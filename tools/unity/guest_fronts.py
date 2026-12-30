"""Additional Hwayang guesthouse elevations, real-time Blender export.

References and extent of reconstruction
- User revision slides 16-18: the April street photographs (slide 17)
  show deep eaves, bent rain pipe, white front band, blue and persimmon
  flashings, dark floor-to-ceiling glazing and a rough stone plinth.
- Hwayang-Photos-40 13/14/17/19/21/23/24: retain the playable three
  floors, dark brick or timber themes, signs, room openings and veranda.
- Restaurant identity and outdoor service:
  https://1004gs.wixsite.com/1004gs/team
  https://www.welfarehello.com/community/hometownNews/cc4927ec-2efb-4292-b0c4-0c1265864559
- Context on the outdoor seating, covered terraces and summer use:
  https://nol.yanolja.com/stay/domestic/3005230
  https://nol.yanolja.com/stay/domestic/1000109830
- Outdoor unit scale only, not site-specific equipment or a period model:
  https://www.samsung.com/sec/support/model/AR06HVAS1WKN/
The live lot dimensions and window centres come from roadview-buildings.js
and hwayang_sites.py. Trim profiles, pipe diameter, weathering, hidden
fixtures and roof seams are inferred. This preserves the playable floor plan.
No downloaded pictures, textures or logos are packed in this export.

Blender -b --factory-startup --python tools/unity/guest_fronts.py
Coordinates are local Unity metres (Y up, street at negative Z).
"""
import os, sys, random, gzip, struct
from pathlib import Path
from math import sin, cos, tau, pi, ceil
# Embedded Blender can ignore the parent process's Python cache settings.
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import Part, U, shade, bpy
bpy.context.scene.render.threads_mode='FIXED'
bpy.context.scene.render.threads=1
rng=random.Random(73289)
metal='797c78'; zinc='acada1'; dark='373831'
gum='343a39'; stone='938675'
palettes=[
    # Width, half depth, seams, painted caps, sash, aged plaster, roof colour.
    (22.4,7.1,'457163','325a55','694731','c6b599','655d4f'),
    (23.2,7.4,'395575','963f31','483b31','ded0b8','805043'),
    (22.0,7.1,'425870','833d2e','493933','c5ad8a','705b4d')]
def channel(p,c,x0,x1,profile,cap=True):
    # Folded sheet around a convex section in the Y/Z plane. Each fold
    # reflects differently from the neighbouring apron or reveal.
    if x0>x1:x0,x1=x1,x0
    area=sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(profile,profile[1:]+profile[:1]))
    if area<0:profile=profile[::-1]
    a=[(x0,y,z) for y,z in profile];b=[(x1,y,z) for y,z in profile]
    for i in range(len(a)):
        if not cap and i%2:continue  # no internal walls between adjacent gutter folds
        j=(i+1)%len(a)
        p.face([a[i],a[j],b[j],b[i]],shade(c,1 if profile[j][1]<=profile[i][1] else .9))
    if cap:
        for i in range(1,len(profile)-1):
            p.face([a[0],a[i+1],a[i]],shade(c,.82))
            p.face([b[0],b[i],b[i+1]],shade(c,.94))
def ledge(p,c,x,y,z,w,h,d):
    # Return on the lower edge and a small slope away from the wall.
    channel(p,c,x-w*.5,x+w*.5,[(y-h*.5,z),(y-h*.5,z-d*.88),
            (y-h*.25,z-d),(y+h*.26,z-d),(y+h*.5,z-d*.82),(y+h*.5,z)])
def collar(p,c,x,y,z,r,h,n=10):
    p.rod(c,(x,y-h*.5,z),(x,y+h*.5,z),r,n=n)
def rivet(p,x,y,z,r=.009):
    p.rod('b0a78c',(x,y,z+.002),(x,y,z-.007),r,n=6)
