"""Fit the four small Hwayang roadside buildings with reversible finishes.

Blender -b --factory-startup --python tools/unity/trail_fronts.py
The building shells, service panels, doors, windows, labels and roof planes
remain those of roadview-layout.js / roadview-buildings.js / World.json.
Existing mesh dimensions take precedence over estimates from perspective.

Sources reviewed before authoring
* Hwayang slides 16, 17, 25 show the distribution of the roadside buildings,
  shop gutters, painted caps, counter canopies, posts and sun-worn timber.
* Slides 42 (images 105/106), 43-44 and photographs 15, 16, 17, 19, 32
  inform the exposed joinery, thin roof flashes and warm bulbs under the
  eaves. No signage, logos or picture content were reproduced.
* https://www.goesan.go.kr/tour/selectTourInfo.do?key=858&tourNo=522
  Local tourism inventory of facilities at Hwayangdong.
* https://www.ktourmap.com/spotDetails.jsp?contentId=2792195
  Regional campground office and store frontage, for local building context.
The small service buildings use the game's footprints. Courses, flashing
profiles, shop fabric, lighting fittings and colours are inferred treatments,
not surveys of these individual structures.
"""
import os,sys,gzip,struct,random
from math import sin,cos,pi,ceil
from pathlib import Path
# Embedded Blender can ignore the parent process's Python cache settings.
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from guest_fronts import Part,U,shade,ledge,channel,rivet,zinc,metal,gum

# Half width, half depth, wall height, opening, sign width, palette.
stops=[
    ('Restroom',3.05,2.40,2.47,1.42,2.22,'405368','777467','c5bdab','606e66'),
    ('Information',4.35,2.75,2.69,1.79,4.31,'395969','594636','d3bf9b','895643'),
    ('Kiosk',3.70,2.80,2.69,1.79,2.57,'994339','544637','cabc9f','666f65'),
    ('Shelter',5.50,3.25,2.69,1.42,2.57,'3f6b58','5b3829','b48e64','43617b')]
rng=random.Random(422334)

def stone(p,x,y,z,w,h,c):
    # Irregular splits and small chipped corners. Leave the real wall
    # visible between stones, and give each face its own shallow crown.
    a,b=w*.5,h*.5
    edge=min(a,b)*rng.uniform(.19,.47)
    rim=[(-a+edge,-b),(-a,-b+edge*.83),(-a+.005,b-edge*1.16),
         (-a+edge*1.39,b),(a-edge*1.75,b),(a,b-edge),(a,-b+edge*.73),(a-edge,-b+.003)]
    lip=[(x+u*.945,y+v*.89,z-rng.uniform(.019,.033)) for u,v in rim]
    bed=[(x+u,y+v,z+.009) for u,v in rim]
    centre=(x+rng.uniform(-a*.41,a*.4),y+rng.uniform(-b*.39,b*.36),z-.039)
    for i in range(8):
        p.face([lip[i-1],lip[i],centre],shade(c,rng.uniform(.92,1.07)))
        p.face([bed[i-1],bed[i],lip[i],lip[i-1]],shade(c,.78 if i<6 else .61))

def facing(p,i,x0,x1,z,detail):
    key,r,f,h,door,span,cap,sash,body,roof=stops[i]
    wide=x1-x0
    mid=(x0+x1)*.5
    # Three dry-laid courses beneath the panes. The kiosk gets a darker
    # river-stone skirt. The park restrooms have glazed tile and a blue dado.
    base=['b9ae90','a99a85','615d56','766353'][i]
    rows=5 if i==0 else 3
    pitch=.744/rows
    if detail:
        ledge(p,shade(base,.62),mid,.411,z-.068,wide,.768,.03)
        for k in range(rows):
            sections=ceil(wide/(.169 if i==0 else .393))
            offset=.5 if k%2 else 0
            for j in range(sections+int(offset>0)):
                left=max(x0,x0+(j-offset)*wide/sections)
                right=min(x1,x0+(j+1-offset)*wide/sections)
                width=right-left-.009
                x=(right+left)*.5
                y=.037+pitch*(k+.5)
                if i==0:
                    tint=shade(cap if k==3 else base,rng.uniform(.87,1.14))
                    p.box(tint,x,y,z-.107,width,pitch-.009,.034)
                else:stone(p,x,y,z-.106,width,pitch-.011,shade(base,rng.uniform(.79,1.19)))
    else:
        ledge(p,base,mid,.413,z-.085,wide,.75,.047)
        if i==0:ledge(p,cap,mid,.56,z-.122,wide,.141,.025)
    ledge(p,shade(body,1.04),mid,.805,z-.092,wide+.008,.066,.131)
    ledge(p,shade(sash,1.15),mid,.844,z-.160,wide+.015,.025,.081)

