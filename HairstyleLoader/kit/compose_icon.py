"""Command-line icon composing (needs Pillow: python3 -m pip install pillow).

Usage: python3 compose_icon.py <render_dir> <out_icon.png> [reference_icon.png]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _load import load  # noqa: E402

if len(sys.argv) < 3:
    sys.exit(__doc__)
load("icon_compose").compose(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else None)
