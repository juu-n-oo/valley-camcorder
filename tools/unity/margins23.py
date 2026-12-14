"""Blender 5.3 · exposed river margins and wooded cuts (slides 36-37)."""
import sys, random
from pathlib import Path
from math import sin,cos,tau
sys.path.insert(0,str(Path(__file__).parent))
from heritage_mesh import begin,face,beam,finish,bundle,repo,gzip,V,bpy
rng=random.Random(2337)
R=rng.uniform
def shade(c,k):
    return tuple(min(235,round(a*k)) for a in c)
def slab(x,y,z,w,d,h,c,angular=False):
    n=7 if angular else 10
    a=R(0,tau)
    outline=[]
    for i in range(n):
        t=a+i*tau/n
        k=R(.78,1.15)
        outline.append((cos(t)*w*k,sin(t)*d*k,R(-.08,.08)))
    last=[]
    for s,v in ([(.88,-.64),(1,.14),(.83,.43)] if angular else [(.73,-.56),(1,-.07),(.86,.27),(.53,.44)]):
        ring=[(x+u*s+v*w*.19,y+b*s,z+(v+e)*h+.08*u) for u,b,e in outline]
        if last:
            for j in range(n):
                face((last[j-1],last[j],ring[j],ring[j-1]),shade(c,R(.86,1.06)))
        else:face(ring[::-1],c)
        last=ring
    face(last,shade(c,1.05))
def tuft(x,y,z):
    for i in range(12):
        a=R(0,tau)
        h=R(.054,.205)
        base=V((x+R(-.04,.04),y+R(-.04,.04),z-.023))
        out=V((cos(a),sin(a),0))
        mid=base+out*h*.32+V((0,0,h*.72))
        tip=base+out*h*.83+V((0,0,h))
        w=V((-sin(a),cos(a),0))*R(.003,.007)
        for sign in (-1,1):
            face((base-w*sign,base+w*sign,mid+w*sign,mid-w*sign),(55,75,24))
            face((mid-w*sign,mid+w*sign,tip),(83,112,37))
def debris(kind):
    if kind in (0,1):
        metal=(139,143,139)
        sections=[(-.065,.027,metal),(-.059,.033,metal),(-.044,.033,(105,26,19)),(.044,.033,(153,50,31)),(.055,.029,metal),(.06,.031,metal)] if kind else [
            (-.1,.027,(98,123,119)),(-.09,.035,(143,163,156)),(-.06,.032,(114,136,135)),(-.048,.035,(41,86,121)),(.025,.035,(56,117,135)),(.05,.033,(117,144,136)),(.078,.014,(140,163,153)),(.086,.014,(34,68,127)),(.101,.014,(31,58,116))]
        def rim(x,r,angle):
            return (x,r*cos(angle),.030+r*sin(angle))
        def band(x,u,r,t,c):
            for i in range(24):
                a=i*tau/24
                b=(i+1)*tau/24
                face((rim(x,r,a),rim(x,r,b),rim(u,t,b),rim(u,t,a)),shade(c,.9+.1*sin(3*a)))
        for (x,r,c),(u,t,col) in zip(sections,sections[1:]):
            band(x,u,r,t,c)
        if kind:
            for x in (-.065,.06):
                beam((x-.001,0,.030),(x+.001,0,.030),.029,(119,119,110),24)
                band(x-.001,x+.001,.031,.031,(159,158,145))
            beam((.061,0,.021),(.063,0,.021),.009,(42,45,45))
            beam((.062,0,.031),(.062,0,.046),.003,metal)
            for x in (-.041,.037):band(x,x+.003,.0334,.0334,(169,136,76))
            for i in range(19):
                x=-.032+i*.0033
                a=1.5+.25*sin(83*x)
                beam(rim(x,.0335,a),rim(x+.0033,.0335,1.5+.25*sin(83*(x+.0033))),.002,(172,153,126))
        else:
            for x in (-.088,-.078,-.068,.033,.041):
                band(x,x+.003,.0354,.0354,(109,131,139))
            for i in range(18):
                a=i*tau/18
                beam(rim(.089,.014,a),rim(.098,.014,a),.001,(42,64,95),4)
            beam((.099,0,.03),(.102,0,.03),.014,(26,49,89))
            beam((-.101,0,.03),(-.099,0,.03),.026,(83,105,100))
            for x in (-.045,.019):band(x,x+.003,.0353,.0353,(145,155,139))
            for i in range(21):
                x=-.043+i*.003
                a=1.7+.23*sin(130*x)
                beam(rim(x,.0354,a),rim(x+.003,.0354,1.7+.23*sin(130*(x+.003))),.002,(144,162,151))
    elif kind==2:
        beam((0,0,.006),(.025,.005,.005),.005,(149,94,43))
        beam((.025,.005,.005),(.033,.006,.005),.005,(56,46,40))
    else:
        for i in range(7):
            x=i*.022-.07
            def pt(u,j):return (u,j*.045+sin(u*62)*.009,.012+.008*cos(u*98+j))
            face((pt(x,-1),pt(x+.022,-1),pt(x+.022,1),pt(x,1)),(156,151,129))
        for j in (-1,1):
            for i in range(7):
                def loop(k):return (.083-.021*cos(k*.45),j*.026+.013*sin(k*.45),.009)
                beam(loop(i),loop(i+1),.003,(160,156,148),4)
begin(12)
for k in range(12):
    slope=4<=k<8
    if k>=8:
        debris(k-8)
    elif slope:
        for j in range(3):
            slab(.042*j,0,j*.054,.31-j*.036,.18,.117,[(51,40,29),(68,57,46),(70,68,51)][j],True)
        for u in (-.1,.05):
            p=(u,0,.183)
            for j in range(7):
                q=(u+.022*sin(j*1.7),-.033*(j+1),.18-.006*j*j)
                beam(p,q,.011-.0013*j,(51,34,20),6)
                p=q
        tuft(.04,.02,.147)
        for j in range(8):slab(R(-.12,.13),R(-.08,.08),.163,.047,.029,.022,(41,56,18))
    else:
        for j in range(26):
            w=R(.011,.072) if j<15 else R(.008,.023)
            slab(R(-.25,.25),R(-.16,.16),.004,w,w*R(.53,.98),w*1.18,rng.choice([(143,136,117),(107,104,93),(135,135,130),(89,82,71),(60,49,37)]))
        if k%2:tuft(.01,.03,0)
    import heritage_mesh as hm
    hm.vertices[:]=[tuple(p) for p in hm.vertices]
    finish(k,'Margin %02d'%k)
out=repo/'unity/Assets/Valley/Resources/ValleyMap/Margins23.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
if '--' in sys.argv:bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()))
