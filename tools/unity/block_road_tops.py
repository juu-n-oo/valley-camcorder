"""Build unbroken rideable surfaces from the original painted speed tables.
Run in background Blender with -- STAGING/Block [TOOLS_DIR].
The upper street surfaces, wheel probes and pedestrian contacts share the
same profile. A thin apron terminates below the road on all four sides.
"""
import sys
import math
import gzip
import struct
from pathlib import Path

args=sys.argv[sys.argv.index('--')+1:]
out=Path(args[0]).resolve()
sys.path.insert(0,args[1] if len(args)>1 else str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from block_geometry import Part
from block_paving import game_y, BUMP_PLAN, bump_point


def build(x,z,turn):
    p=Part('Road top')
    def vertex(s,t):
        X,y,Z=bump_point(x,z,turn,s,t)
        h=game_y(X,Z)
        # Gentle extra tapers below the existing paint. There are no
        # upright skirts for a basket, a stabiliser or a bumper to catch.
        band=max(0,(abs(s)-3)/.64,(abs(t)-1.452)/.46)
        return X,y+(h-.018-y)*band,Z
    across=[-3.64,-3.32]+[i*.5 for i in range(-6,7)]+[3.32,3.64]
    run=[-1.912,-1.682]+[j*.121 for j in range(-12,13)]+[1.682,1.912]
    for a,b in zip(across,across[1:]):
        for u,v in zip(run,run[1:]):
            p.face([vertex(a,u),vertex(a,v),vertex(b,v),vertex(b,u)],'707070')
    for j in range(-6,7):
        for i in range(-3,4):
            a,top,b=vertex(i,j*.242)
            assert abs(top-game_y(a,b)-(.027+.085*math.cos(j*math.pi/12)**2))<1.e-6
    return p


out.mkdir(exist_ok=True,parents=True)
with (out/'RoadTops.valleymesh').open('wb') as raw,gzip.GzipFile(fileobj=raw,filename='',mode='wb',mtime=0) as output:
    output.write(struct.pack('<4si',b'VCM1',len(BUMP_PLAN)))
    total=0
    for idx,table in enumerate(BUMP_PLAN):
        total+=build(*table).write(output,idx)
print('ROAD TOPS',len(BUMP_PLAN),'triangles',total,flush=True)
