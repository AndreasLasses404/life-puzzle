# Life Puzzle — Hosted Test Environment and Deployment Pipeline — Design

Date: 2026-12-05
Status: Awaiting owner approval
Builds on: `2026-12-02-auth-and-deployment-design.md` (Part 1, deployment readiness). This design reverses that document's non-goal "Infrastructure-as-code or CI/CD pipelines".

## Intent

The owner and their wife want to test the app together on their own devices against a hosted API and database. Today, testing happens only locally in a browser. Some problems only appear when two people share a household, for example realtime grocery-list updates and invitations. To find those problems, every merge to `main` should be live within minutes, with no manual `docker push` or `gcloud` steps.

This is a shared **test environment**, not a launch. The data is test data.

## Goals

1. **CI:** every pull request and every push to `main` builds the solution and runs unit and integration tests on GitHub Actions.
2. **CD:** every push to `main` that passes CI pushes both images to Artifact Registry, runs the migration job against Neon, then deploys a new Cloud Run revision of the API.
3. **One-time setup is in the repo** and can be re-run: a script for Google Cloud and a SQL script for Neon. Following the README from zero gives a working environment.
4. **Least privilege:**
   - GitHub signs in to Google Cloud with no stored key (Workload Identity Federation), and only from this repository's `main` branch.
   - The API, migrations and deployer each have their own service account and can read only the secret they need.
   - The API connects to Neon as a role that can read and write data but cannot change the schema.

## Non-goals

- Staging or preview environments, or Neon branches per PR. There is one environment.
- Manual approval before deploying, and backups before migrations. Neon's built-in point-in-time restore covers mistakes.
- Terraform or any other infrastructure-as-code tool. It can be added later if a second environment appears.
- Deploying the frontend (Vercel). The API only needs the frontend's origin in configuration.
- Scaling beyond one instance or adding a SignalR backplane.
- A custom domain. The `*.run.app` URL is enough.

## Anti-goals

- A long-lived Google Cloud key stored in GitHub.
- Secrets or connection strings in the repo, in workflow files or in workflow logs.
- A pull request, a fork or another branch being able to deploy or read production secrets.
- An API revision going live before the migrations it needs have succeeded.

## Constraints

- **Regions:** Neon in `aws-eu-central-1` (Frankfurt), with PostgreSQL 16 to match local `docker-compose` and Testcontainers. Cloud Run, Artifact Registry and the migration job in `europe-west3` (Frankfurt).
- **Google Cloud project:** a separate project for the API, on a **Free Trial** billing account, so the owner can never be charged (decided by the owner on 2026-12-05, replacing "use the Firebase project"). The Firebase project stays on the free Spark plan and is only used for sign-in; its id is the separate GitHub variable `FIREBASE_PROJECT_ID`. When the trial ends the API stops until the owner decides to upgrade or move.
- **Repository:** GitHub `AndreasLasses404/life-puzzle`.
- **Existing pieces are reused unchanged:**
  - the Dockerfile's `final` and `migrations` targets;
  - the secret names `neon-pooled-connection` and `neon-direct-connection`;
  - the Cloud Run flags from the README: `--max-instances 1`, `--timeout 3600`, `/health` as the probe and port 8080.
- **No new NuGet or npm packages.** GitHub Actions from `actions/*` and `google-github-actions/*` are allowed.

## Approaches considered

| | Approach | Trade-off | Decision |
|---|---|---|---|
| A | **GitHub Actions + a committed re-runnable bootstrap script (gcloud) + a Neon SQL setup script** | Quickest to working; setup is a script rather than declared state, so drift made by hand in the console goes unnoticed | **Chosen by the owner** |
| B | Terraform for Google Cloud and Neon + GitHub Actions | Reproducible, declared state; adds a new tool, a remote state bucket and a Neon API key for one environment used by two people | Rejected (possible later) |
| C | Google Cloud Build triggers | No Google credentials in GitHub; PR checks and logs move out of GitHub and need a separate GitHub connection | Rejected |

## Decided by the owner

