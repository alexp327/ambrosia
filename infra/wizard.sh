#!/usr/bin/env bash
# Walks a human through the steps only a human can do: buy a domain, provision
# the VM, point DNS at it, and write one environment file per environment on the
# box. Re-runnable: every step checks whether it is already done and offers to
# skip. Nothing here is ever run by CI.
set -euo pipefail

# shellcheck source=../scripts/lib/credentials.sh
source "$(dirname "$0")/../scripts/lib/credentials.sh"

STATE_FILE="${HOME}/.ambrosia-wizard-state"
touch "$STATE_FILE"

bold() { printf '\033[1m%s\033[0m\n' "$*"; }
step() { printf '\n\033[1;34m== %s\033[0m\n' "$*"; }
note() { printf '   %s\n' "$*"; }

done_already() { grep -qxF "$1" "$STATE_FILE"; }
mark_done() { grep -qxF "$1" "$STATE_FILE" || echo "$1" >> "$STATE_FILE"; }

confirm() {
  local prompt="$1"
  while true; do
    read -rp "   ${prompt} [y/n] " answer
    case "$answer" in
      y|Y) return 0 ;;
      n|N) return 1 ;;
    esac
  done
}

ask() {
  local prompt="$1" default="${2:-}" answer
  if [[ -n "$default" ]]; then
    read -rp "   ${prompt} [${default}]: " answer
    echo "${answer:-$default}"
  else
    read -rp "   ${prompt}: " answer
    echo "$answer"
  fi
}

checkpoint() {
  local key="$1" description="$2"
  if done_already "$key"; then
    note "Already done: ${description}. Skipping."
    return 1
  fi
  return 0
}

bold "Ambrosia infrastructure wizard"
note "Safe to re-run. Completed steps are recorded in ${STATE_FILE}."

DOMAIN="$(ask 'Apex domain (e.g. ambrosia.example.com)')"
VM_HOST="$(ask 'VM hostname or IP')"
VM_USER="$(ask 'SSH user on the VM' 'root')"
REPO="$(ask 'GitHub repository (owner/name)' 'alexp327/ambrosia')"

step "1. Register the domain"
if checkpoint "domain:${DOMAIN}" "domain ${DOMAIN} registered"; then
  note "Buy ${DOMAIN} from any registrar. Nothing here can do it for you."
  confirm "Is ${DOMAIN} registered and under your control?" && mark_done "domain:${DOMAIN}"
fi

step "2. Provision the VM"
if checkpoint "vm:${VM_HOST}" "VM ${VM_HOST} provisioned"; then
  note "Create a small Linux VM with a public IPv4 address."
  note "2GB RAM is enough: images are built in CI, never on the box."
  confirm "Is the VM running and reachable over SSH?" && mark_done "vm:${VM_HOST}"
fi

step "3. Point DNS at the VM"
if checkpoint "dns:${DOMAIN}" "DNS for ${DOMAIN} and dev.${DOMAIN}"; then
  VM_IP="$(ask "The VM's public IPv4 address")"
  note "Create two A records at your DNS provider:"
  note "  ${DOMAIN}        A  ${VM_IP}"
  note "  dev.${DOMAIN}    A  ${VM_IP}"
  confirm "Are both records created?" || exit 1
  note "Checking resolution (certificates depend on it)..."
  for host in "${DOMAIN}" "dev.${DOMAIN}"; do
    resolved="$(getent hosts "$host" | awk '{print $1}' | head -1 || true)"
    if [[ "$resolved" == "$VM_IP" ]]; then
      note "  ${host} -> ${resolved} ✓"
    else
      note "  ${host} -> ${resolved:-nothing} (expected ${VM_IP}); DNS may still be propagating."
    fi
  done
  confirm "Continue?" && mark_done "dns:${DOMAIN}"
fi

step "4. Install Docker and authorise the CI SSH key"
if checkpoint "vmsetup:${VM_HOST}" "Docker and the deploy key on ${VM_HOST}"; then
  note "This generates a deploy keypair locally and configures the VM over SSH."
  if confirm "Generate a deploy keypair now?"; then
    key_path="${HOME}/.ssh/ambrosia_deploy"
    [[ -f "$key_path" ]] || ssh-keygen -t ed25519 -N '' -f "$key_path" -C "ambrosia-ci"
    ssh-copy-id -i "${key_path}.pub" "${VM_USER}@${VM_HOST}"
    note "Private key to paste into the VM_SSH_KEY secret lives at ${key_path}."
  fi
  if confirm "Install Docker and Compose on the VM now?"; then
    ssh "${VM_USER}@${VM_HOST}" 'bash -s' <<'REMOTE'
set -euo pipefail
if command -v docker >/dev/null 2>&1; then
  echo "Docker already installed."
else
  curl -fsSL https://get.docker.com | sh
fi
docker compose version
mkdir -p /opt/ambrosia
docker network inspect ambrosia-edge >/dev/null 2>&1 || docker network create ambrosia-edge
REMOTE
  fi
  mark_done "vmsetup:${VM_HOST}"
fi

