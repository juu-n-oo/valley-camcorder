"""Summer 2004, game-space interpretation of the two housing estates.
Local +Z points towards the noise barrier. No GPS, addresses, private numbers
or floor plans. The alignment table and status are in UPPER_LOWER_BLOCK.md.
"""
import math
from math import sin,cos,sqrt
ORIGIN=(1500,0,300)
DOMAIN=(-228,222,-33,301)
# The long axis of the red outline runs along game +X. +Z is the
# arterial / acoustic wall side. In the rectified aerial (3 pixels/m)
# local x ~= v/3-226, z ~= u/3-26. Minor setbacks keep circulation and
# the four existing underground entrances clear. IDs stay stable.
# x z width depth metres, storeys, facade yaw, archetype, reference seconds.
HOUSES=[
    (  27,146,62,14,15, 90,"salmon",133),    # 301 / J
    ( -42,154,66,14,15,270,"salmon",1971),
    (  79, 33,74,14,15,270,"salmon",262),    # 303 / K
    ( -42, 76,62,14,15,270,"salmon",174),
    ( -42,237,64,14,15,270,"salmon",193),
    (  27, 73,68,14,15, 90,"salmon",1034),
    (  27,233,72,14,14, 90,"salmon",2097),
    (  79,118,74,14,15,270,"salmon",510),
    (  79,222,94,14,15,270,"salmon",741),
    ( 136, 33,74,14,15,270,"salmon",470),
    ( 136,130,88,14,15,270,"salmon",422),
    ( 136,232,74,14,14,270,"salmon",1090),
    (-149, 23,56,13,15, 90,"gallery",2467),
    (-102, 27,58,13,15,270,"gallery",2606),  # covered through-walk
    (-195, 28,66,13,15, 90,"gallery",3222),
    (-195,162,66,13,15, 90,"gallery",3481),
    (-157, 89,44,13,15, 90,"gallery",3130),  # 317 / H
    (-102,162,52,13,15,270,"gallery",2794),  # 318 / I
    (-149,158,58,13,15, 90,"gallery",3050),
    (-102, 92,44,13,15,270,"gallery",2964),
    ( 193, 44,96,14,15,270,"salmon",2902),
    ( 193,140,72,14,15,270,"salmon",2097),
    ( 193,232,74,14,15,270,"salmon",422)]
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
 ('A','ARCADE','벽돌 상가',-173,94,12,8,2.1,11,0,'B C D',3397),
 ('B','UPPER LOT','윗길 주차장',-126,177,12,9,2.3,15,0,'A D E',3010),
 ('C','CROSSING','남문 건널목',-63,22,13,8,1.7,11,1,'A D F',2376),
 ('D','COURT','마당 계단',-64,122,12,11,2.2,1,1,'A B C E F G',948),
 ('E','CEDARS','북쪽 숲길',-60,226,12,8,2,11,1,'B D G',715),
 ('F','SLIDE','솔밭 놀이터',54,68,12,11,2,7,2,'C D G',318),
 ('G','GREEN ROOF','초록 차양',54,181,11,7,1.8,11,2,'D E F',176),
 ('SW HQ','UPPER BLOCK','윗동네',-171,24,13,14,2.4,15,0,'A C',3490),
 ('NE HQ','LOWER BLOCK','아랫동네',165,243,15,13,2.4,15,2,'E G',587)]
# Streets inside courtyards follow the rows. Stagger the spine where
# the satellite image changes from three short to three broad wings.
# A common list drives asphalt, edge strips, route cost and wheel stops.
ROADS=[
 (-228,222,-22,-6),(-224,218,272,280),(-224,-212,-18,280),(210,222,-18,278),
 (-178,-170,-18,206),(-130,-122,-18,269),(-86,-78,-18,278),
 (-216,-173,74,82),(-174,-82,58,66),(-174,-62,116,124),
 (-215,-62,198,206),(-123,-82,262,269),
 (-68,-60,-18,278),(-82,-42,18,26),(-50,-42,22,34),(-82,-60,180,188),(-82,-60,222,230),
 (-64,48,27,35),(-10,51,108,114),(-64,52,189,195),
 (-10,-2,-18,276),(-30,-22,30,100),(0,8,164,276),(0,8,0,144),
 (43,51,27,276),(62,70,-18,276),(47,66,40,48),(47,66,106,114),
 (47,66,148,156),(47,66,216,224),
 (104,112,-18,276),(161,169,-18,276),
 (67,163,73,79),(66,110,160,168),(106,214,182,190),
 (162,214,94,102)]
