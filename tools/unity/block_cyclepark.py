"""Bicycle shelters in the filmed common yards, built in Blender.

These are locked residents' cycles, separate from the playable bicycle.
Lengths, colours and the distribution of occupied bays are inferred.
"""
from block_shell import *
from block_lettering import sign_ko

PLAIN=(6,'989e9f')
BLACK=(0,'202428')
WIRE=(6,'505757')
DECK=.113
PAINT=('293b53','638988','9d4340','355ead','527871','4a4b55','d79e42')

def hoop(p,c,x,y,z,r,width,thick,steps=24,side=6):
    # Continuous mitred profiles. A complete tyre or rim stays together
    # when an impact separates the rest of this bicycle.
    start=len(p.f)
    def point(k,j):
        t=k*2*pi/steps
        a=j*2*pi/side
        rad=r+thick*sin(a)
        return (x+width*cos(a),y+rad*cos(t),z+rad*sin(t))
    for k in range(steps):
        for j in range(side):
            p.face([point(k,j),point(k,j+1),point(k+1,j+1),point(k+1,j)],c)
    p.modules.append((start,len(p.f)))

def parked(index):
    p=Painted('ParkCycle'+str(index))
    child=index==3
    city=index in (1,3,6)
    paint=(6,PAINT[index])
    trim=(6,'e5b92b') if child else paint
    # The back tyre is retained by the two chrome rails. Stagger the
    # steerers so the swept grips of neighbouring machines clear each other.
    r=(.32,.31,.326,.23,.315,.328,.309)[index]
    rear=-.39 if child else -.46
    front=(.514,.42,.595,.398,.569,.431,.574)[index]
    b=.055 if child else -.026
    y=.265 if child else .298
    t=.574 if child else .76
    x0=front-.122
    def rod(c,a,b,r=.013,n=5):p.rod(c,a,b,r,n=n,cap=False)
    def bend(c,v,r=.014):
        for a,b in zip(v,v[1:]):rod(c,a,b,r)
    for z in (rear,front):
        # Keep the actual lower contact vertex on the concrete.
        hoop(p,BLACK,0,r,z,r-.026,.024,.026,24,8)
        hoop(p,trim if child or (index==2 and z==front) else PLAIN,0,r,z,r-.061,.013,.013,24,4)
        p.rod(PLAIN,(-.061,r,z),(.061,r,z),.022,n=7)
        for j in range(16):
            a=2*pi*(j+.164*index)/16
            d=.037*(-1 if j%2 else 1)
            rod(WIRE,(d,r+.013*sin(a),z-.013*cos(a)),
                (0,r+(r-.056)*cos(a),z+(r-.056)*sin(a)),.0022,3)
            if child and (j+1)%3==0:
                p.rod((6,('caa665','d37e69','65b1af')[j%5%3]),(0,r+(r-.095)*cos(a),z+(r-.095)*sin(a)),
                      (0,r+(r-.11)*cos(a),z+(r-.11)*sin(a)),.012,.009,6)
        if city:
            end=7 if z==front else 9
            n=len(p.f)
            for j in range(end):
                def at(k,s):
                    a=(k-(5 if z==front else 4))*.288
                    radial=r+.022+(.009 if s==0 else 0)
                    return .036*s,r+radial*cos(a),z+radial*sin(a)
                for side in (-1,0):
                    q=[at(j,side),at(j+1,side),at(j+1,side+1),at(j,side+1)]
                    p.face(q,paint);p.face(q[::-1],WIRE)
            p.modules.append((n,len(p.f)))
    # Bottom bracket, braces and chain, with offset crank and pedal.
    tube=(0,t,-.122)
    crank=(0,y,b)
    rod(paint,crank,tube,.021)
    for s in (-1,1):
        ax=(s*.048,r,rear)
        bend(paint,[(s*.029,y,b),ax,tube],.011)
        bend(trim,[(s*.048,r,front),(s*.028,t-.112,x0+.033),(0,t-.064,x0+.021)],.016)
        rod(BLACK,(.057,r+.03*s,rear),(.057,y+.082*s,b),.004)
        e=(s*.078,y-.097*s,b+.085*s)
        rod(PLAIN,(s*.078,y,b),e,.011)
        p.box(BLACK,s*.118,e[1],e[2],.094,.023,.061)
        p.box((6,'ce8834'),s*.128,e[1],e[2]+.032,.061,.013,.004)
    p.rod(WIRE,(-.086,y,b),(.086,y,b),.024,n=7)
    hoop(p,WIRE,.057,y,b,.082,.011,.009,14,4)
    if city:
        bend(paint,[tube,(0,y+.144,-.054),(0,y+.121,.048),(0,y+.177,.165),(0,t-.021,x0)],.024)
        rod(paint,crank,(0,t-.092,x0+.036),.017)
        z=.5*(rear+b)
        p.box(trim,.063,y+.039,z,.029,.101,b-rear+.07)
    else:
        rod(paint,tube,(0,t,x0),.019)
        rod(paint,crank,(0,t-.102,x0+.038),.026)
    # A tapered saddle, an extended padded bench and an upright rail
    # on the small step-through, a moulded platform on the utility cycle.
    seat=t+(.024 if child else .142)
    rod(PLAIN,tube,(0,seat,-.14),.018)
    if child:
        p.box(paint,0,seat,-.258,.151,.056,.414)
        p.box(BLACK,0,seat+.036,-.258,.153,.023,.414)
        p.box(trim,0,seat+.05,-.305,.154,.008,.074)
        bend(paint,[(-.065,r,rear),(-.065,.74,-.506),(-.04,.781,-.519),
                     (.04,.781,-.519),(.065,.74,-.506),(.065,r,rear)],.01)
    else:
        p.rod(BLACK,(0,seat,-.219),(0,seat+.018,.002),.072,.025,9)
        if city:
            for s in (-1,1):
                bend(PLAIN,[(.054*s,r,rear),(.068*s,r*2+.078,rear-.093),(.068*s,r*2+.08,-.125)],.009)
            for k in range(5):
                z=rear-.093+k*.09
                rod(PLAIN,(-.068,r*2+.08,z),(.068,r*2+.08,z),.006)
    h=(1.034,1.138,.949,.848,.995,1.078,1.041)[index]
    rod(paint,(0,t-.126,x0+.046),(0,t+.048,x0),.024)
    bend(PLAIN,[(0,t+.034,x0),(0,h-.077,x0-.037),(0,h-.04,x0+.029)],.015)
    for s in (-1,1):
        bend(PLAIN,[(0,h-.04,x0+.029),(.085*s,h-.039,x0+.038),
                     (.14*s,h,x0+.012),(.185*s,h,x0-.03)],.011)
        p.rod(BLACK,(.156*s,h,x0-.004),(.226*s,h,x0-.076),.017,n=7)
        bend(WIRE,[(.146*s,h,x0),(.058*s,h-.079,x0+.129),
                   (.021*s,t-.021,x0+.113),(0,t-.115,x0+.027)],.003)
    # Mesh carrier and U-lock. Keep the basket open and see-through.
    if city:
        colour=paint if child else WIRE
        for k in range(4):
            a=.111+.016*k
            b0=front-.051
            c0=front+.123+.026*k
            g=h-.254+k*.061
            bend(colour,[(-a,g,b0),(a,g,b0),(a,g,c0),(-a,g,c0),(-a,g,b0)],.006)
            for s in (-1,1):
                rod(colour,(s*.111,h-.254,b0+.058*k),(s*.159,h-.071,b0+.084*k),.004)
        for s in (-1,1):rod(WIRE,(s*.046,r,front),(s*.103,h-.254,front+.071),.007)
    bend((0,'373843'),[(.086,r+.094,rear),(.096,r+.222,rear+.065),(.06,r+.243,rear+.107),
                       (-.06,r+.243,rear+.107),(-.096,r+.222,rear+.065),(-.086,r+.094,rear)],.009)
    p.box(WIRE,0,r+.094,rear,.185,.022,.034)
    return p.name

