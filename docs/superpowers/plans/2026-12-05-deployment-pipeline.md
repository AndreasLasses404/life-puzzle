# Hosted Test Environment and Deployment Pipeline Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every merge to `main` is tested, migrated and deployed to Cloud Run against Neon with no manual steps. Every PR runs the tests.

**Architecture:**
- One GitHub Actions workflow with two jobs: `test` (PRs and `main`) and `deploy` (`main` only, with keyless sign-in to Google Cloud through Workload Identity Federation).
- One-time setup lives in `deploy/`: a re-runnable `gcloud` bootstrap script and a re-runnable Neon SQL script.
- Small shell helpers in `deploy/` hold the logic that can be tested (rendering the env-vars file). Each has a shell test that CI runs.
- One small API change: JSON console logs outside Development.

**Tech Stack:** GitHub Actions (`actions/*`, `google-github-actions/auth@v2`, `google-github-actions/setup-gcloud@v2`), bash, PostgreSQL 16 / `psql`, `gcloud`, .NET 10. Tools that aren't installed locally (shellcheck, actionlint, psql) are run through Docker images.

**Spec:** `docs/superpowers/specs/2026-12-05-deployment-pipeline-design.md`

## Global Constraints

- **Regions:** Cloud Run, the migration job and Artifact Registry in `europe-west3`. Neon in `aws-eu-central-1`, PostgreSQL 16.
- **Names:**
  - Artifact Registry repository `lifepuzzle`.
  - Images `lifepuzzle-api` and `lifepuzzle-migrations`, tagged with the commit SHA. No `latest` tag.
  - Service `lifepuzzle-api`; job `lifepuzzle-migrations`.
  - Service accounts `lifepuzzle-api`, `lifepuzzle-migrations` and `lifepuzzle-deployer`.
  - Workload identity pool `github` with provider `github`.
  - Secrets `neon-pooled-connection` and `neon-direct-connection`.
  - Neon role `lifepuzzle_app`.
  - GitHub Environment `production`.
- **GitHub Environment variables:** `GCP_PROJECT_ID`, `GCP_REGION`, `GCP_WORKLOAD_IDENTITY_PROVIDER`, `GCP_DEPLOYER_SERVICE_ACCOUNT`, `CORS_ALLOWED_ORIGINS`, `HOUSEHOLD_CREATOR_EMAILS`.
- **Cloud Run flags:** `--max-instances 1 --timeout 3600 --allow-unauthenticated`, with `/health` as both the startup probe and the liveness probe. The connection string comes from `ConnectionStrings__DefaultConnection=neon-pooled-connection:latest`. The migration job gets `MIGRATIONS_CONNECTION_STRING=neon-direct-connection:latest` and `--max-retries 0`.
- **Federation condition:** `assertion.repository == 'AndreasLasses404/life-puzzle' && assertion.ref == 'refs/heads/main'`.
- **Packages and secrets:** no new NuGet or npm packages. No secret values in the repo, in workflow files or in logs. The repo is public, so its Actions logs are public too: never echo Environment variables, the env-vars file or `gcloud run services describe` output.
- **Workflow permissions:** least privilege. `test` gets `contents: read`. `deploy` gets `contents: read, id-token: write`.
- **Branch:** work on `feature/deployment-pipeline` (the spec is already committed there).

## Review Focus

- **Empty `CORS_ALLOWED_ORIGINS`** produces no `Cors__AllowedOrigins__*` entries. Nothing like `Cors__AllowedOrigins__0: ""` appears, because that would allow an empty origin. Test: `render-env-vars` test, Task 2.
- **List values with spaces or trailing commas** (`a@x.com, b@y.com,`) produce exactly two trimmed entries. Test: `render-env-vars` test, Task 2.
- **Re-running `neon-setup.sql`** after the role exists, with a new password, succeeds and changes the password. Test: `neon-setup` test, Task 1.
- **A table created after the setup script,** as the owner (the way migrations will create one), can be read and written by `lifepuzzle_app`, and `lifepuzzle_app` cannot `CREATE TABLE` or `DROP TABLE`. Test: `neon-setup` test, Task 1.
- **A failed migration job** stops the workflow before `gcloud run deploy`. This is checked by step order and `set -e` semantics in Task 3, reviewed by reading. It can't be exercised in CI without a Google Cloud project.

