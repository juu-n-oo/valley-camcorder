"""Rebuild the lower SVX panels on measured window, door and wheel datums.
Run with Blender bpy and the Valley Resources folder as argument.
"""
import bpy, math, sys
from pathlib import Path
from collections import defaultdict
from math import sqrt,sin,cos,pi,exp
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
def edge(z):
    distance=min(abs(z+1.435),abs(z-1.315))
    return .327+sqrt(max(0,.397**2-distance**2))
def wide(z,h):
    return .911-.055*(h-.825)**2-.035*max(0,(z-1.98)/.24)**2-.011*max(0,(-z-.9)/.52)
def trim(h):
    return .013+.013*exp(-((h-.693)/.02)**2)-sum(.009*exp(-((h-y)/.012)**2) for y in (.498,.566))
for side in (-1,1):
    spans=[('Left' if side>0 else 'Right',-1.415,-.263)]
    spans+=([('Body',-.257,2.196)] if side>0 else [('Body',-.257,-.228),('Slider',-.222,.987),('Body',.993,2.196)])
    for group,a,b in spans:
        def panel(u,v):
            z=lerp(a,b,u);h=lerp(.735,1.193,v)
            return side*wide(z,h),h,z
        grid(group,'Paint',max(4,int((b-a)*28)),12,panel)
        def lower(u,v):
            z=lerp(a,b,u);h=lerp(edge(z),.732,v)
            return side*(wide(z,h)+trim(h)),h,z
        grid(group,'Trim',max(4,int((b-a)*90)),32,lower)
        for z in (a,b):
            grid(group,'Seal',3,10,lambda u,v:(side*(wide(z,lerp(edge(z),1.19,v))-.044*u),lerp(edge(z),1.19,v),z))
        if group!='Body':
            grid(group,'Liner',32,14,lambda u,v:(side*.836,lerp(edge(lerp(a,b,u)),1.191,v),lerp(a,b,u)))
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
def back(x,h):
    return 2.334-.094*(abs(x)/.75)**2-.05*((h-.72)/.49)**2
grid('Tail','Paint',56,28,lambda u,v:(x:=lerp(-.738,.738,u),h:=lerp(.476,1.193,v),back(x,h)))
grid('Tail','Liner',30,14,lambda u,v:(x:=lerp(-.736,.736,u),h:=lerp(.476,1.191,v),back(x,h)-.067))
for side in (-1,1):
    grid('Tail','Seal',3,15,lambda u,v:(side*.738,h:=lerp(.476,1.193,v),back(.738,h)-.067*u))
    grid('Body','Paint',16,22,lambda u,v:(side*(.743+.133*sin(u*pi/2)),h:=lerp(.474,1.193,v),lerp(back(.743,h),2.182,1-cos(u*pi/2))))
    for group,x0,x1 in [('Tail',.438,.736),('Body',.744,.868)]:
        for style,lo,hi in [('Seal',-.106,.106),('Ruby',-.098,.022),('Clear',.024,.098)]:
            def lens(u,v):
                x=lerp(x0,x1,u)
                f=max(0,1-((x-.663)/.226)**4)**.5
                y=1.045+lerp(lo,hi,v)*f
                z=back(x,y)+(.018 if style=='Seal' else .032+.00065*sin(24*pi*u)+.0007*sin(v*pi*8))
                return side*x,y,z
            grid(group,style,48,18,lens)
grid('Tail','Chrome',30,8,lambda u,v:(x:=lerp(-.28,.28,u),.838+.021*sin(v*pi*2),back(x,.84)+.018+.016*cos(v*pi*2)))
grid('Tail','Seal',32,2,lambda u,v:(x:=lerp(-.738,.738,u),.476,back(x,.476)-.067*v))
grid('Body','Trim',60,15,lambda u,v:(x:=lerp(-.892,.892,u),.257+.214*v,2.395-.17*(x/.9)**6-.065*(2*v-1)**4))
grid('Body','Trim',60,5,lambda u,v:(x:=lerp(-.892,.892,u),.471,lerp(2.33-.17*(x/.9)**6,2.115,v)))
grid('Body','Seal',42,4,lambda u,v:(lerp(-.54,.54,u),.473,lerp(2.209,2.331,v)))
for name,(vertices,faces) in parts.items():
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces);mesh.update()
    # Panels on opposite sides have reversed parameterizations. Aim
    # their normals out from the shell, and the lining into the cabin.
    for poly in mesh.polygons:
        c=poly.center
        if name.endswith(('_Ruby','_Clear')) or name.startswith('Tail_'):
            dot=poly.normal.y
        elif c.y>2.2 and abs(c.x)<.75:
            dot=poly.normal.y
        else:
            dot=poly.normal.x*c.x
        if name.endswith('_Liner'):dot=-dot
        if not name.endswith(('_Seal','_Chrome')) and dot<-.001:poly.flip()
        poly.use_smooth=True
    mesh.update()
    ob=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(ob)
bpy.ops.export_scene.fbx(filepath=str(Path(sys.argv[-1])/'SVXPanels.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