step "5. Write the environment files on the VM"
note "These hold the Postgres password, the Caddy bcrypt hash, and the user"
note "UUID. They are created here once and never written by CI, so rotating a"
note "password is an edit on the box rather than a deploy."
note ""
note "Both sites' basic auth credentials live in the production file: one Caddy"
note "per VM serves both hostnames, and it reads that file. See ADR-0003."
for environment in production staging; do
  if checkpoint "env:${VM_HOST}:${environment}" "${environment} environment file"; then
    if ssh "${VM_USER}@${VM_HOST}" "test -f /opt/ambrosia/${environment}.env"; then
      note "/opt/ambrosia/${environment}.env already exists."
      confirm "Overwrite it?" || { mark_done "env:${VM_HOST}:${environment}"; continue; }
    fi

    if [[ "$environment" == "production" ]]; then
      basic_auth_user="$(ask 'Basic auth username for production' 'ambrosia')"
      read -rsp "   Basic auth password for production: " basic_auth_password; echo
      hash="$(hash_password "$basic_auth_password")"
      unset basic_auth_password

      staging_basic_auth_user="$(ask 'Basic auth username for staging' 'ambrosia')"
      read -rsp "   Basic auth password for staging: " staging_basic_auth_password; echo
      staging_hash="$(hash_password "$staging_basic_auth_password")"
      unset staging_basic_auth_password
    else
      # Staging runs no Caddy, so it checks no credentials of its own; the
      # public Caddy in the production project checks them for it.
      basic_auth_user="unused"
      hash="unused"
    fi
    postgres_password="$(openssl rand -hex 24)"
    user_uuid="$(ask "User UUID for ${environment}" "$(uuidgen | tr '[:upper:]' '[:lower:]')")"

    if [[ "$environment" == "production" ]]; then
      site_address="${DOMAIN}"
      staging_site_address="dev.${DOMAIN}"
      alias_prefix="prod"
      http_port=80
      https_port=443
      seed=false
    else
      # Staging runs no Caddy: one process per VM holds :443.
      site_address=""
      staging_site_address=""
      alias_prefix="staging"
      http_port=8081
      https_port=8444
      seed=true
    fi
    acme_email="$(ask 'Email for Let'"'"'s Encrypt' "admin@${DOMAIN}")"

    ssh "${VM_USER}@${VM_HOST}" "cat > /opt/ambrosia/${environment}.env && chmod 600 /opt/ambrosia/${environment}.env" <<ENV
POSTGRES_PASSWORD=${postgres_password}
AMBROSIA_USER_ID=${user_uuid}
AMBROSIA_BASIC_AUTH_USER=${basic_auth_user}
AMBROSIA_BASIC_AUTH_HASH=${hash}
AMBROSIA_SITE_ADDRESS=${site_address}
AMBROSIA_STAGING_SITE_ADDRESS=${staging_site_address}
AMBROSIA_STAGING_BASIC_AUTH_USER=${staging_basic_auth_user:-}
AMBROSIA_STAGING_BASIC_AUTH_HASH=${staging_hash:-}
AMBROSIA_ACME_EMAIL=${acme_email}
AMBROSIA_SEED_FIXTURES=${seed}
EDGE_ALIAS_PREFIX=${alias_prefix}
CADDY_HTTP_PORT=${http_port}
CADDY_HTTPS_PORT=${https_port}
ENV
    note "Wrote /opt/ambrosia/${environment}.env"
    mark_done "env:${VM_HOST}:${environment}"
  fi
done

step "6. Set the GitHub Actions secrets"
note "CI holds only what it needs to reach the VM and the registry. The database"
note "password is deliberately not among them."
if checkpoint "secrets:${REPO}" "repository secrets"; then
  if confirm "Set them now with the gh CLI?"; then
    gh secret set VM_SSH_HOST --repo "$REPO" --body "$VM_HOST"
    gh secret set VM_SSH_USER --repo "$REPO" --body "$VM_USER"
    gh secret set VM_SSH_KEY --repo "$REPO" < "${HOME}/.ssh/ambrosia_deploy"
    note "GHCR_READ_TOKEN must be a personal access token with read:packages."
    read -rsp "   GHCR read token: " ghcr_token; echo
    gh secret set GHCR_READ_TOKEN --repo "$REPO" --body "$ghcr_token"
    unset ghcr_token
    gh variable set PRODUCTION_HOST --repo "$REPO" --body "$DOMAIN"
    gh variable set STAGING_HOST --repo "$REPO" --body "dev.${DOMAIN}"
  else
    note "Set manually: VM_SSH_HOST, VM_SSH_USER, VM_SSH_KEY, GHCR_READ_TOKEN."
  fi
  mark_done "secrets:${REPO}"
fi

step "7. Protect main"
if checkpoint "protection:${REPO}" "branch protection on main"; then
  confirm "Require a passing CI check before merging to main?" && {
    "$(dirname "$0")/protect-main.sh" "$REPO"
    mark_done "protection:${REPO}"
  }
fi

bold "Done."
note "Push a branch: CI builds images and deploys https://dev.${DOMAIN}."
note "Merge to main: CI deploys https://${DOMAIN}."
