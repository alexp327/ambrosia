# ADR-0010: The web app has a dark theme and no light theme

## Status

Accepted. Amended 2026-12-26: a new palette and look (#185). Still dark only.

## Context

shadcn ships light and dark tokens side by side, and `color-scheme: light dark`
was the previous default, so a reader will expect both.

The first design was retro: a script logo, three typefaces, paper textures and
six accent colours. They competed with the one thing on every screen worth
looking at, which is the album art.

## Decision

One theme, dark. The design tokens are defined once, in `web/src/index.css`,
with no `.dark` variant and no theme toggle. `color-scheme: dark`.

Near-black surfaces, one typeface (Geist) and one accent, orange `#ff6b1a`, so
the art supplies the colour. Orange means the main action, what is current or
switched on, a rating, a mark (already reviewed, in the Backlog, a priority) or
focus, and nothing else. Red is for deleting and for errors.

Dark, because covers read best on near-black, and the glow behind a cover on
its own page only works there. A light version would be a second design, not a
token swap, and it would get half the attention.

## Consequences

- Do not add a light theme "for completeness". Adding one means redesigning
  the palette, not inverting it.
- The OS light/dark preference is ignored on purpose.
- A second accent colour needs a reason as strong as the first one's. Reach
  for weight, size or the greys instead.
- Text over the glow has to stay readable on a white cover, which is what
  limits how bright the glow can be.
