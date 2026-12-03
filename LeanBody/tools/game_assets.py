"""Find and load the installed game's Addressables bundles (macOS build)."""
from __future__ import annotations

from pathlib import Path
import re
import sys

import UnityPy

UNITY_VERSION = "6000.3.24f1"
UnityPy.config.FALLBACK_UNITY_VERSION = UNITY_VERSION  # bundles have the version stripped
BUNDLE_SUBDIR = "Moonlight Peaks.app/Contents/Resources/Data/StreamingAssets/aa/StandaloneOSX"


class GameAssets:
    """The game's bundles, plus a cached scan of CAB names and GameObject names."""

    def __init__(self, game_dir: Path, cache: Path):
        self.bundle_dir = game_dir.expanduser() / BUNDLE_SUBDIR
        if not self.bundle_dir.is_dir():
            raise SystemExit(f"No macOS game bundles at {self.bundle_dir}")
        self.catalog = self.bundle_dir.parent / "catalog.bin"
        cabs_file = cache / "cabs.tsv"
        objects_file = cache / "gameobjects.tsv"
        if not (cabs_file.is_file() and objects_file.is_file()):
            cache.mkdir(parents=True, exist_ok=True)
            self._scan(cabs_file, objects_file)
        self.cabs = dict(line.split("\t") for line in cabs_file.read_text(encoding="utf-8").splitlines())
        self.game_objects = [tuple(line.split("\t", 1))
                             for line in objects_file.read_text(encoding="utf-8").splitlines()]

    def _scan(self, cabs_file: Path, objects_file: Path) -> None:
        print("Scanning the game's bundles once; this takes several minutes.", file=sys.stderr)
        cabs, objects = [], []
        for bundle in sorted(path.name for path in self.bundle_dir.iterdir()):
            try:
                env = UnityPy.load(str(self.bundle_dir / bundle))
            except Exception as error:  # noqa: BLE001
                print(f"skip {bundle}: {error}", file=sys.stderr)
                continue
            for bundle_file in env.files.values():
                for cab in getattr(bundle_file, "files", {}):
                    if not cab.endswith((".resS", ".resource")):
                        cabs.append(f"{cab.lower()}\t{bundle}")
            for item in env.objects:
                if item.type.name != "GameObject":
                    continue
                try:
                    name = item.peek_name()
                except Exception:  # noqa: BLE001
                    continue
                if name:
                    objects.append(f"{bundle}\t{re.sub(r'[\t\r\n]+', ' ', name)}")
        # Written last, so an interrupted scan is redone next time.
        objects_file.write_text("\n".join(objects) + "\n", encoding="utf-8")
        cabs_file.write_text("\n".join(cabs) + "\n", encoding="utf-8")

    def load(self, bundle: str):
        """Load a bundle with the bundles its serialized files reference (one level)."""
        env = UnityPy.load(str(self.bundle_dir / bundle))
        deps = {bundle}
        for bundle_file in env.files.values():
            for serialized in getattr(bundle_file, "files", {}).values():
                for external in getattr(serialized, "externals", []) or []:
                    cab = external.path.rsplit("/", 1)[-1].lower()
                    if cab in self.cabs:
                        deps.add(self.cabs[cab])
        return UnityPy.load(*(str(self.bundle_dir / name) for name in sorted(deps)))
