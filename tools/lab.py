"""One fresh Unity process per match. Use a dedicated, trusted checkout."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import threading
import uuid

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Library" / "LineTacticsLab"
RACES = ("Humanic", "Demonic")
lock = threading.Lock()


def validate(seed, pairs, limit):
    if not (0 <= seed <= 2147483600 and 1 <= pairs <= 10 and 30 <= limit <= 1800):
        raise ValueError("seed 0..2147483600, pairs 1..10, limit 30..1800")


def simulate(folder, seed, pairs, limit):
    validate(seed, pairs, limit)
    editor = Path(os.environ["UNITY_EDITOR"])
    if not editor.is_absolute() or not editor.is_file():
        raise ValueError("Set UNITY_EDITOR to the absolute Unity executable path")
    if (ROOT / "Temp/UnityLockfile").exists():
        raise RuntimeError("Close this Unity checkout first")
    ok = True
    for number in range(seed, seed + pairs):
        for race in RACES:
            target = folder / f"{number}-{race}.json"
            env = dict(os.environ, LT_RESULT=str(target), LT_PLAYER=race,
                       LT_LIMIT=str(limit), LT_SEED=str(number))
            args = [str(editor), "-batchmode", "-nographics", "-projectPath", str(ROOT),
                    "-executeMethod", "LineTacticsLab.Batch", "-logFile", str(target.with_suffix(".log"))]
            result = subprocess.run(args, env=env, cwd=ROOT, timeout=limit + 600)
            if not target.exists():
                raise RuntimeError(f"Unity exit {result.returncode}, see {target.with_suffix('.log')}")
            data = json.loads(target.read_text(encoding="utf-8-sig"))
            if (data["seed"], data["player"], data["limit"], data["enemy"]) != (
                    number, race, limit, RACES[1 - RACES.index(race)]):
                raise RuntimeError("Match metadata mismatch")
            if data["status"] == "timeout" and result.returncode == 2:
                ok = False
            elif (result.returncode or data["status"] != "completed" or data["winner"] not in RACES
                  or not data.get("playerStrategy") or not data.get("enemyStrategy")):
                raise RuntimeError(f"Invalid match: {target.name}")
    return ok


def work(folder, seed, pairs, limit):
    try:
        state = "passed" if simulate(folder, seed, pairs, limit) else "timeout"
    except Exception as exc:
        state = "error: " + str(exc)
    finally:
        lock.release()
    (folder / "state.txt").write_text(state, encoding="utf8")
    return state


def start(seed=42, pairs=1, limit=600, background=True):
    validate(seed, pairs, limit)
    if not lock.acquire(False):
        raise RuntimeError("Lab busy")
    folder = OUT / uuid.uuid4().hex
    try:
        folder.mkdir(parents=True)
        if not background:
            print(folder, flush=True)
        if background:
            threading.Thread(target=work, args=(folder, seed, pairs, limit), daemon=False).start()
            return folder.name
    except Exception:
        lock.release()
        raise
    return work(folder, seed, pairs, limit)


def status(job):
    if uuid.UUID(hex=job).hex != job or not (OUT / job).is_dir():
        raise ValueError("Unknown job")
    folder = OUT / job
    state = folder / "state.txt"
    if not state.exists():
        return {"state": "pending or interrupted"}
    return {"state": state.read_text(encoding="utf8"),
            "matches": [json.loads(p.read_text(encoding="utf-8-sig")) for p in sorted(folder.glob("*.json"))]}


def serve():
    from mcp.server.fastmcp import FastMCP
    server = FastMCP("Line Tactics")

    @server.tool()
    def run_pair(seed: int = 42, pairs: int = 1, limit: int = 600) -> str:
        """Start 1-10 mirrored BOT pairs in a closed Unity checkout. Returns job ID."""
        return start(seed, pairs, limit)

    @server.tool()
    def match_status(job: str) -> dict:
        """Read the state and results for one lab job ID."""
        return status(job)

    server.run(transport="stdio")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--mcp", action="store_true")
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--pairs", type=int, default=1)
    parser.add_argument("--limit", type=int, default=600)
    a = parser.parse_args()
    if a.mcp:
        serve()
    else:
        outcome = start(a.seed, a.pairs, a.limit, False)
        print(outcome)
        raise SystemExit(0 if outcome == "passed" else 1)