# Surface above the car park must be continuous except the actual portals.
# Keep the public approaches and east-west aisles intact. The last 6m of
# each 1:6.25 slope passes under a reinforced deck instead of cutting a
# four-metre drop across a surface junction. Holes align to the 2m grid.
OPENINGS=[(0,8,146,164),(-30,-22,100,118),(12,16,156,166),(-14,-10,106,116)]
RAMPS=[(0,8,140,164),(-30,-22,100,124),*OPENINGS[2:]]
def on_slope(x,z):
    return any(a<x<b and c<z<d for a,b,c,d in RAMPS)
GARAGE=(-37,34,90,179)
GAME_LINKS=[(-86,22,-44,22),(-86,120,-60,120),(-86,184,-60,184),(-86,226,-60,226),(-64,192,48,192),(67,76,163,76),(106,186,214,186)]
STOPS=[
    (131,39.2,146,270,'DOOR','A'),(176,3,173,174,'CANOPY','A'),
    (228,3.84,177.4,7,'AISLE','A'),(288,9.63,141.08,178,'SORTING','A'),
    (473,107.46,116.04,358,'FIRE ROAD','A'),(578,121.21,244.81,0,'SECOND PLAY','A'),
    (654,28,290.7,286,'BARRIER','A'),(792,-63.88,172.86,180,'SLOPE','A'),
    (945,-53.26,144.7,8,'WALK','A'),(1299,10.4,166,178,'PARK','A'),
    (1370,21.85,125.7,179,'GARAGE','A'),(1741,-18.25,133,4,'COLUMN','A'),
    (2150,51,5,358,'SHOPS','A'),(2298,15,-11,270,'MAIN ROAD','A'),
    (2415,-126,24,354,'SOUTH GATE','A'),(2581,-106.86,18.79,0,'GALLERY','A'),
    (2825,-64,182,1,'HILL','A'),(2930,-66,239,187,'HIGH ROAD','A'),
    (3030,-159.42,266.6,89,'FENCE','A'),(3270,-118.97,56.16,102,'SHELTER','A'),
    (3388,-189,81,340,'PICNIC','A'),(3488,-143.39,94.22,209,'LOBBY RAMP','A'),
    (3727,-174,83.61,4,'BRICK','A'),(3925,-209.21,131.87,3,'AVENUE','B'),
    (4165,43.39,300.02,92,'WALL','B'),(0,-64,124,270,'PASS','C')]

def fade(a,b,v):
    u=max(0,min(1,(v-a)/(b-a)))
    return u*u*(3-2*u)

def bay_service(x,z):
    return not any(inside(x,z,(x1-2.7,x2+3.3,z1-2,z2+1)) for x1,x2,z1,z2 in RAMPS)

def walk_bend(x):
    return 290.23+1.419*sin(x*.085)+.579*sin(x*.187)
def green_bend(z):
    return -53.28+.735*sin((z-144.5)*.321)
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

def rough_grade(x,z):
    return grade(x,z)+.024*sin(x*.51+z*.16)+.012*cos(x*.79-z*.66)

def grade_at(x,z):
    g=rough_grade(x,z)
    if -78<x<-66 and 160<z<180:
        # The sloping aisle passes two short level service pads. Feather
        # just the apron, without raising the road centre or the next row.
        w=fade(-78,-74,x)*fade(-66,-68,x)*fade(160,164,z)*fade(180,176,z)
        b=fade(168,172,z)
        shelf=rough_grade(-70,166)*(1-b)+rough_grade(-70,174)*b
        g+=(shelf-g)*w
    return g

def park_at(x,z):return grade_at(x,z)-3.84

def rect(h,margin=0):
    x,z,w,d,_,yaw=h[:6]
    if yaw%180:d,w=w,d
    return (x-w*.5-margin,x+w*.5+margin,z-d*.5-margin,z+d*.5+margin)

def inside(x,z,r):
    return r[0]<=x<=r[1] and r[2]<=z<=r[3]

# Keep the porch-to-aisle strip uninterrupted. All stair towers face
# east or west. Reserve the same walk for road paint, tyres and yard props.
DOOR_WALKS=[]
for _x,_z,_,_d,_,_yaw,*_tail in HOUSES:
    assert _yaw in (90,270)
    _front=_x+(_d*.5+3.84)*(1 if _yaw==90 else -1)
    DOOR_WALKS.append((_front-4.1,_front+4.1,_z-1.72,_z+1.72))
DOOR_WALKS.append((-55.92,-53.42,-5.77,15.68))  # covered library walk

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
                escortPath=[v(*p) for p in [(-171,24),(-174,62),(-126,62),(-126,120),(-64,120),
                 (-64,192),(47,192),(47,108),(66,108),(66,76),(108,76),(108,186),(165,186),(165,243)]])
