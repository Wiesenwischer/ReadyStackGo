#!/usr/bin/env bash
# Sign-in with the built-in template "ams.identity" against a REAL ams.identity (plan
# docs/plans/ams-identity-anmeldung.md E9, docs/specs/registrierung-mit-zugangsdaten.md). Each part
# runs on a fresh ReadyStackGo and is skipped without its variables; the script always cleans up.
# Never part of CI.
#
# Always:
#   RSGO_LIVE_AMS_IDENTITY_AUTHORITY        OpenID Connect address of the tenant, https://host/identity/tenant/oidc
#   RSGO_LIVE_AMS_IDENTITY_USERNAME         test user at ams.identity (signs in)
#   RSGO_LIVE_AMS_IDENTITY_PASSWORD         its password
# Setup wizard, registration with an account (e2e/live-wizard-ams-identity.spec.ts):
#   RSGO_LIVE_AMS_IDENTITY_ADMIN_USERNAME   account with the right ManageDeployments
#   RSGO_LIVE_AMS_IDENTITY_ADMIN_PASSWORD   its password
#   (the run leaves the deployment rsgo:<registration name> at the tenant)
# Client registered by hand (e2e/live-ams-identity.spec.ts):
#   RSGO_LIVE_AMS_IDENTITY_CLIENT_ID        client registered at ams.identity for this installation
#   RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET    its secret
#   RSGO_LIVE_AMS_IDENTITY_EMAIL            email address of the test user
#   with the redirect URI http://localhost:${RSGO_LIVE_PORT:-8080}/api/auth/oidc/ams-identity/callback
#   and the scopes openid, profile and email.
# The container must reach the tenant and trust its certificate.
#
# Usage (repo root): scripts/live-ams-identity.sh   (RSGO_LIVE_PORT=8095 if 8080 is taken,
#                    RSGO_LIVE_KEEP=1 to leave the installation running for a look)
# Requires: Docker with compose, Node 22 + pnpm, Chromium for Playwright.
set -euo pipefail

all_set() {
  for name in "$@"; do
    if [ -z "${!name:-}" ]; then
      return 1
    fi
  done
}
COMMON=(RSGO_LIVE_AMS_IDENTITY_AUTHORITY RSGO_LIVE_AMS_IDENTITY_USERNAME RSGO_LIVE_AMS_IDENTITY_PASSWORD)
PROJECTS=()
if all_set "${COMMON[@]}" RSGO_LIVE_AMS_IDENTITY_ADMIN_USERNAME RSGO_LIVE_AMS_IDENTITY_ADMIN_PASSWORD; then
  PROJECTS+=(live-wizard)
fi
if all_set "${COMMON[@]}" RSGO_LIVE_AMS_IDENTITY_CLIENT_ID RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET RSGO_LIVE_AMS_IDENTITY_EMAIL; then
  PROJECTS+=(live)
fi
if [ ${#PROJECTS[@]} -eq 0 ]; then
  echo "Skipped: set ${COMMON[*]} and either the ADMIN_* variables (setup wizard) or CLIENT_ID, CLIENT_SECRET and EMAIL."
  exit 0
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE=(docker compose -p rsgo-live-sso -f "$ROOT/docker-compose.yml" -f "$ROOT/docker-compose.live-sso.yml")
VOLUMES=(rsgo-live-sso-config rsgo-live-sso-data rsgo-live-sso-git-cache)
export RSGO_LIVE_PORT="${RSGO_LIVE_PORT:-8080}"
export E2E_BASE_URL="http://localhost:$RSGO_LIVE_PORT"

RSGO_NET_EXISTED=false
if docker network inspect rsgo-net > /dev/null 2>&1; then
  RSGO_NET_EXISTED=true
fi

reset() {
  "${COMPOSE[@]}" down --remove-orphans || true
  docker rm -f rsgo-live-sso > /dev/null 2>&1 || true
  docker volume rm -f "${VOLUMES[@]}" > /dev/null || true
}

cleanup() {
  if [ "${RSGO_LIVE_KEEP:-}" = "1" ]; then
    echo "Left running: $E2E_BASE_URL (container rsgo-live-sso). Remove it with:"
    echo "  ${COMPOSE[*]} down -v"
    return
  fi
  reset
  if [ "$RSGO_NET_EXISTED" = false ]; then
    docker network rm rsgo-net > /dev/null 2>&1 || true
  fi
}
trap cleanup EXIT

# Every part needs a fresh installation: the setup wizard runs once per installation.
reset
if [ "$RSGO_NET_EXISTED" = false ]; then
  docker network create rsgo-net > /dev/null
fi
"${COMPOSE[@]}" build readystackgo

start_fresh() {
  reset
  "${COMPOSE[@]}" up -d readystackgo
  for _ in $(seq 1 90); do
    if curl -fs "$E2E_BASE_URL/health" > /dev/null; then
      return 0
    fi
    sleep 2
  done
  echo "Timed out waiting for $E2E_BASE_URL/health" >&2
  return 1
}

echo "Redirect URI of this installation: $E2E_BASE_URL/api/auth/oidc/ams-identity/callback"
for project in "${PROJECTS[@]}"; do
  start_fresh
  (cd "$ROOT/src/ReadyStackGo.WebUi" && pnpm run test:e2e:live --project="$project")
done