---

### Task 1: Neon role setup script

**Files:**
- Create: `deploy/neon-setup.sql`
- Create: `deploy/tests/neon-setup.test.sh`

**Interfaces:**
- Produces:
  - `deploy/neon-setup.sql`, run as `psql "<conn>" -v ON_ERROR_STOP=1 -v app_password=<pw> -f deploy/neon-setup.sql`.
  - `deploy/tests/neon-setup.test.sh`, which exits 0 when the checks pass and needs only `docker`. CI calls it in Task 2.

- [ ] **Step 1: Write the failing test `deploy/tests/neon-setup.test.sh`**

  The script uses `set -euo pipefail`. It starts `postgres:16-alpine` with `POSTGRES_DB=life_puzzle`, `POSTGRES_USER=owner` and a random name, waits for `pg_isready`, and removes the container on `trap EXIT`. It runs `psql` with `docker exec`, mounting the repo's `deploy/` read-only. Assertions, in order:
  1. Running the setup as `owner` with `app_password=first-Pass-1` exits 0.
  2. Running it again with `app_password=second-Pass-2` exits 0 (re-runnable).
  3. As `owner`: `CREATE TABLE probe (id serial primary key, name text);`, which creates a table **after** setup, the way a migration would.
  4. As `lifepuzzle_app` with `PGPASSWORD=second-Pass-2` over TCP (`-h 127.0.0.1`): `INSERT INTO probe(name) VALUES ('x'); SELECT count(*) FROM probe; UPDATE probe SET name='y'; DELETE FROM probe;` succeeds. That covers the new password plus default privileges on tables and the sequence.
  5. As `lifepuzzle_app`, `CREATE TABLE nope(id int);` **fails**, and `DROP TABLE probe;` **fails**.
  6. As `lifepuzzle_app` with `PGPASSWORD=first-Pass-1`, the connection **fails**, which shows the password was changed.

  Use a helper `expect_fail "<description>" <cmd...>` that exits 1 if the command succeeds. Print `PASS: neon-setup` at the end.

- [ ] **Step 2: Run it to verify it fails**

  Run: `bash deploy/tests/neon-setup.test.sh`
  Expected: FAIL, because `deploy/neon-setup.sql` doesn't exist.

- [ ] **Step 3: Implement `deploy/neon-setup.sql`**

  Put a header comment with how to run it, and say that it must run as the owner role that migrations use. psql variables aren't expanded inside `DO $$` blocks, so make every statement that depends on whether the role exists conditional with `SELECT format(...) ... \gexec`:
  - `SELECT format('CREATE ROLE lifepuzzle_app LOGIN PASSWORD %L', :'app_password') WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'lifepuzzle_app') \gexec`
  - `SELECT format('ALTER ROLE lifepuzzle_app WITH LOGIN PASSWORD %L', :'app_password') \gexec`. It always runs, which is harmless on the first run.
  - `SELECT format('GRANT CONNECT ON DATABASE %I TO lifepuzzle_app', current_database()) \gexec`
  - `GRANT USAGE ON SCHEMA public TO lifepuzzle_app;`
  - `GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO lifepuzzle_app;`
  - `GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO lifepuzzle_app;`
  - `ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO lifepuzzle_app;`
  - `ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO lifepuzzle_app;`

  Start with `\set ON_ERROR_STOP on`, and fail early with a clear message if `app_password` isn't set: `\if :{?app_password} \else \echo 'Pass -v app_password=...' \quit \endif`.

- [ ] **Step 4: Run the test to verify it passes**

  Run: `bash deploy/tests/neon-setup.test.sh`
  Expected: `PASS: neon-setup`, exit 0.

