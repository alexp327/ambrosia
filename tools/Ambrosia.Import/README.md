# The spreadsheet importer

A one-off tool that moves four hundred-odd reviews out of a spreadsheet and into
the app. It lives outside the deployed application on purpose: it is not
referenced by the API, is not in its image, and has no user interface. Once the
spreadsheet bookmark is deleted, this can be deleted too.

It writes through the HTTP API like any other client. That is the decision that
keeps the system to a single write path into the data — the one the API's own
tests already cover — rather than a second one that could drift from it.

## The spreadsheet

Export one sheet as CSV. Column headers are matched loosely: case, spaces and
punctuation are ignored, so `Date Reviewed` and `date_reviewed` are the same
column. A column that is not there is a value left at its default.

| Column | Meaning |
|---|---|
| `artist`, `title` | What the review is about. All the rule ever sees. |
| `rating` | 1–10. The API refuses anything else, and the row is reported. |
| `notes`, `highlights`, `recommender` | Free text. |
| `date reviewed` | `yyyy-mm-dd` or `dd/mm/yyyy`. A date no format explains is reported and the row is skipped, never invented. |
| `owned physically` (or `owns vinyl`) | `yes`/`no`, `true`/`false`, `1`/`0`, `x`. |

Any other column is ignored. That includes a `redux review` column: marking for
redux is putting the Project in the Backlog now, and old flags are not carried
over.

## Two passes, and why

The first pass is read-only. It asks the catalogue about every row and sorts the
answers into two files: the ones it is certain about, and the ones a person
should look at. Run it early — before the rest of the work if you like — purely
to learn the real match rate.

```
dotnet run --project tools/Ambrosia.Import -- match --spreadsheet export.csv
```

A row matches automatically when the catalogue's score is at least 95 **and**
the artist matches; anything else is left for you, including two candidates that
tie. The rule is strict on purpose: an unmatched row costs you a minute, and a
wrongly matched one silently puts the wrong record in your collection.

Running `match` again refuses to overwrite either file — that is where the
identifiers you typed by hand live. Move them aside, or point `--matched` and
`--unmatched` somewhere else.

`unmatched.csv` carries the near-misses in its last column, with their
identifiers. For each row worth rescuing, paste the identifier into the
`musicbrainz id` column — from the near-misses, or from musicbrainz.org — and
save. Rows you leave alone are dropped; that is the accepted loss, and they can
be added by hand later.

The second pass posts everything that has an identifier:

```
dotnet run --project tools/Ambrosia.Import -- import \
  --api https://ambrosia.example --credentials user:password
```

It is safe to run again. A Project's identifier is unique and you may hold only
one Review per Project, so anything already imported comes back as a conflict,
which is counted as "already present". An interrupted run is resumed by running
it again.

It finishes by saying how many rows were imported, were already present, were
skipped for having no identifier, and failed.

## Requests

Both passes go through the application's own catalogue: retried with backoff,
paced at one request per second, and identifying themselves with contact
information. Four hundred rows therefore takes roughly seven minutes per pass.
