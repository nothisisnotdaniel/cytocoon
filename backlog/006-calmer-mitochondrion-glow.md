# 006 Calmer mitochondrion glow

As a player, I want the mitochondrion glow to stay soft, so that the painted body still reads behind it.

Category: tuning

## What

Lower glowBase (now 0.55) and breathDepth in unity/Assets/StreamingAssets/data/mitochondrion.txt so the amber glow no longer washes out the back half or shows a straight front edge, keeping a calm, visible breath.

## Why

Job 049 build and reviews report that at glowBase 0.55 the amber washes out the back half of the painted mitochondrion.

## Notes

- Follow-up of job 049-painted-mito-proxy-mesh.bcdcb4ba0a3e4aa580670ab22e7d0e10
