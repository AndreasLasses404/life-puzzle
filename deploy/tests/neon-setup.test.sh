#!/usr/bin/env bash
# Runs deploy/neon-setup.sql against a throwaway PostgreSQL 16 container and checks that
# lifepuzzle_app can read/write tables created later by the owner (as migrations do),
# cannot change the schema, and that re-running the script changes the password.
# Needs only docker.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
setup_sql="$repo_root/deploy/neon-setup.sql"
container="neon-setup-test-$$-$RANDOM"

cleanup() { docker rm -f "$container" >/dev/null 2>&1 || true; }
trap cleanup EXIT

fail() { echo "FAIL: $*" >&2; exit 1; }

docker run -d --name "$container" \
  -e POSTGRES_DB=life_puzzle -e POSTGRES_USER=owner -e POSTGRES_PASSWORD=owner-pass \
  postgres:16-alpine >/dev/null

# TCP only accepts connections once the image's init phase has finished.
for _ in $(seq 1 60); do
  if docker exec "$container" pg_isready -h 127.0.0.1 -U owner -d life_puzzle >/dev/null 2>&1; then break; fi
  sleep 1
done
docker exec "$container" pg_isready -h 127.0.0.1 -U owner -d life_puzzle >/dev/null 2>&1 \
  || fail "PostgreSQL did not become ready"

# Runs SQL from stdin as the owner over the local socket.
as_owner() { docker exec -i "$container" psql -X -q -v ON_ERROR_STOP=1 -U owner -d life_puzzle "$@"; }

# The image trusts loopback connections without a password, so the app connects through the
# container's network address, where scram-sha-256 password checks apply.
app_host="$(docker exec "$container" hostname -i | awk '{print $1}')"

# Runs a SQL command as lifepuzzle_app with a password-checked connection.
as_app() {
  local password="$1" sql="$2"
  docker exec -e PGPASSWORD="$password" "$container" \
    psql -X -q -v ON_ERROR_STOP=1 -h "$app_host" -U lifepuzzle_app -d life_puzzle -c "$sql"
}

run_setup() { as_owner -v app_password="$1" -f - <"$setup_sql"; }

expect_fail() {
  local description="$1"; shift
  if "$@" >/dev/null 2>&1; then fail "expected failure: $description"; fi
}

[[ -f "$setup_sql" ]] || fail "$setup_sql does not exist"

run_setup 'first-Pass-1' >/dev/null || fail "first run of neon-setup.sql"
run_setup 'second-Pass-2' >/dev/null || fail "second run of neon-setup.sql (must be re-runnable)"

# A missing or empty password fails (non-zero exit) and leaves the role's password alone;
# the second-Pass-2 sign-ins below prove it was not cleared.
expect_fail "setup without app_password" as_owner -f - <"$setup_sql"
expect_fail "setup with an empty app_password" run_setup ''

# A table created after setup, by the owner, the way a migration creates one.
as_owner -c 'CREATE TABLE probe (id serial PRIMARY KEY, name text);' >/dev/null

as_app 'second-Pass-2' "INSERT INTO probe(name) VALUES ('x');" >/dev/null || fail "app cannot INSERT into a later table"
as_app 'second-Pass-2' "SELECT count(*) FROM probe;" >/dev/null || fail "app cannot SELECT from a later table"
as_app 'second-Pass-2' "UPDATE probe SET name = 'y';" >/dev/null || fail "app cannot UPDATE a later table"
as_app 'second-Pass-2' "DELETE FROM probe;" >/dev/null || fail "app cannot DELETE from a later table"

expect_fail "app creates a table" as_app 'second-Pass-2' "CREATE TABLE nope (id int);"
expect_fail "app drops a table" as_app 'second-Pass-2' "DROP TABLE probe;"
expect_fail "app signs in with the old password" as_app 'first-Pass-1' "SELECT 1;"

echo "PASS: neon-setup"
