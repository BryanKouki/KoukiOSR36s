"""Checks the translation files against the code (run in KoukiOS/frontend): python -I tools/check_lang.py

FAIL (exit 1) when a key used in src/ is missing from a language, a language has a key English does not,
or the printf specifiers (%d %s ...) of a text differ from the English one (a wrong one would crash snprintf).
Keys in code = T("x.y") literals plus the "x.y" strings of the key arrays (tabs, AA, log, materials, ...).
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
LANGS = ("en", "pt-BR", "es")
KEY = re.compile(r'"([a-z0-9_]+(?:\.[a-z0-9_]+)+)"')
SPEC = re.compile(r"%[-+ #0]*\d*(?:\.\d+)?[a-z%]")

used = set()
for f in os.listdir(os.path.join(FRONT, "src")):
    if f.endswith(".c"):
        src = open(os.path.join(FRONT, "src", f), encoding="utf-8").read()
        used |= set(KEY.findall(src))
tables = {c: json.load(open(os.path.join(FRONT, "assets", "lang", c + ".json"), encoding="utf-8")) for c in LANGS}
# file names look like keys ("menu.h", "game.log"): ignored unless English has them
used = {k for k in used if k in tables["en"] or not re.search(r"\.(h|json|txt|png|sh|log|mesh|atlas|so|puppy|cfg|old|state|srm)$", k)}
fails = []
for c in LANGS:
    fails += [f"{c}: missing {k}" for k in sorted(used - tables[c].keys())]
    fails += [f"{c}: extra key {k} (not in en)" for k in sorted(tables[c].keys() - tables["en"].keys())]
    fails += [f"{c}: {k} specifiers {SPEC.findall(v)} != en {SPEC.findall(tables['en'][k])}"
              for k, v in tables[c].items() if k in tables["en"] and SPEC.findall(v) != SPEC.findall(tables["en"][k])]
unused = sorted(tables["en"].keys() - used)
print(f"{len(used)} keys used in src, {len(tables['en'])} in en.json" + (f"; unused: {', '.join(unused)}" if unused else ""))
for f in fails:
    print("FAIL", f)
print("PASS" if not fails else f"{len(fails)} failures")
sys.exit(1 if fails else 0)
