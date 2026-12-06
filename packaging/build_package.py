"""Build and verify the portable Windows ZedSnap package."""
import argparse
import hashlib
from datetime import date
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "packaging" / "dist"


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def build_package(release_id):
    name = f"ZedSnap-windows-x86-standalone-{release_id}.zip"
    archive = DIST / name
    checksum = DIST / (name + ".sha256")
    DIST.mkdir(parents=True, exist_ok=True)
    if archive.exists() or checksum.exists():
        raise FileExistsError(f"Release {release_id} already exists in {DIST}")

    with tempfile.TemporaryDirectory(dir=DIST) as temp:
        work = Path(temp)
        stage = work / "stage"
        subprocess.run(
            ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
             str(ROOT / "build.ps1"), "-OutputDirectory", str(stage)],
            cwd=ROOT, check=True,
        )
        guides = ["README.md", "README.zh-CN.md", "README.zh-TW.md", "README.ja-JP.md"]
        for guide in guides:
            shutil.copyfile(ROOT / "runtime-docs" / guide, stage / guide)
        for doc in ("LICENSE", "THIRD_PARTY_NOTICES.md"):
            shutil.copyfile(ROOT / doc, stage / doc)

        files = ["zedsnap.exe", "zedsnap.exe.config", *guides, "LICENSE", "THIRD_PARTY_NOTICES.md"]
        for source in sorted((ROOT / "src/ZedSnap/Resources").glob("Strings.*.resx")):
            culture = source.stem.split(".", 1)[1]
            files.append(f"{culture}/zedsnap.resources.dll")

        built = work / name
        with zipfile.ZipFile(built, "w", zipfile.ZIP_DEFLATED) as package:
            for entry in files:
                package.write(stage / entry, entry)

        extracted = work / "verify"
        with zipfile.ZipFile(built) as package:
            package.extractall(extracted)
        for entry in files:
            if sha256(stage / entry) != sha256(extracted / entry):
                raise ValueError(f"Archived file differs from the build: {entry}")
        subprocess.run([str(extracted / "zedsnap.exe"), "--self-test"], cwd=extracted,
                       check=True, timeout=60)

        sidecar = work / checksum.name
        sidecar.write_bytes(f"{sha256(built)}  {name}\n".encode("ascii"))
        # Windows rename fails if another build has already published this release.
        built.rename(archive)
        try:
            sidecar.rename(checksum)
        except OSError:
            archive.unlink()
            raise
    return archive


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--release-id", default=date.today().strftime("%Y%m%d"),
                        help="archive suffix (default: today's date as YYYYMMDD)")
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]*", args.release_id):
        parser.error("release ID must contain only ASCII letters, digits, dots, underscores or hyphens")
    print(build_package(args.release_id))
