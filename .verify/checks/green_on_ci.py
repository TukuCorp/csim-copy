"""Checks that CI passed for a commit: every job green and no test failed.

python -X utf8 .verify/checks/green_on_ci.py <commit or HEAD>
"""
import json
import re
import subprocess
import sys


def out(*command):
    return subprocess.run(command, capture_output=True, encoding="utf-8", check=True).stdout


sha = out("git", "rev-parse", sys.argv[1]).strip()
runs = json.loads(out("gh", "run", "list", "--commit", sha, "--workflow", "ci", "--json", "databaseId,status,conclusion"))
assert runs, f"no CI run for {sha}"
run = str(runs[0]["databaseId"])
jobs = {job["name"]: job["conclusion"] for job in json.loads(out("gh", "run", "view", run, "--json", "jobs"))["jobs"]}
log = out("gh", "run", "view", run, "--log")
totals = [(int(m[1]), int(m[2]), int(m[3])) for m in re.finditer(r"Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+)", log)]
warnings = [int(m[1]) for m in re.finditer(r"(\d+) Warning\(s\)", log)]
failed, passed, skipped = (sum(column) for column in zip(*totals))
print(f"commit={sha[:7]} run={run} jobs={jobs}")
print(f"failed={failed} passed={passed} skipped={skipped} warnings={sum(warnings)}")
sys.exit(0 if set(jobs.values()) == {"success"} and failed == 0 and passed > 0 and not sum(warnings) else 1)
