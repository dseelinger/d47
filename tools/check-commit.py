"""Refuses staged conflict markers, runs the Debug build and both Category=Gate test filters, then stamps the staged tree.

The pre-commit hook (.githooks/pre-commit) refuses a commit unless the stamp matches `git write-tree`.
Stage the change first, then run this; staging anything afterwards invalidates the stamp.
"""

import re
import subprocess
import sys

STAMP_NAME = "d47-checked-tree"

STEPS = [
    ["dotnet", "build", "d47.slnx", "-c", "Debug", "--nologo"],
    ["dotnet", "test", "tests/D47.Core.Tests", "--filter", "Category=Gate", "--nologo"],
    ["dotnet", "test", "tests/D47.App.Tests", "--filter", "Category=Gate", "--nologo"],
]


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True, check=True).stdout.strip()


MARKER = re.compile(r"^(<{7}|>{7})( |$)")


def conflict_markers():
    """Each added line in the staged diff that opens or closes a merge conflict, as (path, line, text)."""
    diff = subprocess.run(
        ["git", "diff", "--cached", "-U0", "--no-color", "--no-ext-diff"],
        capture_output=True, encoding="utf-8", errors="replace", check=True).stdout
    found, path, line = [], None, 0
    for text in diff.splitlines():
        if text.startswith("+++ "):
            path = None if text == "+++ /dev/null" else text[4:].strip('"').removeprefix("b/")
        elif text.startswith("@@"):
            line = int(re.match(r"@@ -\S+ \+(\d+)", text).group(1))
        elif text.startswith("+") and path is not None:
            if MARKER.match(text[1:]):
                found.append((path, line, text[1:]))
            line += 1
    return found


def main():
    tree = git("write-tree")
    markers = conflict_markers()
    if markers:
        for path, line, text in markers:
            print(f"check-commit: {path}:{line}: conflict marker {text!r}", file=sys.stderr)
        print("check-commit: resolve the conflict and stage again, no stamp written", file=sys.stderr)
        return 1
    for step in STEPS:
        print("check-commit:", " ".join(step), flush=True)
        if subprocess.run(step).returncode != 0:
            print("check-commit: failed, no stamp written", file=sys.stderr)
            return 1
    if git("write-tree") != tree:
        print("check-commit: the index changed during the run, no stamp written", file=sys.stderr)
        return 1
    with open(git("rev-parse", "--git-path", STAMP_NAME), "w", encoding="ascii") as stamp:
        stamp.write(tree + "\n")
    print("check-commit: stamped", tree)
    return 0


if __name__ == "__main__":
    sys.exit(main())
