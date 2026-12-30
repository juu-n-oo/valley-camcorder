"""Ground footprints shared by the Blender layout pass and exported asset checks."""
from math import cos, sin
import math

def footprint(x,z,width,depth,turn=0):
    r=math.radians(turn);c=cos(r);s=sin(r)
    return (x,z,width*.5,depth*.5,c,s)
def collision(A,B,pad=.07):
    x,z,w,d,c,s=A;a,b,r,t,u,v=B
    dx=a-x;dz=b-z
    if abs(dx)>w+d+r+t+pad or abs(dz)>w+d+r+t+pad:return False
    f=abs(c*u+s*v);g=abs(c*v-s*u)
    return (abs(dx*c-dz*s)<w+r*f+t*g+pad and abs(dx*s+dz*c)<d+r*g+t*f+pad and
            abs(dx*u-dz*v)<r+w*f+d*g+pad and abs(dx*v+dz*u)<t+w*g+d*f+pad)

def ground_box(item):
    x,y,z=item['at']
    w,h,d=item['size']
    tilt=math.radians(item.get('tilt',0))
    s,c=abs(sin(tilt)),abs(cos(tilt))
    return footprint(x,z,w,d*c+h*s,item['yaw']),.5*(h*c+d*s)
