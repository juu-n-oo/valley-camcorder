"""Blender source for the two Hwayang reaches and roadside litter (VCM1)."""
from math import sin, cos, tau, hypot
from pathlib import Path
import random, sys, json
sys.path.insert(0,str(Path(__file__).parent))
from heritage_mesh import begin, face, box, beam, finish, bundle, repo, gzip

out=repo/'unity/Assets/Valley/Resources/ValleyMap'
rng=random.Random(42167)
R=rng.uniform
# X, south station, gravel half span. Registered to the two existing bridges.
routes=[
 [(-19,-320,11),(-11,-355,13),(-3,-393,16),(16,-433,18),(55,-472,22),
  (108,-498,26),(176,-514,25),(240,-532,29),(312,-548,24),(408,-555,22),
  (512,-546,26),(615,-560,20),(710,-566,19),(825,-553,22),(960,-570,20),(1120,-581,24)],
 [(22,180,18),(10,204,17),(-14,239,19),(-53,279,19),(-94,314,20),
  (-133,342,19),(-184,361,21),(-238,380,21),(-292,399,19),(-331,411,19),
  (-364,432,18),(-389,460,17),(-408,493,16),(-414,539,14),(-411,590,13),(-413.34,625,10),(-413.34,655,7)]]
begin(10)
# Horizontal containers with a drawn neck, rolled rims, coloured label and pull tab.
def shell(profile,crush,can):
    last=[]
    for x,r,c in profile:
        ring=[]
        for j in range(16):
            a=j*tau/16
            dent=crush*max(0,1-abs(x)*16)
            k=1+dent*(.21*sin(3*a+120*x)-.24)
            ring.append((x+.007*dent*sin(a*3),r*cos(a)*k,r*(1-.54*crush)*sin(a)*k+.006*dent))
        if last:
            for j in range(16):
                face((last[j-1],last[j],ring[j],ring[j-1]),(228,217,182) if j in (2,3,6) and c==label else c)
        else:face(ring[::-1],c)
        last=ring
    face(last,c)
    if can:
        box(.060,.007,0,.001,.012,.019,(56,53,45))
        box(.061,-.007,0,.002,.012,.015,(201,198,183))
steel=(166,169,163)
pet=(157,192,187)
for i in range(4):
    label=[(39,123,131),(50,102,169),(171,42,30),(49,127,58)][i]
    shell([(-.116,.026,pet),(-.11,.034,pet),(-.09,.031,pet),(-.084,.034,pet),
           (-.067,.032,pet),(-.062,.033,label),(.038,.033,label),(.043,.032,pet),
           (.05,.034,pet),(.055,.031,pet),(.064,.032,pet),(.089,.014,pet),(.097,.014,label),(.111,.015,label)]
          if i<2 else [(-.059,.027,steel),(-.056,.029,steel),(-.051,.033,label),
           (.049,.033,label),(.055,.028,steel),(.058,.03,steel),(.059,.027,steel)],i%2,i>=2)
    finish(i,'PET and soft drinks '+str(i))
for i in range(2):
    for x,end,c in [(-.024,-.005,(191,126,53)),(-.005,.008,(206,196,166)),(.008,.014,(75,56,38)),(.014,.017,(44,42,39))]:
        beam((x,0,0),(end,.007*i if end>.008 else 0,0),.0047 if end<.014 else .006,c)
    finish(4+i,'Spent filter '+str(i))
ring=[]
for j in range(14):
    a=tau*j/14
    k=R(.79,1.14)
    ring.append((.022*k*cos(a),.016*k*sin(a),0))
face(ring,(26,24,21))
finish(6,'Trampled gum')
for i in range(3):
    last=[]
    for rad,h in [(.71,-.73),(1,-.14),(.96,.17),(.68,.37),(.27,.48)]:
        ring=[]
        for j in range(12):
            a=tau*j/12
            k=rad*(1+.11*sin(3*a+i)+.06*cos(5*a-i))
            ring.append((cos(a)*k+h*.24,sin(a)*k,h+.082*k*cos(a+i)+R(-.035,.035)))
        if last:
            for j in range(12):face((last[j-1],last[j],ring[j],ring[j-1]),rng.choice([(94,90,82),(97,94,87),(99,96,90)]))
        else:face(ring[::-1],(93,85,77))
        last=ring
    face(last,(111,106,96))
    finish(7+i,'Granite '+str(i),.68)
