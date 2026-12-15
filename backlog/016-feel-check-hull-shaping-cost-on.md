# 016 Feel check: Hull shaping cost on the slowest device

As the designer, I want to play Hull shaping cost on the slowest device myself, so that I know it feels right.

Category: test

## What

Start a run on the iPhone (and the Steam Deck if it runs there) and on this Mac. Read the line "Cytocoon: mitochondrion model built in ... ms" in the Xcode console or Player.log, then place several mitochondria (key 2) and check that the start of the run and each placement show no stutter (about 80 ms on this Mac, about 230 ms cold).

Run: `python3 adapter.py run`

## Why

The playtest numbers passed, but only a person can judge how this feels. A failed feel check becomes a tuning or feature story.

## Notes

- Feel check from job 054-time-hull-shaping.a51e6dcd3ff14479865d4727b6f7d2c6
