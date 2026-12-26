# Ambrosia

A personal music review app. Replaces a spreadsheet.

Domain vocabulary lives in [`GLOSSARY.md`](./GLOSSARY.md). Decisions live in
[`docs/adr/`](./docs/adr/). Read both before changing anything.

---

## Ship criterion

The MVP is done when **all of the following are true**:

1. My existing reviews are in the app (rows the importer could not match to
   MusicBrainz are dropped and backfilled by hand later — this is accepted).
2. I can add, edit, and delete a Review.
3. Project metadata comes from MusicBrainz, not from typing.
4. Cover art is displayed where available.
5. I have added a Review from my phone's browser and deleted the spreadsheet
   bookmark.

Nothing else is MVP. Everything below the line in "Explicitly not in MVP" is a
later weekend.

## What it does

Three screens.

| Screen | Behaviour |
|---|---|
| **List** | Every Review, one row: cover thumb, artist, title, year, rating. Sorted by date reviewed, newest first. One client-side text box filtering on artist + title. All rows sent in one response — no pagination. |
| **Detail / Edit** | One Review, all fields editable in place, plus delete. |
| **New Review** | MusicBrainz search box → pick a result → fill in the review fields → save. |

## Data model

Two tables. UUID primary keys throughout.

**`projects`** — sourced from MusicBrainz, never authored by the user.

| Column | Notes |
|---|---|
| `id` | uuid pk |
| `musicbrainz_id` | uuid, **NOT NULL**, unique — see ADR-0001 |
| `artist` | text — denormalised artist credit |
| `title` | text |
| `primary_type` | text — MusicBrainz value (Album / EP / Single / …) |
| `secondary_types` | text[] — MusicBrainz values (Mixtape/Street, Live, …) |
| `first_release_date` | text — MusicBrainz `first-release-date`, which is partial: `1994`, `1994-09` and `1994-09-13` are all valid and the precision is kept |
| `genres` | text[] |
| `cover_art_url` | text, nullable — resolved once when the Project is first saved; a Project without it still has to render |

The single type a user sees is **derived** from `primary_type` +
`secondary_types` in code, not stored. Raw values are kept so the derivation
rule can change without a migration.

**`reviews`** — authored entirely by the user.

| Column | Notes |
|---|---|
| `id` | uuid pk |
| `user_id` | uuid fk → users: the User the Review belongs to |
| `project_id` | uuid fk → projects |
| `rating` | int, 1-10 |
| `notes` | text |
| `highlights` | text — standout tracks as prose, not a relation |
| `recommender` | text — a name, not a foreign key |
| `date_reviewed` | date |
| `owned_physically` | bool |

Unique on `(user_id, project_id)`: one Review per Project per user. Revisiting
a Project revises the Review in place; rating history is not kept.

## Architecture

Four containers, one `docker-compose.yml`, one persistent volume for Postgres.

```
caddy   → TLS (Let's Encrypt) + routing. The only public surface.
web     → React SPA
api     → .NET 10 Web API
db      → Postgres, persistent volume
```

Plus a one-shot `migrator` service: same image as `api`, different entrypoint,
runs EF Core migrations to completion before `api` starts
(`depends_on: condition: service_completed_successfully`). Migrations never run
on API startup — a deploy must fail loudly at a named step.

The same image also seeds fixture reviews under `--seed-fixtures <clerk-user-id>`,
into that User's library, run by hand against a new environment (`make seed`
locally). It is never part of a deploy:
re-seeding a database someone has used would bring back every fixture they
deleted.

### Repo layout

One repo. Not two — a change touching schema, endpoint, and form must be one PR.

```
api/          .NET 10 Web API + integration tests
web/          React SPA
infra/        Caddyfile, deploy script, setup wizard
scripts/      local env generation, stack test, image smoke test
docker-compose.yml
```

### The MusicBrainz seam

All MusicBrainz vocabulary is confined behind `IProjectCatalog`, returning our
own `ProjectCandidate` shape. Cover art sits behind a separate
`ICoverArtSource` (Cover Art Archive, keyed by MBID). **Review-writing code
must never mention MusicBrainz.** See ADR-0002.

```csharp
public interface IProjectCatalog {
    Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(string query, CancellationToken ct);
    Task<Result<ProjectCandidate?>> LookupAsync(Guid musicBrainzId, CancellationToken ct);
}
```