def downpipe(p,x,z,high,low,detail):
    r=.044
    collar(p,metal,x,(high+low)/2,z,r,high-low,10 if detail else 6)
    for y in (low+.23,high-.156):
        collar(p,'50504b',x,y,z,r+.007,.038)
        if detail:
            p.box('605c50',x,y,z+.070,.13,.046,.069)
            rivet(p,x+.047,y,z-.018)
            rivet(p,x-.047,y,z-.018)
    if detail:
        collar(p,zinc,x,low+.064,z,.049,.022)
        collar(p,zinc,x,high-.05,z,.049,.019)
        collar(p,zinc,x,(low+high)*.5,z,.047,.029)
        collar(p,metal,x,high+.033,z,.061,.074)
        collar(p,dark,x,high+.08,z,.074,.018)
def plinth(p,x0,x1,z,y,detail):
    n=ceil((x1-x0)/(.48 if detail else 1.37));dx=(x1-x0)/n
    for i in range(n):
        h=.187+rng.uniform(-.011,.007)
        x=x0+(i+.5)*dx
        col=shade(stone,rng.uniform(.84,1.13))
        ledge(p,col,x,y,z,dx-.011,h,rng.uniform(.034,.052))
        if detail:
            p.box(shade(col,.67),x,y-h*.42,z-.049,dx-.036,.017,.012)
def storefront(p,variant,detail):
    width,front,seam,cap,sash,plaster,roof=palettes[variant]
    half=width/2+.07
    z=-front-1.985
    # Existing entrance slides sideways inside its own recessed track.
    # Only dress the outside of each fixed mullion. Nothing crosses it.
    panels=ceil((half-1.116)/1.52)
    for sign in (-1,1):
        left,right=sorted([sign*1.116,sign*half])
        plinth(p,left,right,z-.039,-.093,detail)
        ledge(p,shade(sash,.91),(left+right)/2,.071,z-.04,right-left,.050,.043)
        for j in range(panels+1):
            x=sign*(1.116+(half-1.116)*j/panels)
            outer=j in (0,panels)
            p.box(sash,x,1.151,z-.049,.071 if outer else .050,2.184,.025)
            if detail:
                p.box(shade(sash,1.36),x-.014,1.154,z-.064,.012,2.152,.008)
                p.box(gum,x+.02,1.154,z-.063,.006,2.156,.006)
                for y in (.129,2.153):
                    p.box(metal,x,y,z-.070,.057,.068,.007)
                    rivet(p,x,y,z-.074,.007)
            if j and detail:
                h=sign*(half-1.116)/panels
                # Small, paired weep holes in each track, above the plinth.
                for t in (.12,.88):p.box(dark,x-h*t,.067,z-.086,.044,.011,.007)
        # Neutral light above the track with service retainers at each end.
        for t in (.215,.73):
            x=sign*(1.3+t*(half-1.45))
            p.box('62615a',x,2.236,z-.113,.97,.077,.137)
            ledge(p,'dfdcc4',x,2.216,z-.156,.919,.048,.039)
            if detail:
                for side in (-1,1):
                    p.box(metal,x+side*.426,2.219,z-.186,.041,.078,.025)
                    rivet(p,x+side*.426,2.221,z-.2)
def spillway(p,x,z,detail,raise_by=0):
    # Offset the pipe back to the post with smooth circular knees and
    # a flared hopper. A swept cross-section joins each segment.
    stations=[(2.524,z-.347,0,.067),(2.47,z-.347,0,.064),(2.452,z-.347,0,.046),
              (2.392,z-.347,.2,.043),(2.349,z-.33,.57,.043),(2.313,z-.292,.94,.043),
              (2.163,z-.045,.95,.043),(2.126,z-.014,.55,.043),(2.079,z,.13,.043),(2.012,z,0,.044)]
    n=10 if detail else 6
    last=None
    for y,depth,angle,r in stations:
        y+=raise_by
        row=[(x+r*cos(t),y+r*sin(angle)*sin(t),depth+r*cos(angle)*sin(t)) for t in [j*tau/n for j in range(n)]]
        if last:
            for i in range(n):p.face([last[i-1],last[i],row[i],row[i-1]],zinc if y>=2.452 else metal)
        last=row
    downpipe(p,x,z,2.011+raise_by,.112 if raise_by else .027,detail)
