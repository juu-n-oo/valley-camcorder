"""Two short ends and the sound-barrier road.
At 01:12–02:06 the insets run along the short Waryong edge. At
02:42 and 11:32 the marker is on Gujeuk, at 18:35 on Daedeok.
The red outline covers the estates only. Outside the perimeter the street
continues as scenery. Use repeatable local fittings, no photographic plates.
"""
from block_shell import *
from block_paving import CURBS, game_y
from block_spatial import footprint,collision

# Crossing paint, stop bars, chambered traffic islands and direction arrows.
def lanes(stripe,section):
    from block_walk import deckface
    pale='e5e2d4'
    amber='e6b852'
    breaks=[(-22,-6),(-3,5),(84,92),(94,102),(172,180),(182,190),(272,280)]
    for z in range(-52,348):
        if any(a<=z<b for a,b in breaks) or 304<=z<332:continue
        for s in (-1,1):
            if z%8<3:stripe(216+s*3,z+.5,.11,1,pale,.024)
            stripe(216+s*.168,z+.5,.11,1,amber,.028)
            if s>0 or not any(a<=z<b for a,b in CURBS):
                stripe(216+s*5.79,z+.5,.103,1,amber,.025)
    # The double centre line changes sides at the market entrance
    # in the street footage. Keep the estate exits open as well.
    for z in range(-52,348):
        if any(a<=z<b for a,b in [(-22,-6),(-2,6),(66,82),(190,206),(261,269),(272,280),(304,332)]):continue
        for s in (-1,1):
            if z%9<4:stripe(-218+s*3,z+.5,.118,1,pale,.024)
            stripe(-218+s*.169,z+.5,.123,1,amber,.028)
            stripe(-218+s*5.788,z+.5,.109,1,amber,.025)
    for a,b in CURBS:
        for z in range(a,b,6):
            stripe(208.18,z+3,.09,5.7,pale,.026)
            stripe(209.968,z+3,.09,5.71,pale,.026)
            stripe(209,z+.114,1.811,.097,pale,.026)
        stripe(209,b-.13,1.811,.097,pale,.026)
    for z in (12,59,110,151,204,247):
        p=section(216,z,'Paint',184)
        for side in (-1,1):
            for lane in (1.5,4.5):
                x=216+side*lane
                # +Z traffic keeps right (+X).
                def panel(points):
                    deckface(p,[(x+u*side,z+v*side) for u,v in points],(0,pale),.029)
                for j in range(-2,1):
                    panel([(-.074,j),(.074,j),(.074,j+1),(-.074,j+1)])
                panel([(-.416,.745),(0,2.061),(.416,.745),(0,.922)])
                if lane<2 and z in (59,110,151,204):
                    panel([(0,-.81),(-.544,-.378),(-.436,-.245),(0,-.599)])
                    panel([(-.543,.09),(-.945,-.062),(-.404,-.67),(-.427,-.35)])
    # The wider avenue passes beyond the physical wall and the pedestrian
    # promenade. The yellow pair is continuous except at actual crossings.
    for x in range(-250,250,2):
        if any(a<=x<b for a,b in [(-224,-202),(-78,-50),(202,222)]):continue
        for s in (-1,1):
            stripe(x+1,318+.23*s,2,.147,amber,.022)
            stripe(x+1,318+s*13.73,2,.111,amber,.023)
            if x%10<4:
                for d in (3.46,6.92,10.38):
                    stripe(x+1,318+s*d,2,.133,pale,.023)
    for end,side in ((-88,-1),(24,-1),(78,1)):
        for j in range(12):stripe(end+j+1,318+side*10.4,1,.092,'81acc8',.029)

