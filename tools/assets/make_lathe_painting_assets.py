#!/usr/bin/env python3
"""Copies the owner's ribosome, vacuole and lysosome paintings into Unity's Art folders and writes the metas.
Run from the repo root. Metas are derived from the Er texture meta (same import settings, other max size)."""
import re, shutil, uuid, os
A = "unity/Assets/Art"
KINDS = {"Ribosome": 1024, "Vacuole": 2048, "Lysosome": 1024}
tex = open(f"{A}/Er/Resources/er-iso-v1.jpg.meta").read()
fold = open(f"{A}/Er.meta").read()
def guid(): return uuid.uuid4().hex
for k, size in KINDS.items():
    f = k.lower() + "-iso-v1.jpg"
    os.makedirs(f"{A}/{k}/Resources", exist_ok=True)
    shutil.copyfile(f"mock/gemini/{f}", f"{A}/{k}/Resources/{f}")
    open(f"{A}/{k}.meta", "w").write(re.sub(r"guid: \w+", "guid: " + guid(), fold, 1))
    open(f"{A}/{k}/Resources.meta", "w").write(re.sub(r"guid: \w+", "guid: " + guid(), fold, 1))
    t = re.sub(r"guid: \w+", "guid: " + guid(), tex, 1).replace("maxTextureSize: 2048", f"maxTextureSize: {size}")
    open(f"{A}/{k}/Resources/{f}.meta", "w").write(t)