def street_crown(p,variant,detail):
    w,f,seam,cap,sash,plaster,roof=palettes[variant]
    half=w*.5+.269
    z=-f-(2.38 if variant==1 else 2.502)
    # The two existing projecting labels and canvas are outboard of this
    # return. The white front with navy cap and red edge is at Geumseong.
    shop=variant==1
    top=2.777 if shop else 2.549
    bottom=2.227 if shop else 2.425
    metalFace='ddd9c7' if shop else ('5a8277' if variant==0 else '9e7753')
    count=21 if detail else 8
    for i in range(count):
        dx=half*2/count
        x=-half+dx*(i+.5)
        tint=shade(metalFace,.997+.027*sin(i*23.92))
        ledge(p,tint,x,(top+bottom)*.5,z+.034,dx-.006,top-bottom,.067 if shop else .061)
        if detail:
            for y in ((top-.068,bottom+.068) if shop else (top-.051,)):rivet(p,x-dx*.43,y,z-.035,.009)
            if i%4==2:
                # A short wash line below the joint, behind the painted lip.
                p.face([(x-.12,y+.04,z-.034),(x-.114,y+.023,z-.034),(x-.109,y+.04,z-.034)][::-1],shade(metalFace,.73))
    # The two older inns already have a working gutter on this course.
    # Their cap sits above the existing rolled lip and below the sign.
    bottom=2.227 if shop else 2.22
    ledge(p,shade(cap,.84),0,bottom-.012,z+.033,2*half+.04,.063,.111)
    ledge(p,cap,0,bottom+.019,z-.043,2*half+.054,.029,.071 if shop else .017)
    ledge(p,seam,0,top+.033,z+.062,2*half+.056,.074,.144 if shop else .111)
    ledge(p,shade(seam,1.29),0,top+.06,z-(.052 if shop else .033),2*half+.064,.021,.043 if shop else .023)
    if detail:
        ledge(p,'6d6256',0,bottom-.058,z+.037,2*half+.014,.023,.087)
        # T&G soffit under the eave with a dark air gap and lamp wiring.
        for j in range(4):
            p.box(shade(plaster,.81+j*.023),0,bottom-.009,z+.069+j*.074,w+.324,.024,.068)
        for side in (-1,1):
            for i in range(18):
                x=side*(1.52+i*.067)
                p.box(dark,x,bottom-.024,z+.146,.041,.006,.12)
            tx=side*(half-.028)
            p.box(shade(cap,.9),tx,(top+bottom)*.5,z+.011,.064,top-bottom,.119)
    for side in (-1,1):
        x=side*(w*.5+.045)
        if shop:spillway(p,x,z+.301,detail)
        if detail:
            p.box(sash,x,2.268,z+.197,.19,.112,.337)
            for s in (-1,1):rivet(p,x+s*.054,2.27,z+.024)
    # Closed standing seam profiles run over the original tilted canopy.
    # Match the slope of veranda() in roadview-buildings.js.
    if detail:
        inner=-f+.11
        outer=-f-2.36
        for j in range(35):
            x=(j-17)*(w+.33)/34
            # Raised lozenge over the cover's seam. The gutter clips are
            # purposely small so the door head and existing sign stay clear.
            bottomR=(x,2.335,outer)
            topR=(x,2.805,inner)
            p.rod(shade(roof,1.15),bottomR,topR,.017,n=5)
def glazing(variant):
    w,f,*rest=palettes[variant]
    wing=w*.5-3.96
    windows=[(s*(w*.5-1.98),2.13,.92,2.16) for s in (-1,1)]
    for start in (-wing,0):
        windows.extend([(start+.535,.68,1.482,2.142),
                        (start+(wing-.91)*.5,1.45,.946,2.06),
                        (start+wing-1.43,1.55,.946,2.06)])
    return windows