- [ ] **Step 5: Lint and commit**

  Run: `docker run --rm -v "$PWD:/mnt" -w /mnt koalaman/shellcheck:stable deploy/tests/neon-setup.test.sh`. Expected: no output, exit 0.

  ```bash
  git add deploy/neon-setup.sql deploy/tests/neon-setup.test.sh
  git commit -m "feat(deploy): Neon setup script for a least-privilege app role"
  ```

---

### Task 2: Env-vars renderer and the CI `test` job

**Files:**
- Create: `deploy/render-env-vars.sh`
- Create: `deploy/tests/render-env-vars.test.sh`
- Create: `.github/workflows/ci-cd.yml` (the `test` job only; Task 3 adds `deploy`)

**Interfaces:**
- Consumes: `deploy/tests/neon-setup.test.sh` (Task 1).
- Produces:
  - `deploy/render-env-vars.sh`. It reads the environment variables `FIREBASE_PROJECT_ID` (required; exit 1 with a message on stderr if empty), `CORS_ALLOWED_ORIGINS` and `HOUSEHOLD_CREATOR_EMAILS` (optional, comma-separated). It writes a Cloud Run env-vars YAML file to stdout and never writes values to stderr.
  - The workflow file, with job id `test`, which Task 3 makes `deploy` depend on.

- [ ] **Step 1: Write the failing test `deploy/tests/render-env-vars.test.sh`**

  The test calls the script with `env -i PATH="$PATH" ...` and compares stdout exactly. Cases:
  1. `FIREBASE_PROJECT_ID=p1`, `CORS_ALLOWED_ORIGINS="https://a.vercel.app, http://localhost:3000,"` and `HOUSEHOLD_CREATOR_EMAILS="me@x.com"` produce exactly:

     ```yaml
     Firebase__ProjectId: "p1"
     Cors__AllowedOrigins__0: "https://a.vercel.app"
     Cors__AllowedOrigins__1: "http://localhost:3000"
     Households__CreatorEmails__0: "me@x.com"
     ```

  2. `FIREBASE_PROJECT_ID=p1` with `CORS_ALLOWED_ORIGINS=""` and `HOUSEHOLD_CREATOR_EMAILS` unset produce exactly `Firebase__ProjectId: "p1"`, with no other lines.
  3. Without `FIREBASE_PROJECT_ID`, the script exits non-zero and stdout is empty.

  Print `PASS: render-env-vars`.

- [ ] **Step 2: Run it to verify it fails**

  Run: `bash deploy/tests/render-env-vars.test.sh`. Expected: FAIL (the script is missing).

- [ ] **Step 3: Implement `deploy/render-env-vars.sh`**

  `set -euo pipefail`. Add a helper `emit_list <ConfigKey> <comma-list>`: split on `,`, trim surrounding whitespace, skip empty items, and print `<ConfigKey>__<i>: "<value>"` with a counter that only increases for kept items. Values are double-quoted. Reject a value containing `"` or a newline (exit 1, naming the **key**, not the value). Origins and emails never contain those characters, so YAML escaping isn't needed.

- [ ] **Step 4: Run the test to verify it passes**

  Run: `bash deploy/tests/render-env-vars.test.sh`. Expected: `PASS: render-env-vars`.

- [ ] **Step 5: Write the `test` job in `.github/workflows/ci-cd.yml`**

  - `name: CI/CD`.
  - `on: pull_request` and `push: branches: [main]`.
  - Top-level `permissions: contents: read`.
  - Job `test` runs on `ubuntu-latest`. Steps:
    1. `actions/checkout@v4`.
    2. `actions/setup-dotnet@v4` with `dotnet-version: 10.0.x`. NuGet caching is the builder's call: `cache: true` needs lock files, so you can skip it.
    3. `dotnet restore LifePuzzle.slnx`.
    4. `dotnet build LifePuzzle.slnx --no-restore -c Release`.
    5. `dotnet test src/LifePuzzle.UnitTests --no-build -c Release`.
    6. `dotnet test src/LifePuzzle.IntegrationTests --no-build -c Release`.
    7. `shellcheck deploy/*.sh deploy/tests/*.sh` (shellcheck is preinstalled on `ubuntu-latest`).
    8. `bash deploy/tests/render-env-vars.test.sh`.
    9. `bash deploy/tests/neon-setup.test.sh`.

