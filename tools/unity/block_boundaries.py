"""Public approach, 50:30 stone-bordered walk and 65:00 market-side fence."""
from block_yard import *
from block_walk import deckface

BRICK=(9,'9d5141')
DARK=(7,'656865')
JADE=(6,'2e6452')

def boundary():
    # Repeating, individually breakable piers on the market side.
    # A short gap between courses permits changes of grade along the walk.
    for j in range(4):
        p=Painted('MarketBrick'+str(j))
        p.box((7,'98958a'),0,.356,0,2.99,1.042,.287)
        for x in (.16,.78,1.396,-.47,-1.083):
            p.box((7,'6a685b'),x,.419,.147,.015,.867,.008)
        p.box((7,'807c70'),0,.883,0,2.99,.126,.335)
        p.box((9,'775949'),0,1.107,0,2.991,.365,.229)
        # Stagger joints and keep the mortar returns in the same physical
        # piece as each brick, so a broken wall has no floating brick print.
        rng=random.Random(39250+j)
        def course(left,right,h,n,depth):
            step=.216
            q=left
            while q<right-.012:
                edge=min(right,q+(step*.48 if n%2 and q==left else step))
                if edge-q>.012:
                    tone=(9,shade(rng.choice(('a35645','915043','a65845','984536')),rng.uniform(.92,1.066)))
                    p.box(tone,(q+edge)*.5,h,depth,edge-q-.008,.067,.022+rng.uniform(-.003,.003))
                q=edge
        for n in range(5):
            course(-1.11,1.491,.967+n*.0735,n,.12)
        for k in range(18):
            x=-1.433+.159*k
            p.box((7,'8b887f'),x,.398,.149,.048,.793,.017)
        for k in range(7):
            h=.062+.106*k
            p.box((7,shade('8a8578',.822+.034*k)),1.192,h,.151,.008+.011*k,.102,.006)
        # Return bricks stand proud of the lower plinth. The green
        # rails stand between the supports, never behind a solid box.
        p.box((9,'924c3b'),-1.306,1.542,0,.369,1.271,.375)
        p.box((7,'a7a08b'),-1.305,2.202,0,.381,.089,.424)
        for n in range(16):
            course(-1.487,-1.125,.976+n*.075,n,.192)
        for k in range(13):
            x=-1.051+.2*k
            p.box(((9,'a95745'),BRICK,(9,'94463a'))[(k+j)%3],x,1.294,0,.192,.082,.265)
        p.box((6,'55746b'),.188,1.379,0,2.607,.041,.059)
        for k in range(18):
            x=-1.106+2.588*k/17
            level=1.964+.188*sin(k*pi/17)
            p.box(JADE,x,(1.377+level)*.5,0,.027,level-1.378,.032)
            if k:
                p.rod(JADE,last,(x,level,0),.021,n=6,cap=False)
            last=(x,level,0)
    for j in range(25):
        z=107.5+j*3
        at=(-207.87,game_y(-207.87,z),z)
        group='Masonry/S'+str(j)
        place('MarketBrick'+str(j%4),at,-90,style=95,kind='Masonry',group=group,limit=183)
        def bar(x,y,w,h,d,angle=0):
            solid(tr((x,y,0),at,-90),(w,h,d),'outdoorStone' if y<1.36 or x< -1.2 else 'metal',-90,group,'Masonry',angle)
        bar(0,.583,2.991,1.484,.286)
        bar(-1.306,1.787,.37,.917,.379)
        bar(.188,1.379,2.607,.048,.059)
        for k in range(18):
            x=-1.106+2.588*k/17
            level=1.964+.188*sin(k*pi/17)
            bar(x,(1.377+level)*.5,.027,level-1.378,.032)
        # The projected cap follows the arc rather than filling the gaps.
        for k in range(6):bar(-.89+.4314*k,1.964+.188*sin((k+.5)*pi/6),.428,.052,.04)
    # Dark-paver bands interleaved with repair blocks, along the road face.
    sites=[]
    for k in range(8):
        x=-211.053;z=110.2+9.6*k
        if any((x-e['at'][0])**2+(z-e['at'][2])**2<4.61**2 for e in decor):continue
        decor.append(dict(model=(1,0,4)[k%3],at=xyz(x,game_y(x,z)-.026,z),
                          turn=59*k%360,size=1+.11*sin(k),background=False))
        sites.append(z)
    for j in range(3):
        p=Painted('MarketFoot'+str(j))
        for a in range(65):
            z=106+j*26+.4*a
            for b in range(10):
                x=-211.926+.382*b
                center=min((abs(t-z-.2) for t in sites),default=100)
                soil=1<=b<=3 and center<.61
                color='5a4f41' if soil else ('a9a79e' if b in (1,8) or ((a+7*b+j)%13==0) else '726f69')
                deckface(p,[(x,z),(x+.373,z),(x+.373,z+.392),(x,z+.392)],(7,color),.025 if soil else .032)
        place(p.name,style=95,kind='Walk',limit=92)