def reveal(p,x,w,lo,hi,z,variant,detail,back):
    width,f,seam,cap,sash,plaster,roof=palettes[variant]
    shop=variant==1
    exists=not back and not shop
    y=(hi+lo)*.5
    h=hi-lo
    r=w*.5
    if not exists:
        ledge(p,shade(plaster,.76),x,lo-.071,z-.073,w+.294,.103,.196)
        ledge(p,shade(plaster,1.04),x,hi+.073,z-.068,w+.256,.122,.191)
        for side in (-1,1):
            p.box(shade(plaster,.95),x+side*(r+.064),y,z-.092,.09,h+.148,.099)
    if detail:
        # Stand outside the glazing, clear of both sliding leaves.
        for side in (-1,1):
            u=x+side*(r+.048)
            p.box(sash,u,y,z-.142,.044,h+.056,.061)
            p.box(shade(sash,1.34),u+side*.016,y,z-.179,.009,h+.011,.019)
        ledge(p,metal,x,lo-.034,z-.114,w+.116,.031,.132)
        ledge(p,shade(plaster,1.25),x,lo-.105,z-.231,w+.302,.029,.149)
        ledge(p,shade(sash,.89),x,lo-.126,z-.291,w+.310,.012,.067)
        ledge(p,shade(sash,.67),x,hi+.015,z-.142,w+.176,.019,.062)
        for s in (-1,1):
            p.box(gum,x+s*r*.72,lo-.059,z-.252,.063,.012,.022)
        if variant==0 and not back:
            # Red fired soldier-course lintels, with varied joint widths
            # and colour. Do not mask any part of the existing sun hood.
            n=round((w+.31)/.144)
            for i in range(n):
                d=(w+.31)/n
                p.box(shade('996447',.89+.16*sin(i*4.23+x)),x+d*(i-(n-1)*.5),hi+.205,z-.128,d-.008,.122,.092)
        if variant==2 and not back and w>=1:
            # A round, varnished handrail, flattened foot plates and brass
            # pins over the existing nine upright wood members.
            p.rod('77513b',(x-r-.052,lo+.42,z-.411),(x+r+.052,lo+.42,z-.411),.027,n=8)
            for i in range(9):
                u=x+(i-4)*w*.12
                p.box(shade('7c5840',.8+.23*sin(i+3)),u,lo+.306,z-.411,.056,.043,.062)
                rivet(p,u,lo+.303,z-.444)
    if shop and not back:
        # Narrow painted hoods and a folded drip nose, visible in silhouette.
        channel(p,shade(cap,.87),x-r-.173,x+r+.173,[(hi+.173,z-.078),(hi+.071,z-.426),
                (hi+.014,z-.418),(hi+.136,z-.078)])
        ledge(p,cap,x,hi+.055,z-.390,w+.36,.079,.067)
        if detail:
            for side in (-1,1):
                u=x+side*(r+.076)
                p.rod(dark,(u,hi-.16,z-.111),(u,hi+.015,z-.37),.012,n=6)
                p.box(metal,u,hi-.15,z-.13,.036,.093,.054)
    elif not back:
        # Barge cap beyond the existing shallow guard / canopy.
        off=.517 if variant==0 and w>=1 else .335
        ledge(p,shade(cap,1.11),x,hi+.139,z-off,w+.358,.034,.065)
