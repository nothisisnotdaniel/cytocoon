# 001 Set up the adapter

As the factory, I want Cytocoon to speak the adapter contract, so that every job can build, test, replay and playtest it headless.

Category: adapter

## What

Build the five adapter commands of docs/adapter.md for Unity 6000.3.29f1 in Cytocoon/ (runner script, fixed-timestep loop, seeded random source, input recorder and replay player, state checksum, bot hooks with a random and a greedy policy), fill in the ## Adapter section and the determinism rules of CLAUDE.md, write playtest/config.json and a smoke replay, and make job.py adapter-check pass.

## Why

Until the adapter check passes, the factory refuses feature, content, tuning and prototype jobs for this game.
