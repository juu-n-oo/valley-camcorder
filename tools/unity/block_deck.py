"""Under-deck light, contact and clearance bake for the two residential courts.
Blender units are metres. R contact, G diffuse, B access to daylight, A slab level.
Do not reuse the light at service holes or apply a weather mask under the deck.
"""
from block_plan import *
import numpy as np
import struct

def bake(output,plan,cars,models):
    # 7 columns x 15 rows, as built by garage_trim(). Keep empty slots:
    # replacing a missing tube with the nearest working one creates leaks.
    dims=(640,512)
    z,x=np.indices(dims,dtype='f')
    x=(x+.5)*(72/dims[1])-38
    z=(z+.5)*(90/dims[0])+90
    eta=np.ones(dims,dtype='f')
    bounce=np.zeros(dims,dtype='f')
    sky=np.zeros(dims,dtype='f')
    tubes=[]
    for zz in range(91,180,6):
        for xx in range(-35,34,10):
            y=park_at(xx,zz)+3.112
            lamp=bay_service(xx,zz)
            tubes.append((xx-1.55,y,zz,float(lamp)))
            if lamp:
                r=(x-xx+1.55)**2+(z-zz)**2
                bounce+=.772/(1+r*.102)**1.61
    def shadow(a,b,dx,dz,angle,amount,radius):
        u=(x-a);v=(z-b)
        r=math.radians(angle)
        d=np.maximum(0,np.abs(u*math.cos(r)-v*math.sin(r))-dx)**2
        d+=np.maximum(0,np.abs(u*math.sin(r)+v*math.cos(r))-dz)**2
        eta[:]*=1-amount*np.exp(-d/(radius*radius))
    for obj in cars:
        if not obj.get('lower'):continue
        u,_,v=obj['at'];m=models[obj['model']]
        w,h,l=m['size'];yaw=obj['turn'][1]
        shadow(u,v,w*.406,l*.45,yaw,.69,.41)
        axle=m['tyres']
        a=math.radians(yaw)
        for i in (-axle[3],axle[3]):
            for j in axle[:2]:
                shadow(u+math.cos(a)*i+math.sin(a)*j,v+math.cos(a)*j-math.sin(a)*i,
                       .058,.152,yaw,.82,.148)
    # Pillars and retaining walls. No contact shadow under a ceiling,
    # or projected down through the road from the surface car park.
    for obj in plan['volumes']:
        u,y,v=obj['at'];w,h,d=obj['size']
        if not (-40<u<36 and 88<v<182 and y-h*.5<=park_at(u,v)+.05):continue
        if obj['bank']!='indoorStone':continue
        shadow(u,v,w*.5,d*.5,obj['yaw'],.46,.434)
    for a,b,c,d in OPENINGS:
        q=np.maximum(np.maximum(a-x,x-b),0)**2+np.maximum(np.maximum(c-z,z-d),0)**2
        sky=np.maximum(sky,np.exp(-q/4.4))
    X=np.arange(-38,35,2,dtype='f');Z=np.arange(90,181,2,dtype='f')
    ground=np.array([[grade_at(i,j) for i in X] for j in Z],dtype='f')
    ux=(x+38)*.5;uz=(z-90)*.5
    ix=ux.astype('i');iz=uz.astype('i');ux-=ix;uz-=iz
    levels=(ground[iz,ix]*(1-ux)+ground[iz,ix+1]*ux)*(1-uz)
    levels+=(ground[iz+1,ix]*(1-ux)+ground[iz+1,ix+1]*ux)*uz
    assert len(tubes)==105 and levels.min()>8 and levels.max()<14
    pixels=np.stack([eta,bounce*.628,sky,(levels-8)/6],axis=-1)
    with (output/'Garage.bytes').open('wb') as fh:
        fh.write(struct.pack('<4sII',b'B1LT',dims[1],dims[0]))
        fh.write(np.asarray(tubes,dtype='<f4').tobytes())
        fh.write(np.rint(np.clip(pixels,0,1)*255).astype('u1').tobytes())
    print('DECK LIGHTS',int(sum(t[3] for t in tubes)),len(tubes),'LEVEL',levels.min(),levels.max())
