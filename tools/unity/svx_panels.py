"""Rebuild the SVX front bulkhead, aperture reveals and curved exterior on measured window, door and wheel datums.
Run with Blender bpy and the Valley Resources folder as argument.
"""
import bpy, math, sys
from pathlib import Path
from collections import defaultdict
from math import sqrt,sin,cos,pi,exp
sys.path.insert(0,str(Path(__file__).resolve().parent))
from svx_press import pressing as back, wall, smooth
bpy.ops.wm.read_factory_settings(use_empty=True)
parts=defaultdict(lambda:([],[]))
def grid(group,style,nu,nv,point):
    verts,faces=parts[group+'_'+style]
    start=len(verts)
    for j in range(nv+1):
        for i in range(nu+1):
            x,y,z=point(i/nu,j/nv)
            verts.append((-x,z,y))
            if j and i:
                a=start+j*(nu+1)+i
                faces.append((a-nu-2,a-nu-1,a,a-1))
def lerp(a,b,t):return a+(b-a)*t
def arch_height(z):
    distance=min(abs(z+1.435),abs(z-1.315))
    return .327+sqrt(max(0,.397**2-distance**2))
def wide(z,h):
    # Match the belt crease to the rolling shoulder, including the small
    # highlight just below the side glazing and the cladding return.
    belt=.0034*exp(-((h-1.139)/.036)**2)-.0036*exp(-((h-.802)/.04)**2)
    return .911-.055*(h-.825)**2-.035*max(0,(z-1.98)/.24)**2-.011*max(0,(-z-.9)/.52)+belt
def trim(h):
    return .013+.013*exp(-((h-.693)/.02)**2)-sum(.009*exp(-((h-y)/.012)**2) for y in (.498,.566))
def fuel_quarter(a,b):
    # Driver's side pressing. Trace the four corners on photos 2 and 4
    # relative to the rear hub and glass belt. A real gap separates the
    # rolled skin, dark painted recess and slightly crowned access door.
    zc,hc=1.171,.957
    rz,rh=.087,.082
    half=(.126,.118)
    samples=[-1,-.962,-.916,-.861,-.793,-.71,-.61,-.43,-.22,0,
             .22,.43,.61,.71,.793,.861,.916,.962,1]
    Z,H=half
    def skin(z,h,relief=0):
        return wide(z,h)+relief,h,z
    def patch(z0,z1,h0,h1,u_knots,v_knots):
        grid('Body','Paint',len(u_knots)-1,len(v_knots)-1,
             lambda u,v:skin(lerp(z0,z1,u_knots[round(u*(len(u_knots)-1))]),
                             lerp(h0,h1,v_knots[round(v*(len(v_knots)-1))])))
    k=[.5+.5*s for s in samples]
    spacing=lambda n:[i/n for i in range(n+1)]
    z0,z1=zc-Z,zc+Z
    h0,h1=hc-H,hc+H
    y0clip,y1clip=.735,1.193
    for l,r,U in ((a,z0,spacing(36)),(z0,z1,k),(z1,b,spacing(25))):
        for bot,top,V in ((y0clip,h0,spacing(7)),(h0,h1,k),(h1,y1clip,spacing(8))):
            if l!=z0 or bot!=h0:patch(l,r,bot,top,U,V)
    # All four sides use the same samples as the surrounding sheet.
    path=[(v,-1) for v in samples[:-1]]+[(1,v) for v in samples[:-1]]
    path+=[(-v,1) for v in samples[:-1]]+[(-1,-v) for v in samples[:-1]]
    path.append(path[0])
    def corner(t,s,margin,depth,dome):
        # Rounded rectangle with a sliding tangent and fixed arc centre.
        if margin is None:return skin(zc+Z*t,hc+H*s)
        w,d=rz+margin,rh+margin
        rr=min(w*.84,d*.84,.022+margin)
        p,q=t*w,s*d
        x,y=max(0,abs(p)-w+rr),max(0,abs(q)-d+rr)
        factor=1-rr/math.hypot(x,y)
        z=zc+p-math.copysign(x*factor,p)
        h=hc+q-math.copysign(y*factor,q)
        return skin(z,h,depth+dome*(1-.56*t*t-.44*s*s))
    def stitch(style,layers):
        grid('Body',style,len(path)-1,len(layers)-1,
             lambda u,v:corner(*path[round(u*(len(path)-1))],*layers[round(v*(len(layers)-1))]))
    edge=(.0033,-.0035,0)
    rim=(-.0024,-.0035,0)
    flat=(-.014,.0007,.0006)
    stitch('Paint',[(None,0,0),(.012,0,0),(.006,-.0003,0),(.0042,-.0014,0),edge])
    stitch('Seal',[edge,(.002,-.011,0),(-.0015,-.011,0),rim])
    stitch('Paint',[rim,(-.003,-.001,0),(-.004,.0002,0),(-.006,.0006,0),flat])
    # Fill with a single connected fan to avoid coplanar decals.
    verts,faces=parts['Body_Paint']
    c=len(verts)
    verts.append((-wide(zc,hc)-.0016,zc,hc))
    for j,(s,t) in enumerate(path):
        x,h,z=corner(s,t,*flat)
        verts.append((-x,z,h))
        if j:faces.append((c,c+j,c+j+1))
    # The small filler caution plate is ahead of the access door.
    def tag(group,h,w,y,lift):
        grid('Body',group,3,2,lambda u,v:skin(1.014+(u-.5)*w,y+(v-.5)*h,lift))
    tag('Seal',.043,.057,.935,.00075)
    tag('Gold',.036,.051,.935,.0012)
    for h in (.926,.934,.943):
        tag('Seal',.0026,.039,h,.00148)
    grid('Body','Gold',5,4,lambda u,v:skin(1.014+(.026-.025*v)*(u-.5)*2,.961+v*.033,.0011))
    tag('Seal',.011,.004,.979,.0014)
    tag('Seal',.004,.004,.969,.0014)

