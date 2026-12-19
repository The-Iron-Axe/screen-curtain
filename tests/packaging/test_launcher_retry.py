"""Simulate Windows holding a file open during the final cache directory move."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time


def wait_for(process, condition, label, seconds):
    deadline = time.monotonic() + seconds
    while process.poll() is None and time.monotonic() < deadline:
        value = condition()
        if value:
            return value
        time.sleep(0.02)
    raise RuntimeError(f"Launcher did not reach {label}, exit code {process.poll()}")


def run(executable, root):
    report = root / "check.txt"
    environment = dict(os.environ, SCREENCURTAIN_TEST_CACHE_ROOT=str(root),
                       SCREENCURTAIN_TEST_NO_COMPACT="1")
    with subprocess.Popen([executable, "--self-test-launcher-only", report], env=environment) as launcher:
        try:
            stage = wait_for(launcher, lambda: next(root.glob(".screen-curtain-stage-*/.stage-owner"), None),
                             "the extraction stage", 30).parent
            # An open child without FILE_SHARE_DELETE prevents Directory.Move on Windows.
            with (stage / ".stage-owner").open("rb"):
                wait_for(launcher, (stage / ".ready").is_file, "the final directory move", 120)
                time.sleep(0.35)
                if launcher.poll() is not None or not stage.is_dir():
                    raise RuntimeError("Launcher did not wait for the directory lock")
            if launcher.wait(timeout=30) or not report.read_text(encoding="utf-8-sig").startswith("PASS"):
                raise RuntimeError("Launcher failed after the directory lock was released")
            if stage.exists() or len(list(root.glob("*/.ready"))) != 1:
                raise RuntimeError("The cache was not committed after the retry")
        finally:
            if launcher.poll() is None:
                launcher.kill()
                launcher.wait()


if __name__ == "__main__":
    lab = Path(__file__).resolve().parents[2] / "build/lab"
    lab.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="retry-", dir=lab) as cache:
        run(Path(sys.argv[1]).resolve(), Path(cache))
    print("PASS: a temporarily locked extraction directory is retried without restarting.")
