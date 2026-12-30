"""Original strokes fitted to apartment end walls and directional signs.
See the street recording at 01:12, 06:45, 07:38, 10:00 and 11:38.
The roof paint and cuts are period details. All address numbers come from
the game's own tower and floor lists.
"""
import math
from block_lettering import sign_ko

def bezier(a,b,c,d,n=7):
    def point(t):
        r=1.-t
        return tuple(r**3*i+3*t*r*r*j+3*t*t*r*k+t**3*l for i,j,k,l in zip(a,b,c,d))
    return [point(i/n) for i in range(n+1)]

def draw(p,path,z,width,tone,closed=False):
    # A single mitred ink line instead of separate three-dimensional rods.
    # Lift all contours a few millimetres off the plaster. A triangle with
    # facing < 0 would disappear on the second end wall.
    v=[]
    for point in path:
        if v and math.dist(v[-1],point)<1.e-6:continue
        v.append(point)
    if math.dist(v[0],v[-1])<1.e-5:
        v.pop()
        closed=True
    tangents=[]
    for (a,b),(c,d) in zip(v,v[1:]+v[:1]):
        length=math.hypot(c-a,d-b)
        tangents.append(((b-d)/length,(c-a)/length))
    pairs=[]
    for i,(x,y) in enumerate(v):
        a,b=tangents[i-1 if i or closed else 0]
        c,d=tangents[i if closed or i+1<len(v) else i-1]
        r=.5*width/max(.58,1+a*c+b*d)
        pairs.append([(x+s*r*(a+c),y+s*r*(b+d),z) for s in [-1,1]])
    for i in range(len(v)-int(not closed)):
        a,b=pairs[i]
        c,d=pairs[(i+1)%len(v)]
        for k,l,m in ((a,c,d),(a,d,b)):
            signed=(l[0]-k[0])*(m[1]-k[1])-(l[1]-k[1])*(m[0]-k[0])
            if abs(signed)>1.e-10:p.face([k,l,m] if signed>0 else [k,m,l],tone)

# Condensed hand-painted numerals. Coordinates read left-to-right from
# the outside of the wall. The two bowls of the 8 share a centre stroke.
def bowl(y,h,w,n):
    return [(30+w*math.cos(i*math.tau/n),y+h*math.sin(i*math.tau/n)) for i in range(n+1)]

arch=bezier
three=(arch((7,23),(8,0),(52,0),(52,25))+
       arch((52,25),(52,40),(43,47),(22,47))+
       arch((22,47),(43,47),(55,52),(54,71))+
       arch((54,71),(52,99),(9,100),(5,75)))
six=(arch((52,20),(42,-4),(6,-1),(6,56))+
     arch((6,56),(6,72),(8,94),(31,94))+
     arch((31,94),(63,94),(62,42),(32,42))+
     arch((32,42),(18,42),(9,51),(6,61)))
GLYPHS=[
 [bowl(50,44,24,24)],
 [[(8,25),(19,19),(31,7),(34,7),(34,100)]],
 [arch((6,29),(7,-2),(54,-1),(54,29))+
  arch((54,29),(54,52),(11,68),(6,94))+[(58,94)]],
 [three[:16],three[16:]],
 [[(42,100),(42,5),(5,68),(5,71),(60,71)]],
 [[(55,7),(12,7),(8,49)]+arch((8,49),(22,33),(54,34),(54,65))+
  arch((54,65),(54,103),(12,101),(5,77))],
 [six], [[(2,7),(55,7),(55,10)]+arch((55,10),(32,43),(22,68),(21,100))],
 [bowl(26,20,21,18),bowl(70,24,24,20)],
 [[(60-x,100-y) for x,y in six]]]

def number(p,x,y,z,message,h,c):
    txt=str(message)
    for j,d in enumerate(txt):
        centre=x-h*.742*(j-(len(txt)-1)*.5)
        for contour in GLYPHS[int(d)]:
            draw(p,[(centre+(.3-u*.01)*h,y+(.5-v*.01)*h) for u,v in contour],
                 z,h*.12,c)

def mural(body,join,index,no,first,top,storey,d,gallery,plaster):
    # Side frame is the same for both ends. A roof shadow, restrained
    # pigment and horizontal joints let the wall read in oblique views.
    dark=(0,'373d40')
    if gallery:
        ink=(0,'71ac92')
        block=(0,'caac90')
        body.plate(block,0,first+storey*4.23,.014,d*.295,storey*8.34)
        body.plate((0,'c69572'),d*.166,first+storey*4.23,.015,.174,storey*8.34)
        sign_ko(body,'한솔',dark,0,top-1.77*storey,.042,1.79,2.38)
        number(body,0,top-2.94*storey,.051,no,1.87,dark)
        # Three green tree crowns and two rising stems. This outline is
        # painted across the vertical concrete flutes, never past the corner.
        for j,(dx,dy,w,h) in enumerate([(-2.96,-.6,2.19,3.29),
                                          (-.373,-.31,2.455,3.21),
                                          (2.633,.41,2.088,3.742)]):
            mid=first+storey*8.76+dy
            for k in [0,1]:
                s=1-k*.237
                path=[(dx+s*w*math.cos(t*math.pi/19),mid+s*h*math.sin(t*math.pi/19))
                      for t in range(20)]
                draw(body,path,.031+j*.001+k*.0003,.257,ink)
            if j!=1:body.plate(ink,dx,mid-1.079,.034,.297,2.108)
        for i in range(-31,32):
            if i%19==0:continue
            x=i*.196
            join.plate((0,'acaea3'),x,(first+top)*.5,.037,.019,top-first-.19)
    else:
        if index%3==0 or index in (5,20,22):
            sign_ko(body,'한마을',dark,0,top-1.2*storey,.048,1.91,1.18)
            number(body,0,top-2.31*storey,.054,no,1.81,dark)
            # The low-block end on the outer street has two sloping bands.
            for j,(shift,h) in enumerate([(0,.571),(-1.61,1.394)]):
                bottom=top-storey*5.61+shift
                draw(body,[(d*.44,bottom+4.248),(-d*.44,bottom-3.874)],
                     .016,h,(0,'d7aba7' if j else 'c09393'))
        else:
            wash=['e3d69c','a7b8ca','cec6bd','c4b1b1'][index%4]
            body.plate((0,wash),-.125,(first+top)*.5,.015,d*.413,top-first-.14)
            body.plate((0,'c2beaf'),d*.231,(first+top)*.5,.016,.316,top-first-.14)
            number(body,0,top-2.14*storey,.052,no,1.85,dark)
        # Repeated short building number beside the landscaped turn.
        body.plate((0,'b59c94'),0,first+storey*1.34,.018,d-.612,storey*2.655)
        number(join,-d*.16,first+3.32*storey,.043,no,1.471,dark)
    for level in range(1,round((top-first)/storey)):
        join.plate((7,'8d9389'),0,first+level*storey,.039,d-.246,.032)