def upper(p,variant,detail):
    w,f,seam,cap,sash,plaster,roof=palettes[variant]
    for back in (False,True):
        p.frame(yaw=180 if back else 0)
        for floor in (2.76,5.52):
            for x,width,lo,hi in glazing(variant):
                reveal(p,x,width,lo+floor,hi+floor,-f,variant,detail,back)
            if back or variant==1:
                ledge(p,plaster,0,floor-.073,-f-.078,w+.249,.168,.152)
                ledge(p,shade(sash,1.21),0,floor-.185,-f-.122,w+.308,.056,.128)
            if detail and floor>3:
                ledge(p,shade(seam,1.16),0,floor+.022,-f-.147,w+.29,.04,.182)
                ledge(p,shade(sash,.59),0,floor-.047,-f-.249,w+.32,.019,.053)
        for sign in (-1,1):
            x=sign*(w*.5-.097)
            p.box(sash,x,5.457,-f-.103,.191,5.514,.139)
            if detail:
                p.box(plaster,x+sign*.032,5.43,-f-.188,.063,5.442,.042)
                for k in range(8):
                    y=2.932+k*.681
                    p.box(shade(sash,1.22),x,y,-f-.185,.242,.064,.081)
            # The sign nearest the right-hand corner has its own blade;
            # route the downpipe along the return clear of its bracket.
            if back:spillway(p,x,-f-.244,detail,5.53)
    p.frame()
    # Walls at both gables. Leave the central upper stair lights open.
    for sign in (-1,1):
        p.frame(yaw=-90*sign)
        z=-w*.5
        for floor in (2.76,5.52):
            ledge(p,plaster,0,floor-.067,z-.122,2*f+.212,.135,.129)
            ledge(p,shade(seam,1.14),0,floor+.012,z-.155,2*f+.196,.047,.093)
            reveal(p,0,1.90,1.17+floor,2.2+floor,z,variant,detail,True)
        for section in (-1,1):
            x=section*(f-.208)
            p.box(sash,x,5.436,z-.111,.137,5.484,.112)
            if not detail:continue
            for level in range(19):
                # Corner masonry teeth / timber laps, with slight variation
                # in projection to match the aged edges of the panels.
                c=shade(plaster if variant!=2 else sash,.96+.08*sin(x+level*1.7))
                length=.423 if level%2 else .264
                ledge(p,c,section*(f-length*.5),2.912+level*.269,z-.099,length,.255,.087)
    p.frame()
def eaves(p,variant,detail):
    w,f,seam,cap,sash,plaster,roof=palettes[variant]
    h=8.210
    half=w*.5+.43
    pitch=f+.465
    top=h+(.97 if variant==0 else .79)
    # Split ridge capping, rolled corners, folded cover strips and real
    # section changes at the gutter rather than lines on a flat sheet.
    channel(p,shade(roof,1.21),-half-.04,half+.04,
            [(top-.024,.143),(top-.024,-.143),(top+.032,-.076),
             (top+.048,0),(top+.032,.076)])
    for sign in (-1,1):
        p.frame(yaw=0 if sign==-1 else 180)
        ledge(p,sash,0,h-.107,-pitch+.082,2*half+.029,.219,.146)
        ledge(p,shade(roof,1.27),0,h-.023,-pitch-.053,2*half+.04,.047,.045)
        ledge(p,shade(plaster,.91),0,h-.174,-pitch-.009,2*half+.03,.051,.069)
        if detail:
            # A pressed-metal half-round gutter, continuously doubled
            # over at either edge. Kept behind the end caps.
            segs=8
            for j in range(segs):
                def lip(k,rad):
                    a=pi*(k/segs)
                    return h-.119-rad*sin(a),-pitch-.126+rad*cos(a)
                channel(p,shade(zinc,.79+j*.014),-half,half,
                        [lip(j,.068),lip(j+1,.068),lip(j+1,.074),lip(j,.074)],False)
            for x in [k*(half-.21)/10 for k in range(-10,11)]:
                p.box('5f5446',x,h-.205,-pitch-.079,.029,.028,.235)
                p.box(metal,x,h-.148,-pitch-.201,.029,.112,.014)
            for j in range(30):
                x=(j-14.5)*w/30
                p.rod(shade(roof,1.095+.043*sin(j*5.1)),(x,h+.017,-pitch),(x,top+.017,-.102),.022,n=5)
            for dx in (-half+.038,half-.038):
                p.rod(cap,(dx,h-.021,-pitch-.064),(dx,top-.021,0),.047,n=8)
        else:
            for x in (-half+.038,half-.038):
                p.rod(roof,(x,h-.021,-pitch-.064),(x,top-.021,0),.047,n=5)
    p.frame()
