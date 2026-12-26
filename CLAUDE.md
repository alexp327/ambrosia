## Agent skills

### Issue tracker

Issues live as GitHub Issues in `alexp327/ambrosia`, managed via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Domain docs

Single-context layout: `GLOSSARY.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### Coding standards

How code in this repo is written — layout, dispatch, data access, errors,
frontend, testing — is in `docs/standards.md`. Read it before writing code.
The reasoning behind each rule is in `docs/adr/`.

The API follows it: `Features/Reviews/CreateReview.cs` is the fullest example
of a slice, and `Features/Reviews/ReviewEndpoints.cs` of an endpoint file.
