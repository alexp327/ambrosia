# ADR-0010: The web app has a dark theme and no light theme

## Status

Accepted.

## Context

The UI is being rebuilt on Tailwind and shadcn with a retro identity: vinyl,
turntables, cocktail hour, late evening. shadcn ships light and dark tokens
side by side, and `color-scheme: light dark` was the previous default, so a
reader will expect both.

## Decision

One theme, dark. The design tokens are defined once, with no `.dark` variant
and no theme toggle. `color-scheme: dark`.

"Late evening" is the brief, and the palette (ink background, cream text,
mustard, teal, oxblood, brass) only works on a dark ground. A light version
would be a second design, not a token swap, and it would get half the
attention.

## Consequences

- Do not add a light theme "for completeness". Adding one means redesigning
  the palette, not inverting it.
- The OS light/dark preference is ignored on purpose.
