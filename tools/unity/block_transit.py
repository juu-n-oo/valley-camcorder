"""Period bus stops and the walking strip between the barrier and the bus lane.
Use age, roof colour, curved polycarbonate and sign position from 18:23 / 18:35.
Route labels, line diagram, platform and span are estimates for the game.
"""
from block_yard import Painted,sign_ko,game_y,place,tr,solid,pole,ribbon,pi,sin,cos,shade
from block_shell import RAIL

STEEL=(6,'6a7876')
INK=(6,'263f3c')
PAPER=(0,'eae3cf')
LABEL=(6,'dce6db')
MAP=(3,'d7ddca')

def kiosk(model,label,tint):
    p=Painted(model)
    # Glazed back with an enamel base, name box, and a timetable in a
    # separate extrusion. The front is open all the way to both ends.
    boxes=[]
    rim=(6,shade(tint,.534))
    glazing=(1,shade(tint,1.034))
    for x in (-2.68,-1.34,0.,1.34,2.68):
        p.box(rim,x,1.107,-.644,.109,2.631,.114)
        p.box(STEEL,x,.126,-.644,.147,.295,.156)
        pole(p,rim,(x,1.77,-.63),(x,2.332,.39),.035,n=8)
    for y,h in ((.265,.16),(1.009,.056),(2.133,.095)):
        p.box(rim,0,y,-.644,5.44,h,.093)
    for i in range(4):
        x=(i-1.5)*1.34
        p.box((12,'487171'),x,1.227,-.665,1.302,1.862,.023)
        for j in (-1,1):
            p.box(STEEL,x,1.146+j*.039,-.642,1.242,.029,.007)
    boxes.append((0,1.026,-.645,5.438,2.29,.141))
    for x in (-2.68,2.68):
        pole(p,rim,(x,-.156,.54),(x,2.343,.54),.05,n=9)
        for y in (.271,2.125):pole(p,rim,(x,y,-.667),(x,y,.55),.036,n=8)
        p.box((12,'4f7374'),x,1.19,-.07,.018,1.816,1.159)
        boxes.append((x,1.084,-.045,.121,2.516,1.272))
    for row,x in enumerate((2.001,-2.001)):
        p.box(STEEL,x,1.513,-.563,.939,1.034,.074)
        p.box(PAPER,x,1.5,-.516,.844,.917,.026)
        p.plate((0,'367667'),x,1.864,-.496,.813,.108)
        for j in range(3):
            v=1.732-j*.235
            col=(6,('548b57','805049','477093')[j])
            p.plate(col,x+.306,v,-.499,.116,.121)
            for k in range(4):
                p.plate(INK,x-.04-(.041 if k<2 else 0),v-.034*k+.039,-.498,
                       .584-(.224 if (k+j+row)%4==1 else 0),.011)
    for i in range(2):
        x=(i-.5)*1.44
        for h in (-.55,.55):
            p.box(STEEL,x+h,.191,-.256,.065,.607,.093)
            p.box(STEEL,x+h,.05,-.281,.092,.074,.479)
        for j in range(5):
            p.box((0,shade('aa6938',1+j*.023)),x,.451,-.421+.09*j,1.382,.064,.078)
        for j in range(3):p.box((0,'91613e'),x,.691+.099*j,-.502,1.388,.091,.055)
        boxes.append((x,.387,-.279,1.392,.82,.428))
    # Slightly raised paired arcs across folded fascia, with a real
    # underside, edge capping and ground-facing strip fittings.
    def roof(c,j,z):
        return c-1.438+2.876*j/12,2.411+.417*sin(j*pi/12),z
    for centre in (-1.438,1.438):
        for j in range(12):
            q=[roof(centre,j,-.935),roof(centre,j+1,-.935),
               roof(centre,j+1,.983),roof(centre,j,.983)]
            p.face(q,(1,shade(tint,.763)));p.face(q[::-1],glazing)
            if j%3==1:pole(p,rim,q[0],q[3],.017,n=6)
        for z in (-.934,.982,-.66,.57):
            ribbon(p,rim,[roof(centre,j,z) for j in range(13)],.041,n=7)
        p.box(rim,centre,2.381,.951,2.9,.15,.091)
        p.box(STEEL,centre,2.396,.068,1.042,.099,.164)
        p.box((13,'e9dbbd'),centre,2.34,.069,.968,.026,.126)
    p.box(rim,0,2.206,.904,5.736,.326,.124)
    p.plate(INK,0,2.222,.978,2.446,.292)
    sign_ko(p,label,LABEL,0,2.229,.983,.19)
    for j in (-1,1):
        p.plate(LABEL,1.985*j,2.215,.978,1.508,.029)
    boxes.append((0,2.38,0,5.732,.468,1.912))
    return boxes

def mount():
    for k,(x,z,yaw,name,tint) in enumerate((
       (-100.85,301.711,0,'한솔마을','529761'),
       (78.26,301.761,0,'한마을','508358'),
       (-210.63,249.43,-90,'송강시장','ba722d'))):
        model=f'TransitBay{k}'
        boxes=kiosk(model,name,tint)
        at=(x,game_y(x,z),z)
        tag=f'Transit/{k}'
        place(model,at,yaw,style=95,kind='Transit',group=tag,limit=186)
        for u,h,v,w,t,l in boxes:
            solid(tr((u,h,v),at,yaw),(w,t,l),'metal',yaw,tag,'Transit')
    # A short curved top rail and repeated diamond ties. Outside the two
    # boarding clearances a post must not block the transparent centre.
    for i,(begin,count) in enumerate(((-121,6),(-96,8),(46,10),(84.5,8))):
        for j in range(count):
            span=2.39
            x=begin+span*j;z=303.563
            origin=(x,game_y(x,z),z)
            tag=f'Guide/E{i}/{j}'
            p=Painted(f'DiamondRail_{i}_{j}')
            def point(dx,y):
                return (dx,game_y(x+dx,z)-origin[1]+y,0)
            def rail(dx,y,x1,y1,r):
                u=point(dx,y);v=point(x1,y1)
                pole(p,STEEL,u,v,r,n=6)
            for end in ((0,span) if j+1==count else (0,)):
                rail(end,-.158,end,.995,.042)
                solid(tr(point(end,.473),origin,0),(.091,1.068,.095),'metal',0,tag,'Guide')
                rail(end,.015,end,.154,.071)
            for level in (.227,.961):
                rail(.018,level,span-.018,level,.031)
                solid(tr(point(span*.5,level),origin,0),(span-.025,.074,.068),'metal',0,tag,'Guide')
            for offset in (.062,.395):
                ribbon(p,STEEL,[point(t*span/14,.362+offset+.098*cos(t*pi*4/14)) for t in range(15)],.014,n=5)
            for t in range(3):
                x0=.153+t*.804
                ribbon(p,STEEL,[point(x0,.58),point(x0+.243,.78),point(x0+.494,.58),
                       point(x0+.243,.39),point(x0,.58)],.014,n=5)
            # Preserve the open cells for shot passage. The existing
            # guide owner removes both the geometry and these contacts.
            place(p.name,origin,style=95,kind='Guide',group=tag,limit=113)
