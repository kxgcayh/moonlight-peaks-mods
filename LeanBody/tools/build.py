"""Build and validate a local LeanBody pack without touching the game."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
UNITY_VERSION = "6000.3.24f1"
OUTFITS = ("GenericCropTop01", "GenericPants11", "VampireCloakTop01")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", type=Path, required=True, help="Path to the Unity 6000.3.24f1 executable")
    parser.add_argument("--game", type=Path, default=os.environ.get("MP_GAME_DIR"), required="MP_GAME_DIR" not in os.environ,
                        help="Moonlight Peaks game folder (default: MP_GAME_DIR)")
    parser.add_argument("--work", type=Path, default=HERE.parent / "build",
                        help="Folder for builds and the bundle scan (default: LeanBody/build)")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--outfit", choices=OUTFITS, help="Include only this garment in a test build")
    mode.add_argument("--batch", action="store_true", help="Refit the wardrobe's tops, bottoms, and full outfits")
    args = parser.parse_args()

    unity = args.unity.expanduser().resolve()
    if not unity.is_file():
        parser.error(f"Unity executable does not exist: {unity}")

    work_root = args.work.expanduser().resolve()
    work_root.mkdir(parents=True, exist_ok=True)
    label = "batch" if args.batch else args.outfit or "full"
    work = Path(tempfile.mkdtemp(prefix=f"{label}-", dir=work_root))
    project = work / "UnityProject"
    editor = project / "Assets/Editor"
    editor.mkdir(parents=True)
    (project / "Packages").mkdir()
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies": {
        "com.unity.modules.assetbundle": "1.0.0",
        "com.unity.modules.jsonserialize": "1.0.0",
    }}), encoding="utf-8")
    (project / "ProjectSettings").mkdir()
    (project / "ProjectSettings/ProjectVersion.txt").write_text(
        f"m_EditorVersion: {UNITY_VERSION}\n", encoding="utf-8")
    for name in ("BuildLeanBody.cs", "CrewNeckTee.cs"):
        shutil.copyfile(HERE / name, editor / name)

    command = [sys.executable, "-B", str(HERE / "extract_body.py"), str(project),
               "--game", str(args.game), "--cache", str(work_root / "cache")]
    if args.outfit:
        command.extend(("--outfit", args.outfit))
    if args.batch:
        command.append("--batch")
    subprocess.run(command, check=True)

    log = work / "unity-build.log"
    completed = subprocess.run([
        str(unity), "-batchmode", "-nographics", "-quit", "-projectPath", str(project),
        "-executeMethod", "BuildLeanBody.Build", "-logFile", str(log),
    ], cwd=project)
    bundle = work / "Packs/lean-body.bundle"
    mesh_count = len(json.loads((project / "body.json").read_text(encoding="utf-8"))["parts"])
    validation = f"Validated {mesh_count} LeanBody meshes:"
    log_lines = log.read_text(encoding="utf-8", errors="replace").splitlines() if log.is_file() else []
    result = next((line.strip() for line in log_lines if line.startswith(validation)), None)
    if completed.returncode or result is None or not bundle.is_file() or bundle.stat().st_size == 0:
        raise SystemExit(f"Unity did not produce a validated bundle. See {log}")

    print(result)
    print(f"Bundle: {bundle}")
    if args.batch:
        print(f"Coverage: {work / 'coverage.json'}")
    print(f"Unity log: {log}")


if __name__ == "__main__":
    main()
