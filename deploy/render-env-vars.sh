#!/usr/bin/env bash
# Writes the API's Cloud Run settings as an env-vars YAML file to stdout, for
# `gcloud run deploy --env-vars-file`. Inputs (environment variables):
#   FIREBASE_PROJECT_ID       required
#   CORS_ALLOWED_ORIGINS      optional, comma-separated
#   HOUSEHOLD_CREATOR_EMAILS  optional, comma-separated
# Values are never written to stderr: the repository's workflow logs are public.
set -euo pipefail

emit() {
  local key="$1" value="$2"
  if [[ "$value" == *'"'* || "$value" == *$'\n'* || "$value" == *\\* ]]; then
    echo "render-env-vars: $key has a character that is not allowed (\", \\ or newline)" >&2
    exit 1
  fi
  printf '%s: "%s"\n' "$key" "$value"
}

# Prints <key>__0, <key>__1, ... for the non-blank items of a list separated by commas or
# newlines (one per line is how values are often typed into GitHub's UI).
emit_list() {
  local key="$1" list="$2" item index=0
  local -a items
  list="${list//$'\r'/}"
  list="${list//$'\n'/,}"
  IFS=',' read -r -a items <<<"$list"
  for item in "${items[@]}"; do
    item="${item#"${item%%[![:space:]]*}"}"
    item="${item%"${item##*[![:space:]]}"}"
    [[ -n "$item" ]] || continue
    emit "${key}__${index}" "$item"
    index=$((index + 1))
  done
}

if [[ -z "${FIREBASE_PROJECT_ID:-}" ]]; then
  echo "render-env-vars: FIREBASE_PROJECT_ID is required" >&2
  exit 1
fi

# Render everything first, so a rejected value leaves stdout empty.
output="$(
  emit Firebase__ProjectId "$FIREBASE_PROJECT_ID"
  emit_list Cors__AllowedOrigins "${CORS_ALLOWED_ORIGINS:-}"
  emit_list Households__CreatorEmails "${HOUSEHOLD_CREATOR_EMAILS:-}"
)"
printf '%s\n' "$output"