for side in (-1,1):
    spans=[('Left' if side>0 else 'Right',-1.415,-.263)]
    spans+=([('Body',-.257,2.196)] if side>0 else [('Body',-.257,-.228),('Slider',-.222,.987),('Body',.993,2.196)])
    for group,a,b in spans:
        def panel(u,v):
            z=lerp(a,b,u);h=lerp(.735,1.193,v)
            return side*wide(z,h),h,z
        front=group in ('Left','Right')
        if group=='Body' and side>0:
            fuel_quarter(a,b)
        else:
            grid(group,'Paint',max(4,int((b-a)*(47 if front else 28))),21 if front else 12,panel)
        def lower(u,v):
            z=lerp(a,b,u);h=lerp(arch_height(z),.732,v)
            return side*(wide(z,h)+trim(h)),h,z
        # Separate the rear valance at a vertical cut, without a diagonal notch.
        end=b
        if b>1.714:
            b=1.714
            grid(group,'Trim',max(4,int((b-a)*70)),26,lower)
            b=end
            def valance(u,v):
                z=lerp(1.714,b,u);h=lerp(.471,.732,v)
                return side*(wide(z,h)+trim(h)),h,z
            grid(group,'Trim',24,22,valance)
        else:
            grid(group,'Trim',max(4,int((b-a)*70)),26,lower)
        for z in (a,b):
            grid(group,'Seal',3,10,lambda u,v:(side*(wide(z,lerp(arch_height(z),1.19,v))-.044*u),lerp(arch_height(z),1.19,v),z))
        if group!='Body':
            grid(group,'Liner',32,14,lambda u,v:(side*.836,lerp(arch_height(lerp(a,b,u)),1.191,v),lerp(a,b,u)))
            center=b-.128
            grid(group,'Chrome',22,12,lambda u,v:(side*(.912+.021*sin(pi*u)*cos(2*pi*v)),.982+.017*sin(pi*u)*sin(2*pi*v),center+.082*cos(pi*u)))
        if group in ('Left','Right'):
            grid(group,'Seal',8,2,lambda u,v:(side*(wide(lerp(a,b,u),1.19)-.07*v),1.19,lerp(a,b,u)))
    # The jamb continues under the front fender lip, behind the hinge.
    def jamb(u,v):
        z=lerp(-1.502,-1.413,u)
        h=lerp(.731,1.189,v)
        return side*(wide(z,h)-.004-.066*(1-u)**2),h,z
    grid('Body','Paint',12,12,jamb)
    for station in (-1.435,1.315):
        # Only the portion behind the forward door seam moves with the door.
        for group,lo,hi in ([('Left' if side>0 else 'Right',0,1.515)] if station<0 else [('Body',0,2.50),('Body' if side>0 else 'Slider',2.55,pi)]):
            grid(group,'Seal',36,2,lambda u,v:(side*(.927-v*.115),.327+.397*sin(lerp(lo,hi,u)),station+.397*cos(lerp(lo,hi,u))))
# Stamp a tapered pocket into the actual moving skin. Support rings resolve
# both the tight draw beneath the handle and the rolled lower return.
# The inner metal remains clear of the draw. The number, frame, collision
# surface and two original retaining nuts are set with svx_inset.py.
sections=[(-.738,.476),(-.398,.51),(-.222,.605),(.222,.815),(.398,.903),(.738,1.193)]
steps=[14,22,17,22,14]
def samples(axis):
    points=[]
    for j,n in enumerate(steps):
        for k in range(n):
            points.append(lerp(sections[j][axis],sections[j+1][axis],k/n))
    return points+[sections[-1][axis]]
xs,hs=map(samples,(0,1))
hs=sorted(set(hs+[.4763,.477,.4783,.48,.487,.491,.504,.513,.522,.536,.545,.552]))
def gate_edge(h):
    # The hem turns back into the sill on a 76 mm pressed radius.
    return .662+sqrt(max(0,.076**2-max(0,.552-h)**2))
def hem(x,h):
    a=abs(x)
    return math.copysign(a-(.738-gate_edge(h))*smooth((a-.482)/.256),x)
def lift_sheet(u,v):
    h=hs[round(v*(len(hs)-1))]
    x=hem(xs[round(u*(len(xs)-1))],h)
    turn=.0037*(1-smooth(min(.738-abs(xs[round(u*(len(xs)-1))]),h-.476)/.013))
    return x,h,back(x,h)-turn
grid('Tail','Paint',len(xs)-1,len(hs)-1,lift_sheet)
grid('Tail','Liner',32,33,lambda u,v:
    (x:=hem(lerp(-.736,.736,u),h:=lerp(.476,1.191,v)),h,wall(x,h)-.067-.019*(1-smooth((abs(x)-.29)/.21))*smooth((h-.476)/.088)*(1-smooth((h-.864)/.143))))
# Lips of the two number lamps. Their shadows now fall inside the recess.
for side in (-1,1):
    def lip(u,v):
        x=side*lerp(.104,.194,u)
        h=.861+.014*v
        return x,h,back(x,h)+.002+.004*sin(u*pi)**.55
    grid('Tail','Seal',12,3,lip)
    grid('Tail','Clear',10,3,lambda u,v:(x:=side*lerp(.112,.186,u),h:=.864+.007*v,back(x,h)+.007+.001*sin(v*pi)))
