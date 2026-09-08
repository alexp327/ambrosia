#!/usr/bin/env bash
# Shared by the wizard, the local env generator, and the test scripts: the one
# place that knows how a Caddy password hash has to be written, and where the
# throwaway credentials the test stacks run on come from.

# Compose interpolates values read from an env file, so a bcrypt hash's $ must
# be escaped or compose eats it as a variable reference.
hash_password() {
  docker run --rm caddy:2-alpine caddy hash-password --plaintext "$1" | sed 's/\$/$$/g'
}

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
