"""Blend the short sleeves into the shirt's two 136-edge armhole openings.
Run blender -b -t 1 -P tools/unity/najin_gussets.py -- <Sleeves21.valleymesh>.
The first four Blender meshes are kept unchanged. The two returns share the
shirt's clavicle weights and fold underneath the mobile sleeve crown.
"""
from pathlib import Path
import bpy, math, struct, gzip, sys


def add_gussets(bundle):
    magic,count=struct.unpack_from('<4sI',bundle)
    assert magic==b'VCM1' and count in (4,6)
    end=8
    for expected in (8,9,32,33):
        k,m,n,index,width=struct.unpack_from('<5I',bundle,end)
        assert (k,m)==(expected,52)
        end+=20+n*29+index*width
    out=bytearray(struct.pack('<4sI',magic,6)+bundle[8:end])
    # height, lateral and rearward axis, semi-width and half depth, mm.
    # Stay below the shirt until the 1211 mm arm opening, then flare
    # over the 64 mm skin rim. The inner layers share a clavicle pivot.
    profile=[
        (1093,55,-24, 3, 9), (1099,56,-24, 7,25), (1113,56,-24,11,32),
        (1141,56,-24,12,32), (1172,56,-23,12,34), (1198,57,-23,12,36),
        (1211,58,-22,13,38), (1220,62,-21,15,39), (1236,77,-20,20,40),
        (1248,87,-19,23,43), (1256,91,-18,24,43), (1263,93,-18,24,41),
        (1270,94,-17,23,37), (1277,95,-17,19,30), (1281,95,-17,14,20),
        (1283,95,-17, 7, 9)]
    steps=32
    for k,sign in [(34,-1),(35,1)]:
        vertices=[];faces=[]
        for row,(height,x,z,rx,rz) in enumerate(profile):
            for j in range(steps):
                a=math.tau*j/steps
                idx=row*steps+j
                vertices.append(((x*sign+rx*math.cos(a))*.001,
                                 (z+rz*math.sin(a))*.001,height*.001))
                if row:
                    nex=row*steps+(j+1)%steps
                    faces.append((idx-steps,nex-steps,nex,idx))
        faces.append(tuple(reversed(range(steps))))
        faces.append(tuple(range(len(vertices)-steps,len(vertices))))
        mesh=bpy.data.meshes.new('Inset %d'%k)
        mesh.from_pydata(vertices,[],faces)
        mesh.update()
        assert not mesh.validate()
        obj=bpy.data.objects.new(mesh.name,mesh)
        bpy.context.collection.objects.link(obj)
        joint='LeftClavicle' if k==34 else 'RightClavicle'
        obj.vertex_groups.new(name=joint).add(list(range(len(vertices))),1,'REPLACE')
        for poly in mesh.polygons:
            poly.use_smooth=True
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)==2*len(vertices)-4
        out.extend(struct.pack('<5i',k,52,len(vertices),3*len(mesh.loop_triangles),4))
        for i,v in enumerate(mesh.vertices):
            out.extend(struct.pack('<3f3h2f3B',v.co.x,v.co.z,v.co.y,
                    *(round(c*32767) for c in (v.normal.x,v.normal.z,v.normal.y)),
                    i%steps/steps,i//steps/(len(profile)-1),160,155,158))
        for face in mesh.loop_triangles:
            out.extend(struct.pack('<3i',*reversed(face.vertices)))
    return out


if __name__=='__main__':
    path=Path(sys.argv[sys.argv.index('--')+1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result=add_gussets(gzip.decompress(path.read_bytes()))
    path.write_bytes(gzip.compress(result,mtime=0))
    print('Sleeves',path,len(result))
