#!/usr/bin/env python3
"""Checks that every text of the launcher is in every language file, with the same values in it.

  python Tools/launcher/texts.py            report, exit code 1 when something is missing
  python Tools/launcher/texts.py --list     every English text, one JSON string per line
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCES = [ROOT / "Launcher", ROOT / "AstroHybrid.App" / "Services" / "HdrCalibration.cs"]
LANGUAGES = ROOT / "Launcher" / "Text" / "Languages"
# The same in every language: they are names or measures.
NAMES = re.compile(r"\d+ FPS|Switch Pro|Xbox|Share / View|Options / Menu")
START = re.compile(r"(?<![\w.])new(?: (?:Text\.)?Say)?\(\s*(?=\$?\")")
ESCAPES = {"n": "\n", "t": "\t", '"': '"', "\\": "\\"}


def literal(source: str, at: int):
    """The text of the C# string that starts at `at`, with {0}, {1}... for its values, and where it ends."""
    interpolated = source[at] == "$"
    at += 2 if interpolated else 1
    text, holes = [], 0
    while source[at] != '"':
        char = source[at]
        if char == "\\":
            if source[at + 1] == "u":
                text.append(chr(int(source[at + 2:at + 6], 16)))
                at += 6
            else:
                text.append(ESCAPES[source[at + 1]])
                at += 2
        elif interpolated and char == "{":
            depth, at = 1, at + 1
            while depth:
                if source[at] == '"' or source.startswith('$"', at):
                    at = literal(source, at)[1]
                    continue
                if source[at] == "'":
                    at = source.index("'", at + (3 if source[at + 1] == "\\" else 2))
                depth += {"{": 1, "}": -1}.get(source[at], 0)
                at += 1
            text.append("{%d}" % holes)
            holes += 1
        else:
            text.append(char)
            at += 1
    return "".join(text), at + 1


def texts():
    found = {}
    for place in SOURCES:
        for file in sorted(place.rglob("*.cs")) if place.is_dir() else [place]:
            if {"obj", "bin"} & set(file.parts) or file.name == "ProbeWindow.cs":
                continue
            source = file.read_text(encoding="utf-8-sig")
            for start in START.finditer(source):
                text, end = literal(source, start.end())
                if source[end:].lstrip()[:1] == ")" and re.search("[A-Za-z]{2}|^\\?", text) and "avares:" not in text and not NAMES.fullmatch(text):
                    found.setdefault(text, f"{file.relative_to(ROOT).as_posix()}:{source.count(chr(10), 0, start.start()) + 1}")
    return found


def main():
    english = texts()
    if "--list" in sys.argv:
        for text in english:
            print(json.dumps(text, ensure_ascii=False))
        return 0
    wrong = 0
    values = lambda text: sorted(set(re.findall(r"\{\d\}", text)))
    for file in sorted(LANGUAGES.glob("*.json")):
        words = json.loads(file.read_text(encoding="utf-8"))
        lines = [f"missing   {where}  {text!r}" for text, where in english.items() if text not in words]
        lines += [f"unused    {text!r}" for text in words if text not in english and not text.startswith("?")]
        lines += [f"values    {text!r} -> {words[text]!r}" for text in words if not text.startswith("?") and values(text) != values(words[text])]
        wrong += len(lines)
        print(f"{file.name}: {len(words)} texts, {len(lines)} to fix")
        print("".join("  " + line + "\n" for line in lines), end="")
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