for side in (-1,1):
    def folded(u,v):
        h=hs[round(v*(len(hs)-1))]
        x=gate_edge(h)
        return side*x,h,back(x,h)-.00368-.064*u
    grid('Tail','Seal',3,len(hs)-1,folded)
    def threshold(u,v):
        # Fixed rounded body lips and shaded weatherstrip stay with the van.
        x=.664+.08*sin(.5*pi*v)
        h=.556-.08*cos(.5*pi*v)
        return side*lerp(x,.744,u),h,lerp(back(x,h)-.004,back(.744,h)+.009,u)
    for u0,u1,style in [(0,.018,'Seal'),(.018,.98,'Trim')]:
        grid('Body',style,5,18,lambda u,v:threshold(lerp(u0,u1,u),.968*v))
    # Join the lower quarter to the fixed D pillar. The quarter rolls
    # inwards from the side panel, rather than ending inside its edge.
    def corner(u,v):
        h=lerp(.735,1.193,v)
        return (side*lerp(.743,wide(2.196,h),sin(u*pi/2)),h,
                lerp(back(.743,h),2.196,1-cos(u*pi/2)))
    grid('Body','Paint',16,22,corner)
    # Follow the glass least-squares surface in starex-refine24.py.
    # Leave the rubber return on the body when the liftgate swings up.
    def pillar(u,v):
        h=lerp(1.193,1.85,v)
        x=.743-.028*v
        outer=max(x+.012,.902-.105*(h-1.12)-.18*(h-1.12)**2-.012)
        inner=2.36855-.01865*h-.048024*h*h-.14350*x*x
        inner+=(back(.743,1.193)-2.1989)*(1-v)
        return (side*lerp(x,lerp(wide(2.196,h),outer,min(v*9,1)),sin(u*pi/2)),
                h,lerp(inner,2.196-.093*v*v,1-cos(u*pi/2)))
    grid('Body','Paint',16,24,pillar)
    # Keep the double return intact where the upper rear panel curls
    # over the roof gutter. Outer silhouette measured at x=.729,y=1.852.
    def crown(u,v):
        a=pi*.5*v
        x=side*(.699+.032*cos(a))
        h=1.847+.041*sin(a)+.005*sin(pi*u)
        z=lerp(-.61,2.145,u)-.009*v
        return x,h,z
    grid('Body','Paint',50,12,crown)
    # Return the rear glazing lip into the rounded D post, retaining the
    # original roof and fixed quarter-window datums at each end.
    # Bridge to the measured rear glass seal. It terminates at z=2.167;
    # an unjoined pair of tapering planes showed a line of sky here.
    def quarter_return(u,v):
        x,h,z=pillar(1,v)
        t=h-1.12
        glass_edge=.89-.105*t-.18*t*t
        return side*lerp(abs(x),glass_edge-.006,u),h,lerp(z,2.148,u)
    grid('Body','Paint',5,24,quarter_return)
    grid('Body','Seal',3,24,lambda u,v:
        (side*(abs(quarter_return(1,v)[0])+.003*u),quarter_return(1,v)[1],2.144+.024*u))
    def return_seal(u,v):
        x,h,z=pillar(0,v)
        return x-side*.016*u,h,z-.048*u
    grid('Body','Seal',4,24,return_seal)
    # The liftgate and rear quarter are separate lamp halves. Project the
    # rubber bed back onto each compound panel and roll the lens edge into
    # that bed. The old floating 32 mm sheet cast a dotted strip of shadow.
    def lens_point(run,h,rise):
        # Unwrapped distance around the corner, not a projection on the
        # tail plane. Run .743 is the gate split and .906 the quarter return.
        if run<=.743:
            return side*run,h,back(run,h)+rise
        if run<.906:
            angle=(run-.743)/.163*(pi/2)
            a=wide(2.196,h)-.743
            b=back(.743,h)-2.196
            s=sin(angle); c=cos(angle)
            norm=math.hypot(b*s,a*c)
            x=.743+a*s+rise*b*s/norm
            z=2.196+b*c+rise*a*c/norm
            return side*x,h,z
        z=2.196-(run-.906)
        return side*(wide(z,h)+rise),h,z
    for group,x0,x1 in [('Tail',.418,.7375),('Body',.7445,1.039)]:
        def lamp(u,v,style):
            run=lerp(x0,x1,u)
            # A low, tapered clear half flows into the crimson wraparound.
            f=sqrt(max(.002,1-max(0,(.696-run)/.278)**2.54-max(0,(run-.88)/.159)**2))
            bend=smooth((run-.755)/.164)
            cut=-.008+.104*bend+.007*(min(run,.78)-.64)/.22
            t=(v+.1)/.123 if style=='Ruby' else (v-.025)/.075
            if style=='Ruby':v=lerp(-.1,cut-.00125,t)
            elif style=='Clear':v=lerp(cut+.00125,.102,t)
            h=1.021+v*f*(.832+.18*smooth((run-.493)/.216))-.021*smooth((run-.746)/.194)
            rim=min((1-u)*(x1-x0),u*(x1-x0),(.107-abs(v))*f)
            turn=smooth(max(rim,0)/.019)
            depth=.0046+.0098*sqrt(max(0,1-(1-turn)**2))+.007*(1-(v/.111)**2)
            facet=0 if style=='Seal' else .0026+.0011*sin(pi*t)+.00024*cos(403*run)*cos(319*h)
            return lens_point(run,h,depth+facet)
        for style,lo,hi in [('Seal',-.107,.107),('Ruby',-.1,.023),('Clear',.025,.1)]:
            pad=0 if style=='Seal' else .0032/(x1-x0)
            # Separate optical halves retain independent break events. Leave
            # the bumper reflectors, seals and the lamp base on the body.
            finish=style
            if style!='Seal' and not (group=='Tail' and style=='Ruby' and side<0):
                finish+=('_L' if side>0 else '_R')
            grid(group,finish,37 if group=='Tail' else 43,16,
                lambda u,v:lamp(lerp(pad,1-pad,u),lerp(lo,hi,v),style))
        for edge in (0,1):
            def cap_end(u,v):
                x,h,z=lamp(edge,lerp(-.107,.107,v),'Seal')
                reach=x1 if edge else x0
                return lens_point(reach,h,lerp(math.hypot(x-lens_point(reach,h,0)[0],
                                                           z-lens_point(reach,h,0)[2]),-.001,u))
            grid(group,'Seal',2,18,cap_end)
            grid(group,'Seal',43 if group=='Body' else 37,2,
                lambda u,v:lens_point(lerp(x0,x1,u),lamp(u,lerp(-.107,.107,edge),'Seal')[1],.0053-.006*v))
