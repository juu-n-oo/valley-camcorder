"""Rebuild only miniature cars and the approved female runtime hand.

Run tools/weapon-assets.cjs to merge these exports with the shared asset library.
"""
from pathlib import Path
import json,runpy
import bpy
ROOT=Path(__file__).resolve().parents[1]
out=ROOT/"tmp/weapon-refinement/candidate"
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
env=runpy.run_path(str(ROOT/"blender/build-assets.py"))
env["run_recipe"]("minicar-assets.py","build_minicars")
env["run_recipe"]("female-game-assets.py","build_female_hands")
env["run_recipe"]("weapon-detail-assets.py","build_weapon_details")
env["export_models"].__globals__["ROOT"]=out
env["export_models"]()
new=(out/"blender-models.js").read_text(encoding="utf8")
changes=json.loads(new[new.index("{"):new.rfind("}")+1])
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/"weapon-hands-minicars.blend"),compress=True)
(out/"model-report.json").write_text(json.dumps({n:{"parts":len(m["parts"]),"source":m.get("source"),"anchors":m.get("anchors"),"dimensions":m.get("dimensions")} for n,m in changes.items()},indent=2),encoding="utf8")
print("WEAPON_ASSETS_DONE",flush=True)
