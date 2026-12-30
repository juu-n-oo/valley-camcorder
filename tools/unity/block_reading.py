"""Low neighbourhood annex by the south crossing. Street recording 11:29–11:38.
The map supplies the green roof and the recording the apricot render, projecting
sign, round glazing in the stair bay, running-bond brick and red entrance canopy.
This is a game library. Upper rooms, undocumented rear and public passage are
an interpretation, not an actual institution or floor plan.
"""
from block_shell import *
from block_paving import game_y
from block_lettering import sign_ko

X,Z=-51.8,5.02
BEARING=180
FACE=8.28

def reading_room():
    # The pass follows the grade from the pavement into the internal court.
    # Do not snap the whole parcel level, plant it or roof over the driving lane.
    o=(X,game_y(X,Z),Z)
    base=Painted('Reading room')
    detail=Painted('Reading room trim')
    place(base.name,o,BEARING,style=95,kind='Annex')
    place(detail.name,o,BEARING,style=95,kind='Fittings',limit=129)
    def fixed(c,x,y,z,w,h,d,bank='outdoorStone'):
        base.box(c,x,y,z,w,h,d)
        solid(tr((x,y,z),o,BEARING),(w,h,d),bank,BEARING,kind='Annex')
    rust=(9,'935649')
    stone=(7,'a89f88')
    brick=(9,'936247')
    ivory=(7,'efcfb9')
    band=(11,'deb990')
    trim=(6,'e5decf')
    wood=(10,'94704e')
    # Two upper storeys with a set-back parapet and a moss-green waterproof roof.
    fixed(ivory,-.793,6.381,-.074,10.614,6.704,16.412)
    fixed(rust,5.347,4.904,0,1.666,10.674,16.56)
    fixed(brick,-2.432,1.31,-1.072,7.336,3.45,14.416)
    # Only the actual sill, lintel, back and jambs of the window cases are solid.
    for k in (-6.01,-3.625,-1.285,1.146):
        fixed(brick,k,1.398,7.119,.18,3.386,2.322)
    fixed(brick,-2.432,.194,7.167,7.336,1.171,2.226)
    fixed(brick,-2.432,2.906,7.167,7.336,.63,2.226)
    fixed(wood,-2.432,1.688,6.237,7.185,1.901,.202,'wood')
    base.box((7,'c5bdac'),-.793,3.104,7.464,10.627,.146,1.761)
    # Recessed shelves, books of uneven thickness and little return-date cards.
    r=random.Random(692)
    inks=['686851','bf553c','d5a951','496673','567457','8a7d6a','d3baa2']
    for n,xc in enumerate((-4.812,-2.457,-.069)):
        for i in range(5):
            h=.806+i*.364
            base.box(wood,xc,h,6.693,2.116,.036,.708)
            cursor=xc-.995
            while cursor<xc+.84:
                w=r.uniform(.052,.123)
                ht=r.uniform(.204,.316)
                edge=6.97+r.uniform(-.046,.031)
                detail.box((0,r.choice(inks)),cursor+.5*w,h+.018+.5*ht,edge-.144,w-.004,ht,.288,25)
                if r.random()<.43:
                    detail.plate((0,'e1d8ab'),cursor+.5*w,h+.099,edge+.002,w*.72,.032)
                cursor+=w
        for s in (-1,1):
            u=xc+s*1.071
            base.box(trim,u,1.689,8.275,.064,1.87,.121)
        base.box(trim,xc,2.216,8.269,2.143,.061,.107)
        base.box(trim,xc,1.675,8.272,.056,1.82,.121)
        base.box(stone,xc,.76,8.356,2.338,.094,.281)
        for s in (-1,1):
            at=tr((xc+s*.536,1.686,8.268),o,BEARING)
            place('CounterGlass',at,BEARING,style=106,kind='Pane',limit=152,scale=(1.016,1.759,1))
    # The covered, open-sided entrance runs all the way through the building.
    # Keep a >2.7 m clear lane from the main pavement to the back street.
    for k in range(6):
        z=k*2.73-6.84
        base.box(stone,2.875,3.036,z,3.28,.112,.241)
        for side in (1.242,4.509):
            base.box((6,'695648'),side,.313,z,.044,.845,2.741)
        if k%2==0:
            detail.box((6,'514c46'),2.877,2.94,z,1.267,.084,.265)
            for q in (-.062,.062):
                detail.rod((13,'e8dec2'),(2.232,2.89,z+q),(3.52,2.89,z+q),.029,n=7)
    for s in (-1,1):
        u=4.396
        z=4.925*s
        fixed(wood,u,1.3,z,.249,1.119,2.122,'wood')
        detail.box((6,'e4d8bc'),u-.14,1.327,z,.041,.99,1.98)
        for j in range(5):
            for k in range(2):
                detail.box((0,inks[(k+j)%len(inks)]),u-.169,1.096+k*.422,z+.367*(j-2),.024,.321,.287)
    fixed((6,'983c35'),2.891,2.974,9.141,4.788,.137,2.169,'metal')
    base.box((6,'d26044'),2.891,2.953,10.179,4.808,.182,.112)
    for x in (1.086,4.69):
        detail.rod(RAIL,(x,3.993,8.132),(x,3.021,9.976),.028)
    # Circular recessed stair windows are formed by a 24-sided surround,
    # stepped glazing and a continuous bent return. No floating painted dots.
    for h in (1.724,4.988,8.118):
        u=5.367
        for j in range(24):
            def polar(k,r,d):
                t=2*pi*k/24
                return u+cos(t)*r,h+sin(t)*r,8.28+d
            a=polar(j,.608,.042)
            b=polar(j+1,.608,.042)
            base.face([(u,h,8.323),a,b],(2,'3f585c'))
            base.face([a,polar(j,.633,.126),polar(j+1,.633,.126),b],(6,'524e43'))
            base.face([polar(j,.633,.126),polar(j,.744,.133),polar(j+1,.744,.133),polar(j+1,.633,.126)],rust)
            base.face([polar(j,.744,.133),polar(j,.754,.0),polar(j+1,.754,.0),polar(j+1,.744,.133)],rust)
        detail.box(BLACK,u,h,8.337,.045,1.212,.051)
        detail.box(BLACK,u,h+.143,8.337,1.162,.045,.051)
    # Projecting window hoods hide the frame ends; alternating transom height
    # on the side elevation follows the stair landings.
    for a,depth,span,count in [(0,8.132,10.614,4),(180,8.28,10.614,4),
                               (90,6.18,16.56,5),(270,6.1,16.56,5)]:
        base.frame(yaw=a);detail.frame(yaw=a)
        mid=0 if a%180 else (-.793 if a==0 else .793)
        for i in range(count):
            u=mid+(i-(count-1)*.5)*(span-.674)/count
            for level in range(0 if a else 1,3):
                if a==180 and level==0 and i==0:continue
                if a==0 and level==2 and i in (1,2):continue
                if a==270 and level==0 and i==4:continue
                y=1.678+level*3.136
                w=1.96 if not a%180 else 2.239
                base.box((6,'55493f'),u,y,depth+.047,w+.112,1.606,.117,59)
                base.plate((1 if (i+level)%3 else 2,'648587'),u,y,depth+.111,w,1.481)
                for s in (-1,1):
                    base.box(trim,u+s*(w+.036)/2,y,depth+.12,.062,1.551,.088,59)
                    base.box(trim,u,y+s*.768,depth+.13,w+.115,.074,.126,59)
                detail.box(trim,u-.112,y,depth+.133,.059,1.502,.053,59)
                detail.box(trim,u,y+.311,depth+.15,w,.039,.048,59)
                base.box((7,'b8aca0'),u,y-.85,depth+.179,w+.231,.114,.377,59)
        for side in (-1,1):
            u=mid+side*(span*.5-.235)
            detail.rod((6,'665a51'),(u,-.26,depth+.088),(u,9.668,depth+.088),.064,n=8)
            for j in range(5):detail.box(RAIL,u,.618+j*2,depth+.074,.154,.068,.183)
        base.box(stone,mid,9.634,depth+.057,span+.219,.163,.259)
        base.box((7,'949386'),mid,9.926,depth-.11,span,.496,.222)
        base.box((6,'798879'),mid,10.189,depth-.11,span+.061,.053,.318)
        if a==0:
            for k in range(14):
                detail.box(band,3.024,5.694+k*.099,depth+.036,2.047,.075,.055,59)
            sign_ko(base,'마을 문고',(6,'5d4635'),-1.19,8.242,depth+.05,.68,1.09)
            # Open-book relief above the entrance.
            for s in (-1,1):
                seq=[(1.203,7.911,8.199),(1.203+s*.55,8.054,8.205),(1.203+s*.55,8.69,8.21),(1.203,8.531,8.202)]
                base.face(seq if s>0 else seq[::-1],(6,'9a492e' if s>0 else '49655b'))
    base.frame();detail.frame()
    base.box((0,'5d935f'),-.793,9.753,-.074,10.382,.07,16.056)
    fixed((7,'a2a48d'),1.9,10.42,-5.511,3.553,1.447,3.28)
    base.box((6,'59755d'),1.9,11.165,-5.511,3.81,.143,3.581)
    for i in range(5):detail.box(VENT,1.9,10.313+i*.097,-3.828,2.054,.06,.124)
    print('READING passage width',4.272-1.236,'m, six display panes')
