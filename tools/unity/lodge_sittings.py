"""Separable furnishings replacing the lounge and tea table batches.
Authored in Blender. One intact draw per item. Separate frames, cushions,
bowls, legs and treads are used only after a break.
"""
from block_geometry import *
from functools import lru_cache

def fuse(parts,name):
    p=Part(name)
    for item in parts:
        k=len(p.p)
        p.p.extend(item.p)
        p.c.extend(item.c)
        p.uv.extend(item.uv)
        p.f.extend(tuple(x+k for x in face) for face in item.f)
    return p
def bead(p,pts,r,c,n=5):
    # Thin piping tucked into the rounded break at a leather seam.
    for a,b in zip(pts,pts[1:]+pts[:1]):
        p.rod(c,a,b,r,n=n,cap=False)

def roundbox(w,d,r):
    out=[]
    for j,(a,b) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        for i in range(4):
            angle=(j+i/3)*pi/2
            out.append((a*(w/2-r)+r*cos(angle),b*(d/2-r)+r*sin(angle)))
        # Split long edges at their centres to carry the foam bulge.
        out.append([(0,d*.5),(-w*.5,0),(0,-d*.5),(w*.5,0)][j])
    return out

def stitch(p,a,b,c):
    for j in range(len(a)):
        p.face([a[j-1],b[j-1],b[j],a[j]],c)
def endface(p,row,mid,c,flip):
    for j in range(len(row)):
        pts=[row[j-1],row[j],mid]
        p.face(pts[::-1] if flip else pts,c)

def cushion(p,x,y,z,w,d,h,c,tilt=0,buttons=True):
    C=cos(tilt);S=sin(tilt)
    def at(a,b,f):
        return (x+a,y+b*C-f*S,z+b*S+f*C)
    ring=roundbox(w,d,min(.069,.19*min(w,d)))
    previous=None
    for i,(size,high,value) in enumerate([(.83,-.47,.63),(.97,-.36,.91),(1,-.15,1),
       (1,.22,1),(.962,.382,.98),(.865,.452,1.086),(.69,.49,1.06),(.41,.5,1.012)]):
        row=[]
        for j,(a,b) in enumerate(ring):
            dent=sin(j*.77+3*x)*.003+sin(j*5.4)*.0015
            sag=(.006 if (j+1)%5==0 else 0)*high
            row.append(at(a*size,h*high+dent-sag,b*size))
        if previous:stitch(p,previous,row,shade(c,value))
        else:endface(p,row,at(0,-h*.49,0),shade(c,.72),False)
        if i==4:bead(p,row,.0033,shade(c,.733))
        previous=row
    endface(p,previous,at(0,h*.457,0),c,True)
    if buttons:
        for side in (-1,1):
            for sign in (-1,1):
                a,b=w*.211*side,d*.217*sign
                p.rod(shade(c,.72),at(a,h*.449,b),at(a,h*.504,b),.017,.013,n=8)
                p.rod(shade(c,1.14),at(a,h*.5,b),at(a,h*.513,b),.011,.008,n=7)
            # Pairs of little tension creases, not a flat printed pattern.
            for n in range(3):
                a=w*side*(.14+.053*n)
                p.face([at(a,.444*h,.428*d),at(a+side*.022,.501*h,.314*d),
                        at(a+.006,.445*h,.45*d)],shade(c,.82))

def frame(w,c,timber):
    base=Part('Open frame')
    for side in (-1,1):
        x=side*(w*.5-.074)
        for z in (-.257,.267):
            base.rod('332518',(x,.003,z),(x,.025,z),.041,n=8)
            base.rod('65402d',(x,.021,z),(x-side*.018,.171,z),.036,.049,n=8)
            base.rod('b48559',(x,.052,z),(x,.071,z),.043,n=8)
        timber(base,x,.231,0,.09,.179,.65,'6b432c')
        timber(base,0,.178,.28*side,w-.156,.154,.082,'75432a')
        timber(base,0,.226,.328*side,w-.16,.018,.016,'c98c57')
        x=side*(w*.5-.071)
        for z in (-.24,.23):
            base.rod('895339',(x,.302,z),(x,.514,z-.044),.028,.04,n=8)
            base.rod('b98d53',(x,.476,z-.037),(x,.495,z-.04),.044,n=8)
        cushion(base,x,.529,-.041,.135,.64,.102,c,buttons=False)
    # Shallow recessed foothold, flush with the floor at the sides.
    timber(base,0,.176,.417,.956,.037,.195,'986039')
    for s in (-1,1):
        timber(base,.396*s,.083,.425,.039,.158,.157,'74442b')
        timber(base,0,.196,.417+.043*s,.918,.003,.014,'64371e')
    for k in range(9):
        timber(base,(k-4)*(w-.24)/9,.241,0,.11,.034,.537,'94623b')
    parts=[base]
    for s in (-1,1):
        unit=(w-.277)*.5
        seat=Part('Boxed seat')
        cushion(seat,s*unit*.5,.337,.048,unit-.002,.59,.162,c)
        back=Part('Scrolled back')
        cushion(back,s*unit*.5,.566,-.276,unit-.011,.546,.149,shade(c,.935),1.422)
        timber(back,s*unit*.5,.52,-.345,unit-.007,.461,.038,'583423')
        timber(back,s*unit*.5,.337,-.31,.068,.258,.054,'73452d')
        timber(back,s*unit*.5,.376,-.265,.07,.016,.108,'bd934a')
        parts.extend((seat,back))
    return parts

