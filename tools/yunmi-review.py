"""Compose Yunmi review evidence from real Blender/Unity captures with Pillow.

python tools/yunmi-review.py --native-dir tmp/yunmi-art-review/unity-revision6-final
Add --tests-log <log> to record the actual test summary and --render-wave to
render the editable Blender Wave action into an animated preview. The supplied
drawings are cropped for comparison; the script never repaints their contents.
"""
from __future__ import annotations
import argparse, hashlib, io, json, math, re, shutil, subprocess
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[1]
REF_ROOT = Path('F:/김원준 문서/드로/me/서윤미/윤미/윤미표정연습')
PRIMARY = REF_ROOT.parent/'윤미현재/주력/3.png'
BEFORE_COMMIT = '5c5a268d50cd28683c1db6bd6c04d098bcfe70e1'
BG, INK, MUTED, PAPER, ACCENT = '#f2f1ee', '#272c30', '#697174', '#ffffff', '#3c6253'
EXPRESSION_LABELS = {
 'neutral':'기본', 'focused':'집중', 'tired':'피곤', 'hurt':'아픔',
 'surprised':'놀람', 'smile':'미소', 'angry':'분노', 'blink':'눈 감기',
 'smirk':'능청', 'laugh':'웃음', 'worried':'걱정', 'side_eye':'의심',
 'disgust':'질색', 'embarrassed':'수줍음', 'exasperated':'답답함',
 'wink':'윙크', 'proud':'자신감', 'delighted':'기쁨', 'horrified':'경악',
 'sad':'시무룩', 'rage':'격분', 'grin':'이를 보인 미소'}
REFERENCE_CROPS = [
 ('neutral', None, (155,70,596,610)),
 ('laugh','ChatGPT Image 2026년 5월 11일 오후 01_19_44.png',(640,55,915,300)),
 ('surprised','ChatGPT Image 2026년 5월 10일 오전 10_27_36.png',(500,70,740,300)),
 ('horrified','ChatGPT Image 2026년 5월 10일 오전 10_43_54.png',(35,40,285,285)),
 ('angry','ChatGPT Image 2026년 5월 10일 오전 10_19_34.png',(950,155,1250,435)),
 ('sad','ChatGPT Image 2026년 5월 10일 오전 10_27_36.png',(755,835,1000,1060)),
]

def font(size=22, bold=False):
 candidates = [Path('C:/Windows/Fonts')/('malgunbd.ttf' if bold else 'malgun.ttf'),
               Path('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf')]
 for candidate in candidates:
  if candidate.exists(): return ImageFont.truetype(str(candidate), size)
 return ImageFont.load_default(size=size)

def read(path):
 with Image.open(path) as im: return im.convert('RGB')

def hash_file(path):
 h=hashlib.sha256()
 with Path(path).open('rb') as f:
  for chunk in iter(lambda:f.read(1024*1024), b''): h.update(chunk)
 return h.hexdigest()

def write_image(path, image):
 path.parent.mkdir(parents=True,exist_ok=True)
 image.save(path, optimize=True)