grid('Tail','Seal',36,2,lambda u,v:(x:=lerp(-.662,.662,u),.476,back(x,.476)-.00368-.064*v))
# Closed cabin. Local +X is the driver's door, +Z the rear of the van.
# Keep this separate from the moving glove drawer, hood, pedals and wheel.
def soft(t):
    t=max(0,min(1,t));return t*t*(3-2*t)
def tube(group,style,path,radius,sides=8):
    from mathutils import Vector
    loop=[]
    for i,coord in enumerate(path):
        p=Vector(coord)
        t=(Vector(path[min(len(path)-1,i+1)])-Vector(path[max(i-1,0)])).normalized()
        a=t.cross(Vector((0,0,1)) if abs(t.z)<.86 else Vector((0,1,0))).normalized()
        b=t.cross(a)
        if loop and loop[-1][1].dot(a)<0:a=-a;b=-b
        r=radius if isinstance(radius,(int,float)) else radius[i]
        loop.append((p,a,b,r))
    def section(u,v):
        p,a,b,r=loop[round(u*(len(loop)-1))]
        return p+r*(a*cos(v*2*pi)+b*sin(v*2*pi))
    grid(group,style,len(loop)-1,sides,section)
def section_grid(group,style,nu,profiles,point):
    grid(group,style,nu,len(profiles)-1,lambda u,v:point(u,*profiles[round(v*(len(profiles)-1))]))
# Continuous firewall across the driver's and passenger's footwells with
# a recessed toe board behind the separate pedals. Photo 20 shows this bend.
section_grid('Body','Cowl',30,[(.349,-1.14),(.369,-1.22),(.398,-1.291),(.49,-1.345),(.68,-1.357),(.83,-1.34),(1.069,-1.32),(1.12,-1.354)],
    lambda u,h,z:(x:=lerp(-.811,.811,u),h,z+.048*(x/.811)**4))
def brow(u,v):
    x=lerp(-.816,.816,u)
    z=lerp(-1.137,-1.49+.066*x*x,v)
    h=1.046+.044*exp(-((x-.42)/.32)**2)+.251*soft((v-.13)/.87)-.018*x*x
    return x,h,z
grid('Body','Cowl',36,15,brow)
# Set a broad, shallow demister channel into each half of the padded cowl.
for side in (-1,1):
    for step in range(3):
        def vent(u,v):
            x,y,z=brow(.5+side*(.057+.304*u),.50+.041*step+.016*v*min(1,u*25,(1-u)*25))
            return x,y+.002,z+.002
        grid('Body','Seal',30,1,vent)
    # Side cheeks behind the end vents and return lips along the front sills.
    grid('Body','Cowl',8,12,lambda u,v:(side*(.792+.045*(1-u)),.362+v*.722,-1.417+u*.312))
    for axle in (-1.435,1.315):
        def hood(u,v):
            z=axle+.437*cos(pi*u)
            y=.327+.437*sin(pi*u)
            return side*(.61+.206*v),y,z
        grid('Body','Cowl',40,4,hood)
        grid('Body','Cowl',40,6,lambda u,v:(side*(.603+.007*v),lerp(.324,hood(u,0)[1],v),hood(u,0)[2]))
        grid('Body','Seal',40,2,lambda u,v:(side*lerp(.817,.856,v),.327+(.437-.04*v)*sin(pi*u),axle+(.437-.04*v)*cos(pi*u)))
    # Bridge from the windscreen laminate to the side glass, with a shadow line.
    def post(u,v):
        y=1.187+.673*v
        t=soft((y-1.30)/.54)
        outer=.902-.105*(y-1.12)-.18*(y-1.12)**2-.011*(1-t)
        z=min(1.418,.66+(1.852-y)/.77)
        x=.76-.097*t
        front=1.419-1.47*(max(1.303,y)-1.303)
        return side*lerp(outer,x,u),y,-lerp(z,front,u)-.017*sin(pi*u)
    grid('Body','Paint',9,24,post)
    grid('Body','Cowl',9,24,lambda u,v:(p:=post(u,v))[0:1]+(p[1],p[2]+.026))
    tube('Body','Seal',[post(.98,i/22) for i in range(23)],.005)
    # The side skin and crowned roof follow the polynomial of starex-refine24.
    def rail(u,v):
        z=lerp(-.679,2.189,u)
        h=1.866-.020*((.65-z)/1.85)**2
        t=h-1.12
        x=.902-.105*t-.18*t*t-.018*soft((z-1.65)/.59)
        return side*(x+.002-.014*v),h-.019+.027*v,z
    grid('Body','Paint',48,5,rail)
    tube('Body','Seal',[rail(i/40,.26) for i in range(41)],.004)
def header(u,v):
    x=lerp(-.71,.71,u)
    return x,lerp(1.82-.036*(x/.71)**6,1.935-.076*(x/.71)**4,v),lerp(-.731+.02*x*x,-.638,v)-.014*sin(pi*v)
grid('Body','Paint',42,7,header)
grid('Body','Cowl',42,5,lambda u,v:(p:=header(u,v))[0:1]+(p[1]-.012,p[2]+.025))
# Rear scuff plate closes the original 14 cm gap at the back of the rubber mat.
section_grid('Body','Liner',42,[(.346,1.893),(.365,1.95),(.366,2.084),(.407,2.148),(.435,2.159),(.443,2.222),(.321,2.224)],
    lambda u,h,z:(lerp(-.81,.81,u),h,z))
for i in range(4):
    tube('Body','Seal',[(-.69,.444,2.166+i*.014),(.69,.444,2.166+i*.014)],.003)
