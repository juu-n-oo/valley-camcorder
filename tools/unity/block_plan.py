"""Summer 2004, game-space interpretation of the two housing estates.
Local +Z points towards the noise barrier. No GPS, addresses, private numbers
or floor plans. The alignment table and status are in UPPER_LOWER_BLOCK.md.
"""
import math
from math import sin,cos,sqrt
ORIGIN=(1500,0,300)
DOMAIN=(-222,132,-33,301)
# E / west address on the drawing is symbolic. Rotations increase from +Z to +X.
# x z width depth metres, storeys, facade yaw, archetype, reference seconds.
HOUSES=[
    (  51,185,58,14,15,180,"salmon",133),
    (  56,135,62,14,15,180,"salmon",1971),
    (  65, 86,44,14,13,180,"salmon",262),
    ( -22,200,43,14,15,180,"salmon",174),
    ( -20,153,35,14,14,180,"salmon",193),
    ( -18, 64,34,14,15,180,"salmon",1034),
    (  54, 40,52,14,14,180,"salmon",2097),
    (  40,227,64,14,15,180,"salmon",510),
    ( -19,242,37,14,13,180,"salmon",741),
    ( 111,169,66,14,12,270,"salmon",470),
    ( 111, 73,60,14,12,270,"salmon",422),
    ( -26, 15,30,14,13,180,"salmon",1090),
    (-128, 63,56,13,14, 90,"gallery",2467),
    ( -82, 60,49,13,15,270,"gallery",2606),
    (-157, 59,48,13,15, 90,"gallery",3222),
    (-201, 79,56,13,13, 90,"gallery",3481),
    (-129,139,45,13,15, 90,"gallery",3130),
    ( -82,146,52,13,14,270,"gallery",2794),
    (-171,150,51,13,15, 90,"gallery",3050),
    (-137,214,62,14,15,  0,"gallery",2964),
    (-112,257,47,14,13,180,"gallery",2902)]
GALLERY_WING=13
def gallery_level():
    # A shared datum for the covered walk and its first-person bookmark.
    x,z,w,d,_,yaw,*_=HOUSES[GALLERY_WING]
    assert yaw==270
    reach=2.5*(w-.78)/round(w/4.49)
    return max(grade_at(x-v,z+u) for v in (-d*.5,0,d*.5) for u in (-reach,0,reach))+.11

# Approximate outlets: 1 foot, 2 cycle, 4 armoured house, 8 scout. HQ labels
# are stable game protocol IDs. Nicknames do not identify a private block.
SITES=[
# id short desc x z ew ns headroom allowed sector linked reference
 ('A','ARCADE','벽돌 상가',-166,98,12,8,2.1,11,0,'B C D',3397),
 ('B','UPPER LOT','윗길 주차장',-116,184,13,10,2.3,15,0,'A D E',3010),
 ('C','CROSSING','남문 건널목',-61,22,13,8,1.7,11,1,'A D F',2376),
 ('D','COURT','마당 계단',-54,122,12,11,2.2,1,1,'A B C E F G',948),
 ('E','CEDARS','북쪽 숲길',-47,226,13,8,2,11,1,'B D G',715),
 ('F','SLIDE','솔밭 놀이터',26,68,12,11,2,7,2,'C D G',318),
 ('G','GREEN ROOF','초록 차양',1,182,11,7,1.8,11,2,'D E F',176),
 ('SW HQ','UPPER BLOCK','윗동네',-178,24,16,13,2.4,15,0,'A C',3490),
 ('NE HQ','LOWER BLOCK','아랫동네',105,243,15,13,2.4,15,2,'E G',587)]
# x0,x1,z0,z1 of road surfaces. Overlaps are junctions, not separate polygons.
ROADS=[
 (-218,130,-21,-7),(-200,109,272,280),(-211,-201,-18,280),
 (-191,-183,-17,121),(-181,-173,18,125),(-195,-51,17,25),
 (-153,-80,94,105),(-187,-33,104,112),(-190,-149,86,102),
 (-147,-139,19,110),(-116,-108,-11,110),(-101,-93,20,185),
 (-156,-148,102,198),(-114,-106,106,197),(-157,-52,181,190),
 (-68,-60,-14,268),(-94,-60,216,224),(-92,-54,239,247),
 (-55,-47,10,270),(-83,-14,224,232),
 (-54,97,259,266),(-51,99,210,219),(-55,103,165,173),
 (-44,99,120,128),(-49,99,90,98),(-46,101,49,57),
 (-46,32,26,34),(-67,108,9,17),(-42,-34,-16,58),
 (0,8,127,172),(1,9,172,215),(4,12,215,264),(7,15,14,94),
 (91,99,-10,264),(70,78,-16,34),(31,39,-15,55),
 (49,57,88,120),(71,79,214,264),(-50,-35,109,116),
 (-72,-43,20,28),(-65,-22,181,189),(-64,-12,93,100),
 (-60,13,135,143),(91,128,233,241),
 (121,129,-10,278),(-65,-13,255,262)]
