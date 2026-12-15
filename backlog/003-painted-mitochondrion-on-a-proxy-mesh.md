# 003 Painted mitochondrion on a proxy mesh

As a player, I want mitochondria that look like the painted mockups, so that the cell feels like the art I was promised.

Category: feature

## What

Build approach C from proto/048-mitochondrion-texture-test properly: proxy mesh with the painting projected from the game camera, the glow fold as a breathing separate piece, painted legs fitted to the mesh, no dark fringe at the back chimneys, a projector per instance, and a ledger/ART.md rule for Gemini-painted textures. Decide whether the mitochondrion may turn.

## Why

C was the clear closest to mitochondrion-v1 and -iso-v1 at close zoom at no measurable cost (about 0.04 ms over the placeholder); A and B were not close.

## Notes

- Prototype: branch proto/048-mitochondrion-texture-test.a77ddd91e5694db4b95b67454d9e4c32 (KEEP); keep it for reference, never merge it
- Follow-up of prototype 048-mitochondrion-texture-test.a77ddd91e5694db4b95b67454d9e4c32