An outage is a returned failure rather than an exception, because it happens
often enough to be part of the contract. The implementation sends a
contact-bearing User-Agent, stays at ~1 req/sec, retries 503s for up to 8 seconds
and caches responses; retrying and pacing are handlers on its HTTP client, so no
implementation can forget them. Which implementation answers is configuration —
`Ambrosia__Catalog__Source`, `musicbrainz` or `fixture` — and every stack under
test uses the fixture one. ADR-0009.

### Auth

Users sign in with [Clerk](https://clerk.com). Signed out, the SPA renders only
Clerk's sign-in; there is no sign-up route, because the Clerk instance is
invite-only: Users are invited from its dashboard. The header carries Clerk's
account menu, which is how a User signs out.

The SPA sends `Authorization: Bearer <token>` on every API request, from Clerk's
`getToken()`. The API validates it as a standard JWT against the configured
authority (`Ambrosia__Auth__Authority`, the Clerk instance's Frontend API URL)
and refuses anything without a valid one with 401 — every endpoint but health.
A 401 in the SPA signs the User out, back to sign-in. Caddy does no access
control.

Ambrosia keeps its own `users` table keyed by Guid, with the Clerk user ID as
an external key and nothing else: no name, email or avatar. A User's row is
made on their first signed-in request. Reviews and Backlog Entries belong to a
User and are visible only to them; Projects are shared. See ADR-0014, including
why an existing library's User must be bound to its owner's Clerk ID *before*
they first sign in to that environment.

The publishable key reaches the SPA at runtime, from `/config.js`, which the web
container writes from `CLERK_PUBLISHABLE_KEY` when it starts. One web image runs
on staging (development instance) and production (production instance).

## Deployment

One cheap cloud VM. Production runs the same compose file you run locally.

- **prod** — `yourdomain`, deployed from `main`.
- **staging** — `dev.yourdomain`, same VM, `docker compose -p staging` with its
  own database and ports, deployed from the PR branch. Not a copy of prod data;
  seeded with fixture reviews once, by hand, when the environment is new:
  `bash /opt/ambrosia/staging/seed-on-vm.sh staging <your-dev-clerk-user-id>` on
  the VM, after its first deploy, into your staging library. Deploys never seed.
  Seeding finds or makes the User for that Clerk ID exactly as a first sign-in
  does, so if the environment has an existing library, bind its owner's Clerk ID
  *before* seeding as well as before signing in, or the seed makes a second User,
  holding only the fixtures, and binding then breaks the unique index (ADR-0014).

### Pipeline

1. Push a branch → CI runs tests → images built and pushed to GHCR.
2. Staging job SSHes to the VM: `docker compose -p staging pull && up -d`.
3. Review the change on `dev.yourdomain` from your phone.
4. Merge the PR (branch protection on `main` requires the CI check to pass).
5. Prod job SSHes to the VM: `docker compose pull && up -d`.

The artifact CI tested is byte-identical to the artifact prod runs. Never build
on the VM.

**A new VM deploys production first.** Only one process can hold `:443` and
answer the ACME challenge, so there is a single Caddy and it lives in the
production project ([ADR-0003](docs/adr/0003-one-public-caddy-per-vm.md)),
serving both hostnames. So step 3 depends on production having deployed at least
once: on a fresh VM, `dev.yourdomain` has nothing listening in front of it until
`main` has been merged and deployed. Bring the box up in that order.

**Redeploying production.** The CI workflow can be run manually with **Redeploy
main to production** ticked — for re-running a deploy that failed halfway, or
restoring the box after a rebuild. It is off by default and the job refuses any
ref but `main`, so it is not a way around the merge: to put a given commit in
production, that commit has to be on `main`. Rolling back therefore means
reverting on `main`, not dispatching an old SHA — `workflow_dispatch` only
accepts a branch or tag anyway.

### Secrets

GitHub Actions repo secrets:

- `VM_SSH_HOST`, `VM_SSH_USER`, `VM_SSH_KEY`, `GHCR_READ_TOKEN` — reaching the
  VM and the registry.
- `CLERK_PUBLISHABLE_KEY`, `CLERK_FRONTEND_API_URL` — the Clerk **development**
  instance, used by CI's stack test and by the staging deploy.
- `CLERK_SECRET_KEY`, `E2E_CLERK_USER_ID` — the development instance's secret
  key and the e2e test User's ID, for the browser journeys' sign-in and the
  stack test's fixture seed. Never reach the VM.
- `PRODUCTION_CLERK_PUBLISHABLE_KEY`, `PRODUCTION_CLERK_FRONTEND_API_URL` — the
  Clerk **production** instance, used by the production deploy only. Named
  apart so production can never fall back to the development instance.

Nothing else — a compromised Actions token cannot reach the database password.

The VM holds `/opt/ambrosia/production.env` and `/opt/ambrosia/staging.env`,
written once by `infra/wizard.sh` and never touched by CI: Postgres password and
site addresses. Rotating a password requires no deploy. The Clerk values are
not in them: each deploy passes its environment's.

**Grafana Cloud token.** Telemetry from both environments goes through one
Collector in the production project, to Grafana Cloud
([ADR-0016](docs/adr/0016-telemetry-goes-through-one-collector-per-vm-to-grafana-cloud.md)).
Its OTLP endpoint and auth header (`COLLECTOR_EXPORT_ENDPOINT`,
`COLLECTOR_EXPORT_AUTHORIZATION`) live only in `/opt/ambrosia/production.env`,
written by the wizard's Grafana Cloud step; CI never sees them, and the
production deploy refuses to run without them. The deploy points both APIs at
the Collector itself (`OTEL_EXPORTER_OTLP_ENDPOINT=http://prod-collector:4317`).
To rotate: generate a new token on the stack's **OpenTelemetry (OTLP)**
connection tile, re-run the wizard (it offers to replace the credentials), re-run
the latest production deploy so the Collector is recreated with them, then
delete the old token.

### Setting up the VM

`infra/wizard.sh` walks through the parts only a human can do — domain, VM, DNS,
firewall, environment files, Grafana Cloud, repository secrets, branch protection — and is safe
to re-run: it records what is already done and skips it.

Do not skip the firewall step. Ports 22, 80 and 443 must be open to
`0.0.0.0/0`: GitHub-hosted runners have no fixed egress address, so a security
group scoped to "My IP" — the default in the EC2 launch wizard — passes every
check you can run from your own machine and fails only in the deploy job.

### Connecting to a database

The db containers publish no port, not even on the VM's localhost, so reach
them through an SSH tunnel to the container's address on its compose network.
From inside tmux:

```sh
infra/db-tunnels.sh            # ssh destination, default `ambrosia`
```

It opens a window per environment, each holding a tunnel and printing its
connection string — staging on `localhost:15432`, production on
`localhost:15433`, user and database `ambrosia`, SSL off. Point psql or a VS
Code Postgres extension at either. The container's address changes whenever a
deploy recreates it, so if a client stops connecting, re-run the script.

`ambrosia` is an entry in your `~/.ssh/config`:

```
Host ambrosia
    HostName <VM address>
    User ubuntu
    IdentityFile ~/.ssh/ambrosia.pem
```

For a one-off query there is no need for a tunnel: on the VM,

```sh
docker exec -it ambrosia-staging-db-1 psql -U ambrosia -d ambrosia
```

Production holds real data. Prefer a transaction you can roll back.

### Dashboards

Three dashboards live in `infra/grafana/dashboards/` as Grafana JSON: **API
overview** (rate, 5xx and p50/p95 latency per route, catalogue calls, database,
logs), **Host & containers**, and **Edge (Caddy)**. The repo is the source of
truth. `make up-observability` loads them into the local Grafana's *Ambrosia*
folder at startup; build or change one there, then commit the JSON.

Every panel names its datasource through the `${prometheus}`, `${loki}` and
`${tempo}` variables, never a fixed uid, so the same file works locally and in
Grafana Cloud. Queries filter on `job` and `deployment_environment_name`, the
labels both have (Cloud doesn't promote `service_name` on metrics). Each
dashboard filters by environment. The one Caddy serves both hostnames, so the
Collector gives each of its series the environment of the host it served (the
staging hostname is staging, the rest production), and Edge filters by host too.
`scripts/check-dashboards.sh` lints all of this, and CI runs it.

To change one: edit it in the local Grafana (saves are refused, since it is
provisioned), then **Share → Export → Save to file** with *Export for sharing
externally* **off**, delete the top-level `id`, keep the `uid`, and replace the
file. Run `scripts/check-dashboards.sh`.

To import or update them in Grafana Cloud, by hand (there is no sync):

1. **Dashboards → New → Import**, upload the file, and pick the *Ambrosia*
   folder. The stable `uid` means a re-import offers to overwrite the existing
   one: accept it.
2. On the dashboard, set the *Metrics*, *Logs* and *Traces* variables to the
   stack's `grafanacloud-…-prom`, `-logs` and `-traces` datasources, then
   **Save dashboard** so the choice sticks.
3. For trace → logs, the stack's Tempo datasource needs **Trace to logs**
   pointed at its Loki datasource, with tag `service.name` mapped to
   `service_name` and *Filter by trace ID* on. Locally that is preconfigured.
   Logs → trace needs Loki's derived field `trace_id` → Tempo.

Or with a service-account token (Editor):

```sh
jq '{dashboard: ., overwrite: true, folderUid: "<folder uid>"}' infra/grafana/dashboards/api-overview.json \
  | curl -fsS -X POST -H "Authorization: Bearer $GRAFANA_TOKEN" -H 'Content-Type: application/json' \
      --data @- https://<stack>.grafana.net/api/dashboards/db
```

Then set the datasource variables as in step 2.

### Alerts

Production emails the owner when it is down, when more than 5% of API
responses over 5 minutes are 5xx, when the VM's disk is over 85% full, or when
its memory is over 90% for 10 minutes. "Down" is a Grafana Cloud Synthetic
Monitoring check of `https://<domain>/api/health` from outside the VM, so a dead
box alerts too. Staging has the same check, shown on dashboards, and no alert:
every rule names production.

All of it is committed under `infra/grafana/` and applied to Grafana Cloud by
hand; nothing syncs it. `make test-alerting` (and CI) applies the rules to a
throwaway local Grafana and checks they find production's series, ignore
staging's and fire. Grafana Cloud can't load provisioning files, so the scripts
send the committed YAML and JSON through Grafana's HTTP APIs.

- `alerting/rules.yaml`, `contact-points.yaml`, `policies.yaml` — Grafana
  alerting provisioning YAML. `apply-alerting.sh` sends them through the
  alerting provisioning API. Applying the policy replaces the stack's whole
  notification policy tree.
- `synthetic-monitoring/*.json` — the two checks, as the Synthetic Monitoring
  API takes them: every minute, from one probe location each, about 86k runs a
  month against the free tier's 100k. A second location would go over.
  `apply-synthetic-checks.sh` creates or updates them.

To apply, or re-apply after an edit (both scripts are safe to re-run):

1. **Checks first**, or the probe rule fires on no data. In Grafana Cloud:
   Testing & synthetics → Synthetics → Config. Note the API URL and create an
   access token. Then:
   ```sh
   SM_API_URL=https://synthetic-monitoring-api-<region>.grafana.net SM_TOKEN=... \
     SM_PROBE=London PRODUCTION_HOST=<domain> STAGING_HOST=dev.<domain> \
     infra/grafana/apply-synthetic-checks.sh
   ```
   A wrong probe name lists the valid ones.
2. **Rules, contact point, policy.** Administration → Users and access →
   Service accounts: create one with the Admin role and a token. Connections →
   Data sources → the stack's Prometheus (`grafanacloud-<stack>-prom`): its uid
   is the last part of the page's URL. Then:
   ```sh
   GRAFANA_URL=https://<stack>.grafana.net GRAFANA_TOKEN=glsa_... \
     PROMETHEUS_DATASOURCE_UID=<uid> ALERT_EMAIL=<you@example.com> \
     infra/grafana/apply-alerting.sh
   ```
   Delete the service account afterwards if you like; it is needed only to apply.
3. **Fire each rule once.** The rules are applied editable, so in Alerting →
   Alert rules → Ambrosia, edit one rule at a time: lower its threshold under
   the current value (e.g. memory `0.9` to `0.1`, `for` to `0s`), save, wait
   for the email, then re-run `apply-alerting.sh` to put the committed rule
   back. For the probe, point the production check's target at a path that
   404s, or pause the check (its no data alerts too), and re-run
   `apply-synthetic-checks.sh` after. Stop staging's API for a few minutes and
   confirm no email arrives.

The contact point emails whatever `ALERT_EMAIL` was when it was last applied;
`contact-points.yaml` holds only the placeholder, so no address is committed.

## Running it locally

Docker is the only prerequisite for the stack; `dotnet` and `node` are needed
only to work on the code directly.

```
make up          # generates local credentials if absent, then compose up
                 # http://localhost:8080, sign in with a development-instance User
make up-observability  # the same, plus the Collector and a local Grafana with
                 # Loki, Tempo and Prometheus at http://localhost:3000 (ADR-0016)
make seed        # fixture reviews into the e2e test User, once, with the stack up
                 # (`make seed CLERK_USER_ID=user_...` for someone else)
make test        # API integration tests, then the full stack test
make test-api    # the app in-process against a throwaway Postgres, over HTTP
make test-stack  # health, the token gate, isolation, persistence, migration failure,
                 # a request's trace reaching Tempo through the Collector,
                 # container logs reaching Loki through its file tailer, and
                 # the local Grafana loading the committed dashboards
make check-dashboards  # the dashboards name datasources only by variable
make test-alerting  # the committed alert rules, applied to a throwaway Grafana
```

On Docker Desktop the Collector can't see Docker's log files (the bind mount of
`/var/lib/docker/containers` is empty there), so container logs reach the local
Loki only on native Docker, as in CI and on the VM.

`.env` is generated, gitignored, and holds the only credentials on the machine.
Local stacks sign in against Clerk's development instance: `make up` asks for
its publishable key, Frontend API URL and secret key, and the e2e test User's
ID, unless they are already in the environment. `.env.example` documents every
variable.

The API tests need no Clerk at all: the test host trusts a signing key of its
own, and hands out clients signed in as any Clerk user ID a test names.

### Tests

Application behaviour is tested only through the HTTP API boundary. Tests boot
the real application in-process against a real Postgres in a throwaway container
and exercise it over real HTTP. There is no repository-level or service-level
seam, and adding one needs an ADR.

Startup and schema are the narrow exception: the migrator and the fixture seed
are invoked through the same entrypoints the container uses, and schema
assertions read the database with SQL, because the schema is what is under test.
See ADR-0004.

`scripts/test-stack.sh` covers what in-process tests cannot: that the compose
stack comes up healthy, that Caddy is the only way in, that `/api/*` without a
token is refused while health is not, that the publishable key is the
container's rather than the build's, that data survives a restart, and that a
failing migration stops the API from ever starting. Its browser journeys sign in
with `@clerk/testing` as the e2e test User.

`scripts/smoke-test-image.sh` runs a built image the way production runs it, so
that a green build means the artifact works and not merely that the source did.

## Working from a phone

Prompt Claude Code from the Claude mobile app, dispatching to a session open on
the home machine. The agent opens a PR; CI gates it; staging shows it. **The
human merge is the safety mechanism** — that is the step where you look at
`dev.yourdomain` on your phone.

### What CI must prove before a PR may merge

1. API integration tests against a real Postgres (Testcontainers) covering
   create / edit / delete Review and search Project — with `IProjectCatalog`
   **faked**. CI never hits MusicBrainz.
2. Migrations apply cleanly from empty **and** from the current prod schema.
3. `docker compose up` health checks go green.

No React component tests in MVP: low value, high churn.

## The import

The spreadsheet was imported once by a one-off tool, since retired; it is in
git history.

## Explicitly not in MVP

Each of these was considered and cut. Do not add them without deciding to.

- **Recommendations** (the second spreadsheet tab) — P0 *after* MVP. Until
  then the `recommender` text field carries it. It will become its own table.
- **Social** — friends, seeing other Users' Reviews, shared recommendation
  queues. Users exist, but each library is private; Projects are the only
  thing they share.
- **Track-level reviews** — highlights are prose.
- **Review history / rating over time** — Reviews are revised in place.
- **Tags / playlists** — cut. Genre belongs to Project.
- **Local MusicBrainz dump + weekly updater** — ADR-0002. Comes back as a pure
  optimisation behind `IProjectCatalog` if search latency ever annoys you.
- **Sort controls, filter by rating/year/genre, stats pages, pagination.**
- **Per-PR ephemeral environments** — one persistent staging stack instead.
- **Prod→staging data sync.**
- **Deleting a User** and their data — done by hand if ever needed.
- **Open sign-up** — Users are invited from the Clerk dashboard.
- **CSV upload / import UI.**

## Suggested build order

Plumbing before features, but not before something exists to deploy.

1. Compose stack up locally: Postgres + a .NET API returning hardcoded JSON +
   a React page rendering it. Nothing real.
2. Domain + `migrator` service + the two tables.
3. Buy the domain, provision the VM, Caddy with TLS, deploy by hand once.
4. CI: build → GHCR → SSH deploy. Prod first, staging second.
5. Review CRUD against real data. Now the tests are worth writing.
6. `IProjectCatalog` + MusicBrainz search + New Review screen.
7. Cover art.
8. The importer. Last, because it depends on everything above being stable.
