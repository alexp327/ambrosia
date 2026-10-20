# ADR-0003: One public Caddy per VM, owned by the production project

## Status

Accepted. The basic auth described below has since been removed: Users sign
in with Clerk and the API refuses requests without a token (ADR-0014), so Caddy
only terminates TLS and routes.

## Context

Production and staging run on the same VM as two compose projects with separate
volumes, databases, and internal ports. Both need to be served over HTTPS on the
same public IP address: the apex domain for production, the `dev` subdomain for
staging, each with an automatically obtained certificate.

The compose file defines a `caddy` service. Running it in both projects does not
work: only one process can hold ports 80 and 443, which are also the ports the
ACME HTTP challenge uses.

## Decision

There is exactly one public Caddy per VM, and it belongs to the production
compose project.

Its Caddyfile has two site blocks. The first serves `AMBROSIA_SITE_ADDRESS` from
its own project's `web` and `api`. The second serves
`AMBROSIA_STAGING_SITE_ADDRESS` from the staging project's containers, reached
by alias over a shared external Docker network, `ambrosia-edge`. Both blocks
enforce the same basic auth.

The staging deploy brings up `db`, `migrator`, `api`, and `web` only.

Locally, `AMBROSIA_STAGING_SITE_ADDRESS` is unset and defaults to an unpublished
internal port, so the second block does nothing and one `docker compose up`
still brings up the whole stack including Caddy.

## Consequences

- Both hostnames get certificates, from one ACME client, with no DNS-01 plugin
  and no wildcard certificate.
- Basic auth is configured once, from the production environment file. Staging's
  own basic auth variables are unused while it runs behind that Caddy.
- Deploying production restarts the process that also fronts staging. A brief
  staging interruption during a production deploy is accepted.
- Compose projects are no longer fully independent: staging is reachable only
  when the production project is up. Accepted — production being down is
  already the thing that gets fixed first.