for side in (-1,1):
    # Moulded liner follows the outside of the rear bench. The right
    # sliding door has its own liner; keep the full aperture unobstructed.
    start=-.257 if side>0 else .993
    def wall(z,h):
        arch=soft((z-.975)/.17)*soft((1.748-z)/.18)
        arch*=1-soft((h-.641)/.125)
        rear=soft((z-1.66)/.51)
        relief=.009*soft((h-.51)/.037)*(1-soft((h-.977)/.044))
        return side*(.814-.083*rear-.097*arch-relief+.010*soft((h-1.07)/.121))
    def liner(u,v):
        z=lerp(start,2.18,u)
        h=lerp(.351,1.193,v)
        return wall(z,h),h,z
    grid('Body','Liner',30,16,liner)
    grid('Body','Seal',30,3,lambda u,v:
         (lerp((p:=liner(u,1))[0],side*.88,v),1.191+.005*sin(pi*v),p[2]))
    grid('Body','Liner',30,2,lambda u,v:(lerp((p:=liner(u,0))[0],side*.675,v),.356+.007*v,p[2]))
    grid('Body','Liner',5,18,lambda u,v:(lerp((p:=liner(0,v))[0],side*.873,u),p[1],start))
    grid('Body','Liner',8,18,lambda u,v:(lerp((p:=liner(1,v))[0],side*.859,u),p[1],2.18-.048*u))
    for height in (.504,.992):
        tube('Body','Seal',[(wall(z,height)-side*.001,height,z) for z in
             [lerp(start+.015,2.166,k/35) for k in range(36)]],.0024,6)
    # Fold the upper weatherstrip into the inside of the D post.
    grid('Body','Liner',8,16,lambda u,v:(lerp(side*(.729-.031*v),quarter_return(1,v)[0],u),
          1.193+.657*v,lerp(2.18-.107*v,2.132,u)))
# Rounded rear plastics. Continue the section all the way to the wheel lip
# and turn the upper edge into the two cheeks of the liftgate opening.
def bumper(x,v):
    return 2.395-.045*(x/.744)**4-.058*abs(2*v-1)**3
grid('Body','Trim',54,16,lambda u,v:(x:=lerp(-.744,.744,u),.257+.214*v,bumper(x,v)))
for start_v in (0,1):
    grid('Body','Trim',54,3,lambda u,v:(x:=lerp(-.744,.744,u),.257+.214*start_v,lerp(bumper(x,start_v),2.11,v)))
for side in (-1,1):
    def sweep(u,v):
        x=.744+(.174-.029*abs(2*v-1)**3)*sin(u*pi/2)
        h=.257+.214*v
        z=lerp(2.154,bumper(.744,v),cos(u*pi/2))
        return side*x,h,z
    grid('Body','Trim',19,16,sweep)
    def skirt(u,v):
        h=.257+.214*v
        z=lerp(1.714,2.154,u)
        lift=.07*(1-soft(u))
        h+=lift*(1-v)
        w=lerp(wide(z,h)+trim(h),abs(sweep(1,v)[0]),soft(u))
        return side*w,h,z
    grid('Body','Trim',23,16,skirt)
    for upper in (0,1):
        grid('Body','Trim',20,2,lambda u,v:(p:=sweep(u,upper))[0:2]+(lerp(p[2],2.12,v),))
        grid('Body','Trim',16,3,lambda u,v:(side*lerp(abs((p:=skirt(u,upper))[0]),.777,v),p[1],p[2]))
    def cap(u,v):
        h=lerp(.471,.732,v)
        x=lerp(.744,wide(2.196,h)+trim(h),sin(u*pi/2))
        return side*x,h,lerp(back(.744,h)+.009,2.196,1-cos(u*pi/2))
    grid('Body','Trim',14,14,cap)
    grid('Body','Seal',4,12,lambda u,v:(side*.744,.471+.262*v,lerp(2.15,cap(0,v)[2],u)))
    grid('Body','Trim',16,4,lambda u,v:(side*lerp(abs((p:=cap(u,0))[0]),abs((q:=sweep(u,1))[0]),v),.471,lerp(p[2],q[2],v)))
    for style,tall,offset in [('Seal',.025,.0015),('Ruby',.017,.0045)]:
        def reflector(u,v):
            x=lerp(.538,.702,u)
            h=.366+tall*(2*v-1)*sqrt(max(.01,1-(2*u-1)**8))
            return side*x,h,bumper(x,(h-.257)/.214)+offset+.003*sin(pi*v)
        grid('Body',style,20,6,reflector)
    # Rear quarter inner reveals stay in the van when the liftgate opens.
    def jamb(u,v):
        h=lerp(1.188,1.853,v)
        x=lerp(.744,.713,v)
        z=2.36855-.01865*h-.048024*h*h-.14350*x*x
        return side*(x-.015*u),h,z-.071*u
    grid('Body','Liner',6,18,jamb)
    tube('Body','Seal',[jamb(.67,k/20) for k in range(21)],.012)
    grid('Body','Seal',3,16,lambda u,v:(side*(.736+.005*u),.441+.757*v,lerp(2.141,back(.743,.441+.757*v),u)))
    # Curved rail caps terminate into the rear post, not an exposed plane.
    tube('Body','Seal',[(side*(.7295-.007*smooth((k-50)/6)),1.854+.005*sin(pi*k/56),lerp(-.58,2.135,k/56)) for k in range(57)],.0046,8)
    grid('Body','Seal',4,4,lambda u,v:(side*(.707+.023*u),1.806+.047*v,2.082+.075*u))
    # Return flange across the top of the moving gate and lower edge of the glass.
    grid('Tail','Liner',4,18,lambda u,v:(side*(.717-.011*u),h:=lerp(1.186,1.842,v),2.36855-.01865*h-.048024*h*h-.14350*.717**2-.034*u))
    grid('Tail','Paint',4,16,lambda u,v:(side*(.74-.036*v),h:=lerp(1.188,1.846,v),2.36855-.01865*h-.048024*h*h-.14350*(.74-.036*v)**2-.031*u))
