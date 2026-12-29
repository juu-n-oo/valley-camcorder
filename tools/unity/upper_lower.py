"""Playable twin estate shells, underground decks and common stairs."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import *
from block_shell import towers,Painted
from block_finish import *
from block_paving import street,PARK_ROW
from block_play import *
def ground():
    street()
    # Neighbouring blocks are scenery only. Continue both the street and the
    # profile outside the playable area before the tape turns the player back.
    p=part('outer belt')
    for x in range(-550,450,10):
        for z in range(-352,648,10):
            if -250<x+5<150 and -52<z+5<348:continue
            def backdrop(x,z):
                d=min(1,max(0,-250-x,x-150,-52-z,z-348)/90)
                return grade(x,z)-.15+d*(.5+max(0,z-369)*.19)*(.74+.21*cos(.035*x)+.12*sin(.06*z))
            p.surface('788362' if z>330 else '827f73',x,z,x+10,z+10,backdrop)
    place('outer belt',style=93)
    for i,(x,z) in enumerate([(x,z) for x in range(-414,358,79) for z in range(-176,547,69)
                     if not (-242<x<167 and -65<z<350) and z<500]):
        h=random.choice([8,10,13,14,16])*2.8
        w=random.choice([32,51,58])
        p.box(random.choice(['c9c6b8','bcbdb9','b9bec2']),x+random.uniform(-7,7),
            grade(x,z)+h*.5-3,z,w,h+5,14)
        p.box('a3a5a0',x-3,grade(x,z)+h-.15,z,8,4.7,9)

def garage():
    floor=part('basement');wall=part('basement walls');ceiling=part('ceiling');decks=part('ramps')
    for x in range(-38,34,2):
        for z in range(90,180,2):
            floor.surface('898778',x,z,x+2,z+2,park_at)
            if not opening(x+1,z+1):ceiling.surface('afaca4',x,z,x+2,z+2,grade_at,-.21,True)
    for key in ('basement','ceiling','ramps'):place(key,bank='indoorStone',style=93)
    place('basement walls',style=93)
    def column(x,z,w,d,h=3.78,offset=0,pillar=False):
        y=park_at(x,z)+offset
        wall.box('bcb9ac',x,y+h*.5,z,w,h,d)
        if pillar:wall.box('e2a841',x,y+.89,z,w+.012,1.21,d+.012)
        solid((x,y+h*.5,z),(w,h,d),'indoorStone')
    for z in [90,180]:
        for x in range(-34,34,8):column(min(x,30),z,8,.26)
    for x in [-38,34]:
        for z in range(95,180,10):column(x,z,.24,10)
    for x in range(-33,33,10):
        for z in range(94,176,8):
            if any(inside(x,z,(x1-1,x2+1,z1-1,z2+1)) for x1,x2,z1,z2 in OPENINGS):continue
            column(x,z,.73,.72,pillar=True)
    for i,(left,right,lo,hi) in enumerate(OPENINGS):
        stairsOnly=i>=2
        entry=hi if i%2==0 else lo
        stepDir=-1 if entry==hi else 1
        n=hi-lo
        for j in range(n):
            a=entry+stepDir*j
            z=a+.5*stepDir
            for x in [left,right]:
                column(x,z,.21,1.005,3.94)
                wall.box('b4b3a8',x,grade_at(x,z)+.26,z,.255,.59,1.008)
                solid((x,grade_at(x,z)+.26,z),(.255,.59,1.008))
        # Leave a clear exit where each ramp and stair reaches the lower floor.
        x=(left+right)*.5
        column(x,entry,(right-left),.16,3.86)
        for x in range(left,right,2):
            for j in range(n):
                z=lo+j
                def ramp(a,b):
                    return grade_at(a,b)-min(1,max(0,(b-entry)*stepDir/n))*3.84
                decks.surface('66635b',x,z,x+2,z+1,ramp,.008)
        if stairsOnly:
            xt=(left+right)*.5
            # The visual nosing sits above the continuous collision ramp.
            # The shared floor graph expects 18 ascending samples per flight.
            for j in reversed(range(18)):
                z=entry+(j+.5)*stepDir*n/18
                stairs.extend(xyz(xt,ramp(xt,z)+.03,z))
            for j in range(25):
                z=entry+(j+.5)*stepDir*n/25
                y=grade_at(xt,z)-3.84*(j+.25)/25
                wall.box('bab5a8',xt,y-.099,z,right-left-.19,.21,n/25+.01)
                wall.box('605d56',xt,y+.008,z+stepDir*(n/50-.059),right-left-.24,.009,.045,1)
            for side in (-1,1):
                x=xt+side*1.76
                wall.rod('76746b',(x,grade_at(x,entry)+.97,entry),(x,park_at(x,entry+stepDir*n)+.97,entry+stepDir*n),.046)

def architecture():
    towers()
    for x,z,k,w,d,yaw in [(51,17,'south',22,12,180),(-162,113,'west',22,12,180)]:
        body=Painted(k);place(k,(x,grade_at(x,z),z),yaw,style=95,kind="Arcade")
        def box(c,i,j,k,s,t,u):
            body.box(c,i,j,k,s,t,u)
            solid(tr((i,j,k),(x,grade_at(x,z),z),yaw),(s,t,u),'indoorStone',yaw)
        for side in [-1,1]:
            box((9,'a46b55'),side*(w/2-.14),3.25,0,.28,7.1,d)
            box((9,'a46b55'),side*6.33,3.25,d*.5,9.3,7.1,.24)
            box((9,'a46b55'),side*6.33,3.25,-d*.5,9.3,7.1,.24)
        box((9,'a46b55'),0,6.66,0,w,.27,d)
        box('bcb5aa',2,3.2,0,w-4,.26,d-.25)
        box('bcb5aa',-9,3.2,-4.6,4,.26,2.8)
        for j in range(18):
            p=(-9,(j+1)*.185-.14,3.76-j*.392)
            body.box((7,'bcb6ab'),*p,3.53,.28,.394)
            body.box((6,'686862'),p[0],p[1]+.1412,p[2]+.134,3.5,.006,.059,1)
            stairs.extend(xyz(*tr((-9,(j+1)*.185,3.76-j*.392),(x,grade_at(x,z),z),yaw)))
        commons(body,x,z,k,yaw)
        # continuous tread collision; no false vertical wall on the first step.
        solid(tr((-9,1.56,.42),(x,grade_at(x,z),z),yaw),(3.54,.18,7.95),
              'indoorStone',yaw,tilt=25.252)
def court():
    yard_pass(play_cast)
    yard_pass()
    yard_pass(personal)

def pilot():
    for lane0 in ROADS:
        a,b,c,d=lane0
        if b-a>d-c:lane.append(dict(a=[a,(c+d)*.5],b=[b,(c+d)*.5],width=d-c))
        else:lane.append(dict(a=[(a+b)*.5,c],b=[(a+b)*.5,d],width=b-a))
    court()
    # The painted stalls are populated from block_motorpool.py after
    # architecture, street solids, planting and access reservations are known.
if __name__=='__main__':
    ground();garage();architecture()
    decorate();pilot()
    export()
