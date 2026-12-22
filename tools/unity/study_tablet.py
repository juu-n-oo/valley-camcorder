"""Run in Blender with --background --factory-startup --python tools/unity/study_tablet.py."""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import begin, tablet, finish, repo, bundle, gzip

begin(1)
tablet('巖棲齋', 0, 0, 1.66, .47)
finish(0, 'Amseojae tablet')
out = repo / 'unity/Assets/Valley/Resources/StudyTablet.valleymesh'
out.write_bytes(gzip.compress(bundle, mtime=0))
