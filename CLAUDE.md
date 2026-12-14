# Cytocoon — conventions

Every factory agent reads this file before working on Cytocoon. Keep it short and accurate. The contract
behind the adapter section is `docs/adapter.md` in the factory root.

- **What it is:** a calm, real-time tycoon game inside a cell: build real organelles that turn real molecules
  into growth until the cell becomes the first multicellular organism. The pillars, budgets and targets are in `GAME.md`, the
  style in `ART.md`, the asset ledger in `ASSETS.md`.
- **Engine:** Unity 6000.3.29f1. **Language:** C# (Unity, and a .NET 10 host for the rules), Python 3 runner.
- **Layout:** where the game code, the tests, the data files, the assets and the runner script live. The
  adapter job fills this in.
- **Style:** naming, formatting, libraries to prefer or avoid, and anything reviewers should enforce.
- **Git:** `develop` is the working branch: factory work branches off it as `factory/<job-id>` (prototypes as
  `proto/<job-id>`) and is merged back with `--no-ff`. `main` holds releases only. With the merge setting `pr`
  for this game in the factory's `factory/projects.json`, an approved job ends in a pull request into
  `develop` instead, which a person or PRWatch merges.

## Adapter

engine: Unity 6000.3.29f1
language: C# (Unity, and a .NET 10 host for the rules), Python 3 runner
platforms:
build:
test:
replay:
bots:
shot:
run:
assets: assets
data: data
reference-profile:

## Determinism rules

- Game logic runs in a fixed update with a constant step (for example 60 Hz); rendering may interpolate.
- All randomness in game logic comes from one seeded source per run.
- No wall-clock time, frame time or system locale in game logic.
- Input reaches the game only through the input layer, so it can be recorded, replayed and driven by bots.
- Iteration that reaches the game state has a fixed order.
- A replay prints a checksum of the final game state; two runs of the same replay match.
- A run with no progress and no state change for 600 fixed-update frames ends as `softlock`.
- Engine-specific rules: added by the adapter job.
