"""Build review boards from actual source photographs, Blender renders and game captures."""
import json,hashlib,re
from pathlib import Path
from PIL import Image,ImageOps,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[1];WORK=ROOT/"tmp/najin-bicycle-refinement";OUT=ROOT/"assets/design";OUT.mkdir(parents=True,exist_ok=True)
REF=Path("F:/김원준 문서/드로/me/전령/ZULY00/실제 참고/자전거")
FONT=Path("C:/Windows/Fonts/malgun.ttf")
def font(n):return ImageFont.truetype(str(FONT),n)
def tile(path,size):
    with Image.open(path) as image:im=ImageOps.contain(image.convert("RGB"),size,Image.Resampling.LANCZOS)
    canvas=Image.new("RGB",size,"#d9dcde");canvas.paste(im,((size[0]-im.width)//2,(size[1]-im.height)//2));return canvas
def board(name,title,items,cols=3,cell=(600,450)):
    rows=(len(items)+cols-1)//cols;w=cols*cell[0];h=100+rows*(cell[1]+48)+46
    image=Image.new("RGB",(w,h),"#20272d");draw=ImageDraw.Draw(image)
    draw.text((25,20),title,font=font(31),fill="white")
    for i,(label,path) in enumerate(items):
        x=(i%cols)*cell[0];y=100+(i//cols)*(cell[1]+48)
        image.paste(tile(path,cell),(x,y))
        draw.text((x+14,y+cell[1]+8),label,font=font(22),fill="#f0f2f4")
    draw.text((20,h-35),"실제 파일·렌더·게임 캡처. 색상은 사용자 지정 빨강/노랑, 글자·스티커 없음.",font=font(18),fill="#bec9d1")
    image.save(OUT/name)
board("najin-bicycle-model.png","강나진 자전거 — 원본 대조와 반복 수정",[
 ("실물 구조 참고",REF/"005.jpeg"),("수정 전 Blender",WORK/"baseline/quarter.png"),("수정 후 Blender",WORK/"model-final/quarter.png"),
 ("실물 핸들·브레이크·사이렌",REF/"사이렌2.png"),("수정 전 핸들",WORK/"baseline/handlebar.png"),("수정 후 핸들",WORK/"model-final/handlebar.png")])
board("najin-bicycle-hands.png","강나진 자전거 손 — 같은 메시와 16개 관절",[
 ("실물 그립과 레버",REF/"사이렌.png"),("새 손바닥 방향과 감싸 쥐기",WORK/"hands/wrap-top.png"),("아래에서 본 네 손가락과 엄지",WORK/"hands/wrap-under.png"),
 ("두 손가락 제동",WORK/"hands/brake-under.png"),("엄지로 빨간 버튼 누르기",WORK/"hands/button-top.png"),("Unity에서 손목 연결 확인",WORK/"unity-final/button-fp.png")])
items=[]
for side in ["left","right"]:
    for kind in ["mount","dismount"]:
        for percent in [0,25,50,75,100]:
            label=("왼쪽" if side=="left" else "오른쪽")+" "+("탑승" if kind=="mount" else "하차")+" "+str(percent)+"%"
            items.append((label,WORK/"browser-live"/(kind+"-"+side+"-"+f"{percent:02d}"+"-fp.png")))
board("najin-bicycle-motion.png","1인칭 탑승·하차 — 아래를 보는 시선, 실제 게임 캡처",items,5,(400,300))
board("najin-bicycle-game.png","게임 검토 — 현재 몸체 유지, 자전거와 손 수정",[
 ("웹에서 주행",WORK/"browser-live/ride-25-fp.png"),("웹에서 양손과 전신",WORK/"browser-live/mount-left-100.png"),
 ("Unity에서 버튼 누르기",WORK/"unity-final/button-fp.png"),("Unity 전신 주행",WORK/"unity-final/ride-25.png")],2,(750,560))
sources=[]
for file in sorted(REF.iterdir()):
    if file.suffix.lower() in [".png",".jpg",".jpeg"]:
        with Image.open(file) as im:im.load();size=list(im.size)
        sources.append({"file":file.name,"kind":"image","size":size,"decoded":True,"sha256":hashlib.sha256(file.read_bytes()).hexdigest()})
for file in sorted(REF.glob("*/*.fbx")):
    sources.append({"file":str(file.relative_to(REF)),"kind":"fbx","bytes":file.stat().st_size,"sha256":hashlib.sha256(file.read_bytes()).hexdigest()})
cycle=(WORK/"unity-final/result.txt").read_text(encoding="utf8")
slopes=(WORK/"unity-slopes-balanced-final/result.txt").read_text(encoding="utf8")
browser=json.loads((WORK/"browser-live/result.json").read_text(encoding="utf8"))
log=(WORK/"final-tests.log").read_text(encoding="utf8") if (WORK/"final-tests.log").exists() else ""
match=re.search(r"tests (\d+)",log)
complete=bool(match and "fail 0" in log and cycle.startswith("PASS") and slopes.startswith("PASS") and not browser["errors"])
motion=json.loads((ROOT/"blender/yunmi-bicycle-motion.json").read_text(encoding="utf8"))
reference=json.loads((ROOT/"blender/bicycle-reference-motion.json").read_text(encoding="utf8"))
report={"character":"강나진 (Kang Najin)","status":"verified_revision" if complete else "pending_validation",
 "palette":{"frame":"red","basket":"yellow","decals":False,"authority":"user response in this session"},
 "scope":["bicycle geometry","bicycle hand mesh and finger curves","shared mounting, pushing, riding and dismounting rig"],
 "changes":["joined frame junctions","rounded thick molded basket","crowned banana saddle","pierced flat backrest legs",
 "thick curved mudguards","radially aligned tire tread and broad sidewalls","right-side chain cover",
 "flat training wheel brackets","frame-routed rear brake cable","coaxial 32 mm grips",
 "opposed thumb flexion axes","separate brake/button/horn digit curves","synchronized native hand/body update","world-anchored support foot and shoe ball contact"],
 "handFitMeters":reference["hand"]["fittedErrorMeters"],"handFitMeaning":"Digit end landmarks against authored control targets; this is not a pixel likeness score.",
 "motion":motion,"validation":{"nodeTests":int(match.group(1)) if match else None,"nativeCycle":cycle.splitlines()[0],
 "nativeSlopes":slopes.splitlines()[0], "browserChecks":browser["checks"],"pageErrors":browser["errors"]},
 "sources":sources,"fbxComparisons":json.loads((WORK/"scans/review.json").read_text(encoding="utf8")),
 "limitations":["Original video on E: is currently unavailable; previously extracted original frames and supplied photos were used.",
 "A normal dismount is partly obscured in the original; hidden footwork remains a hand-authored inference.",
 "Current body/head/outfit were retained. This revision does not implement the separate Najin LookLock appearance redesign.",
 "References contain several bicycles. The requested red/yellow palette is an intentional user-approved difference.",
 "No claim of exact pixel or surface equivalence is made."],
 "artifacts":["blender/bicycle.blend","blender/bicycle.fbx","blender/najin-cycle-hand.blend","blender/najin-cycle-hand-right.fbx","blender/yunmi-bicycle-motion.blend"]}
(OUT/"najin-bicycle-review.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
print("NAJIN_BICYCLE_REVIEW",report["status"],len(sources),"readable sources",report["validation"])
