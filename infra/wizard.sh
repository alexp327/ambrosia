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
VM_USER="$(ask 'SSH user on the VM' 'ubuntu')"
note "Cloud images (EC2, Lightsail) disable root login and expect the image's"
note "default user with the keypair the VM was launched with. If your ~/.ssh/config"
note "only matches a host alias, ssh by IP will not find that key, so name it here."
# Validated here rather than at the first ssh, where a wrong answer surfaces as
# "Permission denied (publickey)" and looks like a problem with the VM.
while true; do
  VM_LOGIN_KEY="$(ask 'Path to the private key file that already logs into the VM, e.g. ~/.ssh/ambrosia.pem (blank for ssh defaults)' '')"
  [[ -z "$VM_LOGIN_KEY" ]] && break
  VM_LOGIN_KEY="${VM_LOGIN_KEY/#\~/$HOME}"
  # A bare name is a key in ~/.ssh, and .pem is easy to leave off.
  [[ "$VM_LOGIN_KEY" == */* ]] || VM_LOGIN_KEY="${HOME}/.ssh/${VM_LOGIN_KEY}"
  [[ -f "$VM_LOGIN_KEY" ]] && break
  [[ -f "${VM_LOGIN_KEY}.pem" ]] && { VM_LOGIN_KEY="${VM_LOGIN_KEY}.pem"; break; }
  note "No such file: ${VM_LOGIN_KEY}. Keys in ~/.ssh:"
  find "${HOME}/.ssh" -maxdepth 1 -type f ! -name '*.pub' ! -name 'config' \
    ! -name 'known_hosts*' -printf '     %f\n' 2>/dev/null || true
done
if [[ -n "$VM_LOGIN_KEY" ]]; then note "Using ${VM_LOGIN_KEY}"; fi
REPO="$(ask 'GitHub repository (owner/name)' 'alexp327/ambrosia')"

SSH_OPTS=()
if [[ -n "$VM_LOGIN_KEY" ]]; then SSH_OPTS=(-o "IdentityFile ${VM_LOGIN_KEY}"); fi
# Every connection in this script goes through here so the login key applies
# uniformly. Written to survive `set -u` on bash 4.3, where expanding an empty
# array is an unbound-variable error.
vm_ssh() { ssh ${SSH_OPTS[@]+"${SSH_OPTS[@]}"} "${VM_USER}@${VM_HOST}" "$@"; }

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

step "4. Open the firewall"
if checkpoint "firewall:${VM_HOST}" "inbound firewall rules on ${VM_HOST}"; then
  note "Open three inbound ports on the VM's cloud firewall (an AWS security"
  note "group, a GCP firewall rule, a DigitalOcean cloud firewall):"
  note ""
  note "  22   TCP  from 0.0.0.0/0   so GitHub Actions can deploy"
  note "  80   TCP  from 0.0.0.0/0   so Let's Encrypt can answer the challenge"
  note "  443  TCP  from 0.0.0.0/0   so your phone can open the site"
  note ""
  note "22 has to be open to the world because GitHub-hosted runners have no"
  note "fixed egress address. The published range is thousands of prefixes, far"
  note "past any security group's rule limit. The box accepts keys only, which"
  note "is what makes that acceptable."
  note ""
  note "The default in the EC2 launch wizard is SSH from *My IP*. That lets"
  note "every check in this script pass and fails only in CI, where it reads as"
  note "a rejected deploy key rather than as a blocked port."
  confirm "Are 22, 80 and 443 open from anywhere?" || exit 1

  note "Checking from this machine..."
  for port in 22 80 443; do
    # Host and port go in as arguments, not as interpolated script text, so an
    # answer typed at the prompt above can never be read as shell.
    if timeout 5 bash -c 'cat < /dev/null > /dev/tcp/"$0"/"$1"' \
         "$VM_HOST" "$port" 2>/dev/null; then
      note "  ${port} reachable ✓"
    elif [[ "$port" == 22 ]]; then
      note "  22 unreachable — nothing else in this script will work."
      confirm "Continue anyway?" || exit 1
    else
      note "  ${port} unreachable (expected: nothing is listening there yet)."
    fi
  done
  note ""
  note "A pass here only proves the rule allows *this* machine. If the source"
  note "is still a single IP, the staging deploy is where you will find out."
  mark_done "firewall:${VM_HOST}"
fi

step "5. Install Docker and authorise the CI SSH key"
if checkpoint "vmsetup:${VM_HOST}" "Docker and the deploy key on ${VM_HOST}"; then
  note "This generates a deploy keypair locally and configures the VM over SSH."
  if confirm "Generate a deploy keypair now?"; then
    key_path="${HOME}/.ssh/ambrosia_deploy"
    [[ -f "$key_path" ]] || ssh-keygen -t ed25519 -N '' -f "$key_path" -C "ambrosia-ci"
    # Not ssh-copy-id: its "key already installed" probe logs in with whatever
    # key ssh offers, so it reports success against a box that has none of ours.
    # Grepping the remote authorized_keys is the check that actually answers it.
    if vm_ssh "grep -qxF '$(cat "${key_path}.pub")' ~/.ssh/authorized_keys 2>/dev/null"; then
      note "Deploy key is already authorised on ${VM_HOST}."
    else
      vm_ssh 'umask 077; mkdir -p ~/.ssh; cat >> ~/.ssh/authorized_keys' < "${key_path}.pub"
      note "Deploy key appended to ~/.ssh/authorized_keys on ${VM_HOST}."
    fi
    # CI has only this key and no ssh config, so prove it works on its own.
    if ssh -o BatchMode=yes -o IdentitiesOnly=yes -i "$key_path" \
         "${VM_USER}@${VM_HOST}" true 2>/dev/null; then
      note "Verified: ${VM_USER}@${VM_HOST} accepts the deploy key alone."
    else
      note "WARNING: the deploy key alone cannot log in. CI will fail until it can."
      confirm "Continue anyway?" || exit 1
    fi
    note "Private key to paste into the VM_SSH_KEY secret lives at ${key_path}."
  fi
  if confirm "Install Docker and Compose on the VM now?"; then
    vm_ssh 'bash -s' <<'REMOTE'
set -euo pipefail
# The image's default user is not root, so everything below needs sudo. When the
# SSH user *is* root there may be no sudo binary at all; make it a no-op shim.
if [[ "$(id -u)" -eq 0 ]]; then sudo() { "$@"; }; fi
if command -v docker >/dev/null 2>&1; then
  echo "Docker already installed."
else
  curl -fsSL https://get.docker.com | sudo sh
fi
sudo docker compose version
# So CI's non-root deploys can talk to the daemon without sudo. Takes effect on
# the next login, which is why this script keeps using sudo below.
sudo usermod -aG docker "$USER"
# Owned by the SSH user: the environment files and deploys are written over SSH
# as that user, and CI has no sudo.
sudo mkdir -p /opt/ambrosia
sudo chown "$USER:$USER" /opt/ambrosia
sudo docker network inspect ambrosia-edge >/dev/null 2>&1 || sudo docker network create ambrosia-edge
REMOTE
  fi
  mark_done "vmsetup:${VM_HOST}"
fi

step "6. Write the environment files on the VM"
note "These hold the Postgres password and the site addresses. They are created"
note "here once and never written by CI, so rotating a password is an edit on"
note "the box rather than a deploy. The Clerk values are not here: each deploy"
note "brings its environment's from CI secrets (step 8)."
for environment in production staging; do
  if checkpoint "env:${VM_HOST}:${environment}" "${environment} environment file"; then
    if vm_ssh "test -f /opt/ambrosia/${environment}.env"; then
      note "/opt/ambrosia/${environment}.env already exists."
      confirm "Overwrite it?" || { mark_done "env:${VM_HOST}:${environment}"; continue; }
    fi

    postgres_password="$(openssl rand -hex 24)"

    if [[ "$environment" == "production" ]]; then
      site_address="${DOMAIN}"
      staging_site_address="dev.${DOMAIN}"
      alias_prefix="prod"
      http_port=80
      https_port=443
    else
      # Staging runs no Caddy: one process per VM holds :443.
      site_address=""
      staging_site_address=""
      alias_prefix="staging"
      http_port=8081
      https_port=8444
    fi
    acme_email="$(ask 'Email for Let'"'"'s Encrypt' "admin@${DOMAIN}")"

    vm_ssh "cat > /opt/ambrosia/${environment}.env && chmod 600 /opt/ambrosia/${environment}.env" <<ENV
POSTGRES_PASSWORD=${postgres_password}
AMBROSIA_SITE_ADDRESS=${site_address}
AMBROSIA_STAGING_SITE_ADDRESS=${staging_site_address}
AMBROSIA_ACME_EMAIL=${acme_email}
EDGE_ALIAS_PREFIX=${alias_prefix}
CADDY_HTTP_PORT=${http_port}
CADDY_HTTPS_PORT=${https_port}
ENV
    note "Wrote /opt/ambrosia/${environment}.env"
    mark_done "env:${VM_HOST}:${environment}"
    # A rewritten production file has lost the Grafana Cloud keys, so step 7
    # must run again rather than report itself done.
    if [[ "$environment" == "production" ]]; then
      sed -i "/^grafana:${VM_HOST}\$/d" "$STATE_FILE"
    fi
  fi
done

step "7. Send telemetry to Grafana Cloud"
note "Production's Collector exports traces, metrics and logs for both"
note "environments to Grafana Cloud (ADR-0016). Its credentials live only in"
note "/opt/ambrosia/production.env on the VM: CI never writes or sees them, and"
note "the production deploy refuses to run without them."
note ""
note "In Grafana Cloud: your stack, Connections, OpenTelemetry (OTLP). Copy the"
note "OTLP endpoint and the instance ID, and generate a token there (an access"
note "policy token with metrics, logs and traces write)."
grafana_step="grafana:${VM_HOST}"
if done_already "$grafana_step"; then
  note "Already done. Re-run it to rotate the token."
  confirm "Replace the Grafana Cloud credentials now?" && run_grafana_step=1 || run_grafana_step=0
else
  run_grafana_step=1
fi
if [[ "$run_grafana_step" == 1 ]]; then
  if ! vm_ssh "test -f /opt/ambrosia/production.env"; then
    note "/opt/ambrosia/production.env does not exist yet; step 6 writes it."
    exit 1
  fi
  otlp_endpoint="$(ask 'OTLP endpoint (e.g. https://otlp-gateway-prod-eu-west-2.grafana.net/otlp)')"
  instance_id="$(ask 'Instance ID (numeric)')"
  read -rsp "   Access policy token: " grafana_token; echo
  # Grafana Cloud's OTLP gateway takes HTTP basic auth: instance id as the user,
  # token as the password. Combined here so the Collector config only carries a
  # header, which is empty for the local otel-lgtm.
  authorization="Basic $(printf '%s:%s' "$instance_id" "$grafana_token" | base64 | tr -d '\n')"
  unset grafana_token
  # Only these two keys change: the rest of the file, the Postgres password
  # among it, is kept. The values go over stdin, never onto a command line.
  vm_ssh 'set -euo pipefail
f=/opt/ambrosia/production.env
tmp="$(mktemp)"
grep -v "^COLLECTOR_EXPORT_" "$f" > "$tmp" || true
cat >> "$tmp"
install -m 600 "$tmp" "$f"
rm -f "$tmp"' <<ENV
COLLECTOR_EXPORT_ENDPOINT=${otlp_endpoint}
COLLECTOR_EXPORT_AUTHORIZATION=${authorization}
ENV
  unset authorization
  note "Wrote the Grafana Cloud endpoint and auth header to /opt/ambrosia/production.env."
  note "They apply on the next production deploy, which recreates the Collector."
  note "To rotate: generate a new token, re-run this step, re-run the last"
  note "production deploy, then delete the old token in Grafana Cloud."
  mark_done "$grafana_step"
fi

step "8. Set the GitHub Actions secrets"
note "CI holds what it needs to reach the VM and the registry, and the Clerk"
note "values each environment signs in with. The database password is"
note "deliberately not among them."
note ""
note "Clerk: the development instance serves CI's browser journeys and staging;"
note "the production instance serves production only. Publishable keys, secret"
note "key and Frontend API URLs are on each instance's API keys page; the e2e"
note "test User's ID is on their user page in the development instance."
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

    for secret in CLERK_PUBLISHABLE_KEY CLERK_FRONTEND_API_URL E2E_CLERK_USER_ID \
                  PRODUCTION_CLERK_PUBLISHABLE_KEY PRODUCTION_CLERK_FRONTEND_API_URL; do
      gh secret set "$secret" --repo "$REPO" --body "$(ask "$secret" '')"
    done
    read -rsp "   CLERK_SECRET_KEY (development instance): " clerk_secret_key; echo
    gh secret set CLERK_SECRET_KEY --repo "$REPO" --body "$clerk_secret_key"
    unset clerk_secret_key
  else
    note "Set manually: VM_SSH_HOST, VM_SSH_USER, VM_SSH_KEY, GHCR_READ_TOKEN,"
    note "CLERK_PUBLISHABLE_KEY, CLERK_FRONTEND_API_URL, CLERK_SECRET_KEY and"
    note "E2E_CLERK_USER_ID (development instance), and"
    note "PRODUCTION_CLERK_PUBLISHABLE_KEY and PRODUCTION_CLERK_FRONTEND_API_URL."
  fi
  mark_done "secrets:${REPO}"
fi

step "9. Protect main"
if checkpoint "protection:${REPO}" "branch protection on main"; then
  # GitHub refuses this API on a private repository on the Free plan. That is a
  # billing decision, not a broken script, so it must not abort a wizard whose
  # earlier steps have already succeeded.
  if confirm "Require a passing CI check before merging to main?"; then
    if "$(dirname "$0")/protect-main.sh" "$REPO"; then
      mark_done "protection:${REPO}"
    else
      note "Not marking this step done; re-run the wizard once it can be applied."
    fi
  fi
fi

bold "Done."
note "Push a branch: CI builds images and deploys https://dev.${DOMAIN}."
note "Merge to main: CI deploys https://${DOMAIN}."