- [ ] **Step 6: Lint the workflow and the scripts locally**

  Run:
  - `docker run --rm -v "$PWD:/repo" -w /repo rhysd/actionlint:latest -color`
  - `docker run --rm -v "$PWD:/mnt" -w /mnt koalaman/shellcheck:stable deploy/*.sh deploy/tests/*.sh`

  Expected: both print nothing and exit 0.

  Also run the .NET steps locally to make sure the commands are correct:
  - `dotnet build LifePuzzle.slnx -c Release`
  - `dotnet test src/LifePuzzle.UnitTests --no-build -c Release`
  - `dotnet test src/LifePuzzle.IntegrationTests --no-build -c Release`

  Expected: all pass.

- [ ] **Step 7: Commit**

  ```bash
  git add deploy/render-env-vars.sh deploy/tests/render-env-vars.test.sh .github/workflows/ci-cd.yml
  git commit -m "ci: build and test on every pull request and push to main"
  ```

---

### Task 3: Google Cloud bootstrap script and the `deploy` job

**Files:**
- Create: `deploy/bootstrap.sh`
- Modify: `.github/workflows/ci-cd.yml` (add the `deploy` job)

**Interfaces:**
- Consumes: `deploy/render-env-vars.sh` (Task 2); job id `test` (Task 2); the Dockerfile targets `final` (default) and `migrations`.
- Produces: the Google Cloud resources and names in Global Constraints, which the `deploy` job uses. The bootstrap script finishes by printing the six GitHub Environment variable values.

- [ ] **Step 1: Implement `deploy/bootstrap.sh`**

  `set -euo pipefail`. Inputs:
  - `PROJECT_ID`: from the environment, otherwise from `gcloud config get-value project`; exit if empty.
  - `REGION`: default `europe-west3`.
  - `GITHUB_REPO`: default `AndreasLasses404/life-puzzle`.

  Every step is a small function that checks for the resource (`describe … >/dev/null 2>&1`) before creating it, and logs `✓ exists` or `+ created`. IAM `add-iam-policy-binding` calls are already safe to repeat. Steps, in this order (spec §2):
  1. **`check_billing`:** `gcloud billing projects describe "$PROJECT_ID" --format='value(billingEnabled)'` must be `True`. Otherwise exit 1 with "Enable billing (Firebase Blaze plan): https://console.firebase.google.com/project/$PROJECT_ID/usage/details".
  2. **`enable_apis`:** `run`, `artifactregistry`, `secretmanager`, `iam`, `iamcredentials`, `sts` (`*.googleapis.com`).
  3. **`ensure_secret <name>`** for both secrets:
     - If the secret is missing, `read -rs -p "Paste <name>: "` and create it with `--replication-policy=automatic --data-file=-` fed from the variable through `printf '%s'`.
     - If it exists, ask `Add a new version? [y/N]`.
     - Never echo the value.
  4. **`ensure_registry`:** create the `lifepuzzle` Docker repository in `$REGION`, then `gcloud artifacts repositories set-cleanup-policies` with a policy file written from a heredoc. The policy keeps the 10 most recent versions of each package and deletes older ones.
  5. **`ensure_sa <name> <display>`** for the three service accounts. Then the bindings:
     - `secretAccessor`: `lifepuzzle-api` on `neon-pooled-connection`; `lifepuzzle-migrations` on `neon-direct-connection`.
     - `lifepuzzle-deployer`:
       - `roles/artifactregistry.writer` on the repository;
       - `roles/run.admin` on the project;
       - `roles/iam.serviceAccountUser` on each of the two runtime service accounts.
  6. **`ensure_wif`:**
     - Pool `github`.
     - Provider `github`:
       - `--issuer-uri=https://token.actions.githubusercontent.com`;
       - `--attribute-mapping=google.subject=assertion.sub,attribute.repository=assertion.repository,attribute.ref=assertion.ref`;
       - `--attribute-condition` exactly as in Global Constraints.
     - Bind `roles/iam.workloadIdentityUser` on `lifepuzzle-deployer` to `principalSet://iam.googleapis.com/projects/$PROJECT_NUMBER/locations/global/workloadIdentityPools/github/attribute.repository/$GITHUB_REPO`.
  7. **`print_github_vars`:** print `GCP_PROJECT_ID`, `GCP_REGION`, `GCP_WORKLOAD_IDENTITY_PROVIDER` (full resource name using the project **number**) and `GCP_DEPLOYER_SERVICE_ACCOUNT`, plus reminders to set `CORS_ALLOWED_ORIGINS` and `HOUSEHOLD_CREATOR_EMAILS`. If `gh auth status` succeeds, offer (`[y/N]`) to run `gh api -X PUT repos/$GITHUB_REPO/environments/production` and then `gh variable set … --env production` for the four GCP variables.

  The script must not hold the deployer's or anyone else's key: there is no `gcloud iam service-accounts keys create`.

