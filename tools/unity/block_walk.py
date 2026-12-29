"""Courtyard pavement and street furniture.
Local film 10:10-11:46, 13:02-13:32 and 15:47-16:19. Paths are placed
relative to the game blocks, not surveyed coordinates.
"""
from block_yard import *
from block_plan import walk_bend,green_bend
RAILING=(6,'b6b9ae')
CONCRETE=(0,'8a887e')
FIRE=(0,'d29a38')

def deckface(p,points,color,bias):
    v=[(x,game_y(x,z)+bias,z) for x,z in points]
    if (Vector(v[1])-Vector(v[0])).cross(Vector(v[2])-Vector(v[0])).y<0:v.reverse()
    p.face(v,color)

def margin(p,a,b,height,color):
    x,z=a;u,v=b
    base=game_y(x,z);other=game_y(u,v)
    p.face([(x,base-.037,z),(x,base+height,z),(u,other+height,v),(u,other-.037,v)],color)

def reserve(p,origin,yaw):
    # Painted work area plus the two observed longitudinal syllables.
    # Follow the road crown for each stroke rather than a floating plane.
    def q(x,z):
        u,_,v=tr((x,0,z),(origin[0],0,origin[1]),yaw)
        return u,v
    def band(l,r,a,b):
        deckface(p,[q(u,v) for u,v in [(l,a),(l,b),(r,b),(r,a)]],FIRE,.025)
    for j in range(-5,5):
        for side in (-1,1):band(1.727*side,1.829*side,j,j+1)
    for j in (-1,1):
        for k in range(-2,2):band(.86*k,.86*(k+1),4.893*j,5.007*j)
    class Paint:
        @staticmethod
        def face(pts,tone):
            deckface(p,[q(-x,z*1.34) for x,z,_ in pts],tone,.033)
    for j,letter in enumerate('소방'):
        sign_ko(Paint(),letter,FIRE,0,.945-1.805*j,0,1.472)
    for s in (-1,1):
        deckface(p,[q(s*x,t) for x,t in [(0,4.07),(.907,3.317),(.81,3.215),(0,3.87)]],FIRE,.028)

def avenues():
    r=random.Random(6019)
    for j,(x,z,turn) in enumerate([(-51,185,180),(-64,174,0),(95,135,0),(11,79,180)]):
        paint=Painted(f'fireBay{j}');reserve(paint,(x,z),turn)
        place(paint.name,style=95,limit=139,kind='Paint')
    # North walk. Continuous charcoal curb, granular margins and concrete
    # vibration joint at every panel. Acoustic baffles leave slit openings.
    for panel in range(9):
        start=-176+30*panel
        lane=Painted(f'Cinder{panel}');rail=Painted(f'Sound{panel}')
        for j in range(60):
            a=start+j*.5;b=a+.5
            def edge(u,w):return u,walk_bend(u)+w
            for l,h,tone,lift in [
                (-1.14,-1.013,'a4a194',.048),(-1.013,1.013,(16,'9a8c79'),.023),
                (1.013,1.14,'999487',.047)]:
                deckface(lane,[edge(a,l),edge(b,l),edge(b,h),edge(a,h)],tone,lift)
            for s in (-1,1):
                margin(lane,edge(a,s*1.14),edge(b,s*1.14),.045,CONCRETE)
                margin(lane,edge(b,s*1.14),edge(a,s*1.14),.045,CONCRETE)
                if r.random()<.19:
                    x,z=edge(a,s*1.23)
                    for k in range(r.randrange(2,7)):
                        u=x+r.uniform(-.19,.19);v=z+r.uniform(-.24,.24);w=r.uniform(.018,.061)
                        deckface(lane,[(u-w,v+.69*w),(u,v+w),(u+w,v),(u,v-w)],
                                 shade('907453',r.uniform(.65,1.14)),.038 if abs(v-walk_bend(u))<1.02 else .019)
        for j in range(10):
            x=start+j*3;z=297.44;y=game_y(x,z)
            y2=game_y(x+3,z)
            rail.box((6,'313e3e'),x,y+2.153,z,.13,4.61,.165)
            rail.box((6,'48524e'),x,y+.461,z,.248,.741,.35)
            rail.box((6,'7d7971'),x,y+4.477,z,.194,.063,.212)
            # Each sill tracks the grade, including at the western crest.
            def quad(h1,h2,off,color):
                v=[(x,y+h1,z+off),(x+3,y2+h1,z+off),(x+3,y2+h2,z+off),(x,y+h2,z+off)]
                rail.face(v,color);rail.face(v[::-1],color)
            for side in (-1,1):
                quad(-.19,.609,.09*side,CONCRETE)
                quad(.609,.69,.122*side,(6,'505953'))
            quad(.69,1.39,0,(11,'818a82'))
            for k in range(4):
                h=1.39+k*.745
                quad(h,h+.066,0,(6,'32433f'))
                if k in (0,2):
                    for a in range(6):quad(h+.066+a*.111,h+.142+a*.111,0,(6,'616e6c'))
            quad(4.362,4.45,0,(6,'32433f'))
            solid((x+1.5,(y+y2)*.5+2.109,z),(2.999,4.69,.236),'metal',kind='Shield')
        place(lane.name,style=95,kind='Walk',limit=138)
        place(rail.name,style=95,kind='Barrier')
    # Short worn green lane on the D approach, with steel return bends
    # and ankle curb. Avoid all stairs and vehicular openings.
    lane=Painted('LowerSwitch')
    for j in range(36):
        a=144.5+.5*j;b=a+.5
        def edge(z,s):return green_bend(z)+s,z
        for l,h,tone,lift in [(-1.228,-1.13,'aeaaa3',.058),(-1.13,-.91,'b45a48',.03),
                       (-.91,.91,(17,'598768'),.03),(.91,1.13,'b15845',.03),(1.13,1.228,'a29d95',.058)]:
            deckface(lane,[edge(a,l),edge(b,l),edge(b,h),edge(a,h)],tone,lift)
        for s in (-1,1):
            margin(lane,edge(a,s*1.211),edge(b,s*1.211),.058,CONCRETE)
            margin(lane,edge(b,s*1.211),edge(a,s*1.211),.058,CONCRETE)
    def pt(z,y):
        x=green_bend(z)+1.223
        return x,game_y(x,z)+y,z
    for j in range(13):
        t=144.5+j*1.5
        lane.rod(RAILING,pt(t,-.095),pt(t,.998),.029,n=9)
        lane.rod((6,'72746b'),pt(t,.031),pt(t,.111),.074,n=10)
        if j==12:break
        for k in range(3):
            u=t+k*.5
            for h in (.45,.964):
                lane.rod(RAILING,pt(u,h),pt(u+.5,h),.035 if h>.6 else .016,n=9,cap=False)
        p1,p2=Vector(pt(t,.5)),Vector(pt(t+1.5,.5))
        solid((p1+p2)*.5,(.103,1.003,(p2-p1).length),'metal',
              math.degrees(math.atan2(p2.x-p1.x,p2.z-p1.z)),kind='Guide')
    place(lane.name,style=95,kind='Walk',limit=162)
