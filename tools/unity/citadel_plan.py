"""Gyejoksanseong. Local metres, X east / Z north, wall clockwise.
This is a game interpretation of the extant site. The field is not an
archaeological reconstruction. See docs/GYEJOKSANSEONG_209.md.
"""
from math import sin, cos, atan2, pi, hypot
import json

OFFSET=(3100,0,2300)
DATUM=369.
BOUNDS=(-112,134,-190,280)
# Most of the inside is packed earth against one tall external face.
# East wall and the two shoulders of the southern entrance are exposed.
WALL=[(11,260.92),(34,236),(59,213),(68,192),(83,158),(95,136),(97,113),
      (88,96),(86,74),(97,48),(95,21),(92,-12),(85,-49),(90,-66),(86,-71),(94,-92),
      (99,-113),(92,-134),(80,-147),(62,-156),(48,-158),(34,-157),
      (28.7,-152.44),(23.86,-157.972),(14.32,-156.064),(4,-159),(-3,-154),(-3,-141),(0,-127),(-8,-108),
      (-8,-82),(-15,-62),(-29,-42),(-39,-12),(-44,12),(-57,23),(-62,52),
      (-60,66),(-53,71),(-52,93),(-61,118),(-71,143),(-80,186),(-63,204),
      (-33,214),(-10,234),(0,249)]
# The southern return is splayed to keep the doorway square to the trail.
# Width is the entire opening, measured along the face. Use the same
# outward vector for the grade, vehicle passage and clearance checks.
APRON={'South':(-.196,-.981),'West':(-.646,-.763),'East':(.921,.392)}
GATES=[('South',19,-157,5.35),('West',-47,15,4.35),('East',94,55,4.75)]
# Use the same letter order as the other theatres so the battle rules
# (supply links, sector advances and the escort route) stay unmodified.
POSTS=[
    ('A','Beacon terrace',19,-75,0,9,'B C D'),
    ('B','South orchard',65,-46,0,8,'A D E'),
    ('C','West gate',-31,10,1,8,'A D F'),
    ('D','Ridge crossing',12,45,1,10,'A B C E F G'),
    ('E','East gate',75,57,1,8,'B D G'),
    ('F','Western heights',-35,112,2,9,'C D G'),
    ('G','Cistern walk',44,110,2,9,'D E F'),
    ('SW HQ','South gate',33,-122,0,12,'A B'),
    ('NE HQ','North rampart',-20,181,2,12,'F G')]
# Slightly widened on connected vehicle lanes. Each point provided here
# is used for both surface wear and clearance checks around props.
CREST=[(19,-157),(15,-145),(22,-132),(33,-122),(22,-95),(19,-75),(8,-52),
       (-5,-33),(-15,-12),(-31,10),(-33,30),(-23,52),(-23,78),(-35,112),
       (-48,143),(-49,161),(-38,173),(-20,181),(-7,204),(6,227),(10,250)]
LOW=[(33,-122),(48,-119),(57,-112),(62,-89),(66,-72),(65,-46),(67,-24),(75,1),
     (75,28),(75,57),(72,69),(62,80),(48,93),(44,110),(50,137),
     (43,153),(33,170),(22,181),(7,188),(-8,186),(-20,181)]
CENTRE=[(19,-75),(16,-45),(14,-15),(7,17),(12,45),(11,78),(12,104),
        (6,125),(-14,151),(-20,181)]
CROSSINGS=[
    [(22,-95),(39,-83),(55,-59),(65,-46)],
    [(-5,-33),(15,-25),(29,-12),(56,-26),(65,-46)],
    [(-47,15),(-42,19),(-31,10),(-15,30),(12,45),(34,56),(52,56),(75,57),(94,55)],
    [(-35,112),(-22,98),(-5,102),(12,104),(23,105),(33,113),(44,110)],
    [(-35,112),(-32,145),(-14,151),(4,158),(21,161),(33,170)]]
ESCORT=[(33,-122),(22,-95),(19,-75),(8,-52),(-5,-33),(-15,-12),
        (-31,10),(-15,30),(12,45),(11,78),(12,104),(6,125),(-14,151),(-20,181)]