def tread(u,v):
    x=lerp(-.366,.366,u)
    h=.447+.020*(2*v-1)*sqrt(max(.01,1-(2*u-1)**16))
    return x,h,bumper(x,(h-.257)/.214)+.004+.002*sin(pi*4*v)**4
grid('Body','Seal',32,28,tread)
grid('Body','Liner',32,8,lambda u,v:(x:=lerp(-.72,.72,u),1.839+.044*v+.056*(1-(x/.72)**2),2.093+.057*v))
def crown_return(u,v):
    x=lerp(-.718,.718,u)
    bow=1-(x/.718)**2
    h=1.847+(.033+.093*bow)*sin(v*pi*.5)
    z=2.132+.061*bow-.063*(1-cos(v*pi*.5))
    return x,h,z
grid('Body','Paint',52,13,crown_return)
# Continuous rubber channel over the opening to join the D posts.
tube('Body','Seal',[(x:=lerp(-.706,.706,i/48),1.844+.004*(1-(x/.706)**2),2.175-.098*x*x) for i in range(49)],.007,8)
grid('Tail','Liner',28,4,lambda u,v:(x:=lerp(-.719,.719,u),1.845,2.17-.1435*x*x-.045*v))
grid('Tail','Liner',38,6,lambda u,v:(x:=lerp(-.737,.737,u),1.19+.014*v,lerp(back(x,1.19)-.067,2.268-.144*x*x,v)))
# Rear-view wiper parks just above the rubber lip. The spindle originates
# in the painted panel, the arm and squeegee both follow the glass curvature.
def glass(x,h):return 2.36855-.01865*h-.048024*h*h-.14350*x*x
tube('Tail','Seal',[(-.061,1.166,back(.061,1.166)-.005),(-.061,1.166,2.32),(-.061,1.166,2.331)],[.021,.023,.015],14)
tube('Tail','Seal',[(-.061,1.166,2.321),(.065,1.249,2.306),(.202,1.332,glass(.202,1.332)+.034),(.278,1.351,glass(.278,1.351)+.024)],[.013,.011,.009,.008],10)
for style,rise,r in [('Seal',.009,.0065),('Trim',.017,.005)]:
    tube('Tail',style,[(x:=lerp(.036,.506,k/24),h:=lerp(1.341,1.358,k/24),glass(x,h)+rise) for k in range(25)],r,7)
tube('Tail','Seal',[(.275,1.351,glass(.275,1.351)+.01),(.275,1.351,glass(.275,1.351)+.028)],.012,10)
# Cut vinyl and name stamps follow the replacement door skin. All artwork
# remains below the 1.193 m glass sill, including its stroke thickness.
letters={
 'S':['111','100','111','001','111'],'V':['101','101','101','101','010'],
 'X':['101','101','010','101','101'],'T':['111','010','010','010','010'],
 'U':['101','101','101','101','111'],'R':['110','101','110','101','101'],
 'B':['110','101','110','101','110'],'O':['111','101','101','101','111'],
 'I':['111','010','010','010','111'],'N':['101','111','111','111','101'],
 'E':['111','100','110','100','111'],'C':['111','100','100','100','111'],
 'L':['100','100','100','100','111'],'A':['010','101','111','101','101']}
def stamp(group,finish,text,size,point):
    for j,c in enumerate(text):
        if c==' ':continue
        for row,stroke in enumerate(letters[c]):
            col=0
            while col<3:
                if stroke[col]=='0':
                    col+=1
                    continue
                end=col+1
                while end<3 and stroke[end]=='1':end+=1
                grid(group,finish,1,1,lambda u,v:point(size*(j*4+lerp(col,end,u)+.13*(4-row+v)),size*(4-row+v)))
                col=end
for side,group in [(1,'Left'),(-1,'Right')]:
    def skin(z,h,offset):return side*(wide(z,h)+offset),h,z
    def graphic(style,corners,lift):
        def vinyl(u,v):
            z,h=(lerp(lerp(a,b,u),lerp(d,c,u),v) for a,b,c,d in zip(*corners))
            return skin(z,h,lift)
        grid(group,style,20,22,vinyl)
    graphic('Seal',[(-1.032,.887),(-1.027,.885),(-.653,1.177),(-1.016,1.177)],.002)
    graphic('Trim',[(-.924,.982),(-.919,.981),(-.705,1.177),(-1.009,1.177)],.003)
    graphic('Gold',[(-1.054,.945),(-.932,1.02),(-1.016,1.177),(-1.139,1.098)],.004)
    stamp(group,'Clear','SVX',.0044,lambda z,h:skin(-.777+side*(z-.025),1.14+h,.005))
    stamp(group,'Seal','TURBO INTERCOOLER',.0043,lambda z,h:skin(-.958+side*(z-.143),.765+h,.003))
# Weatherstrip follows the gate opening all the way around the bottom.
strip_path=[]
for side in (-1,1):
    strip_path.extend([(side*.741,h:=lerp(1.19,.551,k/18),back(.741,h)-.001)
                        for k in (range(19) if side<0 else range(18,-1,-1))])
    if side==-1:
        for turn in (-1,1):
            for i in (range(1,18) if turn<0 else range(17,0,-1)):
                theta=i*pi/34
                x=turn*(.662+.079*cos(theta))
                h=.551-.078*sin(theta)
                strip_path.append((x,h,back(x,h)+.0004))
            if turn<0:
                for i in range(1,44):
                    x=lerp(-.662,.662,i/44)
                    strip_path.append((x,.473,back(x,.473)-.0011))
tube('Body','Seal',strip_path,.00365,8)
# Tail hardware, photo 4. Closed black gasket behind the lamp lenses.
stamp('Tail','Chrome','SVX',.0057,lambda x,h:(.642-x,.789+h,back(.642-x,.789+h)+.004))
for side in (-1,1):
    tube('Tail','Chrome',[(side*.031,1.06,back(.031,1.06)+.003),(side*.031,1.09,back(.031,1.09)+.004)],.003)
