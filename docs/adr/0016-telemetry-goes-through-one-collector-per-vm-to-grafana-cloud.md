# ADR-0016: Telemetry goes through one Collector per VM to Grafana Cloud

## Status

Accepted.

## Context

Ambrosia had no monitoring beyond `docker compose logs`. The goal is to answer
three questions: is it up or broken, why did this request fail, and is the 2GB
VM running out of room. That needs metrics, logs and traces, kept somewhere
that outlives the containers.

Self-hosting Prometheus, Loki, Tempo and Grafana costs roughly 600MB–1GB of
RAM. On a 2GB VM already running two copies of the stack (ADR-0003), that means
resizing it or adding a second box. Grafana Cloud's free tier stores all three
signals and needs only an OpenTelemetry Collector on the VM, about 100MB.

## Decision

Telemetry goes to Grafana Cloud's free tier. Nothing is self-hosted in
production.

There is one Collector per VM. Like Caddy, it is a service in the production
compose project. Staging's API reaches it over the shared `ambrosia-edge`
network, and every signal carries `deployment.environment.name`. The Grafana
Cloud token lives only in `production.env`.

The API uses the OpenTelemetry SDK and sends traces, metrics and logs over
OTLP. Exporting is switched on only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
Locally, in CI and in tests it is console logging only. The Collector tails
every other container's stdout from Docker's log files and skips the API's, so
API logs are not duplicated.

The Collector mounts the Docker socket for per-container metrics. Caddy serves
metrics on a metrics-only listener, not on its admin API.

Dashboards and alert rules are exported as JSON/YAML and committed under
`infra/grafana/`. The repo is the source of truth, and they are applied to
Cloud by hand. Panels use a datasource variable so the same JSON loads into the
local `otel-lgtm` stack and into Cloud. "Is it up" is a Grafana Cloud Synthetic
Monitoring probe from outside the VM, because an alert fed by the VM's own
Collector goes quiet exactly when the VM dies.

## Consequences

- Staging telemetry stops while the production project is down. This is the
  same trade-off ADR-0003 already accepts for Caddy.
- Mounting the Docker socket is effectively root on the host. It is accepted
  on a single-tenant box with a pinned official Collector image, because the
  per-container view is what shows which process is using the memory.
- The free tier keeps 14 days of logs and traces. Anything older is gone.
- Moving off Grafana Cloud only changes the Collector's exporters. The API
  speaks OTLP to the Collector and does not know where the data ends up.
