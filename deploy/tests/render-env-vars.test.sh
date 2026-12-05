#!/usr/bin/env bash
# Checks deploy/render-env-vars.sh: list settings become numbered keys, blanks are dropped,
# and a missing project id fails without output.
set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/render-env-vars.sh"

fail() { echo "FAIL: $*" >&2; exit 1; }

[[ -f "$script" ]] || fail "$script does not exist"

render() { env -i PATH="$PATH" "$@" bash "$script"; }

# Lists are trimmed, a trailing comma adds nothing, and indexes count only kept items.
expected='Firebase__ProjectId: "p1"
Cors__AllowedOrigins__0: "https://a.vercel.app"
Cors__AllowedOrigins__1: "http://localhost:3000"
Households__CreatorEmails__0: "me@x.com"'
actual="$(render FIREBASE_PROJECT_ID=p1 \
  CORS_ALLOWED_ORIGINS='https://a.vercel.app, http://localhost:3000,' \
  HOUSEHOLD_CREATOR_EMAILS='me@x.com')"
[[ "$actual" == "$expected" ]] || fail "lists rendered as:
$actual"

# One item per line (as typed in GitHub's UI, possibly with CRLF) counts as separate items.
expected='Firebase__ProjectId: "p1"
Cors__AllowedOrigins__0: "https://a.app"
Cors__AllowedOrigins__1: "https://b.app"'
actual="$(render FIREBASE_PROJECT_ID=p1 CORS_ALLOWED_ORIGINS=$'https://a.app\r\nhttps://b.app\n')"
[[ "$actual" == "$expected" ]] || fail "multi-line list rendered as:
$actual"

# An empty or missing list produces no entries (an empty origin must never be allowed).
actual="$(render FIREBASE_PROJECT_ID=p1 CORS_ALLOWED_ORIGINS='')"
[[ "$actual" == 'Firebase__ProjectId: "p1"' ]] || fail "empty lists rendered as:
$actual"

# A missing project id fails and prints nothing to stdout.
if actual="$(render CORS_ALLOWED_ORIGINS='https://a.vercel.app' 2>/dev/null)"; then
  fail "missing FIREBASE_PROJECT_ID did not fail"
fi
[[ -z "$actual" ]] || fail "missing FIREBASE_PROJECT_ID still printed: $actual"

# A value YAML can't hold in double quotes is rejected, naming the key and not the value.
if errors="$(render FIREBASE_PROJECT_ID=p1 HOUSEHOLD_CREATOR_EMAILS='bad"value@x.com' 2>&1 >/dev/null)"; then
  fail "a value containing a double quote was accepted"
fi
[[ "$errors" == *Households__CreatorEmails* && "$errors" != *bad* ]] \
  || fail "rejection message should name the key, not the value: $errors"

echo "PASS: render-env-vars"
