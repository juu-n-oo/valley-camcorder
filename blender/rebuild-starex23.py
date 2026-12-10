
"""Rebuild the supplied-FBX Starex, preserving the raw reference outside the repository."""
import bpy,argparse,hashlib,json,shutil,sys,zipfile
from io import BytesIO
from pathlib import Path
G=Path(__file__).resolve().parents[1]
args=argparse.ArgumentParser()
args.add_argument("--fbx-zip",type=Path,required=True);args.add_argument("--photos",type=Path);args.add_argument("--work-dir",type=Path,required=True)
a=args.parse_args(sys.argv[sys.argv.index("--")+1:])
R=a.work_dir.resolve()
for folder in("00_INPUTS/FBX","00_INPUTS/PHOTOS","00_INPUTS/LIB","02_WORK","03_REVIEW"):(R/folder).mkdir(parents=True,exist_ok=True)
def extract_model(archive):
    for entry in archive.infolist():
        dest=(R/"00_INPUTS/FBX"/entry.filename).resolve()
        if not dest.is_relative_to(R/"00_INPUTS/FBX"):raise ValueError("Archive path escapes input directory")
    archive.extractall(R/"00_INPUTS/FBX")
with zipfile.ZipFile(a.fbx_zip) as archive:
    if a.photos:
        extract_model(archive)
        for n in range(1,42):
            filename=f"43906_{n}_img.jpg"
            shutil.copyfile(a.photos/filename,R/"00_INPUTS/PHOTOS"/filename)
    else:
        nested,=[name for name in archive.namelist() if name.lower().endswith(".zip")]
        with zipfile.ZipFile(BytesIO(archive.read(nested))) as model:
            extract_model(model)
        for n in range(1,42):
            filename=f"43906_{n}_img.jpg"
            member,=[name for name in archive.namelist() if Path(name).name==filename]
            (R/"00_INPUTS/PHOTOS"/filename).write_bytes(archive.read(member))
fbx=next((R/"00_INPUTS/FBX").rglob("*.fbx"))
if hashlib.sha256(fbx.read_bytes()).hexdigest()!="9137f78c12ede2d062a0d2a3aa980ac55002027b6af7d5ab1cd09867caaa7ae4":raise ValueError("This recipe requires the supplied 9684791b FBX")
for filename in("build-assets.py","vehicle-exterior.py","starex-exterior.py","starex-cabin.py","starex-refine18.py"):shutil.copyfile(G/"blender"/filename,R/"00_INPUTS/LIB"/filename)
for source,target in(("starex-datums23.json","baseline-meta23.json"),("starex-guides23.json","glass-guides23.json")):shutil.copyfile(G/"blender"/source,R/"02_WORK"/target)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(fbx));bpy.ops.file.pack_all()
bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(R/"02_WORK/source23.blend"),compress=True)
old=sys.argv[:];sys.argv=["blender","--work-dir",str(R)]
try:
    for name in("starex-partition23.py","build-starex23.py"):
        file=G/"blender"/name;exec(compile(file.read_text(encoding="utf8"),str(file),"exec"),{"__name__":"__main__","__file__":str(file)})
finally:sys.argv=old
O=R/"02_WORK/EXPORT"
for source,target in(("starex-models.js","starex-models.js"),("starex.blend","blender/starex.blend"),("starex.fbx","assets/models/starex.fbx"),("starex-surface23.json","blender/starex-surface23.json")):shutil.copyfile(O/source,G/target)
(G/"assets/textures").mkdir(exist_ok=True)
for file in(O/"textures").iterdir():shutil.copyfile(file,G/"assets/textures"/file.name)
destination=G/"unity/Assets/Valley/Source/Textures";destination.mkdir(parents=True,exist_ok=True)
for source,target in (("starex-source23-base.jpg","Starex23Base"),("starex-source23-normal.png","Starex23Normal"),("starex-source23-rm.png","Starex23Finish"),("starex-cabin23.png","Starex23Cabin")):
    image=bpy.data.images.load(str(O/"textures"/source),check_existing=False);pixel=image.pixels[0]
    image.filepath_raw=str(destination/(target+".png"));image.file_format="PNG";image.save()
print("STAREX23_REBUILT",R,flush=True)