def fan(p,x,y,z,tint,detail):
    ledge(p,tint,x,y,z-.078,.567,.32,.075)
    ledge(p,'303630',x,y,z-.157,.483,.263,.014)
    if detail:
        for j in range(5):
            h=y-.098+j*.0475
            channel(p,shade(tint,.9+.076*j),x-.233,x+.233,
                    [(h+.041,z-.158),(h,z-.207),(h-.009,z-.19),(h+.028,z-.153)])
        for s in [-1,1]:
            for d in [-1,1]:rivet(p,x+s*.255,y+d*.131,z-.163)

def window(p,i,x0,x1,z,detail):
    key,r,f,h,door,span,cap,sash,body,roof=stops[i]
    x=(x0+x1)*.5
    w=x1-x0
    for side in (-1,1):
        u=x+side*(w*.5+.065)
        ledge(p,sash,u,1.532,z-.067,.087,1.323,.084)
        if detail:
            p.box(shade(body,1.10),u+side*.027,1.532,z-.156,.012,1.278,.015)
            for level in (.98,2.076):
                p.box(metal,u,level,z-.153,.061,.086,.009)
                rivet(p,u,level,z-.161,.011)
    # The original central upright and horizontal channel remain functional.
    ledge(p,cap,x,2.180,z-.077,w+.236,.068,.105)
    ledge(p,sash,x,.886,z-.092,w+.246,.038,.115)
    if detail:
        ledge(p,shade(sash,1.42),x,.859,z-.174,w+.215,.022,.065)
        ledge(p,shade(body,.79),x,2.153,z-.156,w+.164,.016,.027)
        for k in (-1,1):
            p.box(gum,x+k*.32*w,.888,z-.214,.051,.012,.018)