(out/'Riffles.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
begin(5)
# VCM importer reflects the last coordinate a second time.
from heritage_mesh import vertices, faces
def south(index,name):
    vertices[:]=[(x,-y,h) for x,y,h in vertices]
    faces[:]=[f[::-1] for f in faces]
    finish(index,name,.82,True)
for i,route in enumerate(routes):
    sections=[]
    for j,(p,q) in enumerate(zip(route,route[1:])):
        a,b,c,d=map(lambda k:route[min(len(route)-1,max(0,k))],range(j-1,j+3))
        n=round(hypot(p[0]-q[0],p[1]-q[1])/1.55)
        for t in range(n):
            f=t/n
            sections.append(tuple(.5*(2*y+(z-x)*f+(2*x-5*y+4*z-w)*f*f+(3*y-3*z+w-x)*f**3) for x,y,z,w in zip(a,b,c,d)))
    sections.append(route[-1])
    for water in (False,True):
        prev=[]
        for j,(x,y,w) in enumerate(sections):
            dx,dy=[b-a for a,b in zip(sections[max(0,j-1)],sections[min(len(sections)-1,j+1)])][:2]
            span=hypot(dx,dy)
            dx,dy=dy/span,-dx/span
            fade=min(1,j/28,(len(sections)-1-j)/17)
            row=[]
            for k in ([-13,13] if water else range(-19,20)):
                u=k/13
                side=u*w*(1+.094*sin(.072*j+u)+.072*cos(.17*j-u)+.036*sin(.34*j+u))*min(1,.67+fade)
                mid=.22*sin(.103*j)+.106*sin(.047*j)
                gap=abs(u-mid)/(.16+.062*cos(.18*j))
                braid=abs(u+.58+.12*sin(.11*j))/.088+.65+.6*sin(.05*j)
                edge=min(gap,braid)
                h=min(.43,-.42+.43*edge)+.085*sin(j*.38+k*.62)+R(-.06,.06)
                h+=max(0,abs(u)-.78)*1.24
                if abs(k)==19:h=-2.7
                if i==0 and abs(k)>14 and k>0:
                    h+=.43*(k-14)
                if i==0 and 135<x<329 and k>9:
                    h=min(h,1.33)
                if i==0 and 135<x<329 and k>12:
                    h=1.33
                h=-.67+(h+.67)*fade
                level=0 if i else -1.38
                row.append((x+dx*side,y+dy*side,level+(.022 if water else h)))
            if prev:
                for k in range(1,len(row)):
                    quad=[prev[k-1],prev[k],row[k],row[k-1]]
                    # Keep a single sediment base. The shader resolves wetness
                    # continuously from height instead of classifying whole faces.
                    # Preserve the original RNG stream for bed relief and prop placement.
                    if min(v[2] for v in quad)>=level+.08:
                        rng.randrange(4)
                    c=(112,102,86)
                    face(quad,c)
            prev=row
        south(2*i+int(water),'Reach '+str(i)+' water '+str(water))
    (out/('Reach'+str(i)+'.json')).write_text(json.dumps(dict(points=[dict(x=round(x,3),y=-round(y,3),z=round(w,3)) for x,y,w in sections]),separators=(',',':')))
# East bank service track, roofed structures beside the northern gravel bar.
prev=[]
for x,y,w in routes[0][4:-1]:
    row=[(x,y+w*s,.10) for s in (.96,1.12)]
    if prev:
        a,b,c,d=prev[0],row[0],row[1],prev[1]
        face([a,b,c,d],(81,77,68))
        for l,r in ((a,b),(c,d)):
            face([l,r,(*r[:2],-3.5),(*l[:2],-3.5)],(101,92,76))
    prev=row
for x,y in [(223,-497),(251,-493)]:
    box(x,y,-2.4,14,9,5.15,(134,124,109))
    box(x,y,1.74,11,7,3.3,(187,169,135))
    box(x,y,3.47,12,8,.28,(48,76,99) if x==223 else (121,59,39))
    for j in (-4,-2,2,4):
        box(x+j,y-3.51,2,1.44,.06,1.28,(49,61,61))
    box(x,y-3.51,1.32,1.22,.09,2.38,(79,61,45))
south(4,'Gyeongcheon service buildings')
(out/'Shoals.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