# Surface above the car park must be continuous except the actual portals.
# Keep cross streets at 94,124,139 and 169 intact. The last 6m of
# each 1:6.25 slope passes under a reinforced deck instead of cutting a
# four-metre drop across a surface junction. Holes align to the 2m grid.
OPENINGS=[(0,8,146,164),(-30,-22,100,118),(12,16,156,166),(-14,-10,106,116)]
RAMPS=[(0,8,140,164),(-30,-22,100,124),*OPENINGS[2:]]
def on_slope(x,z):
    return any(a<x<b and c<z<d for a,b,c,d in RAMPS)
GARAGE=(-37,34,90,179)
GAME_LINKS=[(-67,23,-44,23),(-69,96,-41,96),(-73,184,-41,184),(-68,228,-41,228),(-68,258,-41,258)]
STOPS=[
    (131,20,161,4,'DOOR','A'),(176,3,173,174,'CANOPY','A'),
    (228,10.95,169.4,267,'PERGOLA','A'),(288,28,76,121,'PLAY','A'),
    (473,94,83,358,'FIRE ROAD','A'),(578,79,246,327,'SECOND PLAY','A'),
    (654,28,290.7,286,'BARRIER','A'),(792,-51,197,180,'SLOPE','A'),
    (945,-42.56,144.7,8,'WALK','A'),(1299,10.4,166,178,'PARK','A'),
    (1370,21.85,125.7,179,'GARAGE','A'),(1741,-18.25,133,4,'COLUMN','A'),
    (2150,51,11,358,'SHOPS','A'),(2298,15,-11,270,'MAIN ROAD','A'),
    (2415,-112,24,354,'SOUTH GATE','A'),(2581,-86.86,51.79,0,'GALLERY','A'),
    (2825,-64,182,1,'HILL','A'),(2930,-66,239,187,'HIGH ROAD','A'),
    (3030,-118,187,274,'FENCE','A'),(3270,-109.2,62,134,'SHELTER','A'),
    (3388,-156,98,340,'PICNIC','A'),(3488,-182.4,76.8,181,'BOUNDARY','A'),
    (3727,-111,108,264,'BRICK','A'),(3925,-208,132,0,'AVENUE','B'),
    (4165,13,275,89,'WALL','B'),(0,-57,124,270,'PASS','C')]

def fade(a,b,v):
    u=max(0,min(1,(v-a)/(b-a)))
    return u*u*(3-2*u)

def bay_service(x,z):
    return not any(inside(x,z,(x1-2.7,x2+3.3,z1-2,z2+1)) for x1,x2,z1,z2 in RAMPS)

def walk_bend(x):
    return 290.23+1.419*sin(x*.085)+.579*sin(x*.187)
def green_bend(z):
    return -42.58+.735*sin((z-144.5)*.321)
def grade(x,z):
    # The grade goes up the west parking lane and flattens into two terraces.
    west=fade(-31,-92,x)
    rise=fade(41,211,z)
    bench=fade(203,245,z)
    return 9.5+west*(.96+4.48*rise+1.17*bench)+fade(9,255,z)*1.7+.24*sin(.025*z)+.22*cos(.018*x)

def road(x,z,margin=0):
    return any(x0-margin<=x<=x1+margin and z0-margin<=z<=z1+margin for x0,x1,z0,z1 in ROADS)

def opening(x,z):
    return any(x0<x<x1 and z0<z<z1 for x0,x1,z0,z1 in OPENINGS)

def grade_at(x,z):
    return grade(x,z)+.024*sin(x*.51+z*.16)+.012*cos(x*.79-z*.66)

def park_at(x,z):return grade_at(x,z)-3.84

def rect(h,margin=0):
    x,z,w,d,_,yaw=h[:6]
    if yaw%180:d,w=w,d
    return (x-w*.5-margin,x+w*.5+margin,z-d*.5-margin,z+d*.5+margin)

def inside(x,z,r):
    return r[0]<=x<=r[1] and r[2]<=z<=r[3]

def protected(x,z,pad=0):
    return any(((x-a)/(ew+pad))**2+((z-b)/(ns+pad))**2<1 for _,_,_,a,b,ew,ns,*_ in SITES)
def strategic():
    def v(x,z):return dict(x=x-DOMAIN[0],y=DOMAIN[3]-z)
    points=[]
    for key,en,ko,x,z,w,d,y,vehicle,sector,links,film in SITES:
        points.append(dict(id=key,pixel=v(x,z),available=True,sector=sector,
                           height=y,radius=min(w,d),radiusEast=w,radiusSouth=d,value=1,links=links.split(),
                           noParking=vehicle==1,bikeLimit=2,vehicleLimit=1))
    return dict(metresPerPixel=1,countdown=5,northWest=v(DOMAIN[0],DOMAIN[3]),
                southEast=v(DOMAIN[1],DOMAIN[2]),
                anchors=[dict(landmark='gameWest',pixel=v(-110,0)),
                         dict(landmark='gameEast',pixel=v(94,0))],points=points,
                escortPath=[v(*p) for p in [(-177,24),(-176,96),(-178,108),(-112,108),(-111,97),
                 (-54,97),(-50,169),(5,170),(95,169),(95,244),(105,243)]])