# Foot paths above the east wall, near the stone basin and around the
# remains of the round beacon. Narrower than the approaches for armour.
PATHS=[(CREST,2.52),(LOW,2.32),(CENTRE,2.28)]+[(p,1.88) for p in CROSSINGS]+[
    ([(11,244),(24,229),(46,211),(57,190),(68,163),(82,137),(83,124),
      (77,122),(60,118),(55,111),(56,94),(62,80)],1.28),
    ([(-67,183),(-48,181),(-31,198),(-7,204)],1.18),
    ([(6,-142),(10,-117),(8,-99),(2,-73),(-11,-55),(-26,-32),(-31,10)],1.02),
    ([(33,-122),(43,-136),(57,-141),(72,-134),(77,-114),(62,-89)],1.34),
    ([(-31,10),(-37,42),(-44,71),(-35,112)],1.2),
    ([(44,110),(54,118),(70,128),(76,145),(68,163)],1.08),
    ([(15,-45),(28,-57),(40,-64),(52,-55)],1.06),
    ([(12,45),(15,65),(26,83),(43,87),(48,93)],1.34),
 ([(19,-157),(17,-166),(15,-175),(11,-178),(7,-178)],1.56),
 ([(-47,15),(-53,8),(-59,1),(-66,-1),(-72,0)],1.39),
 ([(94,55),(103,59),(111,62),(115,68),(116,74)],1.41)]
# Broken lines of foundation courses, with individual dressed corner
# blocks and column footings. Heights are relative to the local grade.
# The nine pads respect counts by side. Coordinates are design estimates.
PADS=[(-52,193,16.4,6.7,-20,'N'),(17,212,13.8,7.6,29,'N'),
      (-60,158,11.7,5.4,-94,'W'),(-40,66,12.2,5.75,99,'W'),
      (-25,-22,11,6.35,71,'W'),
      (74,151,13,5.5,113,'E'),(84,11,10.3,5,91,'E'),
      (48,-146,12,5.4,0,'S'),(70,-115,10,6.3,20,'S')]
BASIN=(75,100,12,28,-9)
BEACON=(41,-101,6.7)
WELLS=[(53,74),(21,133),(-71,7),(107,87)]
# A few particular crowns visible from above. More grow down the hillside.
GROVES=[(-55,160),(-40,178),(-23,186),(-8,201),(4,207),(19,213),(33,193),
        (-34,148),(-4,150),(19,146),(36,162),(22,129),(48,147),
        (-41,87),(-33,65),(-19,114),(-8,127),(8,113),(28,117),(44,120),
        (-18,54),(-2,62),(10,71),(16,91),(23,68),(39,46),(23,42),
        (-11,18),(4,13),(24,15),(57,-9),(52,-27),(62,-29),
        (1,-23),(18,-55),(33,-65),(40,-77),(52,-88),(14,-80),
        (6,-95),(9,-109),(23,-128)]
# The scan extends over all four rectangle corners, well below the wall.
# Markers in non-playable scenery are never used as reinforcement sites.
def posts():
    def pix(x,z):return dict(x=x-BOUNDS[0],y=BOUNDS[3]-z)
    items=[]
    for key,name,x,z,zone,radius,links in POSTS:
        bay=key in ('A','F') or key.endswith(' HQ')
        items.append(dict(id=key,pixel=pix(x,z),available=True,sector=zone,
            height=4.9 if key in ('D','G','E') else 4.25,radius=radius,
            radiusEast=radius,radiusSouth=radius+1,value=1,links=links.split(),
            noParking=not bay,bikeLimit=0,vehicleLimit=1 if bay else 0))
    return dict(metresPerPixel=1,countdown=5,northWest=pix(BOUNDS[0],BOUNDS[3]),
        southEast=pix(BOUNDS[1],BOUNDS[2]),points=items,
        anchors=[dict(landmark='ridgeWest',pixel=pix(-100,0)),
                 dict(landmark='ridgeEast',pixel=pix(100,0))],
        escortPath=[pix(x,z) for x,z in ESCORT])

def save(obj,dest):
    dest.write_text(json.dumps(obj,ensure_ascii=False,separators=(',',':'))+'\n',encoding='utf8')