- [ ] **Step 2: Lint the script**

  Run: `docker run --rm -v "$PWD:/mnt" -w /mnt koalaman/shellcheck:stable deploy/bootstrap.sh && bash -n deploy/bootstrap.sh`. Expected: exit 0, no output.

  This script needs a real project to run, so it isn't exercised until Task 6.

- [ ] **Step 3: Add the `deploy` job to `.github/workflows/ci-cd.yml`**

  - `needs: test`.
  - `if: github.event_name == 'push' && github.ref == 'refs/heads/main'`.
  - `environment: production`.
  - `permissions: contents: read, id-token: write`.
  - `concurrency: { group: deploy-production, cancel-in-progress: false }`.
  - Job-level `env:` maps every `vars.*` (Global Constraints). Add `REGISTRY: ${{ vars.GCP_REGION }}-docker.pkg.dev/${{ vars.GCP_PROJECT_ID }}/lifepuzzle` and `SHA: ${{ github.sha }}`.

  Steps:
  1. `actions/checkout@v4`.
  2. `google-github-actions/auth@v2` with `workload_identity_provider` and `service_account` from vars.
  3. `google-github-actions/setup-gcloud@v2`.
  4. `gcloud auth configure-docker "$GCP_REGION-docker.pkg.dev" --quiet`.
  5. Build and push both images: `docker build -t "$REGISTRY/lifepuzzle-api:$SHA" .` and `docker build --target migrations -t "$REGISTRY/lifepuzzle-migrations:$SHA" .`, then `docker push` both.
  6. **Migrate:**
     - `gcloud run jobs deploy lifepuzzle-migrations` with `--image "$REGISTRY/lifepuzzle-migrations:$SHA"`, `--region "$GCP_REGION"`, `--service-account "lifepuzzle-migrations@$GCP_PROJECT_ID.iam.gserviceaccount.com"`, `--set-secrets MIGRATIONS_CONNECTION_STRING=neon-direct-connection:latest`, `--max-retries 0` and `--quiet`.
     - Then `gcloud run jobs execute lifepuzzle-migrations --region "$GCP_REGION" --wait`.
  7. **Render the env vars:** `FIREBASE_PROJECT_ID="$GCP_PROJECT_ID" bash deploy/render-env-vars.sh > "$RUNNER_TEMP/env.yaml"`. Never `cat` the file.
  8. **Deploy:** `gcloud run deploy lifepuzzle-api` with the flags from Global Constraints, `--service-account "lifepuzzle-api@…"`, `--env-vars-file "$RUNNER_TEMP/env.yaml"`, `--region` and `--quiet`. Probes:
     - `--startup-probe=httpGet.path=/health,httpGet.port=8080,periodSeconds=3,failureThreshold=20`
     - `--liveness-probe=httpGet.path=/health,httpGet.port=8080,periodSeconds=30`

     Check the probe flag syntax with `gcloud run deploy --help`. If the GA command lacks them, use `gcloud beta run deploy`.
  9. **Summary:** `URL=$(gcloud run services describe lifepuzzle-api --region "$GCP_REGION" --format='value(status.url)')`, then `echo "Deployed: $URL" >> "$GITHUB_STEP_SUMMARY"`. Print only the URL.

  Each `run:` step uses `bash` (the default `shell: bash -e {0}`), so a failed migration step ends the job before the deploy step.

