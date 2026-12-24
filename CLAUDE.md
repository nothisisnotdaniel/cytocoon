# Cytocoon — conventions

Every factory agent reads this file before working on Cytocoon. Keep it short and accurate. The contract
behind the adapter section is `docs/adapter.md` in the factory root.

- **What it is:** a calm, real-time tycoon game inside a cell: build real organelles that turn real molecules
  into growth until the cell becomes the first multicellular organism. The pillars, budgets and targets are in `GAME.md`, the
  style in `ART.md`, the asset ledger in `ASSETS.md`.
- **Engine:** Unity 6000.3.29f1. **Language:** C# (Unity, and a .NET 10 host for the rules), Python 3 runner.
- **Layout:** `unity/` is the Unity project. `unity/Assets/Cytocoon/Core/` holds the rules (plain C#, namespace
  `Cytocoon.Core`: `Game`, `Rng`, `Hash`, `InputFrame`, `Session`, `Replay`, `Bots`, `Runs`, `Tuning`,
  `Observation`, since job 068 `Cell` and `Sharing` for the colony of up to four cells, and since job 070
  `ToxinSpell` in `Toxins.cs`, the colony's toxin spells; since job 076 the finale's gluing in `Game` (the seams'
  glue, the end) and `Cell` (the ribosomes that make adhesion proteins). A run is complete when every seam of the
  colony of `goalCells` cells is glued (event `organism`, after `goal` and one `seam` per seam));
  `unity/Assets/Cytocoon/Game/` the MonoBehaviours and views (`GameLoop`, `PlatformInput`, `ColonyView`, `CellView`,
  `CellWall`, `Hud` (since job 076 also the ending window), and `ToxinView` for the haze, the toxin shards and the peroxisome's steam, job 070); `unity/Assets/Cytocoon/Look/` the engine-free view maths and words the .NET host tests; `unity/Assets/Cytocoon/Editor/` the batchmode entry points; since job 076 `ColonyView` draws the seams (adhesion teeth, walls pressed flat by
  `CellWall.Press`) and the ending camera, from `SeamLook` and `EndCamera` in `Look`; (`Commands.Build`, `Commands.Shot`,
  `ProjectSetup.Apply`); `unity/Assets/Scenes/Main.unity` the one scene. `sim/` is the .NET 10 host that compiles
  Core without Unity (`sim/Program.cs`; tests in `sim/Tests/`). Tuning is `unity/Assets/StreamingAssets/data/tuning.txt`
  (the colony's goal, gluing and sharing too); `data/colony.txt` holds the colony's view-only values and `data/toxins.txt` the toxin look's (job 070: the
  haze, the shards, the dim of slowed machines and the steam);
  art goes to `unity/Assets/Art/`. `adapter.py` is the runner; `playtest/` the bot config and replays.
- **Style:** C# 9 in Core (the .NET host builds with `LangVersion` 9, Unity's level); four-space indent, PascalCase
  types and members, camelCase locals and private fields. No NuGet packages and no Unity packages beyond
  `manifest.json`. Commit every `.meta` file with its asset. Core never references UnityEngine.
- **Git:** `develop` is the working branch: factory work branches off it as `factory/<job-id>` (prototypes as
  `proto/<job-id>`) and is merged back with `--no-ff`. `main` holds releases only. With the merge setting `pr`
  for this game in the factory's `factory/projects.json`, an approved job ends in a pull request into
  `develop` instead, which a person or PRWatch merges.

## Adapter

engine: Unity 6000.3.29f1
language: C# (Unity, and a .NET 10 host for the rules), Python 3 runner
platforms: macOS and Windows (keyboard and mouse), iOS
build: `python3 adapter.py build`
test: `python3 adapter.py test`
replay: `python3 adapter.py replay`
bots: `python3 adapter.py bots`
shot: `python3 adapter.py shot`
run: `python3 adapter.py run`
assets: unity/Assets/Art
data: unity/Assets/StreamingAssets/data
reference-profile: this Mac (Apple silicon), headless .NET 10 host: frameMs is the time of one fixed update of the rules (no rendering), memoryMb the host process's peak working set

- `build` takes a target, default the machine's own: `build macos`, `build windows` (needs Windows Build
  Support), `build ios` (Xcode project export only). Players land in `build/<target>/`. Every build first replays
  `playtest/replays/*.replay` inside Unity and fails if a checksum differs from the .NET host. Logs go to
  `build/logs/`. `CYTOCOON_UNITY` and `CYTOCOON_DOTNET` override where the runner finds Unity and `dotnet`.
