# Cytocoon backlog

`/game next --project Cytocoon` runs the first open item, checks it off and records the job id.
Each item is a user story in its own file under `backlog/`, numbered `NNN-slug.md`; the line links it as `#N`.
The order of the lines is the priority. Add items with `python3 factory/tools/job.py add --project Cytocoon '<json>'`
(or by hand: write the story file first, then the line), and keep a number once it is given.
Each story has one `Category: <name>` line after its story sentence, one of: feature, content, tuning, adapter,
bug, perf, a11y, ux, art, audio, tidy-up, test, ci, docs, security.
Marks: `[ ]` open, `[x]` done, `[?]` proposed by the factory (change it to `[ ]` to approve, or delete the line
and its file), `[h]` a task for you. `(after: #3)` waits until item 3 is done. The line
`- [stop] Auto stops here` ends `/game auto`.
- [x] [#1](backlog/001-set-up-the-adapter.md) Set up the adapter → 047-unity-adapter-setup.d8f3a42eac05410691a7138c5746eecb
- [x] [#2](backlog/002-prototype-three-ways-to-texture-the.md) Prototype three ways to texture the mitochondrion (after: #1) → 048-mitochondrion-texture-test.a77ddd91e5694db4b95b67454d9e4c32
- [x] [#3](backlog/003-painted-mitochondrion-on-a-proxy-mesh.md) Painted mitochondrion on a proxy mesh → 049-painted-mito-proxy-mesh.bcdcb4ba0a3e4aa580670ab22e7d0e10
- [h] [#4](backlog/004-feel-check-painted-mitochondrion-look-and.md) Feel check: Painted mitochondrion look and breathing glow
- [x] [#5](backlog/005-mitochondrion-hull-fits-the-painting.md) Mitochondrion hull fits the painting → 050-mito-hull-fits-painting.2efe77c758e44f8b87e7b41c043ea0a2
- [x] [#6](backlog/006-calmer-mitochondrion-glow.md) Calmer mitochondrion glow → 051-calmer-mito-glow.b6e104c28feb4c6f8ed401858f0ad519
- [h] [#7](backlog/007-feel-check-mitochondrion-reads-as-one.md) Feel check: Mitochondrion reads as one solid body at the fixed facing
- [x] [#8](backlog/008-time-the-mitochondrion-hull-shaping.md) Time the mitochondrion hull shaping → 054-time-hull-shaping.a51e6dcd3ff14479865d4727b6f7d2c6
- [h] [#9](backlog/009-feel-check-mitochondrion-glow-softness.md) Feel check: Mitochondrion glow softness
- [x] [#10](backlog/010-ci-workflow-runs-build-and-tests.md) CI workflow runs build and tests on every push → 052-ci-push-workflow.6b4f7311797d4b489f005a236d39f97b
- [x] [#11](backlog/011-hide-the-straight-glow-edge-on.md) Hide the straight glow edge on the mitochondrion → 053-hide-glow-edge.6a3618bdc38e46669fd66c8da6c35469
- [x] [#12](backlog/012-painted-membrane-matches-the-mockups.md) Painted membrane matches the mockups → 058-painted-membrane-mockups.810f2389525d428e95ce538fc5b72627
- [x] [#13](backlog/013-painted-nucleus-matches-the-mockups.md) Painted nucleus matches the mockups → 059-painted-nucleus-mockups.a1e8d98b8f79400c831ca69c8819851c
- [ ] [#14](backlog/014-painted-transporters-match-the-mockups.md) Painted transporters match the mockups
- [h] [#15](backlog/015-feel-check-mitochondrion-glow-breathing.md) Feel check: Mitochondrion glow breathing
- [h] [#16](backlog/016-feel-check-hull-shaping-cost-on.md) Feel check: Hull shaping cost on the slowest device
- [h] [#17](backlog/017-feel-check-painted-membrane-wall-dark.md) Feel check: Painted membrane wall: dark fringe, ring seam and front-wall occlusion
- [h] [#18](backlog/018-feel-check-painted-nucleus-roots-rim.md) Feel check: Painted nucleus: roots, rim and size at the cell heart