def kerb_cars(model,fit,cars,blocked):
    pick=random.Random(9936)
    for a,b in CURBS:
        for z in range(a+3,b,6):
            if pick.random()<.153:continue
            for j in range(7):
                kind=pick.choice([0,1,1,2,3,4,5])
                m=model(kind)
                if m.w+.028*m.l>.989:continue
                X=208.989;Z=z+pick.uniform(-.22,.16)
                yaw=180+pick.uniform(-.73,.73)
                box=footprint(X,Z,2*m.w+.1,2*m.l+.143,yaw)
                if any(collision(box,other,.074) for other in blocked):continue
                pose=fit(m,X,Z,yaw)
                if not pose:continue
                cars.append(dict(model=kind,**pose,finish=pick.choice([0,0,1,1,2,3,5]),wear=round(pick.random(),3),glass=.346))
                blocked.append(box)
                break

def balustrade():
    # The white openwork fence and blue / red split sleeve are visible
    # below the yellow school zone sign, especially at 01:39. The looped
    # leaf is a folded inset between the two rails, not an opaque wall.
    chalk=(6,'e0dfd3')
    iron=(6,'777f80')
    red=(6,'b02e35')
    blue=(6,'38587f')
    gold=(6,'d2a243')
    length=1.954
    x=207.39
    for run,(start,count) in enumerate(((20,7),(36,6),(57,9),(76,4),
                                      (122,5),(145,6),(210,5),(239,7))):
        for k in range(count):
            z=start+length*k
            o=Vector((x,game_y(x,z),z))
            tag=f'Guide/W{run}/{k}'
            p=Painted(f'WaryongRail_{run}_{k}')
            def pt(u,h,depth=0):
                return Vector((depth,game_y(x,z+u)-o.y+h,u))
            def bar(u,h,b,t,r,paint=chalk):
                a=pt(u,h);end=pt(b,t)
                v=end-a
                p.rod(paint,a,end,r,n=7)
                pitch=-math.degrees(math.atan2(v.y,v.z))
                solid(o+(a+end)*.5,(r*2,r*2,v.length),'metal',0,tag,'Guide',pitch)
            for u in ((0,length) if k==count-1 else (0,)):
                bar(u,-.078,u,.946,.046)
                p.rod(iron,pt(u,-.07),pt(u,.091),.079,.063,9)
                p.rod(chalk,pt(u,.928),pt(u,.992),.058,.043,9)
                p.rod(gold,pt(u,.988),pt(u,1.024),.042,.013,8)
                p.rod(red if k%2 else blue,pt(u,.186,.043),pt(u,.866,.043),.017,n=5)
            for h in (.122,.877):bar(0,h,length,h,.0195)
            left=length*.5
            for j in (-1,1):
                u=left+.192*j
                bar(u,.124,u,.874,.0128)
                u=left+.61*j
                bar(u,.123,u,.876,.0124)
                # Turned scroll at the middle, diagonal arms and a
                # coloured pressed-metal leaf on the driver's side.
                a=pt(left+.072*j,.473)
                p.rod(chalk,pt(left+.828*j,.113),a,.012,n=5)
                p.rod(chalk,a,pt(left+.731*j,.877),.012,n=5)
                for n in range(7):
                    def contour(k):
                        f=k*math.pi/7
                        return pt(left+j*(.072+.278*math.sin(f)),.275+.246*math.cos(f),.022)
                    p.rod(chalk,contour(n),contour(n+1),.012,n=5,cap=False)
                leaf=red if j<0 else blue
                base=pt(left+.344*j,.24,.021)
                tip=pt(left+.748*j,.457,.029)
                for side in (-1,1):
                    v=[base,pt(left+.526*j,.351+side*.092,.046),tip]
                    p.face(v,leaf);p.face(v[::-1],leaf)
            if (run+k)%3==0:
                p.box(gold,.027,.78,left,.034,.117,.681)
                for j in range(5):p.box(iron,.053,.78,left+.116*(j-2),.022,.048,.077)
            place(p.name,o,style=95,kind='Guide',group=tag,limit=112)

