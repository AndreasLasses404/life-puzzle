#!/usr/bin/env bash
# One-time Google Cloud setup for the Life Puzzle API (Cloud Run + Neon), safe to re-run:
# each step checks what exists before creating it.
#
#   gcloud auth login
#   gcloud config set project <api-project-id>
#   FIREBASE_PROJECT_ID=<firebase-project-id> deploy/bootstrap.sh
#
# The API runs in its own Google Cloud project (on a Free Trial billing account, so nothing is
# ever charged); the Firebase project, used only for sign-in, stays on the free Spark plan.
#
# Inputs (environment): PROJECT_ID (default: gcloud's current project),
# FIREBASE_PROJECT_ID (optional; set as a GitHub variable when given),
# REGION (default europe-west3), GITHUB_REPO (default AndreasLasses404/life-puzzle).
# Secret values are read from hidden prompts and never printed.
set -euo pipefail

PROJECT_ID="${PROJECT_ID:-$(gcloud config get-value project 2>/dev/null || true)}"
REGION="${REGION:-europe-west3}"
GITHUB_REPO="${GITHUB_REPO:-AndreasLasses404/life-puzzle}"

REPOSITORY=lifepuzzle
POOLED_SECRET=neon-pooled-connection
DIRECT_SECRET=neon-direct-connection
WIF_POOL=github
WIF_PROVIDER=github

if [[ -z "$PROJECT_ID" ]]; then
  echo "No project: run 'gcloud config set project <api-project-id>' or set PROJECT_ID." >&2
  exit 1
fi

# Every gcloud call below targets PROJECT_ID, even when gcloud's config names another project.
export CLOUDSDK_CORE_PROJECT="$PROJECT_ID"

sa_email() { echo "$1@$PROJECT_ID.iam.gserviceaccount.com"; }
API_SA="$(sa_email lifepuzzle-api)"
MIGRATIONS_SA="$(sa_email lifepuzzle-migrations)"
DEPLOYER_SA="$(sa_email lifepuzzle-deployer)"

exists() { "$@" >/dev/null 2>&1; }
created() { echo "  + created $1"; }
present() { echo "  ✓ exists  $1"; }

# New service accounts take a few seconds to be usable in IAM bindings.
retry() {
  local attempt
  for attempt in 1 2 3 4 5 6; do
    if "$@" >/dev/null; then return 0; fi
    echo "  … retrying ($attempt)" >&2
    sleep 5
  done
  "$@" >/dev/null
}

confirm() {
  local answer
  read -r -p "$1 [y/N] " answer
  [[ "$answer" == [yY]* ]]
}

check_billing() {
  echo "Billing"
  local enabled
  if ! enabled="$(gcloud billing projects describe "$PROJECT_ID" --format='value(billingEnabled)' 2>/dev/null)"; then
    echo "  ! could not read billing status; continuing (enabling APIs fails if billing is off)" >&2
    return
  fi
  if [[ "$enabled" != "True" ]]; then
    echo "Billing is not enabled. Link the project to your Free Trial billing account:" >&2
    echo "  https://console.cloud.google.com/billing/linkedaccount?project=$PROJECT_ID" >&2
    exit 1
  fi
  echo "  ✓ enabled"
}

enable_apis() {
  echo "APIs"
  gcloud services enable run.googleapis.com artifactregistry.googleapis.com \
    secretmanager.googleapis.com iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com
  echo "  ✓ enabled"
}

