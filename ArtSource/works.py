"""road works: palisade posts (laid along any angle in game), demonic turret, angelic shrine"""
import math,os,numpy as np
from PIL import Image
import kit,props,icons
from kit import *
from props import *
S,C,pi=math.sin,math.cos,math.pi
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
def cyl(P,x,y,h,r,c,lean=(0,0),z=0,n=9,tip=True):
    R=Ry(lean[0])@Rx(lean[1])
    P(obj(*lathe([(r,0),(r*.92,h)],n),c,smooth=False),V(x,y,z),R)
    if tip: P(obj(*lathe([(r*.92,0),(.01,r*2.1)],n),'ivory',smooth=False,line=.035),V(x,y,z)+R@V(0,0,h),R)
def post(P,variant,g):
    P(disc(.55,.42,'dark',0,k=2,alpha=.28),V(0,0,0)); P(disc(.46,.34,'fur2',.01,k=5),V(0,0,0))
    if variant=='broken':
        for x,y,h,a in((-.2,.02,.7,-.25),(.18,-.06,1.05,.12),(.02,.14,.45,.3)): cyl(P,x,y,h,.2,'wood',(a,0),tip=False); P(obj(*lathe([(.19,0),(.05,.22)],5),'rope',smooth=False),V(x+S(a)*h,y,h*C(a)),Ry(a))
        P(capsule(.9,.13,.13,'wood'),V(-.55,-.3,.13),frame(V(1,.3,0)))
    else:
        for x,y,h,a in((-.21,.06,1.5,-.04),(.2,.04,1.66,.03),(0,-.12,1.32,0)): cyl(P,x,y,h,.22,'wood',(a,0))
        for z in(.45,1.0): P(torus_(.4,.05,'rope'),V(0,-.01,z))
def Post(variant):
    class K:
        size=160; ortho=3.2; cz=1.05; frames=1
        def __init__(s,sc):
            post(sc.put,variant,rng(3))
            if variant in('blue','red'):
                c='cloth' if variant=='blue' else 'red'
                sc.put(capsule(2.4,.055,.055,'wood'),V(0,-.28,0)); sc.put(ball(.12,'gold'),V(0,-.28,2.46))
                sc.put(prism([(0,0),(.75,0),(.75,-.75),(.38,-.52),(0,-.75)],.05,c,line=.035),V(.05,-.3,2.32))
        def apply(s,u): pass
    return K