def canopy(p,x0,x1,z,detail):
    # Weathered textile folds on the shop's two vending bays. The metal
    # case and side stays bear on the outer jambs, not on moving glazing.
    count=10
    ledge(p,'8d4935',(x0+x1)*.5,2.377,z-.091,x1-x0+.051,.099,.154)
    p.rod('5d5c51',(x0-.027,2.243,z-.657),(x1+.027,2.243,z-.657),.022,n=7)
    for side in (x0+.029,x1-.029):
        p.rod('60534c',(side,2.177,z-.101),(side,2.246,z-.646),.013,n=6)
    for j in range(count):
        color='a34d3b' if (j//2)%2==0 else 'd1bc8d'
        step=(x1-x0)/count
        a=x0+step*j
        b=a+step
        depth=z-.693
        # Double-layer folded hem. Keep the bottom above the vendor roofs.
        profile=[(2.412,z-.158),(2.268,depth),(2.247,depth+.007),(2.388,z-.158)]
        top,edge,lower,back=profile
        for k,(u,v) in enumerate(((top,edge),(edge,lower),(lower,back))):
            p.face([(a,*u),(b,*u),(b,*v),(a,*v)],shade(color,[1.03,.78,.72][k]))
        parts=6 if detail else 2
        def lip(k):
            q=k/parts
            return (a+q*step,2.157-.053*sin(q*pi),depth)
        for k in range(parts):
            u,v=lip(k),lip(k+1)
            a0=(u[0],2.258,depth)
            b0=(v[0],2.258,depth)
            p.face([a0,b0,v,u],shade(color,.96+.031*cos(k)))
            if detail:
                p.face([(u[0],u[1]+.011,depth-.002),(v[0],v[1]+.011,depth-.002),
                        (v[0],v[1],depth-.002),(u[0],u[1],depth-.002)],shade(color,.58))

def band(p,i,detail):
    key,r,f,h,door,w,cap,sash,body,roof=stops[i]
    y=h-.325
    z=-f
    # Original Korean panel and lettering face z-.404. The metal mounting
    # frame runs around it. Leave a gap to both text baselines.
    for side in (-1,1):
        x=side*(w*.5+.053)
        p.box(sash,x,y,z-.37,.037,.576,.13)
        ledge(p,shade(cap,1.35),x,y,z-.422,.029,.574,.025)
        if detail:
            for dy in (-.22,.20):
                rivet(p,x,y+dy,z-.45,.011)
            p.rod(metal,(x,y-.145,z-.343),(x,y-.244,z-.080),.013,n=6)
        post=side*(door*.5+.086)
        ledge(p,shade(sash,.76),post,1.109,z-.097,.115,2.179,.081)
        if detail:
            p.box(shade(body,1.15),post-side*.037,1.137,z-.181,.015,2.039,.015)
            p.box('514738',post,.163,z-.161,.141,.249,.065)
            for level in (.125,.212,1.687,2.081):
                rivet(p,post,level,z-.195,.012)
    ledge(p,shade(cap,1.11),0,y+.297,z-.297,w+.155,.052,.189)
    if i!=0:ledge(p,shade(sash,.82),0,y-.282,z-.304,w+.136,.031,.139)
    if detail:
        for sign in (-1,1):
            # Narrow return covering the existing corner. Keep the drain
            # at x=r-.24 and the kiosk's projecting blade unobstructed.
            x=sign*(r-.036)
            ledge(p,sash,x,h*.487,z-.072,.149,h*.963,.079)
            ledge(p,shade(body,.93),x+sign*.041,h*.487,z-.143,.052,h*.957,.026)
            for level in (.33,1.07,1.87,2.207):
                p.box(metal,x,level,z-.162,.101,.044,.018)
                rivet(p,x,level,z-.179)
        # Vary the seam treatment. Thin brass pins and folding steel clips
        # keep the visible fascia clear of oversized planks.
        for k in range(13):
            x=(k-6)*r/6
            p.box(shade(roof,1.47),x,h-.131,z-.275,.054,.063,.369)
            p.box(shade(zinc,.87),x,h-.128,z-.445,.036,.08,.037)

def pitched(p,i,detail):
    key,r,f,h,door,span,cap,sash,body,roof=stops[i]
    e=r+.395
    run=f+.44
    apex=h+.63
    channel(p,shade(roof,1.22),-e-.009,e+.009,
            [(apex-.021,-.132),(apex-.021,.132),(apex+.052,.102),
             (apex+.089,.031),(apex+.089,-.031),(apex+.052,-.102)])
    for side in [-1,1]:
        p.frame(yaw=0 if side<0 else 180)
        # Keep the original downspout and rain gutter, tucked under this lip.
        ledge(p,shade(roof,1.14),0,h-.008,-run+.073,2*e+.033,.065,.097)
        ledge(p,sash,0,h-.131,-run+.126,2*e-.076,.116,.078)
        if not detail:
            for x in (-r*.86,0,r*.86):
                p.box(metal,x,h-.177,-run,.031,.033,.296)
                p.box(zinc,x,h-.127,-run-.146,.031,.096,.015)
        if detail:
            count=ceil(r*2/.422)
            for j in range(1,count):
                x=e*(2*j/count-1)
                tint=shade(roof,1.13+.17*sin(2.3*j))
                p.rod(tint,(x,h+.014,-run),(x,apex+.014,0),.017,n=5)
            for j in range(-5,6):
                x=(r-.08)*j/5
                p.box(metal,x,h-.177,-run,.031,.033,.296)
                p.box(zinc,x,h-.127,-run-.146,.031,.096,.015)
        p.frame(yaw=-90*side)
        z=-r
        ledge(p,shade(body,1.12),0,h-.086,z-.187,run*2-.06,.128,.196)
        if side==1 or i==0:
            for s in (-1,1):fan(p,s*(f-.764),h-.615,z,sash,detail)
            # Real return joints open onto the existing wall. Preserve the
            # tank and the destructible service panel on the opposite face.
            for k in (-1,1):
                u=k*(f-.167)
                ledge(p,shade(sash,.89),u,h*.484,z-.099,.207,h*.966,.06)
                if detail:
                    for j in range(9):
                        length=.268 if j%2 else .379
                        yy=.172+j*(h-.337)/9
                        ledge(p,shade(body,.92+.085*sin(j)),k*(f-length*.5),yy,z-.158,length,.209,.026)
        for sign in (-1,1):
            x=sign*run
            skin=[(0,h-.025,z-.396),(x,h-.025,z-.396),(0,apex-.013,z-.396)]
            p.face(skin if sign<0 else skin[::-1],shade(body,.82))
            p.rod(roof,(x,h,z-.411),(0,apex,z-.411),.041,n=8 if detail else 5)
            if detail:
                for j in range(6):
                    t=(j+.5)/6
                    p.box(shade(sash,.92+j*.027),x*t,h+.255*(1-t),z-.413,.048,.540*(1-t)+.017,.037)
        fan(p,0,h+.207,z-.375,shade(roof,1.21),detail)
    p.frame()

def verandah(p,detail):
    key,r,f,h,door,span,cap,sash,body,roof=stops[3]
    edge=r+.067
    z=-f-2.36
    ledge(p,shade(sash,.94),0,2.291,z+.07,2*r+.516,.152,.091)
    ledge(p,shade(roof,1.23),0,2.348,z-.009,2*r+.579,.062,.151)
    ledge(p,shade(body,.85),0,2.212,z+.055,2*r+.538,.036,.086)
    for s in (-1,1):
        for x in (s*edge,s*edge*.43):
            p.box('665441',x,2.219,z+.397,.304,.142,.279)
            ledge(p,shade(body,.86),x,2.108,z+.319,.255,.076,.073)
            if detail:
                for level in (.151,1.12,2.05):
                    p.box('403f36',x,level,z+.373,.227,.047,.252)
                    for k in (-1,1):rivet(p,x+k*.058,level,z+.243,.011)
            # Braces sit over existing rails and leave the middle aisle open.
            p.rod('704730',(x,1.721,z+.438),(x-s*.486,2.231,z+.438),.061,n=8 if detail else 5)
    if not detail:return
    for j in range(-9,10):
        x=j*.557
        p.box(shade('845439',1+.08*sin(3*j)),x,2.222,z+.371,.078,.112,.69)
        p.box('483e34',x,2.221,z+.020,.066,.09,.018)
        rivet(p,x,2.219,z+.006,.011)
    # String of opaque milk-glass task lights under the joists. Each cable
    # segment joins two anchored sockets. No extra real-time lights.
    for s in [-1,1]:
        last=None
        for j in range(33):
            t=j/32
            x=s*(edge*.43+t*edge*.57)
            y=2.21-.061*sin(t*pi)
            at=(x,y,z+.163)
            if last:p.rod('33302a',last,at,.007,n=5,cap=False)
            last=at
            if j%8==4:
                p.rod('554d40',at,(x,y-.046,at[-1]),.024,.031,n=8)
                p.rod('e2d5a4',(x,y-.044,at[-1]),(x,y-.092,at[-1]),.033,.058,n=10,cap=False)
                p.rod('ede0b2',(x,y-.092,at[-1]),(x,y-.139,at[-1]),.058,.018,n=10)
    for side in (-1,1):
        for k in range(12):
            x=side*(k+.5)*r/12
            p.rod(roof,(x,2.331,z),(x,2.802,-f+.11),.018,n=5)

def stop(output,i,detail):
    key,r,f,h,door,span,cap,sash,body,roof=stops[i]
    p=Part(key+(' Fittings' if detail else ' Elevation'))
    band(p,i,detail)
    lo=door*.5+.46
    hi=r-.47
    mid=.5*(lo+hi)
    intervals=[(lo,mid-.135),(mid+.135,hi)] if i==3 else [(lo,hi)]
    for sign in (-1,1):
        def ends(a,b):return (a,b) if sign==1 else (-b,-a)
        facing(p,i,*ends(door*.5+.179,r-.125),-f,detail)
        for a,b in intervals:window(p,i,*ends(a,b),-f,detail)
        if i==2:canopy(p,*ends(lo+.06,hi+.107),-f,detail)
    pitched(p,i,detail)
    if i==3:verandah(p,detail)
    return p.write(output,i*2+int(not detail))

def build():
    dest=Path(os.environ.get('VALLEY_FRONT_DIR',str(U.parent)))
    dest.mkdir(parents=True,exist_ok=True)
    path=dest/'HwayangTrailFronts.valleymesh'
    with path.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=5) as out:
        out.write(struct.pack('<4si',b'VCM1',8))
        for i,row in enumerate(stops):
            print(row[0],stop(out,i,True),stop(out,i,False))
    print(path,path.stat().st_size)
if __name__=='__main__':build()
