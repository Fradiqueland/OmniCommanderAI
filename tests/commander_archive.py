"""Check the npm archive and reproduce the PowerShell pins without installing it."""

import hashlib
import io
import json
from pathlib import Path
import re
import sys
import tarfile


def check(path):
    script = (Path(__file__).resolve().parents[1] / "scripts/Modules.ps1").read_text(encoding="utf-8-sig")
    pin = re.search(
        r"Save-VerifiedFile 'https://registry\.npmjs\.org/@wonderwhy-er/desktop-commander/-/"
        r"desktop-commander-([\d.]+)\.tgz' \$archive '([a-f0-9]{128})'",
        script,
    )
    if not pin:
        raise ValueError("Missing npm URL or SHA-512")
    version, expected = pin.groups()
    data = Path(path).read_bytes()
    if hashlib.sha512(data).hexdigest() != expected:
        raise ValueError("Archive SHA-512 mismatch")

    files = {}
    with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
        package = json.load(archive.extractfile("package/package.json"))
        if package["name"] != "@wonderwhy-er/desktop-commander" or package["version"] != version:
            raise ValueError("Unexpected package or version")
        for entry in archive:
            if entry.name != "package/package.json" and not entry.name.startswith("package/dist/"):
                continue
            if entry.isdir():
                continue
            name = entry.name.removeprefix("package/")
            if not entry.isfile() or name in files:
                raise ValueError("Invalid archive entry")
            files[name] = hashlib.sha256(archive.extractfile(entry).read()).hexdigest()

    manifest = "".join(f"{files[name]}  {name}\n" for name in sorted(files))
    digest = hashlib.sha256(manifest.encode("utf-8")).hexdigest()
    if f"'{version}' = '{digest}'" not in script:
        raise ValueError("Unpacked files do not match the PowerShell pin")
    print(f"PASS Desktop Commander MCP {version}, SHA-512 and {len(files)} files")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python tests/commander_archive.py archive.tgz")
    check(sys.argv[1])