def service_return(p,variant,detail):
    # The reversible covers sit on solid cupboard and stair walls. Clear
    # the centred stair lights and the usable walk around the lot.
    w,f,seam,cap,sash,plaster,roof=palettes[variant]
    for side in (-1,1):
        p.frame(yaw=-90*side)
        z=-w*.5
        # Pressed metal vent flanges and rain blades. Narrow, shadowed
        # apertures sit above the line of the occupied rooms.
        for s in (-1,1):
            x=(f-1.97)*s
            y=7.462
            ledge(p,shade(plaster,.68),x,y,z-.038,.77,.501,.138)
            ledge(p,'343634',x,y,z-.181,.689,.42,.014)
            ledge(p,shade(sash,1.14),x,y+.287,z-.058,.843,.046,.216)
            if detail:
                for j in range(7):
                    h=y-.167+j*.056
                    channel(p,shade(zinc,.67+j*.016),x-.334,x+.334,
                            [(h+.046,z-.188),(h,z-.242),(h-.016,z-.24),(h+.031,z-.188)])
                for u in (-.366,.366):
                    for v in (-.19,.19):rivet(p,x+u,y+v,z-.186,.012)
            # Jointed base flashing and small anchor plates below each
            # rake board. No projections into the neighbouring paths.
            if detail:
                for i in range(10):
                    u=s*(.36+i*(f-.58)/9)
                    p.box(shade(sash,1+.17*sin(i)),u,8.052,z-.251,.084,.132,.396)
                    p.box(metal,u,8.047,z-.454,.068,.085,.019)
                    rivet(p,u,8.05,z-.464)
        ledge(p,sash,0,8.057,z-.376,2*f+.88,.159,.106)
        ledge(p,shade(plaster,1.21),0,8.119,z-.467,2*f+.91,.048,.054)
        # Full run of individually folded apron returns. The board sits
        # flush with the existing outer rafters.
        ridge=9.18 if variant==0 else 9.0
        for end in (-1,1):
            run=end*(f+.465)
            for dy,color in [(.018,shade(cap,1.17)),(-.041,sash)]:
                p.rod(color,(run,8.21+dy,z-.431),(0,ridge+dy,z-.431),.037,n=7 if detail else 4)
        if detail:
            for i in range(-8,9):
                x=i*f/9
                top=8.21+(ridge-8.21)*(1-abs(x)/(f+.465))
                low=8.13
                p.box(shade(sash,1+.11*sin(i*2.1)),x,(low+top)*.5,z-.422,.029,top-low,.043)
    p.frame()