- `test`, `replay` and `bots` run the rules in the .NET host (`sim/`), without Unity. Bot policies: `random`
  and `greedy` (both on normal), `random-<difficulty>`, `greedy-easy`, `greedy-normal`, `greedy-hard`, and `drift`,
  `drift-easy`, `drift-normal`, `drift-hard` (greedy that builds only at auto spots and never lays a track). While a
  toxin spell is coming or seeping and a cell has no peroxisome but its gene is read or being read, greedy (and drift)
  saves for it (job 070): it builds nothing else that would leave the cell less ATP or amino acids than a peroxisome
  costs. Bot runs stop at 30 minutes of game time (`timeout`). Each run also reports its `checksum`.
- `record --seed <s> --policy <p> [--script F:HEX,...] --out <file>` (a runner command, not a factory one) records a
  bot run as a replay; `--script` replaces the bot's input on the listed frames with packed inputs (hex, see
  below). `001-smoke.replay` is `record --seed 5 --policy greedy --out playtest/replays/001-smoke.replay`
  (re-recorded so in job 068, when every input gained its cell, and in job 076, when the gluing finale made runs
  longer, with the same seed and policy).
- `look-time [--runs N]` (a runner command, N 1..50, default 5) builds the mitochondrion model N times from
  `data/mitochondrion.txt` in the .NET host and prints one JSON line (`passes`, `runs`, `buildMsMedian`,
  `buildMsMax`, `shapeMsMedian`, `msPerPassMedian`, `placeMsMedian`, `builds`); it writes no files. The players log
  the same numbers once per process: `Cytocoon: mitochondrion model built in … ms (… shaping passes, … ms, … ms per
  pass)` in `Player.log` (macOS, Windows) and the Xcode console (iPhone).
