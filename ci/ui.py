"""Tiny helper over a uiautomator XML dump. Usage:
  ui.py DUMP find TEXT        -> "x y" centre of the first visible node whose text or content-desc equals TEXT
  ui.py DUMP bounds TEXT      -> "l t r b" of that node
  ui.py DUMP edit N           -> "x y" centre of the Nth (0-based) EditText
  ui.py DUMP texts            -> every visible text / content-desc, one per line
"""
import re, sys
import xml.etree.ElementTree as ET

def nodes(path):
    for n in ET.parse(path).iter("node"):
        m = re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", n.get("bounds", ""))
        if not m: continue
        l, t, r, b = map(int, m.groups())
        if r - l <= 0 or b - t <= 0: continue
        yield n, (l, t, r, b)

def main():
    path, cmd = sys.argv[1], sys.argv[2]
    if cmd == "texts":
        for n, _ in nodes(path):
            for key in ("text", "content-desc"):
                if n.get(key): print(n.get(key))
        return
    if cmd == "edit":
        edits = [(n, b) for n, b in nodes(path) if n.get("class") == "android.widget.EditText"]
        l, t, r, b = edits[int(sys.argv[3])][1]
        print((l + r) // 2, (t + b) // 2); return
    target = sys.argv[3]
    for n, (l, t, r, b) in nodes(path):
        if n.get("text") == target or n.get("content-desc") == target:
            print(f"{l} {t} {r} {b}" if cmd == "bounds" else f"{(l + r) // 2} {(t + b) // 2}")
            return
    sys.exit(1)

main()
