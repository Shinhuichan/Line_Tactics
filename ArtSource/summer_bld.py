"""summer buildings and road works: palm trees, parasols, swim rings, beach balls and pennants.
python summer_bld.py test|bake [NAME...]    python summer_bld.py works test|bake"""
import sys,os,math,numpy as np,bpy
import kit,props,xmas,summer,xmas_bld,xmas_works
from detail import arc
from kit import *
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
xmas_bld.R=xmas_bld.R.replace('/Xmas','/Summer'); xmas_works.R=xmas_bld.R
def palm(sc,x,y,h,sway):
    p=V(x,y,0)
    for i in range(6):
        lean=V(.05*i*i/6*h*(1 if x<0 else -1),0,.27*i*h)
        sc.put(capsule(.3*h,.11*h-.008*i*h,.09*h-.008*i*h,'wbrown' if i%2==0 else 'wstraw2'),p+lean)
    top=p+V(.25*h*(1 if x<0 else -1),0,1.68*h); leaves=[]
    for i in range(7):
        a=2*pi*i/7; g=[]
        L=1.0*h
        vs=[(0,0,0),(L*.45,L*.17,.16*h),(L,0,-.22*h),(L*.45,-L*.17,.16*h)]
        o=obj(vs,[(0,1,2,3)],'wgreen' if i%2 else 'wleaf',smooth=False,thick=.035,line=.028); leaves.append((o,a))
    for o,a in leaves: sc.put(o,top,Rz(a)@Ry(.06*S(a)))
    for i,(dx,dy) in enumerate(((.12,-.1),(-.12,-.06),(0,-.17))): sc.put(ball(.11*h,'wbrown',n=10),top+V(dx*h,dy*h,-.13*h))
    return [(o,top,a) for o,a in leaves]
def parasol(sc,x,y,h,col):
    sc.put(capsule(1.0*h,.035,.035,'wwhite'),V(x,y,0))
    for i in range(8):
        a0,a1=2*pi*i/8,2*pi*(i+1)/8
        pts=[(0,0,.32*h),(.62*h*C(a0),.62*h*S(a0),0),(.62*h*C(a1),.62*h*S(a1),0)]
        sc.put(obj(pts,[(0,1,2)],col if i%2==0 else 'wwhite',smooth=False,thick=.035,line=.025),V(x,y,1.0*h))
    sc.put(ball(.07*h,'wyellow'),V(x,y,1.35*h))
def ringfloat(sc,p,R,c1,c2,tilt):
    for i in range(8): sc.put(arc(R,R*.3,2*pi*i/8,2*pi*(i+1)/8,(c1,c2)[i%2]),V(*p),tilt)
def beachball(sc,p,r):
    parts=[]
    for i,c in enumerate(('wred','wwhite','wblue','wwhite','wyellow','wwhite')):
        a=2*pi*i/6
        o=ball(r,c,line=.022) if i==0 else None
        if o: sc.put(o,V(*p)); parts.append((o,V(*p)))
        else:
            q=V(*p)+V(r*.34*C(a),r*.34*S(a)-r*.1,r*.3*S(i*2.1)); o=ball(r*.72,c,line=0); sc.put(o,q); parts.append((o,q))
    return parts
def sand(sc,pts):
    for x,y,r in pts: sc.put(ball(r,'wsand',sz=.13,n=18,line=.018),V(x,y,.02))
def decorate(sc,name,c):
    rng=np.random.default_rng(len(name)*7+ord(name[0])); wide=c.ortho*.42; big='Castle' in name
    bpy.context.view_layer.update()
    front=wide*.8
    sand(sc,[(-front*.9,-front*.55,.62),(front*.85,-front*.6,.7),(front*.45,-front*.8,.4),(-front*.45,-front*.82,.36)])
    lights=[]; z0=1.0 if big else .8; span=2.2
    for i,a in enumerate(np.linspace(-span,span,23 if big else 17)):   # pennant string hugging the walls
        z=z0+.14*abs(S(i*pi/3)); d=V(S(a),-C(a),0); p,n=xmas_bld.ray(d*9+V(0,0,z),-d)
        if p is None or np.linalg.norm(p[:2])<.5: continue
        col=('wred','wyellow','wblue','wpink','wteal')[i%5]
        o=prism([(-.13,0),(.13,0),(0,-.27)],.05,col,line=.024); q=p+d*.09; sc.put(o,q,Rz(a)); lights.append((o,q,i,a))
    t=1.35 if big else 1.0
    leaves=palm(sc,-front,-front*.5,t,0)
    parasol(sc,front*.9,-front*.55,1.25 if big else .95,'wred' if not name.endswith('Demonic') else 'worange')
    ball_=beachball(sc,(front*.45,-front*.86,.24),.24 if big else .2)
    ringfloat(sc,(-front*.45,-front*.85,.12),.3 if big else .24,'wred','wwhite',np.eye(3))
    ringfloat(sc,(front*1.02,-front*.3,.34),.32 if big else .25,'wyellow','wblue',Rx(pi/2-.3))
    if big:
        sc.put(ball(.2,'wyellow',sy=.22,sz=4.0),V(-front*.66,-front*.8,.7),Ry(.22)); sc.put(ball(.05,'wred',sy=.4,sz=14),V(-front*.66,-front*.84,.7),Ry(.22))
    return lights,[(leaves,ball_)]