def courtside():
    # The clay-coloured inset crosses each two-metre terrain strip.
    # The hedge and boulder line goes on the upper side, with a low,
    # slotted concrete rail beside the recreation ground.
    p=Painted('CourtFoot')
    pick=random.Random(3030)
    for i in range(76):
        a=-169+i*.5
        for lo,hi,tone,y in [(265.42,265.54,'a8a291',.062),(265.54,267.66,(7,'776a60'),.023),
                             (267.66,267.78,'968e81',.064)]:
            deckface(p,[(a,lo),(a+.5,lo),(a+.5,hi),(a,hi)],tone,y)
        for j in range(7):
            z=265.55+.3*j
            # Interlocking grey and faded red pavers in a broken checker.
            for k in range(2):
                x=a+k*.25
                color=shade('a87668' if ((i*2+k)//2+j//2)%2 else 'b3afa1',1+.048*sin(73*j+7*i+4*k))
                deckface(p,[(x,z),(x+.244,z),(x+.244,z+.293),(x,z+.293)],(7,color),.034)
        if i%3:continue
        c=a+.31
        h=268.22+pick.uniform(-.16,.18)
        def stone(k,t):
            a=2*pi*(k%7)/7
            r=(1.13,.96,.66)[t]*(.89+.11*sin(5*k+c))
            return c+.671*r*cos(a),game_y(c,h)+(-.082,.18,.334)[t]+.061*sin(a*3+c),h+r*.33*sin(a)
        for k in range(7):
            for t in range(2):
                p.face([stone(k,t),stone(k,t+1),stone(k+1,t+1),stone(k+1,t)],
                       (7,shade('807c72',pick.uniform(.821,1.081))))
            if k>0 and k<6:p.face([stone(0,2),stone(k+1,2),stone(k,2)],(7,'a0998e'))
    place(p.name,style=95,kind='Walk',limit=139)
    wall=Painted('CourtRail')
    wall.box((7,'a6a397'),0,.068,0,2.984,.273,.174)
    wall.box((7,'a9a79b'),0,.816,0,2.981,.139,.179)
    for k in range(12):
        wall.box((7,'8d8d80'),-1.365+k*.248,.478,0,.061,.538,.083)
    wall.box((7,'87867d'),-1.36,.479,0,.251,.958,.235)
    wall.box((7,'a09d8d'),-1.36,.961,0,.27,.054,.274)
    for i in range(12):
        x=-166.5+3*i
        h=game_y(x,264.552)
        pose=(x,h,264.552)
        group='Masonry/C'+str(i)
        place(wall.name,pose,0,style=95,kind='Masonry',group=group,limit=147)
        for y,w in ((.075,.26),(.816,.139)):
            solid((x,y+h,264.552),(2.984,w,.177),'outdoorStone',0,group,'Masonry')
        for k in range(12):
            solid((x-1.365+k*.248,h+.478,264.552),(.251 if k==0 else .061,.624,.221 if k==0 else .083),
                  'outdoorStone',0,group,'Masonry')
        # Woven green cloth on the tennis-court side. The strips end
        # below the wire. Keep clear gaps between panels at each end.
        if 0<i<11:
            cloth=Painted('CourtScreen'+str(i))
            col=(0,shade('397458',pick.uniform(.91,1.04)))
            for k in range(9):
                def pt(j,high):
                    return -1.44+.32*j,3.16-.041*sin(j*pi/9) if high else .116+.057*cos(j),-.448+.071*sin(j*.86+i)
                q=[pt(k,0),pt(k+1,0),pt(k+1,1),pt(k,1)]
                cloth.face(q,col);cloth.face(q[::-1],col)
            for s in (-1,1):
                pole(cloth,JADE,(1.447*s,-.14,-.446),(1.447*s,3.22,-.446),.038,7)
            pole(cloth,WIRE_ROD,(-1.45,3.19,-.446),(1.45,3.19,-.446),.029,6)
            tag='Banner/C'+str(i)
            place(cloth.name,pose,0,style=95,kind='Banner',group=tag,limit=173)
            for s in (-1,1):
                solid((x+s*1.447,h+1.516,264.106),(.073,3.358,.074),'metal',0,tag,'Banner')

WIRE_ROD=(6,'676a61')