- [ ] **Step 4: Lint the workflow**

  Run: `docker run --rm -v "$PWD:/repo" -w /repo rhysd/actionlint:latest -color`. Expected: no output, exit 0.

- [ ] **Step 5: Commit**

  ```bash
  git add deploy/bootstrap.sh .github/workflows/ci-cd.yml
  git commit -m "feat(deploy): bootstrap script and deploy job for Cloud Run and Neon"
  ```

---

### Task 4: JSON console logs outside Development

**Files:**
- Create: `src/LifePuzzle.Api/Extensions/LoggingExtensions.cs`
- Modify: `src/LifePuzzle.Api/Program.cs` (call the extension right after `WebApplication.CreateBuilder(args)`)
- Test: `src/LifePuzzle.IntegrationTests/Logging/LoggingExtensionsTests.cs` (the integration-test project already references Api; this test needs no container)

**Interfaces:**
- Produces: `public static ILoggingBuilder AddEnvironmentConsoleFormat(this ILoggingBuilder logging, IHostEnvironment environment)` in namespace `LifePuzzle.Api.Extensions`.

- [ ] **Step 1: Write the failing tests**

  Each test builds a `ServiceCollection`, calls `services.AddLogging(b => b.AddEnvironmentConsoleFormat(env))` with a stub `IHostEnvironment` (a small private test class; the integration-test project has no Moq), and resolves `IOptions<ConsoleLoggerOptions>` and `IOptions<JsonConsoleFormatterOptions>`.
  - `AddEnvironmentConsoleFormat_Production_UsesJsonFormatterWithScopes`: `EnvironmentName = "Production"` gives `FormatterName == ConsoleFormatterNames.Json`, `IncludeScopes == true` and `TimestampFormat == null`.
  - `AddEnvironmentConsoleFormat_Development_KeepsDefaultFormatter`: `EnvironmentName = "Development"` gives `FormatterName` not equal to `ConsoleFormatterNames.Json`.