def shot(sc,b,c,lights,extra,f,path):
    u=f/8; b.apply(u)
    for o,q,i,a in lights: sc.put(o,q,Rz(a)@Rx(.3*S(2*pi*u+i*.9)))
    leaves,ball_=extra[0]
    for o,top,a in leaves: sc.put(o,top,Rz(a+.08*S(2*pi*u))@Ry(.06*S(a)+.09*S(2*pi*u+a)))
    hop=.55*abs(S(2*pi*u))
    for o,q in ball_: sc.put(o,q+V(0,0,hop))
    sc.shot(path)
xmas_bld.decorate=decorate; xmas_bld.shot=shot
def works_build(n):
    xmas.palette(xmas_works.RACE[n]); c=props.B[n]; kit.STYLE='color'; kit.LINE=.05
    kit.PAL['wood']=('#b98149','#b98149')   # posts stay timber
    if n=='Work_PostBlue': kit.PAL['cloth']=xmas.BASE_PAL['cloth']
    sc=kit.Scene(int(round(c.size*xmas_works.K)),c.ortho*xmas_works.K,c.cz); b=c(sc); b.apply(0); lights=[]
    if 'Post' in n:
        if 'Broken' not in n:
            for k,(x,y,h) in enumerate([(-.21,.06,1.5),(.2,.04,1.66),(0,-.12,1.32)]):
                for z,col in((.72,'wred'),(1.02,'wwhite')): xmas_works.band(sc,.215,(x,y,min(z,h-.1)),col)
            ringfloat(sc,(0,-.36,.62),.24,'wyellow','wred',Rx(pi/2))
        sand(sc,[(.3,-.25,.34),(-.28,-.1,.26)])
    elif n=='Work_Turret':
        parasol(sc,0,.2,2.35,'worange')
        ringfloat(sc,(0,-.95,.55),.42,'wred','wwhite',Rx(pi/2-.35)); sand(sc,[(-.9,-.6,.45),(.95,-.5,.4)])
    else:
        xmas_works.band(sc,1.22,(0,0,2.14),'wteal',.13)
        for i,a in enumerate(np.linspace(-2.6,2.6,13)):
            o=prism([(-.15,0),(.15,0),(0,-.32)],.06,('wred','wyellow','wblue','wpink')[i%4],line=.026); q=V(1.38*S(a),-1.38*C(a),2.06-.14*abs(S(i*pi/3))); sc.put(o,q,Rz(a))
        for i in range(10):
            a=2*pi*i/10; sc.put(ball(.24,'wsand',sz=.35),V(1.5*C(a),1.5*S(a),.28))
        parasol(sc,0,0,2.9,'wpink')
    return sc,b,c,lights
def works_shot(sc,b,c,lights,f,path): b.apply(f/8); sc.shot(path)
xmas_works.build=works_build; xmas_works.shot=works_shot
if __name__=='__main__':
    if sys.argv[1]=='works':
        xmas_works.run(sys.argv[2])
        if sys.argv[2]=='test': os.replace('/mnt/project-files/art-samples/ui/xmas-works.png','/mnt/project-files/art-samples/ui/summer-works.png')
    else:
        xmas_bld.run(sys.argv[1],sys.argv[2:] or xmas_bld.NAMES)
        if sys.argv[1]=='test': os.replace('/mnt/project-files/art-samples/ui/xmas-buildings.png','/mnt/project-files/art-samples/ui/summer-buildings.png')