tube('Tail','Chrome',[(x:=.057*cos(2*pi*i/40),y:=1.075+.033*sin(2*pi*i/40),back(x,y)+.005) for i in range(41)],.003,6)
tube('Tail','Chrome',[(.031,1.06,back(.031,1.06)+.005),(-.031,1.09,back(.031,1.09)+.005)],.004)
tube('Tail','Seal',[(0,.942,back(0,.942)+.001),(0,.942,back(0,.942)+.011)],.014,12)
tube('Tail','Chrome',[(0,.942,back(0,.942)+.01),(0,.942,back(0,.942)+.012)],.009,12)

# Front bumper rolled along a common curve, matching the scan on the
# shoulders. Photo 38 has four openings, two raked ribs and a matte
# charcoal surround. Keep the centre clear for the original registration.
def camber(x):
    return .125*x*x+.21*x**4
# At the former hard x=.542 cut the replacement centre could overhang
# the low shoulder by 44 mm. Blend each ring into the measured FBX
# section at the inner edge of each original fog surround. The 9 mm
# overlap is inset under the scan, not another flat strip along the edge.
def nose(u,h,z,y_end,left_depth,right_depth):
    x=lerp(-.512,.512,u)
    t=soft((abs(x)-.266)/.237)
    height=lerp(h,y_end,t)
    recess=.022*soft((h-.327)/.037)*soft((.57-h)/.039)*soft((.254-abs(x))/.086)
    depth=z-camber(x)-recess
    # Depth columns below are from opposite X stations on the original
    # asymmetric shell, at the exact x = +/-503 mm masking boundary.
    end_depth=right_depth if x>0 else left_depth
    depth+=t*(end_depth+.001-(z-camber(.503)))
    depth-=.005*soft((abs(x)-.503)/.009)
    return x,height,-depth
profile=[(.297,2.122,.297,2.116,2.116),(.313,2.209,.313,2.216,2.2012),
         (.317,2.232,.317,2.2185,2.2081),(.323,2.251,.322,2.2206,2.2128),
         (.331,2.275,.331,2.2234,2.2181),(.341,2.284,.341,2.2251,2.2217),
         (.353,2.290,.352,2.2253,2.2247),(.356,2.296,.356,2.2265,2.227),
         (.360,2.303,.36,2.2314,2.2327),(.364,2.308,.364,2.2403,2.2451),
         (.368,2.312,.368,2.2487,2.2555),(.372,2.314,.372,2.2561,2.2609),
         (.376,2.316,.376,2.2593,2.2635),(.383,2.316,.383,2.2609,2.2646),
         (.398,2.312,.398,2.2571,2.2608),(.426,2.307,.426,2.248,2.2521),
         (.463,2.31,.463,2.2528,2.2582),(.49,2.316,.49,2.2591,2.2663),
         (.517,2.321,.517,2.2651,2.2717),(.535,2.322,.535,2.2676,2.2727),
         (.546,2.319,.552,2.2675,2.2721),(.556,2.313,.568,2.266,2.2679),
         (.564,2.304,.577,2.2623,2.2594),(.567,2.296,.582,2.2587,2.2506),
         (.568,2.293,.583,2.2578,2.2453),(.569,2.29,.584,2.2569,2.2124),
         (.57,2.288,.585,2.2559,2.2094),
         (.574,2.259,.59,2.2481,2.1988),(.575,2.203,.59,2.155,2.155)]
lip=[(.664,2.197,.659,2.1874,2.1946),(.666,2.268,.671,2.1861,2.195),
     (.668,2.293,.682,2.1894,2.1948),(.67,2.297,.687,2.1967,2.1972),
     (.671,2.301,.689,2.2057,2.2048),(.672,2.303,.69,2.21,2.2123),
     (.673,2.304,.6915,2.2114,2.2143),(.674,2.305,.692,2.2444,2.2146),
     (.675,2.306,.693,2.2496,2.2152),
     (.677,2.308,.694,2.2521,2.2527),(.687,2.314,.703,2.2555,2.2605),
     (.698,2.316,.711,2.2546,2.2597),(.708,2.312,.715,2.2539,2.259),
     (.721,2.304,.721,2.248,2.253)]
# Add one ring exactly on the shoulder datum so interpolation never skips
# across the outer overlap, even after FBX tessellation.
def shoulder(u,*ring):
    x=abs(2*u-1)
    q=.503*min(1,x*41/40)+.009*max(0,x*41-40)
    return nose(.5+(.5 if u>.5 else -.5)*q/.512,*ring)
for bands in (profile,lip):
    section_grid('Body','Apron',82,bands,shoulder)
    for side in (0,1):
        section_grid('Body','Apron',3,bands,
            lambda u,*ring: (p:=nose(side,*ring))[:2]+(p[2]+.021*u,))
# Round each visible edge over a curved path from the screen to the lip.
for sign in (-1,0,1):
    def pier(u,v):
        h=.556+.135*v
        cx=(.274+.041*v)*sign
        r=.016+.010*(1-soft(v/.26))+.008*soft((v-.75)/.25)
        t=(u-.5)*pi
        x=cx+r*sin(t)
        return x,h,-(2.276+.026*cos(t)+.003*(1-v))+camber(x)
    grid('Body','Apron',12,14,pier)
    for side in (-1,1):
        grid('Body','Apron',4,14,lambda u,v:(p:=pier((side+1)/2,v))[0:2]+(p[2]+.074*u,))
# Vertical baffle and extruded honeycomb behind the lower intakes.
grid('Body','Seal',36,2,lambda u,v:(x:=lerp(-.563,.563,u),.542+.15*v,-2.17+camber(x)))
for line in range(7):
    for col in range(-21,22):
        px=(col+.5*(line%2))*.026
        if abs(px)>.541:continue
        py=.554+.02248*line
        def cell(u,v):
            t=pi/6+2*pi*u
            x=px+(.01525-.0025*v)*cos(t)
            return (x,py+(.01525-.0025*v)*sin(t),-2.219+camber(x)+v*.006)
        grid('Body','Liner',6,1,cell)