def service_set(p,x,y,z,detail,tone,s=1):
    # A generic 720 x 548 x 265 mm casing on two L-shaped angle irons.
    # Stand it off the wall so the insulated lines turn behind the fan.
    # The brackets sit inside the apron of a full-height masonry pier.
    rear=z-.185
    nose=rear-.265
    wall=z-.065
    shade_side=shade(tone,.64)
    grille=shade(tone,.87)
    fan=x-.087
    axis=lambda t:(fan,y,t)
    channel(p,tone,x-.36,x+.36,[(y-.274,rear),(y-.274,nose+.013),
            (y-.259,nose),(y+.263,nose),(y+.274,nose+.012),(y+.274,rear)])
    p.rod('302f2c',axis(nose-.001),axis(nose-.008),.226,n=16 if detail else 10)
    p.rod('817d71',axis(nose-.009),axis(nose-.016),.061,n=10 if detail else 6)
    if not detail:
        p.box(shade_side,x+.25,y,nose-.006,.146,.369,.009)
        p.box(shade_side,x,y-.304,z-.279,.59,.041,.394)
        p.box(shade_side,x,y-.146,z-.146,.55,.253,.151)
        return
    for dx in (-.256,.256):
        u=x+dx
        p.box('646158',u,y-.122,wall-.009,.051,.626,.041)
        p.box('79766d',u,y-.317,(wall+nose)*.5,.042,.045,abs(wall-nose)+.031)
        p.box('463f36',u,y-.284,nose+.136,.055,.021,.202)
        p.rod('6b675e',(u,y-.318,nose+.035),(u,y-.51,wall-.023),.021,n=5)
    # Three swept blades over the dark shroud. The foreground safety
    # cage is separate so its circular edges cast a shadow on the rotor.
    def polar(r,a,t):return fan+r*cos(a),y+r*sin(a),nose-t
    for k in range(3):
        a=tau*k/3
        p.face([polar(.042,a,.009),polar(.19,a+.41,.01),
                polar(.207,a-.14,.011),polar(.134,a-.77,.011)],'646661')
    def rim(r,outer,t,n):
        for j in range(n):
            a=j*tau/n;b=(j+1)*tau/n
            p.face([polar(r,a,t),polar(r,b,t),polar(outer,b,t),polar(outer,a,t)],grille)
    rim(.209,.231,.014,24)
    rim(.161,.17,.018,20)
    rim(.098,.106,.021,16)
    for k in range(10):
        a=k*tau/10
        p.face([polar(.05,a+.059,.023),polar(.22,a+.015,.017),
                polar(.22,a-.015,.017),polar(.05,a-.059,.023)],grille)
    p.rod(shade_side,axis(nose-.021),axis(nose-.026),.061,n=12)
    p.box(shade_side,x+.177,y,nose-.006,.006,.519,.01)
    p.box('484540',x+.263,y+.053,nose-.004,.114,.118,.007)
    for k in range(5):
        p.box(grille,x+.263,y+.103-.024*k,nose-.012,.12,.011,.016,faces=7)
    p.box('967c54',x+.262,y-.171,nose-.009,.114,.029,.009)
    p.box(shade(tone,1.07),x+.262,y-.138,nose-.008,.113,.022,.009)
    # A pair of swept lines rather than a straight stick through the wall.
    for offset,r,skin in [(0,.026,'b9ad96'),(-.051,.012,'6d665b')]:
        route=[(x+s*.344,y-.141+offset,rear-.081),
               (x+s*.422,y-.141+offset,rear-.075),
               (x+s*.463,y-.071+offset,rear-.058),
               (x+s*.466,y+.126+offset,rear-.043),
               (x+s*.453,y+.17+offset,rear-.015),
               (x+s*.42,y+.19+offset,z-.035)]
        for a,b in zip(route,route[1:]):
            p.rod(skin,a,b,r,n=6,cap=False)

def cooling(p,i,detail):
    # A few visibly retrofitted rooms, not a new repeated window grid.
    # The base wall owns the collision and removes these with its facing.
    w,f,seam,cap,sash,plaster,roof=palettes[i]
    wing=w*.5-3.96
    choices=[
        [(-1,0,0),(0,1,0),(0,0,1)],
        [(0,0,0),(-1,1,0),(0,1,1),(-1,0,1)],
        [(-1,1,1),(-1,0,0),(0,1,0)]]
    for k,(half,floor,riser) in enumerate(choices[i]):
        x=half*wing+(1.385 if riser else 1.457)
        tone=['d1cfc3','c3c4bf','d2c8ad','c5c3bc'][(k+i)%4]
        service_set(p,x,2.76*(floor+1)+1.49-.059*(k%3),-f,detail,tone,-1 if riser else 1)
def front(output,idx,detail):
    p=Part(('Muljon','Geumseong','Geumsadam')[idx]+(' Joinery' if detail else ' Return'))
    storefront(p,idx,detail)
    street_crown(p,idx,detail)
    upper(p,idx,detail)
    eaves(p,idx,detail)
    service_return(p,idx,detail)
    cooling(p,idx,detail)
    return p.write(output,idx*2+int(not detail))
def build():
    dest=Path(os.environ.get("VALLEY_FRONT_DIR",str(U.parent)))
    dest.mkdir(parents=True,exist_ok=True)
    path=dest/'HwayangGuestFronts.valleymesh'
    with path.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=5) as output:
        output.write(struct.pack('<4si',b'VCM1',6))
        for idx in range(3):
            print('Storefront',idx,'triangles',front(output,idx,True),front(output,idx,False))
    print('Guest fronts',path,path.stat().st_size)
if __name__=='__main__':build()
