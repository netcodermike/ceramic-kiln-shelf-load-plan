"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0):
    result = subprocess.run([*COMMAND, str(path)], cwd=ROOT, text=True, capture_output=True, timeout=20)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return run(path, expected_code)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
report = run(ROOT / "sample.json")
assert variant({}, 2), "Expected a clear error for missing input fields"

assert (report["shelfCount"], report["placedPieces"], report["issueCount"]) == (2, 3, 3)
assert report["unplacedPieces"] == ["tile"]
assert report["issues"][0] == {"kind": "overhead", "shelf": "lower", "piece": "vase", "missingMm": 1}
assert report["issues"][1] == {"kind": "shelf-edge", "shelf": "lower", "piece": "plate", "missingMm": 30}
assert report["issues"][2]["actualGapMm"] == 4
assert report["plan"][1]["widthMm"] == 50 and report["plan"][1]["depthMm"] == 82
base = {**sample, "placements": [
    sample["placements"][0],
    {**sample["placements"][1], "shelf": "upper", "xMm": 15},
]}
assert [issue["kind"] for issue in variant(base)["issues"]] == ["overhead"]
overlap = {**sample, "pieceClearanceMm": 0, "placements": [
    sample["placements"][0], {**sample["placements"][1], "xMm": 105}
]}
assert variant(overlap)["issues"][-1]["kind"] == "footprint-overlap"
exact = {**sample, "placements": [
    sample["placements"][0], {**sample["placements"][1], "xMm": 118}
]}
assert [issue["kind"] for issue in variant(exact)["issues"]] == ["overhead"]
assert "placed more than once" in variant({**sample, "placements": [sample["placements"][0]] * 2}, 2)
print("Sample, edge case and invalid input checks passed.")