# Inside of front wings and upper carrier. These rolled edges remain
# visible when the bonnet tilts up. Photo 34 supplies the fastener layout.
for s in (-1,1):
    def rail(u,v):
        # Lamp housings begin at z=1.973. Keep the flange behind both
        # housings, including the rolled edge and the three screw heads.
        z=1.493+v*.462
        d=z-1.91
        sh=.636-.111*soft((z-1.82)/.141)
        x=lerp(sh,.788-.119*soft((z-1.70)/.31),u)
        h=1.1074-.102*x*x-.526*d-.215*d*d-.474*d**3-.015*u
        return s*x,h,-z
    grid('Body','Paint',10,30,rail)
    grid('Body','Liner',5,30,lambda u,v:(p:=rail(0,v))[0:1]+(p[1]-.091*u,p[2]))
    tube('Body','Seal',[rail(.045,j/29) for j in range(30)],.0035)
    for h in (.18,.675,.915):
        x,y,z=rail(.21,h)
        tube('Body','Chrome',[(x,y,z),(x,y+.006,z)],.0095,6)
    def sill(u,v):
        x=.065+.503*u
        y=.827-.022*x*x
        return s*x,y-.007*v,-2.175+.058*v+.177*x*x
    grid('Body','Paint',24,3,sill)
    grid('Body','Paint',24,5,lambda u,v:(p:=sill(u,0))[0:1]+(p[1]-.061*v,p[2]+v*.008))
    for x in (.261,.409):
        a,h,z=sill((x-.065)/.503,.40)
        tube('Body','Seal',[(a,h,z),(a,h+.007,z)],.011,8)
# Hydroformed duct on the moving bonnet. Positive x faces the driver.
# Centre of the scan's duct x=.204, mouth z=-2.061, crown ~61 mm.
def deck_h(x,z):
    d=z-1.91
    return 1.12580-.1171*x*x+.0517*x**4-.52555*d-.20781*d*d-.4836*d**3
def scoop(u,v):
    z=lerp(1.753,2.061,v)
    half=.152+.042*v
    s=2*u-1
    x=.203+s*half
    crest=.072*soft((v-.04)/.86)
    closing=soft((1-abs(s))/.25)
    z-=.013*s**6*soft((v-.77)/.23)
    return x,deck_h(x,z)-.0033+crest*closing*(1-.038*s*s),-z
grid('Hood','Paint',72,35,scoop)
def throat(u,v):
    x,h,z=scoop(u,1)
    return x,h-v*.006,z+v*.008
grid('Hood','Paint',72,3,throat)
grid('Hood','Seal',72,5,lambda u,v:(p:=throat(u,1))[0:1]+(lerp(p[1],deck_h(p[0],-p[2])-.007,v),p[2]+.013*v,))
grid('Hood','Paint',48,6,lambda u,v:(x:=.203+(2*u-1)*(.154+.018*v),deck_h(x,z:=2.039+.055*v)+.0026-.0056*soft(v),-z))
# Stiffening ribs and textured underside liner behind the induction duct.
for sign in (-1,1):
    def rib(u,v):
        z=1.565+.534*v
        x=sign*(.568-.131*v+.019*cos(2*pi*u))
        return x,deck_h(x,z)-.033-.017*sin(2*pi*u),-z
    grid('Hood','Liner',10,17,rib)
def felting(u,v):
    z=1.574+v*.497
    x=(2*u-1)*(.549-.141*v-.022*abs(2*v-1)**8)
    return x,deck_h(x,z)-.027-.012*abs(x/.545)**2,-z
grid('Hood','Liner',36,19,felting)
for u in (.094,.361,.639,.906):
    for v in (.098,.874):
        x,y,z=felting(u,v)
        tube('Hood','Seal',[(x,y+.002,z),(x,y-.004,z)],.009,8)
tube('Hood','Chrome',[(x:=.203+.142*math.cos(pi*k/20),deck_h(x,2.057)+.034,-2.057) for k in range(21)],.002,6)
tube('Hood','Seal',[scoop(.076+.848*k/38,.676) for k in range(39)],.00085,6)
for s in (0,1):
    tube('Hood','Seal',[scoop(.005+.99*s,.68+.31*k/20) for k in range(21)],.0014,6)

for name,(vertices,faces) in parts.items():
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces);mesh.update()
    # Panels on opposite sides have reversed parameterizations. Aim
    # their normals out from the shell, and the lining into the cabin.
    for poly in mesh.polygons:
        c=poly.center
        if name.startswith('Hood_'):
            dot=poly.normal.z
        elif name.endswith('_Apron'):
            dot=-poly.normal.y
        elif c.y < -2.2:
            dot=-poly.normal.y
        elif name.endswith('_Cowl'):
            dot=poly.normal.y if c.y < -1.2 else -poly.normal.x*c.x
        elif name.startswith(('Body_Ruby_', 'Body_Clear_')):
            roll=smooth((abs(c.x)-.751)/.111)
            dot=poly.normal.y*(1-roll)+poly.normal.x*c.x*roll
        elif ('_Ruby' in name or '_Clear' in name) or name.startswith('Tail_'):
            dot=poly.normal.y
        elif c.y>2.2 and abs(c.x)<.75:
            dot=poly.normal.y
        else:
            dot=poly.normal.x*c.x
        if name.endswith('_Liner'):dot=-dot
        if not name.endswith(('_Seal','_Chrome','_Cowl')) and dot<-.001:poly.flip()
        poly.use_smooth=True
    mesh.update()
    print("SVX",name,len(mesh.vertices),len(mesh.polygons))
    assert all(math.isfinite(a) for p in vertices for a in p),name
    assert max(abs(p[0]) for p in vertices)<.965 and max(p[1] for p in vertices)<2.41,name
    ob=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(ob)
bpy.ops.export_scene.fbx(filepath=str(Path(sys.argv[-1])/'SVXPanels.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
