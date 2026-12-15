# 017 Feel check: Painted membrane wall: dark fringe, ring seam and front-wall occlusion

As the designer, I want to play Painted membrane wall: dark fringe, ring seam and front-wall occlusion myself, so that I know it feels right.

Category: test

## What

Look at the painted cell wall and compare it with mock/gemini/cell-v1.jpg and membrane-attack-v1.jpg. Check for a dark ragged rim around the outer beads (lower left and right), any seam where the ring closes, and whether the front wall hides too much of the organelles behind it. Tunables: keyTolerance, bleedPx, wallGrowPx in data/membrane.txt.

Run: `python3 adapter.py run`

## Why

The playtest numbers passed, but only a person can judge how this feels. A failed feel check becomes a tuning or feature story.

## Notes

- Feel check from job 058-painted-membrane-mockups.810f2389525d428e95ce538fc5b72627