- Purpose: a hosted environment where the owner and their wife test together.
- One environment, deployed automatically on every merge to `main`.
- Neon in Frankfurt, created from scratch; Cloud Run in `europe-west3`.
- Approach A.

---

## Design

### 1. CI/CD workflow — `.github/workflows/ci-cd.yml`

**Triggers:** `pull_request` (any target branch) and `push` to `main`.

**Job `test`** (always runs, `ubuntu-latest`, `permissions: contents: read`):
1. Checkout; `actions/setup-dotnet` with `10.0.x`.
2. `dotnet restore`, `dotnet build --no-restore -c Release` (warnings are already errors through `Directory.Build.props`).
3. `dotnet test` for unit and integration tests with `--no-build -c Release`. Integration tests use Testcontainers, which works with the Docker that comes on GitHub's Ubuntu runners.
4. `shellcheck deploy/*.sh` (shellcheck comes on the runner).

**Job `deploy`** (`needs: test`, only `if: github.event_name == 'push' && github.ref == 'refs/heads/main'`):
- `environment: production`, a GitHub Environment that holds the variables below. Its branch rule allows only `main`.
- `permissions: contents: read, id-token: write`.
- `concurrency: { group: deploy-production, cancel-in-progress: false }`, so deploys run one at a time and in order.
- Steps:
  1. `google-github-actions/auth` with Workload Identity Federation, acting as the deployer service account.
  2. `google-github-actions/setup-gcloud`; `gcloud auth configure-docker europe-west3-docker.pkg.dev`.
  3. Build and push both images, tagged with the commit SHA:
     - `$REGISTRY/lifepuzzle-api:$SHA` (default target)
     - `$REGISTRY/lifepuzzle-migrations:$SHA` (`--target migrations`)

     `$REGISTRY` = `europe-west3-docker.pkg.dev/$PROJECT/lifepuzzle`. No `latest` tag: every revision points to an exact image.
  4. `gcloud run jobs deploy lifepuzzle-migrations --image …migrations:$SHA --service-account lifepuzzle-migrations@… --set-secrets MIGRATIONS_CONNECTION_STRING=neon-direct-connection:latest --max-retries 0`, then `gcloud run jobs execute lifepuzzle-migrations --wait`. If the run fails, the workflow fails and the API is not deployed. The migrations bundle only applies migrations that are still pending, so it runs on every deploy.
  5. Deploy the API:

     ```bash
     gcloud run deploy lifepuzzle-api \
       --image …api:$SHA \
       --service-account lifepuzzle-api@… \
       --allow-unauthenticated \
       --max-instances 1 --timeout 3600 \
       --startup-probe httpGet.path=/health,… --liveness-probe httpGet.path=/health,… \
       --set-secrets ConnectionStrings__DefaultConnection=neon-pooled-connection:latest \
       --set-env-vars …
     ```

     `--set-env-vars` sets `Firebase__ProjectId`, `Cors__AllowedOrigins__N` and `Households__CreatorEmails__N`. A step before the deploy builds that string from GitHub Environment variables: comma-separated lists are expanded into `__0`, `__1`, and so on. Use `--env-vars-file` (a YAML file written in the step) rather than the inline flag, because values may contain commas.
  6. Print the service URL as a job summary.

**GitHub Environment `production` variables** (variables, not secrets; none of them is a credential):

| Variable | Example |
|---|---|
| `GCP_PROJECT_ID` | the API's Google Cloud project id |
| `FIREBASE_PROJECT_ID` | the Firebase project id (sign-in) |
| `GCP_REGION` | `europe-west3` |
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | `projects/<number>/locations/global/workloadIdentityPools/github/providers/github` |
| `GCP_DEPLOYER_SERVICE_ACCOUNT` | `lifepuzzle-deployer@<project>.iam.gserviceaccount.com` |
| `CORS_ALLOWED_ORIGINS` | `https://<app>.vercel.app,http://localhost:3000` (may be empty) |
| `HOUSEHOLD_CREATOR_EMAILS` | the owner's Google email |

