#!/usr/bin/env python3
"""Makes unity/Assets/Art/Er/Resources/er-iso-v1.jpg from mock/gemini/er-iso-v1.jpg (run from the game folder, macOS sips).
Only trims plain #2A1A1D background (crop x 540, y 200, 1520 x 1060 of the 2576 x 1449 original) and scales it down to
1024 px wide. Nothing is painted. The fit data in unity/Assets/StreamingAssets/data/er.txt is measured on the result."""
import subprocess
SRC, DST = "mock/gemini/er-iso-v1.jpg", "unity/Assets/Art/Er/Resources/er-iso-v1.jpg"
subprocess.check_call(["sips", "-c", "1060", "1520", "--cropOffset", "200", "540", SRC, "--out", DST])
subprocess.check_call(["sips", "--resampleWidth", "1024", "-s", "format", "jpeg", "-s", "formatOptions", "85", DST, "--out", DST])
