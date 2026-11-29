"""Check that every Rimfluence translation key used in C# exists in the English
Keyed file, that each call passes as many arguments as the string has
placeholders, and that the Keyed file has no unused keys.

Run from anywhere:  python tools/check_keys.py
"""

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

# Config
REPO_ROOT = Path(__file__).resolve().parent.parent
SOURCE_DIR = REPO_ROOT / "Source" / "Rimfluence"
KEYED_FILE = REPO_ROOT / "Languages" / "English" / "Keyed" / "Rimfluence.xml"
KEY_PREFIX = "Rimfluence_"
# Keys built at runtime ("Rimfluence_Tier" + n), with the argument count they take.
DYNAMIC_KEYS = {f"Rimfluence_Tier{n}": 0 for n in range(8)}


def split_top_level_args(text):
    """Split the inside of a call's parentheses on top-level commas."""
    args, depth, current, in_string = [], 0, "", False
    i = 0
    while i < len(text):
        ch = text[i]
        if in_string:
            current += ch
            if ch == "\\":
                current += text[i + 1]
                i += 1
            elif ch == '"':
                in_string = False
        elif ch == '"':
            in_string = True
            current += ch
        elif ch in "([{":
            depth += 1
            current += ch
        elif ch in ")]}":
            depth -= 1
            current += ch
        elif ch == "," and depth == 0:
            args.append(current.strip())
            current = ""
        else:
            current += ch
        i += 1
    if current.strip():
        args.append(current.strip())
    return args


def find_calls(source):
    """Yield (key, argument_count) for each "Key".Translate(...) call."""
    for match in re.finditer(r'"(' + KEY_PREFIX + r'\w+)"\s*\.Translate\(', source):
        start = match.end()
        depth, i = 1, start
        while depth and i < len(source):
            if source[i] == "(":
                depth += 1
            elif source[i] == ")":
                depth -= 1
            i += 1
        inner = source[start:i - 1]
        yield match.group(1), len(split_top_level_args(inner))


def placeholder_count(text):
    indexes = [int(n) for n in re.findall(r"\{(\d+)\}", text)]
    return max(indexes) + 1 if indexes else 0


def main():
    keyed = {el.tag: (el.text or "") for el in ET.parse(KEYED_FILE).getroot()}
    used = dict(DYNAMIC_KEYS)
    problems = []

    for path in sorted(SOURCE_DIR.glob("*.cs")):
        for key, argc in find_calls(path.read_text(encoding="utf-8")):
            if key in used and used[key] != argc:
                problems.append(f"{path.name}: {key} called with {argc} args here but {used[key]} elsewhere")
            used[key] = argc

    for key, argc in sorted(used.items()):
        if key not in keyed:
            problems.append(f"missing key: {key}")
            continue
        needed = placeholder_count(keyed[key])
        if needed != argc:
            problems.append(f"{key}: string has {needed} placeholders, code passes {argc}")

    for key in sorted(set(keyed) - set(used)):
        problems.append(f"unused key: {key}")

    if problems:
        print("\n".join(problems))
        sys.exit(1)
    print(f"OK: {len(used)} keys, all present with matching placeholder counts.")


if __name__ == "__main__":
    main()
