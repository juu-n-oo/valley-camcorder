"""Poured return ramp and entry landing seen at 57:40–58:12.
The film establishes the bend, flanking cheek and stainless top rails.
The length and slope match the actual game slab, not a surveyed address.
"""
from block_shell import Painted
from block_geometry import *
from math import atan2,hypot

IVORY=(25,'d8d9d0')
STEP=(24,'b4a795')
BASE=(25,'9e9485')
STEEL=(6,'a8b2b0')
PIPE=(6,'606866')

def side_entry(x,z,top):
    # Use the ground floor of the east-facing slab. Its +u direction
    # points back up the block, the accessible lane runs towards +Z.
    assert x==-157 and z==89
    body=Painted('LobbyReturn317')
    body.frame((x,0,z))
    detail=Painted('ReturnFinish317')
    detail.frame((x,0,z))
    gap,tangent=1.116,5.674
    near,far=7.571,11.554
    centre=(near+far)*.5
    radius=(far-near)*.5
    lead=gap+1.775
    lo=grade_at(x+10.635,z+lead)+.008
    middle=(lo+top)*.5
    assert middle>grade_at(x+centre,z+tangent+radius)+.097
    base=min(grade_at(x+u,z+v) for u in (near,far) for v in (-1,3))-.22
    def hit(typ,u,h,t,w,a,d,turn=0,tilt=0):
        bank='metal' if typ=='GalleryRail' else 'indoorStone'
        solid((x+u,h,z+t),(w,a,d),bank,turn,kind=typ,tilt=tilt)
    def landing(a,b,t,d,h):
        body.box(STEP,(a+b)*.5,(h+base)*.5,(t+d)*.5,b-a,h-base,d-t)
        hit('GalleryEntry',(a+b)*.5,(h+base)*.5,(t+d)*.5,b-a,h-base,d-t)
    landing(6.5,9.43,-1.042,gap,top)
    def deck(a,b,start,end,knee=gap):
        run=tangent-knee
        pitch=atan2(start-end,run)
        # Ascent follows the same inclined collision plane as the visible
        # surface. Offsetting along its normal leaves both ends flush.
        hit('GalleryEntry',(a+b)*.5,(start+end)*.5-.069*cos(pitch),
            (knee+tangent)*.5-.069*sin(pitch),b-a,.138,hypot(start-end,run)+.004,0,math.degrees(pitch))
        for side,u in enumerate([a,b]):
            v=[(u,base,knee),(u,base,tangent),(u,end,tangent),(u,start,knee)]
            body.face(v if not side else v[::-1],BASE)
        # Pour joints and brushed non-slip bands across the run.
        def course(k):
            return (knee+run*k,start+(end-start)*k)
        for k in range(12):
            u,h=course(k/12)
            v,y=course((k+1)/12)
            body.face([(a,h,u),(a,y,v),(b,y,v),(b,h,u)],(24,shade('b6a996',1-.02*(k%3))))
            if k%4:continue
            detail.rod((7,'726f68'),(a+.046,h,u),(b-.046,h,u),.008,n=6)
    deck(near,centre-.069,top,middle)
    landing(centre+.083,far,gap,lead,lo)
    deck(centre+.083,far,lo,middle,lead)
    # Flat half-disc between the two pitched runs. The narrow overlapping
    # rectangles have one top plane. Their union stays inside the kerb.
    def arc(i,r,h):return centre-r*cos(i*pi/24),h,tangent+r*sin(i*pi/24)
    for i in range(24):
        a,b=arc(i,radius,middle),arc(i+1,radius,middle)
        body.face([(centre,middle,tangent),a,b],STEP)
        body.face([a,arc(i,radius,base),arc(i+1,radius,base),b],BASE)
    for i in range(12):
        u=(i+.5)*radius/12
        w=2*math.sqrt(radius*radius-u*u)
        hit('GalleryEntry',centre,(middle+base)*.5,tangent+u,w,middle-base,radius/12+.002)
    # Closed vertical fascia on the high side beside the stair. The ramp
    # returns to sidewalk level at the opposite side of this short wall.
    def bolt(a):
        u,h,t=a
        detail.rod(PIPE,(u,h-.004,t),(u,h+.021,t),.082,.069,n=10)
        detail.rod(STEEL,(u,h,t),(u,h+.348,t),.025,n=9)
    def rail(nodes):
        for k,((u,h,t),(a,b,d)) in enumerate(zip(nodes,nodes[1:])):
            run=hypot(a-u,d-t)
            def offset(j):
                before=nodes[max(0,j-1)]
                after=nodes[min(len(nodes)-1,j+1)]
                du=after[0]-before[0];dt=after[2]-before[2]
                v=.078/hypot(du,dt)
                return dt*v,-du*v
            ux,uz=offset(k)
            ax,az=offset(k+1)
            detail.rod(STEEL,(u,h+.347,t),(a,b+.347,d),.033,n=10,cap=True)
            # Sides, coping, recessed plinth and a joint at each pour.
            def corners(s,j=0):
                return (u+s*ux,h+j,t+s*uz),(a+s*ax,b+j,d+s*az)
            left,right=corners(-1),corners(1)
            body.face([left[0],left[1],right[1],right[0]],IVORY)
            for s in (-1,1):
                l,r=corners(s)
                pts=[l,(l[0],base,l[2]),(r[0],base,r[2]),r]
                body.face(pts if s<0 else pts[::-1],IVORY)
                a1,a2=corners(s,-.038)
                detail.rod((25,'bebfb9'),a1,a2,.007,n=5)
            if k==0 or k==len(nodes)-2:
                l,r=left[0],right[0]
                if k:l,r=right[1],left[1]
                body.face([l,r,(r[0],base,r[2]),(l[0],base,l[2])],IVORY)
            yaw=math.degrees(math.atan2(a-u,d-t))
            mid=(b+h)*.5
            hit('Guard',(u+a)*.5,(mid+base)*.5,(t+d)*.5,.159,mid-base,run+.007,yaw)
            hit('GalleryRail',(u+a)*.5,mid+.346,(t+d)*.5,.069,.067,hypot(run,h-b)+.016,
                yaw,math.degrees(math.atan2(h-b,run)))
    # Outer parapet and the curved steel handrail turn continuously.
    left=[(near,top+.628,1.116)]
    right=[(far,lo+.628,lead)]
    inner=[]
    for i in range(1,7):
        d=i/6
        t=gap+(tangent-gap)*d
        left.append((near,top+(middle-top)*d+.628,t))
        right.append((far,lo+(middle-lo)*d+.628,lead+(tangent-lead)*d))
    inner=[(centre+.004,h-.028,t) for _,h,t in left]
    hoop=[arc(i,radius,middle+.628) for i in range(25)]
    outer=left[:-1]+hoop+right[-2::-1]
    rail(outer)
    rail(inner)
    for a in left[::2]+right[::2]+inner[::2]+hoop[4:24:4]:bolt(a)
    for section in (outer,inner):
        for q,a in enumerate(section):
            if q not in (0,len(section)-1) and q%2:continue
            u,y,t=a
            hit('GalleryRail',u,y+.173,t,.049,.346,.049)
    # White cheek of the straight staircase beside the turn.
    stair_end=9.43+2.488
    step_floor=grade_at(x+stair_end,z)-.026
    for s in (-1,1):
        back=9.438 if s==1 else 7.05
        pts=[(u,top+.58,t) for u,t in [(back,s*1.069),(9.634,s*1.069)]]
        pts+=[(stair_end-.26,step_floor+.672,s*1.069),(stair_end+.06,step_floor+.672,s*1.069)]
        rail(pts)
        for k in ([1,2] if s>0 else [0,1,2]):
            bolt(pts[k])
            u,y,t=pts[k]
            hit('GalleryRail',u,y+.173,t,.049,.346,.049)
    place(body.name,style=95,kind='Access')
    place(detail.name,style=95,kind='Access',limit=103)
