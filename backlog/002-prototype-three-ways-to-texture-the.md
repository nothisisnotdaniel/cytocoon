# 002 Prototype three ways to texture the mitochondrion

As the owner, I want to see the mitochondrion rendered three ways next to the mockups, so that I can pick the texture approach that gets the game closest to the binding art.

Category: art

## What

On a proto branch, render one mitochondrion from the fixed isometric game camera at two zoom levels (whole cell, close-up), three ways, in the same toon shader with ink outlines and the ART.md palette: (A) a procedural model with a painted texture generated in code; (B) the same model with a Gemini-painted texture sheet wrapped onto it; (C) a simple proxy mesh with a Gemini painting made from exactly the game angle, projected from the camera, the moving part (a vent or the glowing fold) as a separate piece. Save one screenshot per approach and zoom, plus a side-by-side sheet with mock/gemini/session-v1.jpg and mock/gemini/mitochondrion-v1.jpg, and note the frame time of each on the reference profile.

## Why

ART.md binds the look to the Gemini mockups. Code-made textures reach an estimated 60-70% of that look, wrapped Gemini textures about 75%, and camera-projected Gemini paintings about 85-90%, at the cost of 2-3 paintings per organelle and a licence change. The winner decides how every organelle is made, so it is checked on one before ART.md changes.

## Notes

- The two Gemini images (B: a seamless texture sheet; C: the mitochondrion painted from the game camera, with a plain background) come from the owner before the job starts; put them in mock/gemini/ and record their prompts in mock/gemini/prompts.md.
- Afterwards ART.md (Resolution and scale) names the winning approach, and the ledger rules for Gemini-painted textures are added if B or C wins.
- The owner judges the result by eye; the prototype adds no rules and no bots.