def covers():
    for closed in (False,True):
        p=Painted('coveredRack' if closed else 'rack')
        p.frame((0,DECK,0))
        # Stanchions are at the outer corners only. Centre columns
        # behind the row allow a continuous entrance along the pavement.
        for x,z in [(-2.153,-.807),(2.153,-.807),(-2.153,.854),(2.153,.854),(0,-.851)]:
            p.rod(PLAIN,(x,0,z),(x,1.997,z),.033,n=7)
            p.box(WIRE,x,.015,z,.109,.029,.096)
        for j in range(9):
            x=(j-4)*.468
            for s in [-.078,.078]:
                u=x+s
                v=[(u,.022,-.818),(u,.496,-.722),(u,.646,-.619),(u,.641,-.484),(u,.022,-.073)]
                for a,b in zip(v,v[1:]):p.rod(PLAIN,a,b,.013,n=5,cap=False)
        for z in [-.818,-.073]:p.rod(PLAIN,(-2.173,.022,z),(2.171,.022,z),.019,n=6)
        for k in range(12):
            def arc(x,k):
                return x,2.313-.372*(k/6-1)**2,-1.041+k*2.082/12
            row=[arc(-2.255,k),arc(-2.255,k+1),arc(2.255,k+1),arc(2.255,k)]
            p.face(row,(1,'817f76' if closed else '387564'))
            p.face(row[::-1],(0,'494b49' if closed else '345a4e'))
            for x in (-2.19,-1.11,0,1.11,2.19):
                p.rod(WIRE,arc(x,k),arc(x,k+1),.023,n=5,cap=False)
        if closed:
            # Cloth skirts, the scalloped front lip and the posted notice
            # seen on the walk at 54:25. The far side is open to the hedge.
            for s in (-1,1):
                for j in range(12):
                    def edge(i,h):
                        x,y,z=arc(s*(2.184+.024*cos(3*i)),i)
                        return x,y if h else .37+.019*sin(i*4),z
                    q=[edge(j,0),edge(j+1,0),edge(j+1,1),edge(j,1)]
                    p.face(q,(0,'787971'));p.face(q[::-1],(0,'454745'))
            for j in range(60):
                def lip(k,top):
                    return (k*.075-2.25,1.949 if top else 1.724+.045*cos(k*pi/3),1.041+.009*sin(k*2))
                q=[lip(j,0),lip(j+1,0),lip(j+1,1),lip(j,1)]
                p.face(q,(0,'918e86'));p.face(q[::-1],(0,'444745'))
            p.box((0,'eee9dd'),0,1.846,1.065,1.021,.239,.021)
            sign_ko(p,'자전거보관소',(0,'703632'),0,1.847,1.077,.127)
    slab=Painted('RackPlinth')
    slab.box((7,'8d8b7e'),0,DECK-.151,0,4.51,.302,2.036)
    for s in (-1,1):
        slab.box((7,'706e62'),s*1.07,DECK+.001,0,.008,.002,2.036,1)
    for i in range(len(PAINT)):parked(i)

