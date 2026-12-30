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
    # The surrounding district is appended after the playable architecture.

def garage():
    floor=part('basement');wall=part('basement walls');ceiling=part('ceiling');decks=part('ramps')
    for x in range(-38,34,2):
        for z in range(90,180,2):
            if not on_slope(x+1,z+1):floor.surface('898778',x,z,x+2,z+2,park_at)
            if not opening(x+1,z+1):ceiling.surface('afaca4',x,z,x+2,z+2,grade_at,-.21,True)
    for key,kind in [('basement','DeckFloor'),('ceiling','Soffit'),('ramps','Ramp')]:
        place(key,bank='indoorStone',style=105,kind=kind)
    place('basement walls',style=105,kind='DeckWall')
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
            if any(inside(x,z,(x1-1,x2+1,z1-1,z2+1)) for x1,x2,z1,z2 in RAMPS):continue
            column(x,z,.73,.72,pillar=True)
    for i,(left,right,lo,hi) in enumerate(RAMPS):
        stairsOnly=i>=2
        entry=hi if i%2==0 else lo
        stepDir=-1 if entry==hi else 1
        n=hi-lo
        for j in range(n):
            a=entry+stepDir*j
            z=a+.5*stepDir
            for x in [left,right]:
                column(x,z,.21,1.005,3.94)
                if not OPENINGS[i][2]<z<OPENINGS[i][3]:continue
                wall.box('b4b3a8',x,grade_at(x,z)+.26,z,.255,.59,1.008)
                solid((x,grade_at(x,z)+.26,z),(.255,.59,1.008))
        # Leave a clear exit where each ramp and stair reaches the lower floor.
        x=(left+right)*.5
        column(x,entry,(right-left),.16,3.823)
        lip=OPENINGS[i][2 if stepDir<0 else 3]
        # Keep both sides of the covered portal solid up to street level.
        # A parapet and concrete slab fascia prevent seeing the undercroft.
        for ax in range(left,right):
            y=grade_at(ax+.5,lip)
            wall.box('a0998e',ax+.5,y-.106,lip,1.001,.224,.107)
            wall.box('c2b7a2',ax+.5,y+.379,lip,1.001,.812,.197)
            wall.box('777873',ax+.5,y+.792,lip,1.001,.056,.273)
            if (ax-left)%2==0:
                wall.box('bf9c45',ax+.5,y+.561,lip-stepDir*.101,.353,.093,.01)
        solid((x,grade_at(x,lip)+.299,lip),(right-left,.996,.207),'outdoorStone',kind='Parapet')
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
    from block_shops import mall
    from block_storeys import street_addresses,shop_address
    towers()
    for x,z,k,w,d,yaw in [(51,17,'south',22,12,180),(-195,97,'west',22,12,180)]:
        h=max(grade_at(x+a,z+b) for a in (-11,-6,0,6,11) for b in (-6,-2,3,6))+.081
        body=Painted(k);place(k,(x,h,z),yaw,style=95,kind="Arcade")
        def box(c,i,j,k,s,t,u):
            body.box(c,i,j,k,s,t,u)
            solid(tr((i,j,k),(x,h,z),yaw),(s,t,u),'indoorStone',yaw,kind='Shop')
        for side in [-1,1]:
            box((9,'a46b55'),side*(w/2-.14),3.25,0,.28,7.1,d)
        box((9,'a46b55'),0,6.66,0,w,.27,d)
        box('bcb5aa',2,3.2,0,w-4,.26,d-.25)
        box('bcb5aa',-9,3.2,-4.6,4,.26,2.8)
        for j in range(18):
            p=(-9,(j+1)*.185-.14,3.76-j*.392)
            body.box((7,'bcb6ab'),*p,3.53,.28,.394)
            body.box((6,'686862'),p[0],p[1]+.1412,p[2]+.134,3.5,.006,.059,1)
            stairs.extend(xyz(*tr((-9,(j+1)*.185,3.76-j*.392),(x,h,z),yaw)))
        mall(body,(x,h,z),yaw,k,h)
        commons(body,x,z,k,yaw,h)
        shop_address(801 if k=="south" else 802,x,z,yaw,h)
        # continuous tread collision; no false vertical wall on the first step.
        solid(tr((-9,1.56,.42),(x,h,z),yaw),(3.54,.18,7.95),
              'indoorStone',yaw,kind="StairRun",tilt=25.252)
    from block_green import civic
    civic()
    from block_reading import reading_room
    reading_room()
    from block_south import frontage
    frontage()
    from block_transit import mount
    mount()
    from block_perimeter import street
    street()
    street_addresses()

def court():
    yard_pass(play_cast)
    yard_pass()
    yard_pass(personal)
    yard_pass(park_benches)
    from block_green import court as mark_courts
    mark_courts()

def pilot():
    for lane0 in ROADS:
        a,b,c,d=lane0
        if b-a>d-c:lane.append(dict(a=[a,(c+d)*.5],b=[b,(c+d)*.5],width=d-c))
        elif (a,b)==RAMPS[0][:2] and c<RAMPS[0][2]<d:
            lane.append(dict(a=[(a+b)*.5,c],b=[(a+b)*.5,OPENINGS[0][2]-.67],width=b-a))
            lane.append(dict(a=[(a+b)*.5,RAMPS[0][3]],b=[(a+b)*.5,d],width=b-a))
        else:lane.append(dict(a=[(a+b)*.5,c],b=[(a+b)*.5,d],width=b-a))
    for i,(a,b,c,d) in enumerate(RAMPS[:2]):
        lane.append(dict(a=[(a+b)*.5,d if i==0 else c],b=[(a+b)*.5,c if i==0 else d],
                         width=b-a-.34,slope=True))
    court()
    from block_walk import avenues
    avenues()
    from block_avenue import roadside
    roadside()
    # The painted stalls are populated from block_motorpool.py after
    # architecture, street solids, planting and access reservations are known.
if __name__=='__main__':
    ground();garage();architecture()
    decorate();pilot()
    from block_rim import district
    district()
    from block_fracture import fracture, glass
    fracture();glass()
    export()
