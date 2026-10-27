#!/usr/bin/env bash
# Opens an SSH tunnel to each environment's database on the VM, one tmux window
# apiece, so a local client (psql, a VS Code extension) can connect to it.
#
# The db containers publish no port, not even on the VM's own localhost, so the
# tunnel targets the container's address on its compose network. That address
# changes whenever a deploy recreates the container: if a client stops
# connecting, re-run this.
set -euo pipefail

# An ssh destination: a host alias from ~/.ssh/config, or user@address.
host="${1:-ambrosia}"

if [[ -z "${TMUX:-}" ]]; then
  echo "Run this inside tmux: each tunnel gets a window of its own." >&2
  exit 1
fi

open_tunnel() {
  local environment="$1" local_port="$2"
  local remote address password url

  # Looked up by compose labels rather than container name, which compose
  # derives and could change.
  remote="$(ssh "$host" "bash -s" <<REMOTE
set -euo pipefail
container="\$(docker ps -q \
  -f label=com.docker.compose.project=ambrosia-${environment} \
  -f label=com.docker.compose.service=db)"
[[ -n "\$container" ]] || { echo "No running ${environment} db container." >&2; exit 1; }
docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}} {{end}}' "\$container" | cut -d' ' -f1
sed -n 's/^POSTGRES_PASSWORD=//p' /opt/ambrosia/${environment}.env
REMOTE
)"
  address="$(sed -n 1p <<< "$remote")"
  password="$(sed -n 2p <<< "$remote")"
  # The wizard generates hex passwords, so this needs no URL-encoding.
  url="postgresql://ambrosia:${password}@localhost:${local_port}/ambrosia"

  # Several arguments make tmux run the command directly, with no shell to
  # re-split them.
  tmux new-window -n "db-${environment}" bash -c \
    'printf "%s tunnel open. Connect with:\n  %s\nCtrl-C closes it.\n\n" "$1" "$2"; exec ssh -N -o ExitOnForwardFailure=yes -L "127.0.0.1:$3:$4:5432" "$5"' \
    _ "$environment" "$url" "$local_port" "$address" "$host"
  echo "${environment}: localhost:${local_port} (window db-${environment})"
}

open_tunnel staging 15432
open_tunnel production 15433