def street():
    balustrade()
    # Rotate the same pole and the cable attachment points together.
    # Each run belongs to its endpoints for damage and round reset.
    last=None
    for i,z in enumerate((13.1,43.99,73.67,113.12,143.74,169.17,205.36,232.21,266.2)):
        tag=f'Pole/W{i}'
        o=Vector((206.57,game_y(206.57,z),z))
        place('RoadMast',o,-90,95,group=tag,kind='Utility',limit=264)
        for k in range(3):
            d=.38-.036*k
            solid(o+Vector((0,1.541+k*3.16,0)),(d,3.16,d),'outdoorStone',-90,tag,'Utility')
        if last is not None:
            a,prev=last
            m=(a+o)*.5
            wire=Painted('WestCable_'+str(i))
            for h,r,k in [(9.071,.778,.056),(6.792,.363,.036)]:
                for side in (-1,1):
                    for j in range(13):
                        f=j/12.
                        t=a.lerp(o,f)-m+Vector((side*r,h-(o.z-a.z)*k*f*(1-f),0))
                        if j:wire.rod((6,'343b37'),earlier,t,.012 if h>8 else .019,n=5,cap=False)
                        earlier=t
            place(wire.name,m,style=95,kind='CableRun',group=prev+'|'+tag,limit=192)
        last=o,tag
    for i,(x,z) in enumerate(((207.55,53.4),(207.55,163.32))):
        tag=f'School/W{i}'
        o=(x,game_y(x,z),z)
        place('SchoolPath',o,0,95,kind='Board',group=tag,limit=187)
        solid(tr((0,1.925,0),o,0),(.132,4.35,.132),'metal',0,tag,'Board')
        solid(tr((1.83,3.37,.08),o,0),(2.45,1,.101),'metal',0,tag,'Board')


def skylight(p,trim,h,r):
    # Above the shop fascia on the left at 01:39. Faceted glazing
    # between rolled mullions and an ivory cap over the arch.
    steel=(6,'6f736b')
    panel=(2,'759193')
    ivory=(7,'d6c5a7')
    def edge(i,scale=1):
        t=i*math.pi/16
        return r*scale*math.cos(t),h+.41+scale*math.sin(t)*r*.563
    root=(0,h+.432,.115)
    for i in range(16):
        x,y=edge(i);u,v=edge(i+1)
        for z in (.102,-.21):
            a=[(root[0],root[1],z),(x,y,z),(u,v,z)]
            p.face(a if z>0 else a[::-1],panel)
        p.face([(x,y,-.21),(u,v,-.21),(u,v,.102),(x,y,.102)],ivory)
        p.rod(ivory,(x,y,.123),(u,v,.123),.139,n=8)
        if i%2==0:trim.rod(steel,root,(x,y,.128),.044,n=7)
        a,b=edge(i,.802);c,d=edge(i+1,.802)
        p.rod(steel,(a,b,.125),(c,d,.125),.074,n=6)
    p.box(ivory,0,h+.347,-.031,2*r+.386,.268,.491)
    p.box((7,'bbaa91'),0,h+.172,-1.067,2*r+.503,.196,2.562)
    for j in (-1,1):p.rod(steel,(j*r*.46,h+.431*r,0),(j*r*.46,h+.191,-2.86),.086,n=7)