# Reads a connection string from a hidden prompt; insists on Npgsql's Key=Value format.
read_connection_string() {
  local name="$1" value
  while true; do
    read -r -s -p "  Paste $name (Neon 'Connect' → .NET format): " value
    echo >&2
    if [[ "$value" == postgres://* || "$value" == postgresql://* ]]; then
      echo "  ! that is a URL; choose the .NET format (Host=...;Database=...;...)" >&2
    elif [[ "$value" != *Host=* ]]; then
      echo "  ! expected a .NET connection string containing Host=..." >&2
    else
      printf '%s' "$value"
      return
    fi
  done
}

ensure_secret() {
  local name="$1" value
  if exists gcloud secrets describe "$name"; then
    present "secret $name"
    confirm "  Add a new version of $name?" || return 0
    value="$(read_connection_string "$name")"
    printf '%s' "$value" | gcloud secrets versions add "$name" --data-file=- >/dev/null
    echo "  + new version of $name"
  else
    value="$(read_connection_string "$name")"
    printf '%s' "$value" | gcloud secrets create "$name" --replication-policy=automatic --data-file=- >/dev/null
    created "secret $name"
  fi
}

ensure_registry() {
  echo "Artifact Registry"
  if exists gcloud artifacts repositories describe "$REPOSITORY" --location="$REGION"; then
    present "repository $REPOSITORY"
  else
    gcloud artifacts repositories create "$REPOSITORY" --location="$REGION" --repository-format=docker \
      --description="Life Puzzle images" >/dev/null
    created "repository $REPOSITORY"
  fi

  # Keep the 10 most recent versions of each image; delete the rest (Keep wins over Delete).
  local policy
  policy="$(mktemp)"
  cat >"$policy" <<'JSON'
[
  { "name": "keep-recent", "action": { "type": "Keep" }, "mostRecentVersions": { "keepCount": 10 } },
  { "name": "delete-older", "action": { "type": "Delete" }, "condition": { "tagState": "ANY" } }
]
JSON
  gcloud artifacts repositories set-cleanup-policies "$REPOSITORY" --location="$REGION" \
    --policy="$policy" --no-dry-run >/dev/null
  rm -f "$policy"
  echo "  ✓ cleanup policy: keep 10 most recent versions"
}

ensure_sa() {
  local name="$1" display="$2"
  if exists gcloud iam service-accounts describe "$(sa_email "$name")"; then
    present "service account $name"
  else
    gcloud iam service-accounts create "$name" --display-name="$display" >/dev/null
    created "service account $name"
  fi
}

ensure_service_accounts() {
  echo "Service accounts"
  ensure_sa lifepuzzle-api "Life Puzzle API (Cloud Run service)"
  ensure_sa lifepuzzle-migrations "Life Puzzle migrations (Cloud Run job)"
  ensure_sa lifepuzzle-deployer "Life Puzzle deployer (GitHub Actions)"

  echo "Permissions"
  retry gcloud secrets add-iam-policy-binding "$POOLED_SECRET" \
    --member="serviceAccount:$API_SA" --role=roles/secretmanager.secretAccessor
  retry gcloud secrets add-iam-policy-binding "$DIRECT_SECRET" \
    --member="serviceAccount:$MIGRATIONS_SA" --role=roles/secretmanager.secretAccessor
  retry gcloud artifacts repositories add-iam-policy-binding "$REPOSITORY" --location="$REGION" \
    --member="serviceAccount:$DEPLOYER_SA" --role=roles/artifactregistry.writer
  # run.admin: --allow-unauthenticated sets the service's access policy, which run.developer cannot.
  retry gcloud projects add-iam-policy-binding "$PROJECT_ID" \
    --member="serviceAccount:$DEPLOYER_SA" --role=roles/run.admin --condition=None
  local runtime_sa
  for runtime_sa in "$API_SA" "$MIGRATIONS_SA"; do
    retry gcloud iam service-accounts add-iam-policy-binding "$runtime_sa" \
      --member="serviceAccount:$DEPLOYER_SA" --role=roles/iam.serviceAccountUser
  done
  echo "  ✓ api → $POOLED_SECRET; migrations → $DIRECT_SECRET; deployer → registry, Cloud Run, act as runtime accounts"
}

ensure_wif() {
  echo "Workload Identity Federation (GitHub → Google Cloud, no keys)"
  local condition="assertion.repository == '$GITHUB_REPO' && assertion.ref == 'refs/heads/main'"
  local mapping="google.subject=assertion.sub,attribute.repository=assertion.repository,attribute.ref=assertion.ref"

  if exists gcloud iam workload-identity-pools describe "$WIF_POOL" --location=global; then
    present "pool $WIF_POOL"
  else
    gcloud iam workload-identity-pools create "$WIF_POOL" --location=global --display-name="GitHub Actions" >/dev/null
    created "pool $WIF_POOL"
  fi

  # Update on re-runs too, so the condition always matches this script.
  if exists gcloud iam workload-identity-pools providers describe "$WIF_PROVIDER" \
    --location=global --workload-identity-pool="$WIF_POOL"; then
    gcloud iam workload-identity-pools providers update-oidc "$WIF_PROVIDER" --location=global \
      --workload-identity-pool="$WIF_POOL" --attribute-mapping="$mapping" --attribute-condition="$condition" >/dev/null
    present "provider $WIF_PROVIDER (condition updated)"
  else
    gcloud iam workload-identity-pools providers create-oidc "$WIF_PROVIDER" --location=global \
      --workload-identity-pool="$WIF_POOL" --issuer-uri="https://token.actions.githubusercontent.com" \
      --attribute-mapping="$mapping" --attribute-condition="$condition" >/dev/null
    created "provider $WIF_PROVIDER"
  fi

  retry gcloud iam service-accounts add-iam-policy-binding "$DEPLOYER_SA" \
    --role=roles/iam.workloadIdentityUser \
    --member="principalSet://iam.googleapis.com/projects/$PROJECT_NUMBER/locations/global/workloadIdentityPools/$WIF_POOL/attribute.repository/$GITHUB_REPO"
  echo "  ✓ only $GITHUB_REPO on main can act as lifepuzzle-deployer"
}

ensure_github_environment() {
  local provider="$1"
  gh api -X PUT "repos/$GITHUB_REPO/environments/production" --silent \
    -F "deployment_branch_policy[protected_branches]=false" \
    -F "deployment_branch_policy[custom_branch_policies]=true"
  gh api -X POST "repos/$GITHUB_REPO/environments/production/deployment-branch-policies" \
    -f name=main --silent 2>/dev/null || true # already exists on re-runs
  gh variable set GCP_PROJECT_ID --env production --repo "$GITHUB_REPO" --body "$PROJECT_ID"
  gh variable set GCP_REGION --env production --repo "$GITHUB_REPO" --body "$REGION"
  gh variable set GCP_WORKLOAD_IDENTITY_PROVIDER --env production --repo "$GITHUB_REPO" --body "$provider"
  gh variable set GCP_DEPLOYER_SERVICE_ACCOUNT --env production --repo "$GITHUB_REPO" --body "$DEPLOYER_SA"
  if [[ -n "${FIREBASE_PROJECT_ID:-}" ]]; then
    gh variable set FIREBASE_PROJECT_ID --env production --repo "$GITHUB_REPO" --body "$FIREBASE_PROJECT_ID"
  fi
  echo "  ✓ GitHub environment 'production' (main only) with the GCP_* variables${FIREBASE_PROJECT_ID:+ and FIREBASE_PROJECT_ID}"
}

print_github_vars() {
  local provider="projects/$PROJECT_NUMBER/locations/global/workloadIdentityPools/$WIF_POOL/providers/$WIF_PROVIDER"
  cat <<EOF

GitHub Environment 'production' variables:
  GCP_PROJECT_ID=$PROJECT_ID
  GCP_REGION=$REGION
  GCP_WORKLOAD_IDENTITY_PROVIDER=$provider
  GCP_DEPLOYER_SERVICE_ACCOUNT=$DEPLOYER_SA
  FIREBASE_PROJECT_ID=${FIREBASE_PROJECT_ID:-<your Firebase project id>}
Set these yourself in the 'production' environment (comma-separated):
  variable CORS_ALLOWED_ORIGINS    e.g. https://<app>.vercel.app (may be empty)
  secret   HOUSEHOLD_CREATOR_EMAILS your Google email (a secret so it is masked in the public logs)
EOF
  if gh auth status >/dev/null 2>&1 && confirm "Create the GitHub environment and set these variables with gh?"; then
    ensure_github_environment "$provider"
  fi
}

echo "Project $PROJECT_ID, region $REGION, repository $GITHUB_REPO"
check_billing
enable_apis
PROJECT_NUMBER="$(gcloud projects describe "$PROJECT_ID" --format='value(projectNumber)')"
echo "Secrets"
ensure_secret "$POOLED_SECRET"
ensure_secret "$DIRECT_SECRET"
ensure_registry
ensure_service_accounts
ensure_wif
print_github_vars
