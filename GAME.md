# Cytocoon

A tycoon game inside a cell: build up one cell with real organelles until it becomes the first
multicellular organism. The design decisions so far are idea #12 in the factory's `ideas.md`.

Fill this in before the first feature job: the game designer, the reviewers and the playtester read it.

## Pillars

Three to five sentences on what the game is and what it is not.

## Audience

Who it is for, and what they already know.

## Platforms

Targets and input devices (keyboard, controller, touch), and the smallest screen size text must read on.

## Session length

How long one sitting is meant to last.

## Difficulty targets

One line per target: `- <metric> (<policy>): <min>–<max>`. Metrics are completionRate, durationMedian,
deathsMean and progressMean (see `docs/adapter.md`). Replace these examples:

- completionRate (greedy): 0.5–0.95
- deathsMean (random): 0–20

## Budgets

One line per budget: `- <metric>: <max>`, for the reference profile of the adapter section.

- frameMsP95: 16.6
- memoryMbMax: 1024

## Accessibility

What the game must offer (remapping, colour-independent cues, motion and flash options, captions).

## Allowed asset licences

- own
- CC0-1.0