- [ ] **Step 2: Run them to verify they fail**

  Run: `dotnet test src/LifePuzzle.IntegrationTests --filter FullyQualifiedName~LoggingExtensionsTests`. Expected: build failure (the extension doesn't exist yet).

- [ ] **Step 3: Implement the extension and call it from `Program.cs`**

  Outside Development, call `logging.AddJsonConsole(o => { o.IncludeScopes = true; o.TimestampFormat = null; })`. In Development, return unchanged. In `Program.cs`, add `builder.Logging.AddEnvironmentConsoleFormat(builder.Environment);`.

- [ ] **Step 4: Run the full tests to verify everything passes**

  Run: `dotnet build LifePuzzle.slnx -c Release && dotnet test src/LifePuzzle.UnitTests -c Release --no-build && dotnet test src/LifePuzzle.IntegrationTests -c Release --no-build`. Expected: all pass, with warnings treated as errors.

- [ ] **Step 5: Commit**

  ```bash
  git add src/LifePuzzle.Api/Extensions/LoggingExtensions.cs src/LifePuzzle.Api/Program.cs src/LifePuzzle.IntegrationTests/Logging/LoggingExtensionsTests.cs
  git commit -m "feat(api): JSON console logs outside Development for Cloud Logging"
  ```

---

### Task 5: README deployment section

**Files:**
- Modify: `README.md`. Replace the body of `## Deploying to Google Cloud` (currently from "Target setup" through the last bullet of "Deploy the API").

- [ ] **Step 1: Rewrite the section** with these subsections (content per spec §5):
  1. **How it works:** PRs run `test`; merges to `main` run test, then migrate, then deploy. Link the Actions tab.
  2. **First-time setup**, in order:
     1. Neon console: project `life-puzzle`, AWS Frankfurt, PostgreSQL 16, database `life_puzzle`.
     2. Run `neon-setup.sql`. psql isn't installed locally, so show both `psql` and `docker run --rm -it postgres:16-alpine psql …`.
     3. Build the two connection strings with `SSL Mode=Require;Timeout=30`: pooled with user `lifepuzzle_app`, direct with the owner.
     4. Turn on Firebase Blaze.
     5. Run `gcloud auth login`, then `gcloud config set project`, then `deploy/bootstrap.sh`.
     6. Set the GitHub Environment variables. Note that the repo is public: Environment variables don't appear in logs as long as workflows don't echo them.
     7. Add the Vercel domain to Firebase Authentication → Authorized domains.
     8. Merge to `main`.
  3. **Day to day:**
     - Rollback command, with the note that migrations aren't rolled back.
     - Rotating a Neon password: `gcloud secrets versions add`, then re-run the last workflow.
     - Writing migrations: don't drop or rename what the running code uses. Do it in two merges.
     - Cold starts are expected; `--min-instances 1` costs money.
  4. **Keep** the existing bullets explaining `--allow-unauthenticated`, port 8080 and `/health`, forwarded headers, `--max-instances 1` and `--timeout 3600`, and extra CORS origins. Rewrite the CORS one to refer to the `CORS_ALLOWED_ORIGINS` variable.

- [ ] **Step 2: Verify that the commands and names in the README match the code**

  Run: `grep -oE 'lifepuzzle[-_a-z]*|neon-(pooled|direct)-connection|europe-west3|GCP_[A-Z_]+|CORS_ALLOWED_ORIGINS|HOUSEHOLD_CREATOR_EMAILS' README.md | sort -u`.

  Expected: every name is in Global Constraints, and nothing is misspelled (for example `lifepuzzle-app`).

- [ ] **Step 3: Commit**

  ```bash
  git add README.md
  git commit -m "docs: README deployment section for the CI/CD pipeline"
  ```

---

### Task 6: Push, CI check, then first-time setup with the owner

This task needs the owner. Steps marked **(owner)** are theirs. Secrets are typed into hidden prompts, never into chat.

- [ ] **Step 1: Push the branch and open a PR.** The `test` job must go green on GitHub, including the integration tests and both shell tests. If it fails, fix it on the branch before continuing.
- [ ] **Step 2 (owner):** Create the Neon project (spec §3), run `neon-setup.sql` with a generated password, and turn on Firebase Blaze.
- [ ] **Step 3 (owner):** `! gcloud auth login`, then `! gcloud config set project <firebase-project-id>`.
- [ ] **Step 4:** Run `deploy/bootstrap.sh` in a terminal the owner can type into, so they can answer the hidden prompts. Then set the GitHub Environment variables through the script's `gh` option. Confirm the result with `gh variable list --env production` (names only).
- [ ] **Step 5:** Merge the PR (owner's decision), then watch the run with `gh run watch`. Expected: `test`, then `deploy`, both pass, with the URL in the run summary.
- [ ] **Step 6: Smoke test.**
  - `curl -s -o /dev/null -w '%{http_code}' <url>/health` returns `200`.
  - `curl -s -o /dev/null -w '%{http_code}' <url>/api/households` returns `401`.
- [ ] **Step 7 (owner):** From the frontend, sign in, invite the second household member, and check together that grocery-list changes show up live on both devices.
