"""Original period apartment lift kit. Run from Blender with --background.

+Z looks into the hall. The sill centre at finished floor level is the
origin. Every item, including numeral segments and button mechanics, is a
Blender mesh. The game instances, lights and slides these authored pieces.
The walk at 01:10-01:40 informs the layout. Dimensions, type and labels
belong to this fictional building, not to the filmed address.
"""
from pathlib import Path
import math, sys, gzip, struct
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import Part, U, shade
from block_lettering import sign_ko

# Each planar light or key face keeps an integer circuit in the UV stream.
# The slot is local to its panel, never a world-coordinate lookup.
class Relief(Part):
    def face(self, pts, color, uv=None):
        if isinstance(color, str): color=(0, color)
        tag, paint, *slot=color
        super().face(pts, paint, [(tag,slot[0] if slot else 0)]*len(pts))

    def label(self, paint, text, x,y,z,h,inside=False):
        if inside: self.frame((0,0,0),180)
        sign_ko(self,text,paint,-x if inside else x,y,-z if inside else z,h)
        if inside: self.frame()

    def strip(self, paint, x,y,z,w,h,inside=False):
        dx=w*.5
        if inside: dx=-dx
        self.face(((x-dx,y-h*.5,z),(x+dx,y-h*.5,z),
                   (x+dx,y+h*.5,z),(x-dx,y+h*.5,z)),paint)

    def stroke(self, paint, a,b,z,r,inside=False):
        x,y=a; u,v=b
        dx=u-x;dy=v-y
        t=r/math.hypot(dx,dy)
        ox=dy*t;oy=-dx*t
        loop=[(x+ox,y+oy,z),(u+ox,v+oy,z),(u-ox,v-oy,z),(x-ox,y-oy,z)]
        self.face(loop[::-1] if inside else loop,paint)

    def rim(self, paint, x,y,z,w,h,d,inset=.0025,inside=False):
        """Pressed rectangular surround. Back, rolled side and bevel."""
        dz=-1 if inside else 1
        def ring(width,height,b,depth):
            xx=width*.5;yy=height*.5
            return [(x+u*dz,y+v,z+depth*dz) for u,v in (
                (-xx+b,-yy),(xx-b,-yy),(xx,-yy+b),(xx,yy-b),
                (xx-b,yy),(-xx+b,yy),(-xx,yy-b),(-xx,-yy+b))]
        a=ring(w,h,inset,0)
        b=ring(w,h,inset,d-inset*.55)
        c=ring(w-inset,h-inset,inset*.72,d)
        for l,r in ((a,b),(b,c)):
            for i in range(8):
                j=(i+1)%8
                self.face((l[i],l[j],r[j],r[i]),paint)
        for i in range(1,7):self.face((c[0],c[i],c[i+1]),paint)

WALL='dddacf';DADO='a7b3ac';BASE='606767'
INOX=(1,'b4b3a9');PEWTER=(1,'888e8d');EDGE=(5,'deddd1')
BRONZE=(2,'bd9f79');GOLD=(2,'e1c498')
DARK=(3,'363b3c');RUBBER=(3,'272a2b');GLASS=(7,'241e1a')
BLACK='293a3a';PAPER='f2ecd5';RED='aa4134';BLUE='335464';GREEN='376d64'
MILK=(4,'fcf8df')
# Freehand moulded number outlines for the ivory keys.
DIGITS=(
 ((1,0,3,0,4,1,4,6,3,7,1,7,0,6,0,1,1,0),),
 ((.6,5.6,2.3,7,2.3,0),(1,0,3.7,0)),
 ((0,5.6,1.2,7,3,7,4,6,4,4.8,0,0,4,0),),
 ((0,6.5,1,7,3,7,4,6,4,4.8,3,3.9,1.4,3.9),(3,3.9,4,3,4,1,3,0,1,0,0,1)),
 ((3.2,0,3.2,7,0,2.4,4.4,2.4),),
 ((4,7,0,7,0,4,3,4,4,3,4,1,3,0,1,0,0,1),),
 ((3.4,7,1.5,6.4,0,4,0,1,1,0,3,0,4,1,4,3,3,4,1,4,0,3),),
 ((0,7,4,7,1,0),),
 ((0,4.8,0,6,1,7,3,7,4,6,4,4.8,0,2.3,0,1,1,0,3,0,4,1,4,2.3,0,4.8),),
 ((.3,0,2.5,.7,4,3,4,6,3,7,1,7,0,6,0,4,1,3,3,3,4,4),)
)

