# Cytocoon — asset ledger

One row per file under the adapter's assets folder. The licence must be listed under
`## Allowed asset licences` in `GAME.md`; `source` says how it was made (the generator script and its
arguments, `code-drawn`, or where a CC0 file came from); `bytes` is the file size.
`python3 factory/tools/job.py ledger-check --project Cytocoon` checks it.

A painting the owner made with Gemini (ART.md, camera-projected painting): the original stays in `mock/gemini/`
with its prompt in `mock/gemini/prompts.md`; the copy under `unity/Assets/Art/` gets one row with source
`copy of mock/gemini/<file> (Gemini, prompt <id>)`, licence `own` and author `owner (Gemini)`. Only the owner
makes these paintings; the factory never generates or downloads one.

| path | source | licence | author | bytes |
|---|---|---|---|---|
| unity/Assets/Art/Mitochondrion/Resources/mitochondrion-iso-v1.jpg | copy of mock/gemini/mitochondrion-iso-v1.jpg (Gemini, prompt T2) | own | owner (Gemini) | 391743 |
| unity/Assets/Art/Mitochondrion/Resources/MitoPainted.shader | code-drawn | own | asset-maker, builder | 6195 |
| unity/Assets/Art/Mitochondrion.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Mitochondrion/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Mitochondrion/Resources/MitoPainted.shader.meta | code-drawn (Unity import settings) | own | asset-maker | 204 |
| unity/Assets/Art/Mitochondrion/Resources/mitochondrion-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Membrane/Resources/membrane-iso-v1.jpg | copy of mock/gemini/membrane-iso-v1.jpg (Gemini, prompt T3) | own | owner (Gemini) | 294282 |
| unity/Assets/Art/Membrane.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Membrane/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Membrane/Resources/membrane-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Nucleus/Resources/nucleus-iso-v1.jpg | copy of mock/gemini/nucleus-iso-v1.jpg (Gemini, prompt T4) | own | owner (Gemini) | 694481 |
| unity/Assets/Art/Nucleus.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Nucleus/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Nucleus/Resources/nucleus-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Transporter/Resources/transporter-iso-v1.jpg | copy of mock/gemini/transporter-iso-v1.jpg (Gemini, prompt T5) | own | owner (Gemini) | 679324 |
| unity/Assets/Art/Transporter.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Transporter/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Transporter/Resources/transporter-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Er/Resources/er-iso-v1.jpg | copy of mock/gemini/er-iso-v1.jpg (Gemini, prompt T6) | own | owner (Gemini) | 315950 |
| unity/Assets/Art/Er.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Er/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Er/Resources/er-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Cytoskeleton.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Cytoskeleton/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Cytoskeleton/Resources/Ghost.shader | code-drawn (shader text) | own | asset-maker | 2277 |
| unity/Assets/Art/Cytoskeleton/Resources/Ghost.shader.meta | code-drawn (Unity import settings) | own | asset-maker | 204 |
| unity/Assets/Art/Cytoskeleton/Resources/Glow.shader | code-drawn (shader text) | own | asset-maker | 1512 |
| unity/Assets/Art/Cytoskeleton/Resources/Glow.shader.meta | code-drawn (Unity import settings) | own | asset-maker | 204 |
| unity/Assets/Art/Toxins.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Toxins/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Toxins/Resources/Haze.shader | code-drawn (shader text) | own | asset-maker | 2412 |
| unity/Assets/Art/Toxins/Resources/Haze.shader.meta | code-drawn (Unity import settings) | own | asset-maker | 204 |
| unity/Assets/Art/Ribosome/Resources/ribosome-iso-v1.jpg | copy of mock/gemini/ribosome-iso-v1.jpg (Gemini, prompt T7) | own | owner (Gemini) | 171298 |
| unity/Assets/Art/Ribosome.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Ribosome/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Ribosome/Resources/ribosome-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Vacuole/Resources/vacuole-iso-v1.jpg | copy of mock/gemini/vacuole-iso-v1.jpg (Gemini, prompt T8) | own | owner (Gemini) | 195520 |
| unity/Assets/Art/Vacuole.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Vacuole/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Vacuole/Resources/vacuole-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
| unity/Assets/Art/Lysosome/Resources/lysosome-iso-v1.jpg | copy of mock/gemini/lysosome-iso-v1.jpg (Gemini, prompt T9) | own | owner (Gemini) | 140436 |
| unity/Assets/Art/Lysosome.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Lysosome/Resources.meta | code-drawn (Unity import settings) | own | asset-maker | 172 |
| unity/Assets/Art/Lysosome/Resources/lysosome-iso-v1.jpg.meta | code-drawn (Unity import settings) | own | asset-maker | 3005 |
