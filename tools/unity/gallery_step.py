"""Shared open-gallery platform, in metres relative to WalkRail's sill.
Blender: --background --factory-startup --python gallery_step.py
Patterned aluminium treads and side strings, plus an independent walk mesh.
The steel rail, gaps between its pickets, window trim and floor stay intact.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import U, gzip, struct
from block_shell import Painted

zinc=(6,'82928f')
steel=(6,'445656')
nose=(6,'c1c8bb')
deck=(6,'929c98')
rubber=(6,'252e2c')
caution=(6,'ebbf4e')

def risers():
    v=Painted('GalleryStep')
    solid=Painted('GalleryFooting')
    # 1.82 m across. Keep the original post locator and the two
    # circulation lanes inside the gallery clear of the lowest tread.
    for j,(a,b) in enumerate(((-1.262,-.994),(-.994,-.726),(-.726,-.137))):
        y=.16*(j+1)
        length=b-a
        centre=(a+b)*.5
        solid.box(steel,0,y*.5,centre,1.82,y,length)
        # Folded treads. The underside is rolled down over the stringers.
        v.box(steel,0,y-.046,centre,1.812,.054,length-.003)
        v.box(nose,0,y-.021,a+.016,1.82,.038,.032)
        v.box(caution,0,y-.030,a-.001,1.68,.011,.003)
        v.box(rubber,0,y-.002,a+.043,1.764,.004,.038)
        n=(5,5,12)[j]
        for i in range(n):
            pitch=(length-.067)/n
            z=a+.065+(i+.5)*pitch
            v.box(deck if i%3 else zinc,0,y-.010,z,1.796,.019,pitch-.0027)
            v.box(nose,0,y-.0014,z-pitch*.4,1.781,.0028,.0029)
        for u in (-.819,0,.819):
            # Recessed cross rail, legs and rubber floor shoes.
            v.box(steel,u,y-.087,centre,.054,.034,length-.008)
            v.box(zinc,u,(y-.092)*.5,a+.11,.056,y-.116,.051)
            v.box(rubber,u,.011,a+.11,.075,.022,.069)
            v.rod(steel,(u,.016,a+.010),(u,y-.064,b-.027),.013,n=6)
        for sign in (-1,1):
            v.box(zinc,sign*.884,y*.5-.022,centre,.041,y-.052,length-.003)
            v.box(nose,sign*.896,y-.026,centre,.028,.04,length-.038)
            for z in (a+.068,b-.058):
                v.rod(steel,(sign*.902,y-.061,z),(sign*.910,y-.061,z),.012,n=6)
    # Rubber sleeve on the existing round handrail. The two clamps
    # stay entirely above the openings between the pickets.
    v.rod(rubber,(-.652,1.062,0),(.652,1.062,0),.047,n=12)
    for u in (-.616,.616):
        v.rod(nose,(u-.01,1.062,0),(u+.01,1.062,0),.049,n=12)
    solid.rod(rubber,(-.65,1.062,0),(.65,1.062,0),.049,n=12)
    return v,solid

if __name__=='__main__':
    target=U/'GalleryStep.valleymesh'
    if '--' in sys.argv:
        target=Path(sys.argv[sys.argv.index('--')+1])
    with target.open('wb') as out, gzip.GzipFile(fileobj=out,mode='wb',filename='',mtime=0,compresslevel=6) as data:
        data.write(struct.pack('<4si',b'VCM1',2))
        for i,p in enumerate(risers()):
            print('GALLERY',p.name,'triangles',p.write(data,i))