`Firebase__ProjectId` is set from `FIREBASE_PROJECT_ID`.

**The repository is public, so its Actions logs are public too** (decided by the builder). Steps read these variables through `env:` and never echo them, the generated env-vars file, or `gcloud`'s full service description. This keeps the owner's email (`HOUSEHOLD_CREATOR_EMAILS`) out of the logs.

The bootstrap script prints these values, and the owner sets them in GitHub once. Builder's call: the script may set them itself with `gh variable set --env production` when `gh` is logged in.

### 2. Google Cloud bootstrap — `deploy/bootstrap.sh`

A bash script (`set -euo pipefail`) that is **safe to re-run**: each step checks whether its resource exists before creating it. Inputs come from environment variables or prompts: `PROJECT_ID` (required), `REGION` (default `europe-west3`) and `GITHUB_REPO` (default `AndreasLasses404/life-puzzle`). It never echoes secret values.

Steps:

1. **Billing check:** Cloud Run, Artifact Registry and Secret Manager need billing enabled on the project (a Free Trial billing account). The usage stays within free tiers, but the account must exist. If `gcloud billing projects describe` shows billing disabled, stop with a clear message that links to the project's billing page.
2. **Enable APIs:** `run`, `artifactregistry`, `secretmanager`, `iam`, `iamcredentials`, `sts`.
3. **Secrets** (before the service accounts, because a permission on a secret can only be granted once the secret exists):
   - Create `neon-pooled-connection` and `neon-direct-connection` if they are missing. The script reads each value with a silent prompt (`read -s`) and stores it with `--data-file=-`, so values never appear in shell history.
   - If a secret already exists, the script asks whether to add a new version.
4. **Artifact Registry:** Docker repository `lifepuzzle` in the region, with a cleanup policy that keeps the 10 most recent versions of each image and deletes older ones, to stay in the free tier.
5. **Service accounts:**
   - `lifepuzzle-api`: runtime identity of the Cloud Run service. `roles/secretmanager.secretAccessor` on secret `neon-pooled-connection` only.
   - `lifepuzzle-migrations`: runtime identity of the migration job. `roles/secretmanager.secretAccessor` on `neon-direct-connection` only.
   - `lifepuzzle-deployer`: the identity GitHub acts as. It has:
     - `roles/artifactregistry.writer` on the `lifepuzzle` repository;
     - `roles/run.admin` on the project, because `--allow-unauthenticated` changes the service's access policy, which `run.developer` cannot do;
     - `roles/iam.serviceAccountUser` on the two runtime accounts only, which lets it deploy services and jobs that run as them;
     - no access to any secret.
6. **Workload Identity Federation:**
   - Pool `github`, with OIDC provider `github` (issuer `https://token.actions.githubusercontent.com`).
   - Attribute mapping: `google.subject=assertion.sub`, plus `attribute.repository` and `attribute.ref`.
   - Attribute condition: `assertion.repository == '<GITHUB_REPO>' && assertion.ref == 'refs/heads/main'`. No other repository or branch can get a Google token at all.
   - Grant `roles/iam.workloadIdentityUser` on `lifepuzzle-deployer` to `principalSet://…/workloadIdentityPools/github/attribute.repository/<GITHUB_REPO>`.
7. **Print** the values for the GitHub Environment (section 1).

The owner runs it once from WSL, after `gcloud auth login` and `gcloud config set project <id>`.

### 3. Neon setup — `deploy/neon-setup.sql` and README steps

**Manual steps in the Neon console** (documented in the README):
1. Create project `life-puzzle` in AWS Frankfurt (`aws-eu-central-1`), PostgreSQL 16, with database `life_puzzle`. The owner role Neon creates (`neondb_owner` or similar) is used **only for migrations**.
2. Run `deploy/neon-setup.sql` once with `psql` as the owner role, on the direct connection, **before the first deploy**:

   ```bash
   psql "<direct connection string>" -v app_password="<generated>" -f deploy/neon-setup.sql
   ```

