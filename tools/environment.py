"""Locate the Windows .NET Framework compiler used for the standalone launcher."""
import os
from pathlib import Path


def framework_compiler():
    folder = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64"
    candidates = sorted(folder.glob("v4.*/csc.exe"), reverse=True)
    if not candidates:
        raise FileNotFoundError(f".NET Framework 4 x64 compiler missing under {folder}")
    return candidates[0]
