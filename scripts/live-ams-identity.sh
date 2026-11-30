#!/usr/bin/env bash
# Sign-in with the example template "ams.identity" against a REAL ams.identity (plan
# docs/plans/ams-identity-anmeldung.md E9). Starts a fresh ReadyStackGo with the template mounted,
# runs the Playwright project "live" (e2e/live-ams-identity.spec.ts) and always cleans up.
# Without the variables below it does nothing and ends successfully. Never part of CI.
#
#   RSGO_LIVE_AMS_IDENTITY_AUTHORITY      OpenID Connect address of the tenant, https://host/identity/tenant/oidc
#   RSGO_LIVE_AMS_IDENTITY_CLIENT_ID      client registered at ams.identity for this installation
#   RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET  its secret
#   RSGO_LIVE_AMS_IDENTITY_USERNAME       test user at ams.identity
#   RSGO_LIVE_AMS_IDENTITY_PASSWORD       its password
#   RSGO_LIVE_AMS_IDENTITY_EMAIL          its email address
#
# Register at ams.identity, for the client: the redirect URI
#   http://localhost:${RSGO_LIVE_PORT:-8080}/api/auth/oidc/ams-identity/callback
# and the scopes profile and email. The container must reach the tenant and trust its certificate.
#
# Usage (repo root): scripts/live-ams-identity.sh   (RSGO_LIVE_PORT=8095 if 8080 is taken,
#                    RSGO_LIVE_KEEP=1 to leave the installation running for a look)
# Requires: Docker with compose, Node 22 + pnpm, Chromium for Playwright.
set -euo pipefail

REQUIRED=(
  RSGO_LIVE_AMS_IDENTITY_AUTHORITY
  RSGO_LIVE_AMS_IDENTITY_CLIENT_ID
  RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET
  RSGO_LIVE_AMS_IDENTITY_USERNAME
  RSGO_LIVE_AMS_IDENTITY_PASSWORD
  RSGO_LIVE_AMS_IDENTITY_EMAIL
)
MISSING=()
for name in "${REQUIRED[@]}"; do
  if [ -z "${!name:-}" ]; then
    MISSING+=("$name")
  fi
done
if [ ${#MISSING[@]} -gt 0 ]; then
  echo "Skipped: the test against a real ams.identity needs ${MISSING[*]}."
  exit 0
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE=(docker compose -p rsgo-live-sso -f "$ROOT/docker-compose.yml" -f "$ROOT/docker-compose.live-sso.yml")
VOLUMES=(rsgo-live-sso-config rsgo-live-sso-data rsgo-live-sso-git-cache)
export RSGO_LIVE_PORT="${RSGO_LIVE_PORT:-8080}"
export E2E_BASE_URL="http://localhost:$RSGO_LIVE_PORT"

if [ ! -f "$ROOT/examples/identity-provider-templates/ams-identity/template.json" ]; then
  echo "Example template missing in $ROOT/examples/identity-provider-templates" >&2
  exit 1
fi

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

# The test needs a fresh installation: its first administrator gets the email address of the test user.
reset
if [ "$RSGO_NET_EXISTED" = false ]; then
  docker network create rsgo-net > /dev/null
fi
"${COMPOSE[@]}" build readystackgo
"${COMPOSE[@]}" up -d readystackgo

for _ in $(seq 1 90); do
  if curl -fs "$E2E_BASE_URL/health" > /dev/null; then
    break
  fi
  sleep 2
done
curl -fs "$E2E_BASE_URL/health" > /dev/null || { echo "Timed out waiting for $E2E_BASE_URL/health" >&2; exit 1; }

echo "Redirect URI to register at ams.identity: $E2E_BASE_URL/api/auth/oidc/ams-identity/callback"
cd "$ROOT/src/ReadyStackGo.WebUi"
pnpm run test:e2e:live
