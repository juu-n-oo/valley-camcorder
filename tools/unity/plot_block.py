"""Review generated game geometry in aerial orientation (Pillow).
Run after baking the district, parking and grove, with the review folder
as the only argument. Does not require, embed or publish source imagery.
"""
import json, sys
from pathlib import Path
from math import cos, sin, radians
from block_plan import *
from PIL import Image, ImageDraw, ImageFont

root=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Block'
def read(name):
    return json.loads((root/(name+'.json')).read_text('utf8'))
ground=read('Plans')
grove=read('Grove')
parking=read('Parking')
u=6
x0,x1,z0,z1=DOMAIN
w,h=(z1-z0)*u,(x1-x0)*u
field=Image.new('RGB',(w,h),'#768966')
draw=ImageDraw.Draw(field)
def pt(x,z):return (round((z-z0)*u),round((x-x0)*u))
def rect2(r):return pt(r[0],r[2]),pt(r[1],r[3])
def font(n,b=False):
    return ImageFont.truetype('C:/Windows/Fonts/'+('malgunbd' if b else 'malgun')+'.ttf',n)
def text(p,txt,n,c='#f6f0dc',b=False,a='mm'):
    draw.text(p,txt,fill=c,font=font(n,b),anchor=a)
def footprint(x,z,l,d,yaw,tint,border=None):
    a=radians(yaw);c=cos(a);s=sin(a)
    pts=[pt(x+i*c-j*s,z+i*s+j*c) for i,j in [(l*.5,d*.5),(-l*.5,d*.5),(-l*.5,-d*.5),(l*.5,-d*.5)]]
    draw.polygon(pts,tint,border)
for r in ROADS:draw.rectangle(rect2(r),'#a09f92')
for r in OPENINGS:draw.rectangle(rect2(r),'#154747','#fff3c9',2)
# Follow the rendered court dimensions. These pitches are street paint
# following the ground, not outer walls in the collision list.
for q in ground['geometry']:
    if q['kind']=='Banner' and q['at'][0]==-150:
        z=q['at'][2]
        footprint(-150,z,34,17.84,0,'#677665')
        footprint(-150,z,23.77,10.97,0,'#607977','#dedcc8')
        footprint(-150,z,12.8,8.23,0,None,'#dedcc8')
        draw.line([pt(-150,z-6.36),pt(-150,z+6.36)],'#3b4e49',2)
        draw.line([pt(-156.4,z),pt(-143.6,z)],'#dedcc8',1)
for p in ground['volumes']:
    x,y,z=p['at'];l,b,d=p['size']
    if y+.5*b<grade_at(x,z)+.01 or y-.5*b>grade_at(x,z)+2.8 or p['kind']=='Bump':continue
    footprint(x,z,l,d,-p['yaw'],'#3d524c')
for p in parking['cars']:
    if p.get('lower'):continue
    x,y,z=p['at'];l,b,d=parking['models'][p['model']]['size']
    footprint(x,z,l,d,-p['turn'][1],['#e9e7e3','#b5c0c4','#303840','#376962','#213659','#953e3f','#ccba9c','#fcc139'][p['finish']],'#4e5151')
for p in sorted(grove['plants'],key=lambda v:-v['model']):
    x,_,z=p['at'];idx=p['model']
    if idx==8:continue
    a,b=pt(x,z)
    rad=round(p['size']*u*(2.6 if idx<4 else 1.65 if idx==4 else .61))
    draw.ellipse((a-rad,b-rad,a+rad,b+rad),['#3a6445','#385c39','#244a33','#2c5339','#57733f','#678a51','#517643','#5f723d'][idx],outline='#37583c')
for idx,k in enumerate(HOUSES):
    l,t=pt(k[0],k[1]);r=rect2(rect(k))
    draw.rectangle(r,'#9cb776' if k[6]=='gallery' else '#deddd0','#43524d',3)
    text((l,t),str(idx+301),26,'#213443',True)
    for d in (-1,1):
        draw.rectangle((l+d*65-17,t-28,l+d*65+17,t-6),'#435047')
for t in ground['towers']:
    if t['number']<800:continue
    x,_,z=t['at']
    if t['number']!=900:
        footprint(x,z,t['width'],t['depth'],-t['yaw'],'#af6748')
        text(pt(x,z),'상가',21,'#fff5db',True)
def publish(dest,suffix):
    field.save(dest/(suffix+'.png'))
    field.resize((w//2,h//2),Image.Resampling.LANCZOS).save(dest/(suffix+'.jpg'),quality=94)
dest=Path(sys.argv[1])
publish(dest,'footprint')
draw.rectangle(rect2(GARAGE),outline='#47e3e4',width=5)
for k,en,ko,x,z,r,d,y,mask,*_ in SITES:
    a,b=pt(x,z)
    draw.ellipse(rect2((x-r,x+r,z-d,z+d)),outline='#172d37',width=8)
    draw.ellipse(rect2((x-r,x+r,z-d,z+d)),outline='#fee891',width=4)
    delta=52 if len(k)>1 else 25
    draw.rounded_rectangle((a-delta,b-23,a+delta,b+23),radius=15,fill='#122634')
    text((a,b),k,24,'#ffedac',True)
page=Image.new('RGB',(w+890,h+350),'#152834')
page.paste(field,(110,200));field=page;draw=ImageDraw.Draw(field)
text((110,80),'ZULY 00    /    윗동네, 아랫동네',49,'#e6eee7',True,'lm')
text((110,150),'2004년 여름    ·    게임 내 실제 배치    ·    제공된 위성사진과 같은 방향으로 정렬한 평면도',27,'#a3c8bc',False,'lm')
left=w+186
text((left,242),'거점과 출발지',38,'#9ee4ce',True,'lm')
for i,(k,en,ko,x,z,w0,d,y,mask,*_) in enumerate(SITES):
    py=347+140*i
    text((left,py),k+'    '+ko,29,'#f1ede1',True,'lm')
    text((left,py+53),' · '.join(t for j,t in enumerate(['보병','자전거','장갑','정찰']) if mask&(1<<j)),22,'#9dc0c0',False,'lm')
for i,(c,txt) in enumerate([('#9cb776','윗동네 복도형 주동'),('#deddd0','아랫동네 발코니형 주동'),('#af6748','2층 상가'),('#a09f92','차도'),('#47e3e4','지하주차장 범위')]):
    py=1720+i*77
    draw.rectangle((left,py-15,left+59,py+15),fill=c)
    text((left+87,py),txt,25,'#e0eaee',False,'lm')
text((left,2222),f'{z1-z0} × {x1-x0} m',49,'#ffedac',True,'lm')
text((left,2320),f'주동 {len(HOUSES)}개  ·  주차 차량 {len(parking["cars"])}대',27,'#daebed',True,'lm')
text((left,2410),'동 번호와 거점은 게임용입니다.',24,'#a7cfca',False,'lm')
text((left,2460),'실제 건물의 주소나 내부 도면을 표시하지 않습니다.',22,'#a7cfca',False,'lm')
draw.line((110,200+h+60,110+50*u,200+h+60),'#ecf2e9',7)
for s in (0,25,50):text((110+u*s,200+h+96),str(s)+(' m' if s==50 else ''),24)
field.save(dest/'layout.png');field.thumbnail((1150,1340));field.save(dest/'draft.jpg',quality=95)
