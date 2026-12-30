"""Yard planters. Each angular module owns a root ball and a complete
plant. Breaks split the terracotta and soil instead of releasing a floating
disc of flowers. Build exclusively in Blender with upper_lower.py.
"""
from block_shell import Painted,Vector,sin,cos,pi
from random import Random

def plant_bowl():
    p=Painted('tub')
    rnd=Random(18252)
    count=24
    step=2*pi/count
    foot=(7,'824635')
    clay=(7,'a85c47')
    rim=(7,'c57959')
    sand=(0,'603f2e')
    # From the base up and back into the inset soil bed.
    profile=[(.002,-.053,foot),(.445,-.053,foot),(.448,.022,foot),
             (.477,.034,clay),(.511,.192,clay),(.535,.312,foot),
             (.541,.344,clay),(.566,.351,rim),(.572,.394,rim),
             (.562,.416,rim),(.504,.416,clay),(.492,.386,foot),
             (.492,.371,sand),(.335,.377,sand),(.002,.39,sand)]
    shoots=['56733c','506c39','44613a','74813b','72864c']
    blooms=[('d55238','a32d28'),('e69926','be7126'),('f5ddac','ccab61')]

    def patch(seq,front,back):
        p.face(seq,front)
        p.face(seq[::-1],back)

    for j in range(count):
        begin=len(p.f)
        def vertex(k,i):
            r,h,_=profile[k]
            # Offset the break edge along the profile, not along the
            # circumference. Both neighbours share the very same cut.
            angle=step*(i+.108*sin(i*step*3+k*1.8))
            return r*cos(angle),h,r*sin(angle)
        left=[vertex(k,j) for k in range(len(profile))]
        right=[vertex(k,j+1) for k in range(len(profile))]
        for a in range(len(profile)):
            b=(a+1)%len(profile)
            p.face([left[a],left[b],right[b],right[a]],profile[a][2])
        # Close both fracture faces. Triangulate from the core to avoid
        # drawing a bridge across the return on the upper rim.
        for edge,forward in [(left,False),(right,True)]:
            for a in range(1,len(edge)-1):
                seq=[edge[0],edge[a],edge[a+1]]
                p.face(seq if forward else seq[::-1],sand if a>10 else foot)
        angle=(j+.5)*step
        radius=rnd.uniform(.277,.437) if j%3 else rnd.uniform(.058,.238)
        radial=Vector((cos(angle),0,sin(angle)))
        side=Vector((-sin(angle),0,cos(angle)))
        up=Vector((0,1,0))
        start=radial*radius+up*.35
        stalk=radial*rnd.uniform(-.056,.101)+up*rnd.uniform(.208,.416)
        end=start+stalk
        p.rod('446832',start,end,.0067,.0037,n=4,cap=False)
        for leaf in range(5):
            a=angle+leaf*2.4
            span=Vector((cos(a),0,sin(a)))*rnd.uniform(.088,.173)
            half=Vector((-sin(a),0,cos(a)))*rnd.uniform(.021,.047)
            base=start+stalk*(.146+leaf*.113)
            ridge=base+span*.49+up*.07
            tip=base+span+up*rnd.uniform(.007,.089)
            for direction in (-1,1):
                shoulder=ridge+half*direction-up*.016
                seq=[base,shoulder,tip,ridge]
                if direction<0:seq.reverse()
                patch(seq,rnd.choice(shoots),'395531')
        if j%5!=4:
            tone,shadow=blooms[(j//4+j)%len(blooms)]
            axis=(up+radial*rnd.uniform(.22,1.3)).normalized()
            U=axis.cross(side)
            for i in range(6):
                a=2*pi*i/6+angle
                ray=side*cos(a)+U*sin(a)
                tip=end+ray*rnd.uniform(.034,.052)+axis*.014
                leg=ray.cross(axis)*.015
                mid=(end+tip)*.5+axis*.006
                patch([end,mid+leg,tip,mid-leg],tone,shadow)
            p.rod('e8ad25',end-axis*.003,end+axis*.012,.013,.010,n=6)
        # Group the full rooted section, even the double-sided foliage.
        p.modules.append((begin,len(p.f)))
