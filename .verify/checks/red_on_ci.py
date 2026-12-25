"""Lists the tests that failed in a CI run and checks they are exactly the ones a file names.

python -X utf8 .verify/checks/red_on_ci.py <run id> <file with one test name per line>
"""
import re
import subprocess
import sys
from pathlib import Path

run, wanted_file = sys.argv[1], Path(sys.argv[2])
wanted = {line.strip() for line in wanted_file.read_text(encoding="utf-8").splitlines() if line.strip()}
log = subprocess.run(["gh", "run", "view", run, "--log"], capture_output=True, encoding="utf-8", check=True).stdout
failed = {match[1] for match in re.finditer(r"CarbonSim\.\w+\.Tests\.(?:\w+\.)*(\w+)(?:\([^)]*\))? \[FAIL\]", log)}
print(f"failed={len(failed)} wanted={len(wanted)}")
print("not failing:", sorted(wanted - failed))
print("failing but not named:", sorted(failed - wanted))
sys.exit(0 if failed == wanted else 1)
