"""Generate a developer plan for layout/route review. Run with Pillow, outside Blender."""
import sys
from pathlib import Path
from block_plan import *
from PIL import Image, ImageDraw, ImageFont
u=5
orig=(170,160)
def pt(x,z):return (round((x+222)*u)+orig[0],round((301-z)*u)+orig[1])
def box(r):return (pt(r[0],r[3]),pt(r[1],r[2]))
canvas=Image.new("RGB",(2310,2040),"#111f2a")
pen=ImageDraw.Draw(canvas)
def font(n,b=False):
 return ImageFont.truetype('C:/Windows/Fonts/'+('malgunbd' if b else 'malgun')+'.ttf',n)
def title(x,y,s,n=22,c="#eaf2f3",b=False,a="lm"):pen.text((x,y),s,c,font(n,b),anchor=a)
def label(p,k,n,c='#112638'):title(*p,k,n,c,True,'mm')
title(110,54,'ZULY 00     /     UPPER BLOCK, LOWER BLOCK',31,'#91ded5',True)
title(110,107,'윗동네, 아랫동네       2004년 여름     ·     배치 검토용     ·     실제 지적도와 차이가 있는 게임용 재구성',25)
pen.rectangle(box(DOMAIN),fill='#395b55')
for z in range(-30,300,10):
 for x in range(-220,130,10):
  y=(grade(x,z)-9.2)/7.5
  pen.rectangle(box((x,x+10,z,z+10)),fill=(int(55+y*44),int(85+y*34),int(81+y*13)))
for x in range(-200,131,50):
 pen.line([pt(x,-33),pt(x,301)],'#638280',1)
 label(pt(x,-42),str(x),19,'#a0c3ca')
for z in range(0,301,50):
 pen.line([pt(-222,z),pt(132,z)],'#638280',1)
 label(pt(-232,z),str(z),19,'#a0c3ca')
for lane in ROADS:pen.rectangle(box(lane),fill='#98aab0')
pen.rectangle(box(GARAGE),outline='#40dfb3',width=3)
for lane in OPENINGS:pen.rectangle(box(lane),fill='#136d6c',outline='#65e1c5',width=2)
for a in HOUSES:
 r=box(rect(a))
 pen.rectangle(r,fill=('#f4d3b4' if a[6]=='salmon' else '#edeee0'),outline='#122638',width=2)
 label(pt(*a[:2]),str(a[4])+'F',17)
for x,z,a,b in GAME_LINKS:
 pen.line([pt(x,z),pt(a,b)],'#f7d46e',6)
for x,z,w,d in [(51,17,22,12),(-162,111,22,12)]:
 pen.rectangle(box((x-w/2,x+w/2,z-d/2,z+d/2)),fill='#bf7057')
 label(pt(x,z),"상가",20,'#fff6c0')
for key,en,ko,x,z,w,d,y,mask,k,links,t in SITES:
 pen.ellipse(box((x-w,x+w,z-d,z+d)),outline='#17364b',width=5)
 pen.ellipse(box((x-w,x+w,z-d,z+d)),outline='#f5f3c6',width=3)
 px,py=pt(x,z)
 pen.rounded_rectangle((px-45,py-19,px+45,py+19),radius=12,fill='#183448')
 label((px,py),key,20,'#ffe794')
title(1990,161,'거점과 출발지',23,'#67dac4',True)
for i,(k,en,ko,x,z,w,d,y,mask,*_) in enumerate(SITES):
 yy=224+85*i
 title(1990,yy,k+'    '+ko,21,'#e4f1ed',True)
 title(1990,yy+33,' · '.join(t for j,t in enumerate(['보병','자전거','장갑','정찰']) if mask&(1<<j)),16,'#a8cfc9')
for i,(col,txt) in enumerate([('#f4d3b4','발코니형 주동'),('#edeee0','복도형 주동'),('#bf7057','공용 상가'),('#98aab0','도로와 주차 통로'),('#136d6c','지하 진출입'),('#40dfb3','지하층 범위'),('#f7d46e','보완한 연결 동선')]):
 yy=1060+i*58
 pen.rectangle((1990,yy-12,2030,yy+12),fill=col);title(2051,yy,txt,19)
title(1990,1508,'N     ↑     게임 북쪽',21,'#afe8db',True)
title(1990,1580,'354 × 334 m',29,'#ffe794',True)
title(1990,1645,'높이는 추정값',19,'#c5dde2')
title(1990,1681,'F는 설계 층수',19,'#c5dde2')
pen.line([pt(-222,-57),pt(-172,-57)],fill='#edeee0',width=6)
for x,v in [(-222,'0'),(-197,'25'),(-172,'50 m')]:label(pt(x,-64),v,17,'#e8efed')
title(650,1945,'게임 로컬 좌표(m)    /    통행·가시성·스폰을 실기에서 조정하기 위한 1차 설계',21,'#9fc1c6')
dest=Path(sys.argv[1]);canvas.save(dest/'layout.png');canvas.thumbnail((963,850));canvas.save(dest/'draft.jpg',quality=93)
for h in HOUSES:
 for k,n,m,x,z,*_ in SITES:
  if inside(x,z,rect(h,5)):print("CHECK",k,h[:2])