def fill():
    # After placement, the pad, sockets and locked bikes all inherit the
    # resolved rack pose. Separate shells and impacts keep neighbours intact.
    patterns=((0,1,2,4,3,5,6,0,1), (2,5,-1,3,0,-1,1,4,-1),
              (-1,4,0,2,-1,-1,5,6,3), (1,2,-1,-1,0,3,6,-1,4))
    covers_=[i for i in pieces if i['kind']=='CycleRack']
    for j,v in enumerate(covers_):
        o=v['at'];yaw=v['yaw']
        place('RackPlinth',o,yaw,style=95,kind='Paving',limit=137)
        solid(tr((0,DECK-.15,0),o,yaw),(4.51,.30,2.036),'outdoorStone',yaw,kind='KerbStep')
        for i,k in enumerate(patterns[j%4]):
            if k<0:continue
            tag=f'Stored/R{j}/{i}'
            x=(i-4)*.468
            a=tr((x,DECK,0),o,yaw)
            place('ParkCycle'+str(k),a,yaw,style=95,kind='Stored',group=tag,limit=70)
            h=.799 if k==3 else .947
            front=(.514,.42,.595,.398,.569,.431,.574)[k]
            # The narrow central body remains hittable. Do not fill the
            # gap between the steering column and the high open canopy.
            solid(tr((0,h*.5,.173),a,yaw),(.113,h,.624),'metal',yaw,tag,'Stored')
            solid(tr((0,.313,front+.141),a,yaw),(.058,.376,.214),'metal',yaw,tag,'Stored')
    print('RACK SERVICE',len(covers_),sum(i['kind']=='Stored' and i['group'].startswith('Stored/R') for i in pieces))
