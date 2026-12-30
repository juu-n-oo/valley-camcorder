"""Street-side fixtures under the canvas at the two arcades.
The shopfront coordinates are local to each glazed bay. The mesh and
its removable ground contacts use the same base and yaw.
"""
from block_shell import *
from block_paving import game_y
from block_lettering import sign_ko
from random import Random

DESCRIPTIONS=('과일 야채','학용품','대여 전문','국수 라면','수선 전문','빵과 우유','기타 교실','음악 교실',
              '컴퓨터','대여 전문','생활 용품','장난감','주산 교실','체력 교실','보습 학원','화방')

def caption(body,bx,y,shop,number,msg,swatch):
    # The two adjacent bays belong to the same tenant. Carry the
    # product line on one half, the name on the other.
    sub=number in (0,3)
    words=DESCRIPTIONS[shop] if sub else msg
    high=y>1
    cy=y+(2.677 if high else 2.762)
    h=.631 if high else .494
    letter=(.269 if sub else .38) if high else (.233 if sub else .335)
    body.box((6,'b7b2a1'),bx,cy,6.196,4.517,h+.024,.461)
    body.plate(swatch,bx,cy,6.432,4.444,h-.012)
    body.box((6,'6e766c'),bx,cy-h*.5,6.416,4.497,.032,.116)
    body.box((6,'dedacb'),bx,cy+h*.5,6.416,4.507,.038,.13)
    sign_ko(body,words,(6,'fff5cc' if sub else 'fffdf2'),bx,cy,6.45,letter,1.15 if len(words)>3 else 1.524)
    if not sub:
        # Slim enamel inlay and screw heads on the 2000s lightbox.
        for s in (-1,1):
            body.plate((6,'ebc583'),bx+1.73*s,cy,6.446,.542,.028)
            for t in (-1,1):body.plate(BLACK,bx+s*2.16,cy+t*(h*.5-.065),6.447,.024,.024)

def harvest(p,x,y,z,r,colour,rng,pear):
    # Ringed shoulders, a shallow indentation and an inset stem.
    start=len(p.f)
    phase=rng.random()
    profile=[(-.79,.468),(-.22,.925),(.37,.89),(.86,.457),(.746,0)]
    if pear:profile=[(-.83,.462),(-.376,.96),(.185,.846),(.864,.428),(1.095,0)]
    def v(i,j):
        t=phase+2*pi*j/7
        height,span=profile[i]
        return (x+r*span*cos(t),y+r*height,z+r*span*sin(t))
    for i in range(4):
        c=(0,shade(colour,.657+.099*i))
        for j in range(7):
            pts=[v(i,j),v(i+1,j),v(i+1,j+1),v(i,j+1)]
            if i==3:pts.pop(2)
            p.face(pts,c)
    for i in range(1,6):p.face([v(0,0),v(0,i),v(0,i+1)],(0,shade(colour,.61)))
    p.modules.append((start,len(p.f)))
    if rng.random()<.35:
        p.rod((0,'5d5938'),(x,y+r*.656,z),(x+.009,y+r*1.28,z),.003,n=4)

def showcase(key,fruit,toys=False):
    p=Painted(key)
    rng=Random(522+int(fruit))
    wood=(7,'a88156')
    post=(6,'4f6757' if fruit else '495d75')
    for s in (-1,1):
        x=s*1.091
        for t in (-1,1):
            z=t*.324
            p.box(post,x,.32,z,.057,.966,.047)
            p.box(BLACK,x,.037,z,.071,.119,.065)
        p.box(wood,x,.233,0,.056,.061,.699)
        p.rod(post,(x,.179,-.321),(x,.542,.325),.022,n=6)
    for row in range(2):
        z=.206-.393*row
        top=.553+.29*row
        p.box(wood,0,top-.052,z,2.332,.08,.383)
        p.box(post,0,top-.101,z+.146,2.343,.047,.039)
        if row:
            for s in (-1,1):
                p.box(post,s*1.091,.648,-.047,.059,.294,.045)
        for j in range(3):
            x=(j-1)*.748
            if fruit:
                shade0=(6,('00726a','af652c','98412b')[(row+j)%3])
                p.box(shade0,x,top,z,.711,.046,.37)
                for s in (-1,1):
                    p.box(shade0,x+s*.344,top+.068,z,.026,.111,.368)
                    for k in range(2):
                        p.box(shade0,x,top+.05+k*.057,z+s*.17,.675,.037,.022)
                    for k in range(-2,3):
                        p.box(shade0,x+k*.131,top+.076,z+s*.17,.018,.107,.024)
                for k in range(6):
                    for t in range(3):
                        c=['be3520','9eb944','e8a145','e5c97f','b04c41','859143'][row*3+j]
                        r=rng.uniform(.048,.054)
                        harvest(p,x+(k-2.5)*.105+rng.uniform(-.004,.004),top+.061,
                            z+(t-1)*.103+rng.uniform(-.003,.003),r,shade(c,rng.uniform(.87,1.12)),rng,row==0 and j==1)
            else:
                p.box(post,x,top+.169,z-.17,.726,.402,.038)
                for k in range(10):
                    u=x+(k-4.5)*.07
                    h=rng.uniform(.238,.36)
                    c=(0,rng.choice(('a74d34','315a87','7e8553','ded17c','b7cacf','5e7477','ac624c')))
                    p.box(c,u,top+h*.5-.01,z-.015,.063,h,.28)
                    p.plate((0,'e8e1c9'),u,top+h*.682,z+.127,.047,.052)
                p.box((6,'899e96'),x,top+.083,z+.158,.748,.035,.027)
            if row and j!=1:
                p.box(wood,x,top+.267,z-.156,.016,.55,.029)
                p.box((0,'f2dd95'),x,top+.491,z-.13,.371,.149,.023)
                words=('사과' if j else '과일') if fruit else ('장난감' if j else '완구') if toys else ('노트' if j else '만화')
                sign_ko(p,words,(0,'802918'),x,top+.494,z-.111,.091,1.19)

def stands(offset,yaw,west):
    if not west:
        showcase('BookLeaf',False)
        showcase('ToyLeaf',False,True)
        showcase('Orchard',True)
    # Keep the ramp, rear service door and side return clear.
    for fruit in (False,True):
        key='Orchard' if fruit else 'ToyLeaf' if west else 'BookLeaf'
        sign=-1 if fruit!=west else 1
        turn=yaw+180*int(west)
        x,_,z=tr((sign*4.42,0,7.028),offset,turn)
        base=max(game_y(x+i,z+j) for i in (-1.09,1.09) for j in (-.32,.32))
        at=(x,base,z)
        tag='Display/'+str(int(fruit)+2*int(west))
        place(key,at,turn,style=95,kind='Display',group=tag,limit=96)
        for up,dz,w,h,d in [(.321,0,2.22,.844,.68),(.898,-.19,2.32,.596,.378),(.579,.189,2.302,.27,.409)]:
            solid(tr((0,up,dz),at,turn),(w,h,d),'wood',turn,tag,'Display')