def residential_front(district,height):
    """Looking west and along Gujeuk. The estate across the road is
    scenery. The long white slabs are visible in the upper left of the
    satellite view, not a continuous run of three-storey shops.
    Widths are approximate, with small setbacks at the playable border.
    Refer to 11:41, 20:12 and the return towards Songgang at 20:40.
    """
    # north/south coordinate, east/west centre, length, storeys, paint
    rows=[(-193,-128.6,94,15,'748fa2'),(-137.63,-84,76,15,'6997b0'),
          (-81.14,-80.5,68.4,15,'739aae'),(-14.22,-83.61,79,15,'6894ab'),
          (43.2,-75.48,60.8,14,'86a6b3'),(97.42,-76.22,59.8,15,'7593a1'),
          (154.45,-75.92,59.22,14,'6986a2')]
    variety=random.Random(7011212)
    for i,(x,z,w,floors,accent) in enumerate(rows):
        assert district.building(x,z,w,13.78,floors,90,frontage=True),(x,z,w)
        y=height(x,z);h=floors*2.8
        east=z+w*.5
        edge=district.piece(x,z)
        edge.frame((x,y,east))
        # Narrow blue bands and panels below the upper storey number.
        # The ends face Gujeuk, so the plaster continues behind the
        # alternating glass bays around each corner, in both directions.
        edge.box(accent,-.48,h*.412,.047,5.372,.769*h,.088,59)
        edge.box('95b6c0',3.99,h*.43,.057,1.33,.829*h,.115,59)
        edge.box('babebf',5.54,h*.466,.08,.364,.913*h,.16,59)
        edge.box('646967',0,1.166,.09,13.789,2.341,.186,59)
        edge.box('486875',-.48,5.622,.12,5.39,3.039,.066,59)
        for layer in range(3,floors-3,2):
            width=variety.uniform(2.33,4.67)
            edge.box('b9d0d1',1.5-width*.5,layer*2.8,.102,width,.639,.039,11)
        # The first slab beyond the corner is the one with the shop.
        # Keep the game block IDs distinct from the neighbouring district.
        number(edge,-.64,.887*h,.176,str(406-i),1.83,'333c45')
        edge.frame()
        near=district.piece(x,z,True)
        near.frame((x,y,east))
        for k in range(1,floors):
            near.box('999e9c',0,k*2.8,.175,13.8,.043,.067,11)
        for side in (-1,1):
            u=side*6.98
            near.rod('798887',(u+.17*side,.39,-1.7),(u+.17*side,h+.14,-1.7),.086,n=6)
            for k in range(1,floors,2):
                near.box('6a767b',u,k*2.8,-1.7,.54,.09,.231)
            # Concrete cheeks, window surrounds, drainage pans and air
            # conditioning units. These remain in the nearby sector only.
            bays=max(5,round(w/6.04))
            for b in range(bays):
                z0=-w*(b+.5)/bays
                near.box('cbd1cb',u,h*.5,z0+.433*w/bays,.68,h,.405,63)
                if (b+1)%3==0:continue
                for k in range(1,floors-1,2):
                    if variety.random()<.43:continue
                    v=k*2.8+.58
                    near.box('b6b6a9',u+.347*side,v,z0,.79,.721,1.12,63)
                    near.box('747c76',u+.749*side,v,z0,.027,.485,.83,16 if side<0 else 32)
                    near.box('9da599',u+.39*side,v-.382,z0,.835,.073,1.25)
        near.frame()
    # Repeat the measured row spacing farther up the rise. Preserve the
    # slanted forest edge rather than extending blocks to the south road.
    for x,z,w in [(-193,-289,74),(-177,-235,44),(-138,-289,53),(-122,-164,54),
                  (-117,-239,46),(-78,-292,58),(-79,-238,46),(-70,-166,51),
                  (-28,-291,53),(-33,-237,47),(8,-161,46),(31,-267,64)]:
        district.building(x,z,w,13,15,90)
    print('GUJEUK WEST rows',len(rows),'gables',len(rows),'closest',round(max(z+w/2 for x,z,w,_,_ in rows),2))

def neighbours(s,height):
    # Reprojected relative to the red outline. These are generalized
    # shop roofs, shared school grounds and housing massing. Leave the
    # market lanes open for this era, before the later continuous roof.
    pick=random.Random(7881)
    for x,z,w,d,n,a in [(-291,-59,51,13,4,90),(-278,-42,21,12,3,90),
                         (304,-87,63,14,4,90),(323,-60,29,13,3,90),
                         (309,-201,47,13,3,0),(-181,383,57,17,4,0)]:
        s.building(x,z,w,d,n,a,True)
    for x in (-283,-303,-336,-357,-391,-412,-448,-470):
        for z in range(1,306,23):
            w=pick.uniform(10.4,15.7)
            d=pick.uniform(9.4,13.4)
            s.building(x+pick.uniform(-.98,.98),z+pick.uniform(-1.51,1.51),
                       w,d,pick.choice((2,2,3,3,4)),90)
    residential_front(s,height)
    # Beyond the southern shops, open views towards the cross roads.
    for z in (32,93,147,230):
        s.building(319,z,45,14,11 if z<140 else 14,90)
