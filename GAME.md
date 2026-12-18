# Cytocoon

A tycoon game inside a cell: build up one cell with real organelles until it becomes the first
multicellular organism. The design decisions so far are idea #12 in the factory's `ideas.md`.

The game designer, the reviewers and the playtester read this file.

## Pillars

- **A living economy.** Real organelles make and use real molecules. The first version has six molecules
  (glucose, oxygen, amino acids, ATP, lipids, nucleotides) and six organelles (nucleus, mitochondrion, ribosome,
  vacuole, endoplasmic reticulum (ER), peroxisome). Production chains, growth of the cell and survival against
  the outside weigh about the same: none of the three is the whole game. The first version has four playable
  cells that share molecules through touching walls, with click placement and player-drawn cytoskeleton tracks.
- **Calm and wondrous.** The cell is quiet and beautiful to watch; the player is looking at life itself
  working. Time runs in real time and can be paused or sped up at any moment, and every decision can be made
  while paused.
- **Pressure from outside.** The environment changes (heat, acidity, food running out, toxins), viruses get in
  and rival cells compete for nutrients. On easy and normal they cause setbacks the cell can always recover
  from; only on hard can the cell die.
- **Real biology as a guide.** Names and roles are real and roughly right; the rules simplify freely wherever
  that makes the game more fun.
- **A clear end.** The first version ends when four cells are glued into the first multicellular organism. Later stages
  (not in the first version) bind cells together into higher-order organisms; there the building blocks and
  tasks may change, for example from organelles inside one cell to specialised cells inside a body. The first
  version should not rule that out, but builds nothing for it yet.
- **It is not** a combat game (the player never fights directly; defence comes from what the cell builds) and
  not a quiz or teaching app (biology is the setting, never tested; players learn by playing, without lessons).

## Audience

Broad: fans of city builders and tycoon games, curious newcomers who have rarely played a builder,
biology-minded players who enjoy recognising the real processes, and families with younger players. No genre
or biology knowledge is assumed: onboarding is gentle, every organelle and molecule is explained in one line
where it appears, and reading and controls stay simple.

## Platforms

- macOS first: mouse and keyboard, windowed or fullscreen. Early jobs build and feel-check here. Text must read
  in a 1280×720 window.
- Windows: the same build and rules as macOS, mouse and keyboard. Text must read in a 1280×720 window.

## Session length

One sitting: the whole first version takes about 30 minutes on normal. The game saves anywhere.

## Difficulty targets

The first version is balanced on normal. Difficulties: easy and normal give setbacks only, so the cell never
dies; on hard the cell can die. The bots play each difficulty as its own policy (`greedy-easy`, `greedy-normal`,
`greedy-hard`), plus `random` as a sanity check. A run is `complete` when four cells are glued into the first
multicellular organism; `deaths` counts cell deaths (hard only).

The numbers are not set yet: the first feature jobs set them once there is something to measure.

## Budgets

For the reference profile of the adapter section.

- frameMsP95: 16.6
- memoryMbMax: 512

## Accessibility

- Colour is never the only cue: molecules and organelles differ in shape and icon as well.
- Pause and speed control at any time; nothing needs fast reactions, and every decision can be made paused.
- No flashing faster than 3 Hz.

## Allowed asset licences

- own
- CC0-1.0
- OFL-1.1 (fonts only)

## After the first version

Not part of the first version; kept here so nothing is lost.

- iPhone: touch. Text must read on a 375×667 pt screen (iPhone SE).
- iPad: touch.
- Steam Deck: the Deck's built-in controls only, at 1280×800 fullscreen; every menu works with a controller.
  Text must read at 1280×800 on the 7-inch screen. Checked by hand, not by the bots: 60 fps, frame time at most
  16.6 ms, at 1280x800 fullscreen on the Deck's default power settings, read with the Steam performance overlay.
- Remappable keys and buttons.
- Adjustable UI text size.
- A reduced-motion option (stops the cytoplasm sway and camera drift; machines and molecules keep moving).
