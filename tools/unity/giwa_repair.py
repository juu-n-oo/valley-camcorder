"""Reconstruct the mortar bed and timber laths under the existing tiled roofs.
Run with Blender from tools/unity after exporting the main campus. The old
fitted clay scrolls remain native. Course extents and face spans are exported
with the substrate so hits can uncover individual patches without recooking
a whole building collider. Source coordinates are already world metres.
"""
import valley_bays as baked
from block_geometry import *
import struct
dest=U.parent/'FieldCourse'
roofs={5157,5164,5171,5178,5185,5191,5205,5214}
out=[]
chart=bytearray()
def point(p):
    return np.asarray(p,dtype=np.float64)*np.array([1,1,-1])
def surface(p,pts,color):
    a,b,c,d=pts
    if np.cross(b-a,c-a)[1]<0:pts=pts[::-1]
    p.face(pts,color)
def bed(p,verts):
    a,b,c,d=verts
    # The original common roof is a ruled surface. The flat timber
    # courses and clay bedding follow it all the way to the turned corners.
    at=lambda s,t:((1-t)*((1-s)*a+s*d)+t*((1-s)*b+s*c))
    def sub(s,t,drop):return at(s,t)-[0.,drop,0.]
    for line in range(3):
        x=line/3.;y=(line+1)/3.
        lo=sub(x,0.,.051);hi=sub(y,0.,.051)
        low=sub(x,1.,.051);high=sub(y,1.,.051)
        # Dark seams in the boarding, occupied by straw or a lath.
        surface(p,[lo,low,high,hi],shade('694631',random.uniform(.79,1.1)))
        t0=.14+random.uniform(-.07,.07)
        t1=.87+random.uniform(-.08,.08)
        wa=sub(x+.011,t0,.042);wb=sub(x+.011,t1,.042)
        wc=sub(y-.011,t1,.042);wd=sub(y-.011,t0,.042)
        surface(p,[wa,wb,wc,wd],shade('9e7957',random.uniform(.67,1.03)))
        for base in (.028,.19):
            v=x+base
            surface(p,[sub(v,.046,.038),sub(v,1.,.038),sub(v+.009,1.,.038),sub(v+.009,.046,.038)],'482e20')
    surface(p,[sub(0,.006,.033),sub(0,.056,.033),sub(1,.056,.033),sub(1,.006,.033)],'a17c54')
def shells(fs):
    hi=-1;begin=0;lo=0
    for i,face in enumerate(fs):
        if int(face.min())>hi:
            if i:yield begin,i,lo,hi+1
            begin=i;lo=int(face.min())
        hi=max(hi,int(face.max()))
    yield begin,len(fs),lo,hi+1
for code,style,v,f in baked.batches():
    if code not in roofs:continue
    assert style==20
    p=Part('Sanded mortar %d'%code)
    solid=Part('Clay support %d'%code)
    extent=point(v['p'])
    spans=[]
    for i,j,lo,hi in shells(f):
        vv=extent[lo:hi]
        size=hi-lo
        if size==4 and j-i==2:
            if np.linalg.norm(vv[3]-vv[0])>2.5:continue
            bed(p,vv)
            # The support stays in place. A broken tile reveals real
            # backing, not a way to fall into the roof from above.
            surface(solid,vv-[0.,.036,0.],'583125')
            family=0
        elif size>=60:
            family=1
        else:
            # Long ridge beams are structural. Do not let a single hit
            # remove the ridge from end to end.
            continue
        floor=vv.min(0);top=vv.max(0)
        spans.append((i,j-i,family,*((floor+top)/2),*((top-floor)/2)))
    assert len(spans)>80 and len(solid.f)>44,code
    print('ROOF',code,len(spans),len(solid.f),len(p.f))
    chart.extend(struct.pack('<4i',code,len(f),len(out),len(spans)))
    for row in spans:chart.extend(struct.pack('<3i6f',*row))
    out.extend([p,solid])
assert len(out)==2*len(roofs)
(dest/'Jacketing.bytes').write_bytes(chart)
with (dest/'Underlay.valleymesh').open('wb') as target,gzip.GzipFile(fileobj=target,mode='wb',mtime=0,filename='',compresslevel=3) as g:
    g.write(struct.pack('<4si',b'VCM1',len(out)))
    print('TOTAL tiles',sum(p.write(g,i) for i,p in enumerate(out)),'triangles',len(chart))
