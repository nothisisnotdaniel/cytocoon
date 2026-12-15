# 008 Time the mitochondrion hull shaping

As the player, I want time the mitochondrion hull shaping.

Category: feature

## What

Measure how long the 48 hull shaping passes in MitoModel take when a mitochondrion model is built, on this Mac and on the slowest target, and cut the pass count or cache the shaped mesh if the time shows as a hitch when a mitochondrion is placed.

## Why

Job 050 added a build-time fit of 48 passes; the performance review could not measure its cost, and placing a mitochondrion must not stutter.

## Notes

- From the nits of job 050-mito-hull-fits-painting (review-performance 1)