class Turret:
    """데모닉 포탑: black rock spire crowned with horns around a burning eye"""
    size=384; ortho=6.2; cz=2.0; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(5); P(disc(1.75,1.45,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(1.55,1.28,'dirt',.01,k=6),V(0,0,0))
        for i in range(9):
            a=2*pi*i/9; h=g.uniform(.45,.9); P(obj(*lathe([(.28,0),(.17,h*.5),(.01,h)],6),'demon' if i%3==0 else 'iron',smooth=False),V(1.15*C(a),.92*S(a),0),Rz(a))
        P(obj(*lathe([(1.0,0),(.66,.9),(.55,2.1),(.82,2.45),(.82,2.75),(.6,2.8)],8),'iron',smooth=False),V(0,0,0))
        P(torus_(.64,.09,'demon2'),V(0,0,1.0)); P(torus_(.58,.08,'demon2'),V(0,0,1.95))
        P(box(.3,.1,.6,'dark',line=.04),V(0,-.8,.42)); P(box(.14,.08,.34,'rage',flat=True,line=.03),V(0,-.66,1.45))
        for i in range(6):
            a=2*pi*i/6+pi/6; P(horn(1.15,.17,1.0,'bone'),V(.72*C(a),.72*S(a),2.7),Rz(a))
        for q in(-1,1): P(ball(.13,'bone',sy=.6),V(q*.2,-.83,1.0))
        s.eye=ball(.42,'fire'); s.iris=ball(.16,'dark',sx=.45,line=0,flat=True); s.fl=[(flame(r=.16,c='rage'),(-.45,-.35),.75,0),(flame(r=.16,c='rage'),(.45,-.35),.75,2),(flame(r=.14),(0,.35),.95,1)]
    def apply(s,u):
        w=2*pi*u; z=3.6+.12*S(w)
        s.sc.put(s.eye,V(0,0,z),scale=1+.07*S(w*2)); s.sc.put(s.iris,V(.08*S(w),-.45,z))
        for t,(x,y),h,ph in s.fl: setflame(s.sc,t,V(x,y,2.72),h,w+ph,.09)
class Shrine:
    """엔젤릭 신전: white columns, gold dome and a turning light crystal"""
    size=384; ortho=6.2; cz=2.0; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; P(disc(2.1,1.75,'dark',0,k=2,alpha=.22),V(0,0,0))
        P(obj(*lathe([(1.7,0),(1.62,.22),(1.35,.22),(1.28,.45)],16),'ivory',smooth=False),V(0,0,0)); P(torus_(1.5,.07,'gold'),V(0,0,.24))
        for i in range(6):
            a=2*pi*i/6; x,y=1.02*C(a),1.02*S(a); P(obj(*lathe([(.19,0),(.14,.15),(.13,1.45),(.19,1.6)],9),'white'),V(x,y,.45)); P(ball(.1,'gold'),V(x,y,2.12))
        P(obj(*lathe([(1.3,0),(1.3,.18),(1.18,.2)],16),'gold',smooth=False),V(0,0,2.04))
        P(obj(*lathe([(1.15,0),(.98,.42),(.6,.74),(.22,.9),(.01,1.25)],12),'aqua',smooth=False),V(0,0,2.22))
        P(ball(.14,'gold'),V(0,0,3.5))
        s.halo=torus_(.72,.07,'gold'); s.core=obj(*lathe([(.01,-.42),(.3,0),(.01,.42)],6),'glow',smooth=False)
        s.sat=[obj(*lathe([(.01,-.24),(.15,0),(.01,.24)],6),'aqua',smooth=False) for _ in range(3)]
    def apply(s,u):
        w=2*pi*u; s.sc.put(s.halo,V(0,0,4.05+.08*S(w)),Rx(.16*S(w)))
        s.sc.put(s.core,V(0,0,1.25+.1*S(w)),Rz(w/6))
        for i,o in enumerate(s.sat): a=w/3+i*2*pi/3; s.sc.put(o,V(1.75*C(a),1.4*S(a),2.3+.18*S(w+i*2)),Rz(a))
STATIC=dict(Work_Post=Post(''),Work_PostBroken=Post('broken'),Work_PostBlue=Post('blue'),Work_PostRed=Post('red'))
props.B.update(STATIC); props.B.update(Work_Turret=Turret,Work_Shrine=Shrine)
def out(n,frames):
    c=props.B[n]; z=int(round(c.size*.75)); s=Image.new('RGBA',(z*frames,z))
    for f in range(frames): s.paste(Image.open(f'out/color/{n}/idle_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
    s.save(f'{RES}/Buildings/{n}_idle.png')
def portrait(n,dest,cols,zoom,cz):
    c=props.B[n]; kit.STYLE='color'; kit.LINE=.04*c.ortho/5; sc=Scene(768,c.ortho*zoom,cz,elev=24); c(sc).apply(.12); sc.shot(f'hero/p_{n}.png')
    icons.frame_icon(Image.open(f'hero/p_{n}.png').convert('RGBA'),cols[0],cols[1],cols[2],f'{RES}/Icons/Building_{dest}.png')
class Wall:
    """portrait of the palisade"""
    size=768; ortho=4.6; cz=1.15; frames=1
    def __init__(s,sc):
        for i,x in enumerate((-1.45,-.72,0,.72,1.45)):
            post(lambda o,p=V(0,0,0),R=None,x=x,**k: sc.put(o,p+V(x,0,0),*(() if R is None else (R,)),**k),'',rng(i))
    def apply(s,u): pass
props.B['Work_Wall']=Wall
if __name__=='__main__':
    import sys
    for n in list(STATIC): props.bake(n,'color'); out(n,1)
    for n in('Work_Turret','Work_Shrine'): props.bake(n,'color'); out(n,8)
    portrait('Work_Wall','Palisade',('#cfe3f8','#4a78b8','#ffffff'),.92,1.1)
    portrait('Work_Turret','Turret',('#e2a0b4','#5b2a4d','#ffd0c0'),.86,2.1)
    portrait('Work_Shrine','Shrine',('#fff3c4','#5aa6b8','#ffffff'),.9,2.1)
    s=Image.new('RGBA',(1600,620),(160,176,108,255))
    ims=[Image.open(f'{RES}/Buildings/Work_{n}_idle.png').convert('RGBA') for n in('Turret','Shrine')]
    for i,im in enumerate(ims): s.alpha_composite(im.crop((0,0,288,288)).resize((380,380)),(i*380,0))
    for i,n in enumerate(('Post','PostBroken','PostBlue','PostRed')): s.alpha_composite(Image.open(f'{RES}/Buildings/Work_{n}_idle.png').convert('RGBA').resize((200,200)),(780+i*200,60))
    for i,n in enumerate(('Palisade','Turret','Shrine')): s.alpha_composite(Image.open(f'{RES}/Icons/Building_{n}.png').convert('RGBA'),(40+i*300,360))
    s.convert('RGB').save('works_sheet.png')
