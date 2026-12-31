"""Outer walk from the wrought-iron fence to the large crossing.
The far kerbs are scenery. Inside the game boundary every opaque rail has
its own physical post and ties. The crossing and tactile tiles are flush.
"""
from block_yard import *
from block_walk import deckface

IRON=(6,'4b483e')
RUST=(6,'6d5945')
STONE=(7,'929081')
PIP=(7,'e4b43f')
TILE=(7,'ce9633')
CHALK=(0,'dedccc')

def fence(x,z):
    # At 67:50 there are open curls on both sides of the central stile.
    # Each span owns the left post, and the ground drops slightly along it.
    idx=(x+106)//3
    tag=f'Guide/I/{idx}'
    y=game_y(x,z)
    origin=(x,y,z)
    panel=Painted(f'Scrollwork{idx}')
    def q(u,h,off=0):
        return u,h+game_y(x+u,z)-y,off
    def rod(col,a,b,r,touch=True):
        panel.rod(col,a,b,r,n=7,cap=touch)
        if not touch:return
        u,v,_=a;w,t,_=b
        d=max(.025,r*2)
        at=tr(((u+w)*.5,(v+t)*.5,0),origin,0)
        solid(at,(max(abs(w-u),d),max(abs(t-v),d),d),'metal',0,tag,'Guide')
    panel.box(STONE,1.499,.046,0,2.997,.32,.222)
    solid(tr((1.499,.046,0),origin,0),(2.997,.32,.222),'outdoorStone',0,tag,'Guide')
    for u in (.066,2.932):
        panel.box(IRON,u,q(u,1.243)[1],0,.119,2.139,.118)
        panel.box(RUST,u,q(u,2.32)[1],0,.131,.052,.149)
        panel.rod(IRON,q(u,2.347),q(u,2.457),.069,.026,7)
        solid(tr(q(u,1.28),origin,0),(.126,2.274,.134),'metal',0,tag,'Guide')
    for h in (.27,1.968,2.208):rod(IRON,q(.108,h),q(2.883,h),.034)
    for j in range(8):
        a=.306+j*.341
        rod(IRON,q(a,.238),q(a,2.216),.018)
        for sign in (-1,1):
            def turn(k):
                theta=pi*k/7
                return q(a+.132*sin(theta),1.191+sign*(.428-.374*cos(theta)),.011)
            for k in range(7):rod(RUST,turn(k),turn(k+1),.012,False)
            for k in range(6):
                def scroll(k):
                    theta=pi*k/3.8
                    return q(a+.057*(1-cos(theta)),1.191+sign*(.809+.1*sin(theta)),.018)
                rod(RUST,scroll(k),scroll(k+1),.011,False)
        panel.rod(RUST,q(a,1.23,.022),q(a,1.094,.023),.034,.013,6)
    place(panel.name,origin,style=95,kind='Guide',group=tag,limit=128)

def hedge():
    p=Painted('ArteryPlanting')
    r=random.Random(4250)
    for i in range(86):
        a=106.12+i*1.014
        b=a+1.014
        deckface(p,[(a,301.49),(b,301.49),(b,303.58),(a,303.58)],(7,'625447'),.041)
        for c,u in ((301.47,.08),(303.61,.12)):
            deckface(p,[(a,c),(b,c),(b,c+u),(a,c+u)],STONE,.076)
        x=(a+b)*.5
        z=302.731+r.uniform(-.067,.067)
        if any(abs(x-e["at"][0])<.814 and abs(z-e["at"][2])<1.64 and e['model']<5 for e in decor):continue
        decor.append(dict(model=5 if i%9 else 6,at=xyz(x,game_y(x,z)+.04,z),
            turn=r.uniform(-5,5),size=r.uniform(.936,1.26),background=False))
    place(p.name,style=95,kind='Walk',limit=139)

def pavers(p,x,z,knobs=True,rim=False):
    base=game_y(x,z)
    def at(dx,dz,h=.048):return x+dx,base+h,z+dz
    edge=.147
    deckface(p,[(x-edge,z-edge),(x+edge,z-edge),(x+edge,z+edge),(x-edge,z+edge)],TILE,.061)
    if rim:
        deckface(p,[(x-.151,z-.156),(x+.151,z-.156),(x+.151,z+.151),(x-.151,z+.151)],(7,'917359'),.054)
    if knobs:
        for i in (-1,0,1):
            for j in (-1,0,1):
                u,v=.086*i,.086*j
                p.rod(PIP,at(u,v,.058),at(u,v,.069),.022,.016,6,False)
                # The top face needs a real surface even at grazing angles.
                m=at(u,v,.069)
                for n in range(6):
                    def rim_pt(k):return at(u+.016*cos(k*pi/3),v+.016*sin(k*pi/3),.069)
                    p.face([m,rim_pt(n+1),rim_pt(n)],PIP)
    else:
        for dx in (-.102,-.034,.034,.102):
            p.box(PIP,x+dx,base+.066,z,.025,.008,.241)

def junctions():
    hedge()
    for i,x in enumerate((-206.45,-73.26,-54.33,205.31)):
        p=Painted('AvenueRamp'+str(i))
        for k in range(14):
            u=x+(k-6.5)*.304
            for j in range(2):pavers(p,u,303.242+.306*j,True,True)
        for j in range(2):
            for k in range(8):pavers(p,x+(j-.5)*.304,302.938-k*.304,False,True)
        # The long pedestrian crossing continues into the background.
        for j in range(26):
            z=304.253+j*1.052
            for k in range(4):
                u=x-2+k
                deckface(p,[(u,z),(u+.999,z),(u+.999,z+.55),(u,z+.55)],CHALK,.039)
        for s in (-1,1):
            v=x+s*2.762
            for k in range(24):
                z=304.617+k*1.114
                deckface(p,[(v,z),(v+.123,z),(v+.123,z+.574),(v,z+.574)],CHALK,.039)
        place(p.name,style=95,kind='Paint',limit=185)
    # A zebra across the side-road mouth at the break in the old shield.
    p=Painted('SideZebra')
    for j in range(8):
        x=-67.82+j*.98
        for z in (298.56,299.56,300.56,301.56):
            deckface(p,[(x,z),(x+.496,z),(x+.496,z+.993),(x,z+.993)],CHALK,.038)
    place(p.name,style=95,kind='Paint',limit=114)