def key_number(p,n,x,y,z):
    for j,d in enumerate(str(n)):
        for outline in DIGITS[int(d)]:
            x0=x+(j-(len(str(n))-1)*.5)*.0143
            points=[(x0+(a-2)*.00237,y+(b-3.5)*.00277) for a,b in zip(outline[::2],outline[1::2])]
            for a,b in zip(points,points[1:]):
                p.stroke((13,BLACK,n),a,b,z,.00124,True)

def arrow(p,paint,x,y,z,dx,dy,s,inside):
    points=[(x+s*(a*dx+b*dy),y+s*(a*dy-b*dx),z)
            for a,b in ((-.68,-.82),(-.68,.82),(.68,0))]
    p.face(points[::-1] if inside else points,paint)

def segments(p,x,y,z,h,inside=False,engraved=False):
    """Two groups of seven short bevelled lenses, no texture font."""
    direction=1 if inside else -1
    for column in range(2):
        cx=x+direction*(column-.5)*h*.74
        for i,(x0,y0,horiz) in enumerate(((0,.47,1),(.259,.235,0),(.259,-.235,0),
                (0,-.47,1),(-.259,-.235,0),(-.259,.235,0),(0,0,1))):
            tag=14 if engraved else 8
            length=.215 if horiz else .19
            width=.046
            points=[(-length,0),(-length+width,-width),(length-width,-width),
                    (length,0),(length-width,width),(-length+width,width)]
            if not horiz:points=[(-v,u) for u,v in points]
            loop=[(cx+direction*h*(a+x0),y+h*(b+y0),z) for a,b in points]
            # Display plane faces the lobby (+Z) or cabin (-Z).
            for j in range(1,5):
                p.face((loop[0],loop[j+1],loop[j]),(tag,PAPER if engraved else 'f98734',column*7+i))

def board(p,x,y,z,inside):
    dz=-1 if inside else 1
    p.rim(BLACK,x,y,z,.247,.157,.012,.004,inside)
    p.rim(PEWTER,x,y,z+dz*.012,.235,.145,.005,.003,inside)
    p.strip(GLASS,x,y,z+dz*.0174,.223,.130,inside)
    segments(p,x+(.035 if inside else -.035),y,z+dz*.0185,.087,inside)
    for sign in (-1,1):
        arrow(p,(9,'f98c3c',1 if sign>0 else 2),x+(-.067 if inside else .067),
              y+sign*.022,z+dz*.0187,0,sign,.026,inside)

def button(p,slot,x,y,z):
    inside=slot<=17
    s=-1 if inside else 1
    w,h=(.09,.071) if inside else (.088,.083)
    p.rim(DARK,x,y,z,w+.004,h+.005,.006,.004,inside)
    p.rim(EDGE,x,y,z+s*.005,w,h,.004,.004,inside)
    p.rim((10,'e5b968',slot),x,y,z+s*.007,w-.006,h-.006,.004,.003,inside)
    p.rim((11,'e6dec4',slot),x,y,z+s*.009,w-.017,h-.016,.009,.004,inside)
    face=z+s*.0184
    if slot<16:
        key_number(p,slot,x,y+.004,face)
        # Cast locator marks beneath each number.
        for k in range(4):
            if (slot>>k)&1:p.strip((13,'8e846d',slot),x+(k-1.5)*.005,y-.015,face,.0021,.0021,True)
    elif inside:
        p.strip((13,BLACK,slot),x,y,face,.002,.021,True)
        for d in (-1,1):arrow(p,(13,GREEN if slot==16 else BLACK,slot),x+d*.013,y,face,d*(1 if slot==16 else -1),0,.012,True)
    else:arrow(p,(13,BLACK,slot),x,y,face,0,(1 if slot==18 else -1),.021,False)
