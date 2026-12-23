"""large iron deposit / large oil field (centre of the map): gold-rimmed plaza, much bigger landmark"""
import math,os,numpy as np
from PIL import Image
import kit,props,icons
from kit import *
from props import *
S,C,pi=math.sin,math.cos,math.pi
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
def plaza(sc,g):
    """the shared 'this one is special' base: stone plaza with a gold rim and four banner posts"""
    P=sc.put; P(disc(2.55,2.15,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(2.38,2.0,'gold',.01,k=4),V(0,0,0)); P(disc(2.12,1.76,'stone',.02,k=5),V(0,0,0)); P(disc(1.82,1.5,'dirt',.03,k=4),V(0,0,0))
    for x,y in((-2.05,-.95),(2.05,-.95),(-2.05,.85),(2.05,.85)):
        P(capsule(1.15,.06,.06,'wood'),V(x,y,0)); P(ball(.13,'gold'),V(x,y,1.2))
        P(prism([(0,0),(.5,0),(.5,-.55),(.25,-.4),(0,-.55)],.05,'red',line=.03),V(x+(.04 if x<0 else -.54),y,1.08))
def sparkle(): return prism([((.24 if i%2==0 else .06)*S(i*pi/4),(.24 if i%2==0 else .06)*C(i*pi/4)) for i in range(8)],.02,'glow',flat=True,line=.02)
def twinkle(sc,st,u):
    for i,(o,p) in enumerate(st): q=(u+i/len(st))%1; sc.put(o,p,scale=max(.05,S(pi*q*2)) if q<.5 else .001,vis=q<.5)
class BigDeposit:
    """대형 철 광맥"""
    size=512; ortho=5.5; cz=1.25; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(9); plaza(sc,g)
        def crystal(x,y,h,r,tx,ty,c): P(obj(*lathe([(r*.75,0),(r,h*.62),(.01,h)],6),c,smooth=False),V(x,y,0),Ry(tx)@Rx(ty))
        for x,y,h,r,tx,ty,c in((0,.35,3.0,.62,.02,0,'aqua'),(-.75,.3,2.1,.45,-.32,0,'stone'),(.8,.3,2.3,.46,.34,0,'stone'),(-1.25,-.05,1.3,.34,-.6,.15,'aqua'),(1.35,-.1,1.25,.33,.65,.15,'aqua'),(.3,-.35,1.35,.36,.2,.35,'stone'),(-.45,-.45,1.0,.3,-.25,.42,'stone2'),(.15,.95,1.9,.42,-.1,-.3,'stone2')): crystal(x,y,h,r,tx,ty,c)
        P(torus_(.95,.09,'gold'),V(0,.35,.55))
        # mine cart full of ore
        P(box(.8,.5,.4,'wood',(0,0,.32)),V(-1.1,-1.25,0)); P(box(.86,.56,.09,'iron',(0,0,.5)),V(-1.1,-1.25,0))
        for q in(-1,1): P(ball(.15,'dark',sy=.5),V(-1.1+q*.28,-1.52,.15))
        for i in range(6): P(ball(.17,'aqua' if i%2 else 'gold',n=6),V(-1.35+.1*i,-1.25+g.uniform(-.1,.1),.62+g.uniform(0,.1)))
        for i in range(9): a=g.uniform(0,6.28); d=g.uniform(1.2,1.65); P(obj(*lathe([(.08,-.05),(.16,.05),(.02,.18)],5),'gold' if i%3==0 else 'stone2',smooth=False,line=.025),V(d*C(a),d*S(a)*.8,.06),Rz(i))
        P(capsule(1.1,.05,.05,'wood'),V(.55,-1.4,.08),frame(V(1,.35,0))); P(horn(.42,.09,1.1,'gold'),V(1.57,-1.04,.08),Rx(-pi/2)@Rz(.3))
        s.st=[(sparkle(),p) for p in(V(-.25,-.5,2.6),V(1.35,-.5,1.45),V(-1.35,-.6,1.2),V(.75,-.5,2.0))]
    def apply(s,u): twinkle(s.sc,s.st,u)
class BigOilWell:
    """대형 유전: tall derrick with a gusher"""
    size=512; ortho=5.9; cz=1.55; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(12); plaza(sc,g)
        P(disc(1.6,1.2,'dark',.045,k=8),V(0,-.15,0))
        def leg(a,b,r=.09,c='wood'): d=b-a; P(capsule(float(np.linalg.norm(d)),r,r,c),a,frame(d/np.linalg.norm(d)))
        top=3.0
        corners=[(-.95,-.6),(.95,-.6),(.95,.65),(-.95,.65)]
        at=lambda i,t: V(corners[i][0]*(1-.68*t),corners[i][1]*(1-.68*t),top*t)
        for i in range(4): leg(at(i,0),at(i,1))
        for t in(.36,.68,1.0):
            for i in range(4): leg(at(i,t),at((i+1)%4,t),.055)
        for t0,t1 in((0,.36),(.36,.68)): leg(at(0,t0),at(1,t1),.04); leg(at(1,t0),at(0,t1),.04)
        P(box(.78,.56,.16,'gold',(0,0,.08)),V(0,0,top)); 
        def barrel(x,y,z=0): P(obj(*lathe([(.22,0),(.3,.28),(.22,.58)],12),'wood'),V(x,y,z)); P(torus_(.28,.026,'gold'),V(x,y,z+.17)); P(torus_(.28,.026,'gold'),V(x,y,z+.43))
        barrel(1.45,-.8); barrel(1.85,-.35); barrel(1.3,-.25); barrel(1.55,-.55,.55)
        P(box(.6,.5,.45,'iron',(0,0,.22)),V(-1.55,-.55,0)); P(capsule(1.0,.08,.08,'iron'),V(-1.5,-.55,.45),frame(V(.9,.3,.15)))
        s.jet=Tube(5,.17,'dark',line=.03); s.crown=[ball(.3,'dark') for _ in range(5)]; s.drop=[ball(.13,'dark',sz=1.4,line=.02) for _ in range(10)]; s.rip=[torus_(.4,.025,'iron') for _ in range(2)]
        s.st=[(sparkle(),p) for p in(V(-1.0,-.8,.9),V(1.0,-.7,2.4),V(.55,-1.0,4.0))]
    def apply(s,u):
        w=2*pi*u; h=3.95+.16*S(w)
        s.jet.set([V(.04*S(w*2+i),0,.1+(h-.1)*i/4) for i in range(5)]); s.sc.put(s.jet,V(0,0,0))
        for i,o in enumerate(s.crown):
            a=i*2*pi/5+w/5; s.sc.put(o,V(.3*C(a),.2*S(a),h+.06*S(w+i*2)),scale=1+.15*S(w*2+i))
        for i,o in enumerate(s.drop):
            q=(u+i*.37)%1; a=i*2*pi/10; s.sc.put(o,V(1.15*q*C(a),.8*q*S(a),h+.7*q-3.0*q*q),scale=1-.45*q)
        for i,o in enumerate(s.rip): q=(u+i/2)%1; s.sc.put(o,V(0,-.15,.06),scale=.6+2.4*q,vis=q<.85)
        twinkle(s.sc,s.st,u)
props.B.update(Resource_Iron_Big=BigDeposit,Resource_Oil_Big=BigOilWell)
def sheet(n):
    c=props.B[n]; z=int(round(c.size*.75)); s=Image.new('RGBA',(z*8,z))
    for f in range(8): s.paste(Image.open(f'out/color/{n}/idle_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
    s.quantize(256,method=Image.FASTOCTREE).save(f'{RES}/Buildings/{n}_idle.png')
def portrait(n,cols):
    c=props.B[n]; kit.STYLE='color'; kit.LINE=.045; sc=Scene(768,c.ortho*(1.0 if "Oil" in n else .88),c.cz*(1.0 if "Oil" in n else .9),elev=28); c(sc).apply(.12); sc.shot(f'hero/p_{n}.png')
    icons.frame_icon(Image.open(f'hero/p_{n}.png').convert('RGBA'),cols[0],cols[1],cols[2],f'{RES}/World/{n}.png',rim='#ffd84a')
if __name__=='__main__':
    import sys
    for n,cols in(('Resource_Iron_Big',('#ffe9a8','#c48a1e','#fff6d0')),('Resource_Oil_Big',('#ffe9a8','#8a4fb0','#fff6d0'))):
        frames=[0] if 'test' in sys.argv else None
        props.bake(n,'color',frames)
        if not frames: sheet(n)
        portrait(n,cols)
    s=Image.new('RGBA',(1280,320),(120,150,90,255))
    for i,n in enumerate(('Resource_Iron','Resource_Iron_Big','Resource_Oil','Resource_Oil_Big')):
        p=Image.open(f'{RES}/World/{n}.png').convert('RGBA').resize((300,300)); s.alpha_composite(p,(i*320+10,10))
    s.convert('RGB').save('/mnt/project-files/art-samples/ui/big-resources.png')