**What the script does** (safe to re-run):
- `CREATE ROLE lifepuzzle_app LOGIN PASSWORD :'app_password'` if the role is missing; otherwise `ALTER ROLE … PASSWORD`.
- `GRANT CONNECT ON DATABASE life_puzzle`; `GRANT USAGE ON SCHEMA public`.
- `GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public` and `GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public` to `lifepuzzle_app`. This covers anything that already exists.
- `ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO lifepuzzle_app`, and the same for sequences. Tables that **future migrations** create as the owner are then granted automatically, so EF migrations stay free of environment-specific role names. That matters because the same migrations run against the Testcontainers databases in tests.

**Connection strings** (both get `SSL Mode=Require;Timeout=30`, as the README already says):
- **Pooled, used by the API:** the `-pooler` host, user `lifepuzzle_app`. Stored in `neon-pooled-connection`.
- **Direct, used by migrations:** the non-pooler host, as the owner role. Stored in `neon-direct-connection`.

**Order on first setup:** create Neon, run `neon-setup.sql`, run `bootstrap.sh`, set the GitHub Environment variables, then merge to `main`. The first run creates the Cloud Run service and job.

### 4. Structured logging (builder's call, not confirmed by the owner)

Outside Development, log through the built-in JSON console formatter (`builder.Logging.AddJsonConsole()`, no new package). Cloud Logging then shows severity levels and structured fields, which makes it much easier to find out what went wrong after a test session. Development keeps the plain console output. Include `"IncludeScopes": true`; leave the timestamp off, because Cloud Logging records it.

Cloud Logging only reads severity from a field named `severity`, and the .NET JSON formatter writes `LogLevel`. So severity mapping won't work without a custom formatter, which this design doesn't ask for. JSON output alone is still worth it, because it makes logs searchable by field. Builder: don't write a custom formatter.

### 5. README

Replace the manual "Deploying to Google Cloud" commands with:
- An overview of the pipeline and what triggers it.
- First-time setup, in the order from section 3. Include the Firebase step: add the Vercel domain to Firebase Authentication → Authorized domains.
- Day-to-day use:
  - Merging to `main` deploys; watch it in the Actions tab.
  - **Rollback:** `gcloud run services update-traffic lifepuzzle-api --to-revisions <revision>=100 --region europe-west3`. Rolling back a revision does not roll back migrations.
  - **Rotating a Neon password:** add a new secret version, then re-run the last deploy. Cloud Run resolves `:latest` when a revision is deployed.
- **Writing migrations for this setup:** migrations run before the new revision goes live, while the old revision is still serving. Don't drop or rename a column or table that the current code still uses. Do it in two merges instead: stop using it, then remove it.
- **Cold starts:** after a period of no traffic, the first request can take a few seconds while Cloud Run and Neon both wake up. That's expected; `--min-instances 1` removes the Cloud Run part at a cost.
- Keep the existing explanations of the flags (`--max-instances 1`, `--timeout 3600`, `/health`, forwarded headers).

### Tests and verification

- **CI proves itself:** the PR that adds the workflow must show the `test` job passing on GitHub, including integration tests on the runner.
- `shellcheck` passes on `deploy/bootstrap.sh`.
- If structured logging is added, an integration test or unit test asserts that the JSON console formatter is registered outside Development. Builder: keep this light.
- **End-to-end check by the owner after setup:** merge to `main`, then confirm:
  - the deploy job passes;
  - `GET <url>/health` returns 200;
  - a request without a token returns 401;
  - signing in from the frontend works;
  - two people in the same household see each other's grocery-list changes live.

## Left to the builder

- Splitting the workflow into reusable steps or one file. One file is the default.
- Exact `gcloud` flags for the cleanup policy and the job's resources (CPU and memory defaults are fine).
- Whether the bootstrap script also sets the GitHub Environment variables through `gh`.
- How the env-vars YAML is generated in the workflow (bash or a small inline script), as long as list variables become `__0`, `__1`, and so on, and empty lists produce no entries.
- Caching NuGet packages in the `test` job.
- Docker layer caching in the `deploy` job (not required).
- README wording.