PITCH=2.81
def landing(p):
    # The two hall door pockets are behind the jambs. The car's front
    # runners, in turn, pass behind all of the fixed thresholds.
    for d in (-1,1):
        p.box('969792',1.32*d,1.405,-1.36,.12,PITCH,2.72,60)
        p.box(PEWTER,1.229*d,1.405,-1.287,.062,PITCH,.12,60)
        p.box(PEWTER,1.190*d,1.405,-1.287,.031,PITCH,.056,60)
        p.box(WALL,.89*d,1.405,-.035,.74,PITCH,.07,60)
        p.box(WALL,1.17*d,1.405,-.103,.18,PITCH,.066,60)
        p.box(DADO,.952*d,.575,.002,.856,1.15,.004,61)
        p.box(BASE,.952*d,.053,.006,.856,.106,.013,61)
        p.box(PEWTER,.952*d,1.15,.004,.856,.014,.009,61)
        p.box(PEWTER,.56*d,1.06,-.023,.08,2.12,.095)
        p.box(INOX,.554*d,1.06,.024,.068,2.12,.011)
        p.box(EDGE,.53*d,1.06,.031,.012,2.12,.006)
    p.box('9d9e96',0,1.405,-2.66,2.52,PITCH,.12,60)
    # End the lintel at the bottom of the next 74 mm sill. Its upper
    # face must never be a second floor at the same height as the stop.
    p.box(WALL,0,2.428,-.035,1.04,.616,.07)
    p.box(PEWTER,0,2.162,-.041,1.2,.084,.137)
    p.box(INOX,0,2.166,.029,1.19,.064,.01)
    p.box(DARK,0,2.125,.028,1.04,.008,.006)
    p.box(PEWTER,0,-.037,-.07,1.04,.074,.14)
    for z in (-.035,-.102,-.123):
        p.box(DARK,0,.0003,z,1.045,.0005,.006,1)
    for side in (-1,1):
        p.box(EDGE,side*.49,.0005,-.071,.015,.0008,.131,1)

def hall_plate(p,base=False,top=False):
    p.rim(PEWTER,-.777,1.24,.004,.151,.39,.021,.004)
    p.rim(INOX,-.777,1.24,.025,.142,.384,.004,.003)
    for sign in (-1,1):
        p.rod(DARK,(-.777,1.24+sign*.176,.029),(-.777,1.24+sign*.176,.030),.0045,n=8)
    if not top:button(p,18,-.777,1.307,.029)
    if not base:button(p,19,-.777,1.173,.029)
    p.label(BLACK,'호출',-.777,1.372,.0294,.017)
    p.rim(PEWTER,0,2.336,0,.279,.185,.013,.004)
    board(p,0,2.336,.013,False)
    # Fixed level plate, independent of the live car display.
    p.rim(PEWTER,.819,1.583,0,.244,.204,.014,.006)
    p.strip(GREEN,.819,1.583,.0144,.23,.188)
    p.label(PAPER,'층',.74,1.554,.0148,.029)
    segments(p,.838,1.589,.015,.118,False,True)