def paste_fit(canvas, picture, box, background=PAPER):
 x,y,w,h=map(int,box)
 canvas.paste(Image.new('RGB',(w,h),background),(x,y))
 fitted=ImageOps.contain(picture,(w,h),Image.Resampling.LANCZOS)
 canvas.paste(fitted,(x+(w-fitted.width)//2,y+(h-fitted.height)//2))

def pad_square(picture):
 side=max(picture.size);canvas=Image.new('RGB',(side,side),PAPER)
 canvas.paste(picture,((side-picture.width)//2,(side-picture.height)//2))
 return canvas

def center_square(picture):
 side=min(picture.size);x=(picture.width-side)//2;y=(picture.height-side)//2
 return picture.crop((x,y,x+side,y+side))

def heading(canvas,title,subtitle):
 draw=ImageDraw.Draw(canvas)
 draw.text((28,18),title,font=font(30,True),fill=INK)
 draw.text((29,62),subtitle,font=font(18),fill=MUTED)

def board(items, columns, cell=(400,500), title='', subtitle=''):
 gap,pad,header=16,24,110;cw,ch=cell;rows=math.ceil(len(items)/columns)
 canvas=Image.new('RGB',(pad*2+columns*cw+(columns-1)*gap,header+rows*ch+(rows-1)*gap+pad),BG)
 heading(canvas,title,subtitle);draw=ImageDraw.Draw(canvas)
 for i,(picture,label,note) in enumerate(items):
  x=pad+(i%columns)*(cw+gap);y=header+(i//columns)*(ch+gap)
  paste_fit(canvas,picture,(x,y,cw,ch-56))
  draw.text((x+8,y+ch-49),label,font=font(20,True),fill=INK)
  draw.text((x+8,y+ch-23),note,font=font(14),fill=MUTED)
 return canvas

def git_previous_board():
 blob=subprocess.check_output(['git','show',f'{BEFORE_COMMIT}:assets/design/yunmi-before-after.png'],cwd=ROOT)
 with Image.open(io.BytesIO(blob)) as im:return im.convert('RGB')

def actual_face(expression, render_dir, native_dir):
 candidate=native_dir/f'face-{expression}.png'
 if candidate.exists():return center_square(read(candidate)), 'Unity', candidate
 candidate=render_dir/f'face-{expression}.png'
 if not candidate.exists() and expression=='neutral':candidate=render_dir/'face.png'
 if not candidate.exists():raise FileNotFoundError(f'Missing actual {expression} capture: {candidate}')
 return read(candidate), 'Blender', candidate

def reference_board(render_dir,native_dir,reference_root,primary):
 gap,pad,cw,ch,header=18,24,620,470,126
 canvas=Image.new('RGB',(pad*2+3*cw+2*gap,header+2*ch+gap+pad),BG)
 heading(canvas,'윤미 · 원본 표정과 3D 렌더 비교','왼쪽: 제공 원화의 실제 크롭  /  오른쪽: 정면 3D 캡처 · 원화의 각도와 조명은 서로 다릅니다')
 draw=ImageDraw.Draw(canvas);sources=[]
 for i,(expression,filename,crop) in enumerate(REFERENCE_CROPS):
  source=reference_root/filename if filename else primary
  original=read(source).crop(crop);render,backend,render_path=actual_face(expression,render_dir,native_dir)
  x=pad+(i%3)*(cw+gap);y=header+(i//3)*(ch+gap)
  draw.text((x+8,y),EXPRESSION_LABELS[expression],font=font(24,True),fill=ACCENT)
  paste_fit(canvas,pad_square(original),(x,y+41,300,366));paste_fit(canvas,pad_square(render),(x+320,y+41,300,366))
  draw.text((x+8,y+417),'제공 원화',font=font(18),fill=INK)
  draw.text((x+328,y+417),backend+' 실제 렌더',font=font(18),fill=INK)
  draw.line((x+310,y+43,x+310,y+404),fill='#ccd4cf',width=2)
  sources.append({'expression':expression,'source':source.name,'crop':list(crop),'sourceSha256':hash_file(source),
   'render':str(render_path.relative_to(ROOT)),'renderSha256':hash_file(render_path),'backend':backend})
 return canvas,sources

def render_wave(render_dir,blender):
 cache=render_dir/'wave-frames';cache.mkdir(parents=True,exist_ok=True)
 digest=hash_file(ROOT/'blender/yunmi-player.blend');manifest=cache/'source.json'
 if manifest.exists() and json.loads(manifest.read_text())['blendSha256']==digest and len(list(cache.glob('wave-*.png')))==13:return cache
 program='''from pathlib import Path
import bpy,json
ROOT=Path.cwd();OUT=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'blender/yunmi-player.blend'))
scene=bpy.context.scene;scene.render.resolution_x=660;scene.render.resolution_y=840;scene.render.resolution_percentage=100
start=next(m.frame for m in scene.timeline_markers if m.name=='Wave')
for index,offset in enumerate(range(0,49,4)):
 scene.frame_set(start+offset);scene.render.filepath=str(OUT/('wave-%02d.png'%index));bpy.ops.render.render(write_still=True)
print('REVIEW_WAVE_FRAMES_PASS',flush=True)
'''
 script=cache/'render.py';script.write_text(program,encoding='utf8')
 with (cache/'render.log').open('w',encoding='utf8') as log:
  subprocess.run([blender,'--background','--python-exit-code','1','--python',str(script)],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=True)
 if len(list(cache.glob('wave-*.png')))!=13:raise RuntimeError('The real Wave action did not render all 13 frames')
 manifest.write_text(json.dumps({'blendSha256':digest,'frames':13,'action':'Wave','actionOffsets':list(range(0,49,4))},indent=2))
 return cache

def gif_frames(pictures,title,subtitle,size=(600,650)):
 frames=[]
 for picture in pictures:
  canvas=Image.new('RGB',size,BG);draw=ImageDraw.Draw(canvas)
  draw.text((18,12),title,font=font(23,True),fill=INK);draw.text((19,44),subtitle,font=font(14),fill=MUTED)
  paste_fit(canvas,picture,(16,76,size[0]-32,size[1]-92))
  frames.append(canvas)
 return frames

def test_summary(path):
 if not path or not path.exists():return None
 text=path.read_text(encoding='utf8',errors='replace')
 def number(key):
  hits=re.findall(r'(?m)^(?:ℹ|#)\s*'+key+r'\s+(\d+)\s*$',text)
  return int(hits[-1]) if hits else None
 return {'tests':number('tests'),'passed':number('pass'),'failed':number('fail'),'log':str(path.relative_to(ROOT))}

def main():
 parser=argparse.ArgumentParser(description=__doc__)
 parser.add_argument('--render-dir',type=Path,default=Path('tmp/yunmi-art-review/revision6-model'))
 parser.add_argument('--native-dir',type=Path,default=Path('tmp/yunmi-art-review/unity-revision6-final'))
 parser.add_argument('--reference-root',type=Path,default=REF_ROOT)
 parser.add_argument('--primary-reference',type=Path,default=PRIMARY)
 parser.add_argument('--tests-log',type=Path)
 parser.add_argument('--render-wave',action='store_true')
 parser.add_argument('--reference-only',action='store_true',help='Refresh only the original-versus-render comparison board')
 parser.add_argument('--blender',default=shutil.which('blender') or 'C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe')
 args=parser.parse_args()
 def absolute(path):return path if path.is_absolute() else ROOT/path
 renders,native=absolute(args.render_dir),absolute(args.native_dir)
 out=ROOT/'assets/design';report=json.loads((ROOT/'blender/yunmi-player.json').read_text(encoding='utf8'))
 written=[]
 if args.reference_only:
  comparison,_=reference_board(renders,native,args.reference_root,args.primary_reference)
  write_image(out/'yunmi-reference-match.png',comparison)
  print('REFERENCE_BOARD_UPDATED: square padding preserves every source crop aspect ratio');return
 def save(name,picture):write_image(out/name,picture);written.append(name)
 save('yunmi-summer.png',board([(read(renders/f'{name}.png'),label,'Blender · revision 6') for name,label in [('front','정면'),('quarter','3/4 보기'),('back','뒷면')]],3,(450,710),
  '윤미 · 기준 외형','초록 캐미솔 · 검정 와이드 팬츠 · 낮은 포니테일 · 코 없음'))
 faces=[];face_sources=[]
 for expression in report['expressions']:
  picture,backend,path=actual_face(expression,renders,native)
  faces.append((picture,EXPRESSION_LABELS.get(expression,expression),backend+' · '+expression))
  face_sources.append({'expression':expression,'backend':backend,'capture':str(path.relative_to(ROOT)),'sha256':hash_file(path)})
 save('yunmi-expressions.png',board(faces,6,(280,330),'윤미 · 22가지 표정','실제 모델 캡처 · 눈·눈썹·입 윤곽을 각각 설계 · 깜박임과 시선 변형에 같은 정점 사용'))
 comparison,crop_sources=reference_board(renders,native,args.reference_root,args.primary_reference)
 save('yunmi-reference-match.png',comparison)
 previous=git_previous_board()
 source=ROOT/'tmp/yunmi-fbx-review/textured-front.png'
 original=read(source) if source.exists() else previous.crop((20,78,512,570))
 before=previous.crop((520,78,1011,700))
 save('yunmi-before-after.png',board([(original,'제공 FBX','원본 형상·비율 참조'),(before,'이전 모델 · revision 5','고정된 이전 커밋에서 추출'),(read(renders/'quarter.png'),'수정 모델 · revision 6','실제 Blender 렌더')],3,(440,670),
  '윤미 · 모델 비교','참조 FBX / 이전 모델 / 수정 모델 · 각 단계의 실제 이미지'))
 native_items=[]
 for filename,label in [('02-front.png','전신 정면'),('gesture-wave.png','손 인사'),('gesture-surprise.png','놀람'),('gesture-angry.png','팔짱·분노'),('07-smg-contact.png','무기 파지'),('09-mounted.png','자전거 탑승')]:
  if (native/filename).exists():native_items.append((read(native/filename),label,'Unity 실제 플레이 화면'))
 if len(native_items)==6:
  save('yunmi-in-game.png',board(native_items,3,(480,400),'윤미 · Unity 적용 화면','실제 장면의 피부·얼굴 모프·손가락 관절·무기와 자전거 접촉'))
 blink_paths=[native/f'blink-{i}.png' for i in range(4)]
 if all(p.exists() for p in blink_paths):
  order=[0,1,2,3,2,1,0];pictures=[center_square(read(blink_paths[i])) for i in order]
  frames=gif_frames(pictures,'윤미 · 연속 눈 깜박임','Unity 실제 모프 캡처 · 걱정하는 입 모양 유지',(600,660))
  frames[0].save(out/'yunmi-blink.gif',save_all=True,append_images=frames[1:],duration=[700,65,65,90,65,65,500],loop=0,optimize=False);written.append('yunmi-blink.gif')
 wave_dir=render_wave(renders,args.blender) if args.render_wave else renders/'wave-frames'
 wave_manifest=wave_dir/'source.json'
 wave_current=wave_manifest.exists() and json.loads(wave_manifest.read_text())['blendSha256']==hash_file(ROOT/'blender/yunmi-player.blend')
 if wave_current and len(list(wave_dir.glob('wave-*.png')))==13:
  frames=gif_frames([read(p) for p in sorted(wave_dir.glob('wave-*.png'))],'윤미 · 손 인사','Blender Wave 액션 · 몸·얼굴·손가락을 함께 재생',(600,790))
  frames[0].save(out/'yunmi-wave.gif',save_all=True,append_images=frames[1:],duration=[500]+[90]*11+[600],loop=0,optimize=False);written.append('yunmi-wave.gif')
 result_path=native/'result.txt';result=result_path.read_text(encoding='utf8').splitlines()[0] if result_path.exists() else 'PENDING: native review has not completed'
 match=re.match(r'PASS (\d+) live character assertions',result)
 tests=test_summary(absolute(args.tests_log)) if args.tests_log else None
 hash_paths=['blender/yunmi-player.blend','blender/yunmi-player.fbx','blender/yunmi-reference.blend','yunmi-models.js',
  'unity/Assets/Valley/Resources/ValleyYunmi/Character.json','unity/Assets/Valley/Resources/ValleyYunmi/Meshes.valleymesh']
 metadata={'revision':6,'sourceFbxSha256':report['source']['sha256'],'sourceOriginalTriangles':report['source']['inputTriangles'],
  'outfit':report['outfit'],'face':report['face']['landmarks'],
  'rig':{'bodyDeformBones':report['bodyRig']['bones'],'bodyControls':9,'fingerBonesPerHand':16,
   'shapeKeysExcludingBasis':len(report['expressions'])*2+4,'nativeBlendShapes':len(report['expressions'])*2+2,'actions':report['bodyRig']['actions']},
  'verification':{'unitTests':tests,'unityLiveAssertions':int(match[1]) if match else None,'nativeResult':result,'nativeReviewDirectory':str(native.relative_to(ROOT)),
   'declaredExpressions':len(report['expressions']),'facialVertices':report['face']['vertices'],
   'referenceComparison':'Actual supplied 2D crops beside actual frontal 3D captures; source angles, volume and lighting differ.'},
  'assetHashes':{path:hash_file(ROOT/path) for path in hash_paths if (ROOT/path).exists()},
  'previews':written,'expressionCaptures':face_sources,'referenceCrops':crop_sources,
  'regenerate':'python tools/yunmi-review.py --render-dir '+str(args.render_dir).replace('\\','/')+' --native-dir '+str(args.native_dir).replace('\\','/')+(' --tests-log '+str(args.tests_log).replace('\\','/') if args.tests_log else '')+' --render-wave'}
 (out/'yunmi-review.json').write_text(json.dumps(metadata,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
 print(json.dumps({'revision':6,'written':written+['yunmi-review.json'],'nativeResult':result,'faceBackends':sorted({s['backend'] for s in face_sources})},ensure_ascii=False))

if __name__=='__main__':main()