def twoStep(timber):
    planks=[];riser=Part('Splayed leg pair')
    for s in (-1,1):
        x=s*.333
        for z,y in ((-.259,.411),(.05,.411),(.293,.217)):
            riser.rod('563623',(x,.007,z),(x,.037,z),.027,.023,n=8)
            timber(riser,x,.5*y,z,.037,y-.026,.044,'975c31')
            riser.rod('ba9561',(x+s*.018,y-.081,z),(x+s*.023,y-.081,z),.006,n=8)
        timber(riser,0,.089,s*.255,.643,.043,.043,'7a4e36')
        timber(riser,x,.144,.164,.044,.061,.328,'935d3b')
        timber(riser,x,.341,-.105,.044,.067,.342,'8d5832')
    planks.append(riser)
    for j in range(3):
        k=Part('Reeded step')
        z,y,d=[(-.218,.393,.22),(.005,.393,.21),(.224,.195,.227)][j]
        timber(k,0,y,z,.778,.039,d,'ae7545')
        for sign in (-1,1):
            timber(k,0,y+.019,z+.064*sign,.74,.003,.009,'85542b')
            k.rod('79482a',(.333*sign,y+.019,z),(.333*sign,y+.021,z),.009,n=9)
        planks.append(k)
    return planks

def tea(timber):
    parts=[]
    for sign in (-1,1):
        p=Part('Lacquered leaf')
        timber(p,0,.275,sign*.121,.888,.054,.24,'835434')
        timber(p,0,.3045,sign*.106,.806,.007,.21,'ac7446')
        for side in (-1,1):
            timber(p,.399*side,.3085,sign*.106,.004,.001,.211,'d1a46f')
            timber(p,side*.387,.218,sign*.106,.033,.062,.219,'8c5937')
            p.rod('bc925b',(side*.372,.222,sign*.187),(side*.375,.222,sign*.205),.011,n=9)
        timber(p,0,.3085,sign*.206,.799,.001,.004,'d1a46f')
        timber(p,0,.236,sign*.203,.778,.036,.045,'73442c')
        parts.append(p)
    for sign in (-1,1):
        p=Part('Hinged ash legs')
        for side in (-1,1):
            x,z=sign*.379,side*.187
            for l,h,b,t,c in [(0,.019,.028,.031,'392a1e'),(.019,.066,.031,.043,'925530'),
                            (.066,.09,.043,.035,'af7439'),(.09,.225,.035,.045,'8d4e2b')]:
                p.rod(c,(x,l,z),(x,h,z),b,t,n=9)
        timber(p,x,.124,0,.036,.041,.36,'aa754a')
        parts.append(p)
    p=Part('Rice bowl and saucer')
    x,z=.14,.008;prev=None
    for r,y,c in [(.041,.31,'60483a'),(.062,.315,'896042'),(.083,.327,'be864f'),(.081,.338,'d6c097'),
              (.049,.329,'9a674b'),(.045,.335,'efefde'),(.065,.359,'ece5ce'),(.064,.38,'bdbfbd'),(.06,.381,'fff9ea'),
              (.058,.358,'e4dacc'),(.031,.337,'c4b79e')]:
        row=[(x+cos(t*pi/9)*r,y,z+sin(t*pi/9)*r)for t in range(18)]
        if prev:stitch(p,prev,row,c)
        else:endface(p,row,(x,y,z),c,False)
        prev=row
    endface(p,prev,(x,.337,z),'d7d0b7',True)
    parts.append(p)
    return parts

def install(baked,asset,site,timber):
    @lru_cache(None)
    def assemble(kind,w,palette):
        if kind=='settee':parts=frame(w,['576f62','936451','536473'][palette],timber)
        elif kind=='treads':parts=twoStep(timber)
        else:parts=tea(timber)
        p=fuse(parts,kind)
        return asset(p),[asset(e) for e in parts]
    def spec(q,kind,x,y,z,w,h,d,palette,clear=-1):
        num,drop=assemble(kind,w,palette)
        info=dict(id=num,loose=drop,kind=kind,at=xyz(x,y,z),size=xyz(w,h,d),yaw=0,lift=0,sign=-1)
        if clear>=0:q['clear'].append(clear)
        q['parts'].append(info)
    for i,b in baked.lounges:
        q=site(i,b)
        spec(q,'settee',0,-.161,0,b['size'][0],.414,.629,i%3,i)
        if b['size'][0]<1.95:
            # From the lounge reference to the adjacent bedroom sill. Use
            # the yaw of the actual fitted sofa in each half-turned wing.
            suites=[(7.24,7.1),(7.64,7.4),(7.04,7.1)]
            distances=[]
            for (code,w) in zip(('muljon','geumseong','geumsadam'),suites):
                anchor=next(e for e in baked.world['landmarks'] if e['id']==code)
                distances.append((math.dist(anchor['at'],b['at']),w[0]))
            width=min(distances)[1]
            # The outer jamb is at width-2.205. Offset the stool to the
            # clear pane while leaving 56 mm between the tread and bedding.
            x=width-1.920-(1.95+width-2.86)*.5
            spec(q,'treads',x,-.161,.035,.778,.412,.437,0)
    for i,b in baked.tables:
        q=site(i,b)
        spec(q,'tealeaf',0,-.272,0,.889,.306,.478,0,i)
