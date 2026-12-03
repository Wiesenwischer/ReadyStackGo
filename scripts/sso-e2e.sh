#!/usr/bin/env bash
# Browser test of single sign-on against the container with the test identity provider
# (plan docs/plans/identity-provider-vorlagen.md E29). Builds both images, starts them, waits
# for /health, runs the Playwright project "sso" and always cleans up. The stack runs as compose
# project "rsgo-sso-e2e" with its own volumes; only those are removed, never the volumes of a
# local development stack (docker-compose.yml names them rsgo-config and rsgo-data).
#
# Usage (repo root): scripts/sso-e2e.sh  (RSGO_SSO_E2E_PORT=8095 scripts/sso-e2e.sh if 8080 is taken)
# Requires: Docker with compose, Node 22 + pnpm, Chromium for Playwright
#           (pnpm exec playwright install --with-deps chromium in src/ReadyStackGo.WebUi).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE=(docker compose -p rsgo-sso-e2e -f "$ROOT/docker-compose.yml" -f "$ROOT/docker-compose.sso-e2e.yml")
VOLUMES=(rsgo-sso-e2e-config rsgo-sso-e2e-data rsgo-sso-e2e-git-cache)
export RSGO_CONTAINER=rsgo-sso-e2e
# Host port of ReadyStackGo (default 8080; set RSGO_SSO_E2E_PORT when a local stack uses it).
export RSGO_SSO_E2E_PORT="${RSGO_SSO_E2E_PORT:-8080}"
export E2E_BASE_URL="http://localhost:$RSGO_SSO_E2E_PORT"
TEMPLATES="$ROOT/src/ReadyStackGo.WebUi/e2e/test-data/identity-provider-templates"

# Without the test templates the built-in template "wysch" points at the real WYSCH.
if [ ! -f "$TEMPLATES/wysch/template.json" ] || [ ! -f "$TEMPLATES/company-sso/template.json" ]; then
  echo "Test templates missing in $TEMPLATES" >&2
  exit 1
fi

# The network "rsgo-net" (ReadyStackGo's deployment network) is created for the test when it is
# missing and removed afterwards only in that case.
RSGO_NET_EXISTED=false
if docker network inspect rsgo-net > /dev/null 2>&1; then
  RSGO_NET_EXISTED=true
fi

reset() {
  "${COMPOSE[@]}" down --remove-orphans || true
  docker rm -f rsgo-sso-e2e rsgo-test-idp > /dev/null 2>&1 || true
  docker volume rm -f "${VOLUMES[@]}" > /dev/null || true
  # The test needs a fresh installation: stop if a volume survived (for example after a Docker crash).
  for volume in "${VOLUMES[@]}"; do
    if docker volume inspect "$volume" > /dev/null 2>&1; then
      echo "Volume $volume could not be removed" >&2
      return 1
    fi
  done
}

cleanup() {
  "${COMPOSE[@]}" logs --no-color > "$ROOT/sso-e2e-containers.log" 2>&1 || true
  reset
  if [ "$RSGO_NET_EXISTED" = false ]; then
    docker network rm rsgo-net > /dev/null 2>&1 || true
  fi
}
trap cleanup EXIT

reset
# ReadyStackGo's deployment network; joined as an external network (docker-compose.sso-e2e.yml).
if [ "$RSGO_NET_EXISTED" = false ]; then
  docker network create rsgo-net > /dev/null
fi
"${COMPOSE[@]}" build

wait_for() {
  local url="$1"
  for _ in $(seq 1 90); do
    if curl -fs "$url" > /dev/null; then
      return 0
    fi
    sleep 2
  done
  echo "Timed out waiting for $url" >&2
  return 1
}

start_stack() {
  "${COMPOSE[@]}" up -d readystackgo test-idp
  wait_for http://localhost:9090/health
  wait_for "$E2E_BASE_URL/health"
}

# The setup wizard runs once per installation: the ams.identity wizard gets a fresh stack of its
# own, then the stack is reset for the WYSCH wizard and the projects that build on it.
start_stack
(cd "$ROOT/src/ReadyStackGo.WebUi" && pnpm run test:e2e:sso --project=sso-wizard-ams-identity)
reset
start_stack
(cd "$ROOT/src/ReadyStackGo.WebUi" && pnpm run test:e2e:sso --project=sso --project=sso-ams-identity)