def car_shell(p):
    # 2.03 x 2.04 m clear plan. The front of the car always stays at
    # least five millimetres behind the static hall sill.
    p.box('696964',0,-.064,-1.300,2.204,.124,2.31)
    p.box((3,'48493e'),0,-.003,-1.335,2.022,.006,2.03)
    p.box(PEWTER,0,-.003,-.2325,1.044,.006,.175)
    for z in (-.177,-.198,-.269,-.284):p.box(DARK,0,.0002,z,1.037,.0003,.006,1)
    # Linoleum tiles, with a double bottle-green running border.
    for i in range(8):
        for j in range(8):
            color='647572' if i in (0,7) or j in (0,7) else ('bfbca7','c8c4ad','bfbcac','c7c5b4')[(i*i+j+i*j)%4]
            p.box((6,color),(i-3.5)*.252,.00035,(j-3.5)*.253-1.335,.250,.0008,.251,1)
    for d in (-1,1):
        p.box((6,'cfccb4'),d*.804,.00094,-1.335,.012,.0003,1.62,1)
        p.box((6,'cfccb4'),0,.00094,-1.335+d*.81,1.62,.0003,.012,1)
    # Compressed coving, stainless wall sheets and chamfered stiles.
    for d in (-1,1):
        p.box(PEWTER,d*1.057,1.143,-1.394,.088,2.286,2.12)
        for i in range(4):
            p.box((1,'abaea8' if i%2==0 else 'b2b3ab'),d*1.013,1.188,-.584-i*.5,.009,2.084,.495)
        p.box(DARK,d*1.006,.073,-1.343,.018,.146,2.046)
        p.box(EDGE,d*1.001,.152,-1.345,.021,.012,2.043)
        p.box(BRONZE,d*.994,1.166,-2.334,.043,2.126,.038)
        p.box(BRONZE,d*.994,1.166,-.351,.043,2.126,.041)
        # The fixed cabin returns are behind the two sliding panels.
        p.box(PEWTER,d*.804,1.058,-.293,.568,2.116,.072)
        p.box(INOX,d*.784,1.061,-.334,.485,2.115,.01)
        p.box(EDGE,d*.537,1.06,-.29,.034,2.12,.098)
        p.box(DARK,d*.784,.064,-.345,.499,.128,.012)
        p.box(MILK,d*.971,1.18,-.344,.012,2.02,.007)
    p.box(PEWTER,0,2.202,-.293,2.179,.164,.072)
    p.box(BRONZE,0,2.180,-.335,2.02,.116,.01)
    p.box(INOX,0,1.133,-2.405,2.024,2.266,.11)
    p.box(DARK,0,.078,-2.339,2.024,.156,.022)
    p.box(EDGE,0,.156,-2.326,2.024,.016,.014)
    for d in (-1,1):
        p.strip(PEWTER,d*.65,1.206,-2.348,.004,2.07)
    # In-game standing eye level is about 0.91 m. Keep the whole
    # face inside the silvered area, with the rail below the glass.
    rail=.618
    p.rod(EDGE,(-.885,rail,-2.258),(.885,rail,-2.258),.021,n=16)
    for d in (-1,1):
        for x in (.28,.84):
            p.rod(PEWTER,(x*d,rail,-2.357),(x*d,rail,-2.264),.018,n=10)
            p.rod(EDGE,(x*d,rail,-2.351),(x*d,rail,-2.338),.035,n=14)
        p.rod(EDGE,(d*.918,rail,-2.172),(d*.918,rail,-.507),.021,n=16)
        for z in (-.543,-1.341,-2.121):
            p.rod(PEWTER,(d*1.014,rail,z),(d*.927,rail,z),.018,n=10)
            p.rod(EDGE,(d*1.014,rail,z),(d*.992,rail,z),.035,n=14)
    p.rim(PEWTER,0,1.30,-2.350,1.269,1.277,.018,.007)
    p.rim(EDGE,0,1.30,-2.332,1.247,1.256,.007,.004)
    p.strip((7,'889394'),0,1.30,-2.324,1.217,1.225)
    # Ceiling diffuser banks separated by ballast grille and hatch.
    p.box(PEWTER,0,2.318,-1.316,2.2,.121,2.278)
    p.box((1,'d0d0c1'),0,2.244,-1.334,2.013,.042,2.019)
    p.box(PEWTER,0,2.207,-1.334,.386,.035,1.77)
    p.box('d6d3c4',0,2.184,-1.334,.355,.012,1.73)
    for side in (-1,1):
        p.box(PEWTER,.553*side,2.197,-1.334,.523,.056,1.73)
        p.box(MILK,.553*side,2.165,-1.334,.476,.016,1.685)
        for i in range(9):p.box(EDGE,.553*side,2.153,-.637-.174*i,.49,.009,.009)
        for i in range(9):p.box(DARK,0,2.177,-1.334+(.449+.033*i)*side,.219,.004,.016,2)
    # Period notices on the left side of the doors and the rear mirror.
    p.rim(PEWTER,-.762,1.508,-.34,.329,.476,.012,.004,True)
    p.strip(PAPER,-.762,1.508,-.353,.306,.45,True)
    p.strip(BLUE,-.762,1.665,-.354,.283,.078,True)
    p.label(PAPER,'여름 방학 안내',-.762,1.665,-.355,.031,True)
    for row,txt in enumerate(('어린이 여러분','복도에서','달리지 마세요','문에 기대지','마세요')):
        p.label(RED if row in (2,4) else BLACK,txt,-.762,1.566-row*.053,-.3545,.023,True)
    p.rim('dbcda8',-.762,1.121,-.34,.228,.081,.007,.003,True)
    p.label(RED,'금 연',-.762,1.121,-.348,.036,True)
    p.strip('d4cbaa',-.824,1.743,-2.348,.199,.111)
    p.label(RED,'정기 점검',-.824,1.765,-2.347,.023)
    p.label(BLACK,'필 증',-.824,1.723,-2.347,.018)

