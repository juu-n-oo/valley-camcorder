"""Bake terrain, masonry, planting, relics and the summit panorama in Blender."""
from pathlib import Path
import sys,os
sys.dont_write_bytecode=True
args=sys.argv[sys.argv.index('--')+1:]
base=Path(args[0]).resolve()
destination=Path(args[1]).resolve()
sys.path.insert(0,str(Path(__file__).resolve().parent))
from citadel_studio import Studio,landscape
from citadel_masonry import ramparts

s=Studio(base,destination)
s.protect()
with s.bundle('Ridge'):
    landscape(s)
    ramparts(s)
    import citadel_relics
    citadel_relics.dress(s)
with s.bundle('Groves'):
    import citadel_woods
    citadel_woods.woodlands(s)
with s.bundle('Panorama'):
    import citadel_range
    citadel_range.panorama(s)
s.finish()