- `shot` renders the scene's camera in the Unity editor (batchmode with graphics, offscreen) to
  `build/shots/<scene>-<moment>.png` at 1280x720. Scene `start`; moments `first-frame`, `grown` (a greedy normal
  seed-1 run once its third cell's birth picture has ended: a colony) and `virus` (the same run once two viruses are in). Scene `mito`;
  moments `whole` and `close` (the grown run, close on the first mitochondrion). Scene `membrane`; moment `close`
  (the first frame, close on the painted wall nearest the camera). Scene `nucleus`; moment `close` (the first
  frame, close on the middle of the painted nucleus). Scene `transporter`; moment `close` (the first frame, close
  on the first painted transporter beside the wall). Scene `er`; moment `close` (the first frame, close on the
  starter ER). Scene `tracks`; moments `laid` (the greedy normal seed-1 run on the step its third track is laid)
  and `ghost` (that run on the first step a non-starter is under construction). Scene `colony` (job 068); moments
  `two` (the greedy seed-1 run once its second cell's birth picture has ended), `birth` (that run half way through
  the birth) and `four-trouble` (the first random-hard run of seeds 1-40 with four cells, all births ended, and a
  cell in trouble). Scene `toxins` (job 070); moments `haze` (the first greedy-hard run of seeds 1-40 on the step
  its cell 1 holds at least `toxinSlowFrom` toxins while they seep in) and `peroxisome` (the first such run in which, after
  that step, a built peroxisome of cell 1 breaks toxins down, on that first step). Scene `organelles` (job 071); moments `whole`, `ribosome`, `vacuole` and `lysosome` (a
  scripted normal seed-1 run that reads the vacuole and lysosome genes and builds one of each in cell 1, on the first
  step cell 1 has a built ribosome, vacuole and lysosome; `whole` is the game's camera, the other three close on
  that kind's first built one). Scene `finale` (job 076); moments `gluing` (the greedy normal seed-1 run on the
  first step a seam is at least half glued) and `organism` (the same run once complete, with the ending camera
  settled on the whole organism). Otherwise the camera frames the selected cell (cell 1) as in the game; the trouble sacs are in shots,
  the OnGUI HUD is not.
- `run` starts `build/macos/Cytocoon.app` (`build/windows/Cytocoon.exe` on Windows), building it first if missing.
- In the game: keys 1-7 (or the build buttons) choose a kind to place (transporter, mitochondrion, ribosome,
  vacuole, lysosome, ER, peroxisome; the same key again drops it), and a left click on the floor places it there; T chooses
  the track tool, and a press on an organelle dragged to another lays a track; a right click (Ctrl + click on
  macOS), X or Delete on a track removes it; Esc drops the choice. G grows the membrane by one room, Space pauses,
  Tab changes speed (1x, 2x, 3x). The mouse over a molecule row, a button, an organelle or a track shows its
  one-line explanation. N opens and closes the nucleus panel (so does a click on the nucleus tag); V picks the
  vacuole gene, L the lysosome gene and P the peroxisome gene (job 070), also with the panel closed. A vacuole, a
  lysosome or a peroxisome can only be built after the nucleus has read its gene. Player actions wait in a queue (up to 32) and reach the rules one per step. With
  two or more cells (job 068) a left click on another cell, its sac in the colony strip, or C (the next cell)
  selects it; every action goes to the cell selected when it was given, and the camera glides to that cell. When the
  run ends (job 076) the HUD shows only the ending window; its "Back to the title" button, Return, Enter or keypad
  Enter call `GameLoop.ToTitle()` (a new run on the same difficulty until the title screen exists), and every
  other game key does nothing.
- An input is 64 bits, one action per step. Bits 0 to 7 hold the code: 0 nothing, 1 to 6 build that organelle at
  its auto spot, 7 grow, 8 pick the vacuole gene, 9 pick the lysosome gene, 10 place (kind in bits 8 to 15, x +
  32768 and y + 32768 in rule units in bits 16 to 31 and 32 to 47), 11 lay a track and 12 remove one (the two
  organelle ids in bits 16 to 31 and 32 to 47), 13 build a peroxisome at its auto spot and 14 pick the peroxisome
  gene (job 070; place kinds 1 to 7, 7 the peroxisome; a code above 14 is a format error). Bits 48 to 55 hold the cell the action is for (0 to 3, job 068;
  0 in files from before). Replays are `cytocoon-replay 2` (each token `count*hex`);
  version 1 files (one-byte codes 0 to 9) still play. Rule units are world units × 100 on the floor. Replays of
  human games go to the player's `persistentDataPath/replays`.

## Determinism rules

- Game logic runs in a fixed update with a constant step (for example 60 Hz); rendering may interpolate.
- All randomness in game logic comes from one seeded source per run.
- No wall-clock time, frame time or system locale in game logic.
- Input reaches the game only through the input layer, so it can be recorded, replayed and driven by bots.
- Iteration that reaches the game state has a fixed order.
- A replay prints a checksum of the final game state; two runs of the same replay match.
- A run with no progress and no state change for 600 fixed-update frames ends as `softlock`.
- Game rules live only in `unity/Assets/Cytocoon/Core/` (namespace `Cytocoon.Core`): plain C# with no
  `UnityEngine` and no `UnityEditor`; the asmdef's `noEngineReferences` and the .NET host both enforce it.
  MonoBehaviours only call `Session.Tick`, read `Observation` to draw, and read devices in `PlatformInput`.
- One fixed step is one `Game.Step` (60 per second). `GameLoop` steps from its own accumulator; pause and
  speed (1x-3x) only change how many steps it runs per rendered frame, never the rules. Never put rules in
  `Update`, `FixedUpdate`, coroutines, physics callbacks, animation events or timers, and never let rules read
  `Time.*`, `DateTime`, `Stopwatch`, `Environment.TickCount` or the frame rate (hosts may use a clock only to
  measure frame times, outside the rules).
- The only random source is `Game.Random` (`Cytocoon.Core.Rng`, SplitMix64, seeded once per run and stored in
  the replay). `System.Random`, `UnityEngine.Random`, `Guid.NewGuid` and hash codes of objects or strings are
  banned in rules. Bots draw from their own `Rng`, never the game's.
- Rules use whole numbers only (molecules in thousandths, frames): no `float` or `double` in game state, so
  Mono (Unity), IL2CPP (iOS) and CoreCLR (.NET host) agree. A `double` may only be derived for output
  (progress, rates shown, interpolation). No Unity physics in rules.
- Iterate game state in a fixed order: lists and arrays in insertion or index order. Never iterate a
  `Dictionary`, `HashSet` or `Hashtable` into the game state, and never sort with an unstable key.
- Every state that decides play is in `Game.StateHash` (the checksum); new state must be added there. The
  softlock watch uses `StateHash(false)`, which leaves out the frame counter and timers that tick on their own.
- Parsing and formatting use `CultureInfo.InvariantCulture`; no text from the system locale reaches the rules.
- Data files are read by the host and handed to the rules as text (`GameData`); the rules never touch files.
- A change that alters play changes the checksum: `CoreTests.GoldenChecksum` and the replays' expect files
  show it; update the golden value only on purpose.