def car_plate(p,levels):
    # Two columns, first floor bottom left. Floor circuit 16 opens,
    # circuit 17 closes. A short return spring leaves 5 mm of travel.
    x=.767
    p.rim(DARK,x,1.28,-.339,.323,1.554,.014,.004,True)
    p.rim(INOX,x,1.28,-.353,.313,1.546,.009,.005,True)
    p.rim(PEWTER,x,1.122,-.362,.266,1.068,.007,.004,True)
    p.rim(BLACK,x,1.122,-.369,.256,1.056,.004,.004,True)
    for floor in range(1,levels+1):
        button(p,floor,x+(.061 if floor%2==0 else -.061),.84+.104*((floor-1)//2),-.373)
    for j in range(2):
        bx=x+(j-.5)*.122
        button(p,16+j,bx,.701,-.373)
        p.label(PAPER,'열림' if j==0 else '닫힘',bx,.629,-.3736,.021,True)
    board(p,x,1.809,-.362,True)
    p.label(BLACK,'승강기',x,1.976,-.3625,.03,True)
    for col in (-1,1):
        for i in range(4):
            p.strip(DARK,x+col*.078,1.679+i*.009,-.3625,.088,.0045,True)
        for y in (.543,2.015):p.rod(DARK,(x+col*.124,y,-.362),(x+col*.124,y,-.363),.004,n=8)

def leaf(p,inside):
    # Opposite faces receive different treatments. The guide shoes and
    # rubber seals are integral to each panel, not independent animations.
    dz=-1 if inside else 1
    p.box(PEWTER,0,1.061,0,.52,2.114,.04)
    p.strip(BRONZE if inside else INOX,0,1.061,dz*.0205,.504,2.097,inside)
    for x in (-.255,.255):
        p.box(RUBBER,x,1.061,0,.0097,2.112,.043)
        p.strip(GOLD if inside else EDGE,x*.954,1.051,dz*.021,.0055,2.074,inside)
    if inside:
        p.strip((2,'ac906e'),0,.097,-.021,.475,.127,True)
        p.strip(EDGE,0,.169,-.021,.474,.007,True)
        for sign in (-1,1):
            p.strip((2,'ddc8a8'),.152*sign,1.075,-.021,.0025,1.793,True)
    else:
        # Etched lozenge motif inspired by pressed 1990s steel doors.
        for y in (.35,1.763):
            for span in (.097,.129):
                pts=((0,y+span),(-span,y),(0,y-span),(span,y),(0,y+span))
                for a,b in zip(pts,pts[1:]):p.stroke((1,'93958d'),a,b,.0216,.0035)
        for x in (-.164,.164):
            p.strip((1,'93958d'),x,1.056,.021,.0035,1.599)
            p.strip((5,'cdc7b5'),x*.94,1.056,.021,.0027,1.584)

def export(where=U):
    where.mkdir(parents=True,exist_ok=True)
    parts=[]
    def make(name):
        p=Relief(name)
        parts.append(p)
        return p
    landing(make('Shaft and landing'))                              # 0
    leaf(make('Outer leaf'),False)                                 # 1
    leaf(make('Inner leaf'),True)                                  # 2
    car_shell(make('Lift car'))                                    # 3
    hall_plate(make('Ground call'),base=True)                      # 4
    hall_plate(make('Mid call'))                                   # 5
    hall_plate(make('Top call'),top=True)                          # 6
    for n in range(12,16):car_plate(make('Button board '+str(n)),n) # 7..10
    make('Silver').strip((7,'859498'),0,0,0,1.21,1.22,True)          # 11
    make('Slab').box('817f74',0,0,-1.36,2.76,.12,2.72)             # 12
    result=where/'Lift.valleymesh'
    with open(result,'wb') as stream, gzip.GzipFile(fileobj=stream,mode='wb',mtime=0,compresslevel=6,filename='') as g:
        g.write(struct.pack('<4si',b'VCM1',len(parts)))
        total=0
        for i,p in enumerate(parts):
            count=p.write(g,i)
            total+=count
            print(i,p.name,count,'triangles')
    print('LIFT KIT',len(parts),'parts',total,'triangles',result.stat().st_size,'bytes')
    return parts

if __name__=='__main__':export()
