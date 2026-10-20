#!/usr/bin/env bash
# Shared by the wizard, the local env generator, and the test scripts: where the
# throwaway credentials the test stacks run on come from, and where the Clerk
# values they sign in with are found.

# The test stacks live for one invocation and are torn down with their volumes,
# so their credentials are generated rather than written down. A literal would
# never be a real credential, only a secret scanner's finding.
random_password() {
  openssl rand -hex 16
}

# Shared between compose projects on the VM so the one public Caddy can reach
# the staging stack's containers.
ensure_edge_network() {
  docker network inspect ambrosia-edge >/dev/null 2>&1 || docker network create ambrosia-edge >/dev/null
}

# The Clerk development instance a test stack signs in against, and the e2e
# test User it signs in as. CI sets these from repository secrets; locally they
# come from the repository's .env, which `make up` writes. A value already in
# the environment wins. Exits naming whatever is still missing.
CLERK_TEST_VARIABLES=(CLERK_PUBLISHABLE_KEY CLERK_FRONTEND_API_URL CLERK_SECRET_KEY E2E_CLERK_USER_ID)

require_clerk_test_env() {
  local env_file="$1" name value missing=()
  for name in "${CLERK_TEST_VARIABLES[@]}"; do
    if [[ -z "${!name:-}" && -f "$env_file" ]]; then
      value="$(sed -n "s/^${name}=//p" "$env_file" | tail -n 1)"
      [[ -n "$value" ]] && export "${name}=${value}"
    fi
    [[ -n "${!name:-}" ]] || missing+=("$name")
  done
  if (( ${#missing[@]} > 0 )); then
    echo "Missing ${missing[*]}: set them, or add them to ${env_file}." >&2
    exit 1
  fi
}
