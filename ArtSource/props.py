import sys,os,math,numpy as np
import kit; from kit import *
pi=math.pi; S=math.sin; C=math.cos; I=np.eye(3)
def flame(n=9,r=.16,c='fire'): return Tube(n,lambda t:r*(S(pi*min(1,.14+t*.86))**.8)*(1-.4*t)+.004,c,line=.0,flat=True)
def setflame(sc,t,base,h,ph,amp=.08,n=9): t.set([V(*base)+V(amp*S(j*5-ph)*j,0,h*j*(1+.18*S(ph*1+base[0]*9))) for j in np.linspace(0,1,n)]); sc.put(t,V(0,0,0))
def rng(k): return np.random.default_rng(k)
def disc(rx,ry,c,z=0,n=30,k=0,**kw):
    g=rng(k); r=1+.05*np.array([S(3*a+k)+.7*S(5*a+k*2) for a in np.linspace(0,2*pi,n,endpoint=False)])
    return obj([(rx*r[i]*C(2*pi*i/n),ry*r[i]*S(2*pi*i/n),z) for i in range(n)],[tuple(range(n))],c,flat=True,line=0,**kw)
class Castle:
    size=512; ortho=8.4; cz=1.35; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; P(disc(3.75,3.45,'dark',.0,k=2,alpha=.30),V(0,0,0)); P(disc(3.5,3.2,'grass',.01,k=1),V(0,0,0)); P(disc(.75,1.0,'dirt',.02,k=3),V(0,-2.55,0))
        def bricks(cx,y,w,h,k):   # short ink ticks on south faces
            g=rng(k)
            for _ in range(int(w*h*5)):
                P(box(.20,.012,.028,'stone2',line=0,flat=True),V(cx+g.uniform(-w/2+.14,w/2-.14),y-.005,g.uniform(.12,h-.12)))
        def wall(x,y,w,d,h,k=0,mer=True):
            P(box(w,d,h,'stone',(0,0,h/2)),V(x,y,0)); P(box(w+.1,d+.1,.10,'stone2',(0,0,h)),V(x,y,0)); bricks(x,y-d/2,w,h,k)
            if mer:
                L=max(w,d); n=int(L/.36)
                for i in range(n):
                    q=(i-(n-1)/2)*L/n
                    for e in(-1,1): P(box(.19,.13,.2,'stone',(0,0,h+.15)) if w>d else box(.13,.19,.2,'stone',(0,0,h+.15)),V(x+q,y+e*(d/2),0) if w>d else V(x+e*(w/2),y+q,0))
        def tower(x,y,r,h,rh,k):
            P(cone(r*1.08,r,h,'stone',n=18),V(x,y,0)); P(obj(*lathe([(r,h-.12),(r*1.22,h+.05),(r*1.22,h+.28),(r*.9,h+.28)],18),'stone2'),V(x,y,0)); P(obj(*lathe([(r*1.34,0),(r*.62,rh*.55),(.02,rh)],18),'roof'),V(x,y,h+.26)); P(capsule(.55,.025,.02,'leather',line=.025),V(x,y,h+.2+rh))
            for i in range(9):
                g=rng(k*31+i); a=g.uniform(-2.7,-.4); P(box(.17,.02,.028,'stone2',line=0,flat=True),V(x+r*1.05*C(a),y+r*1.05*S(a),g.uniform(.15,h-.3)),Rz(a+pi/2))
            P(box(.10,.05,.26,'dark',line=.02),V(x,y-r*1.02,h*.62)); f=Sheet(6,2,'cloth',thick=.02,line=.025); s.flags.append((f,V(x,y,h+rh+.70),.55,x)); 
        s.flags=[]
        wall(0,1.75,3.9,.34,1.1,1); wall(-1.95,0,.34,3.5,1.1,2); wall(1.95,0,.34,3.5,1.1,3)
        for x in(-1.28,1.28): wall(x,-1.75,1.35,.34,1.1,4+int(x>0))
        # keep
        P(box(1.75,1.5,2.5,'stone',(0,0,1.25)),V(0,.55,0)); P(box(1.95,1.7,.16,'stone2',(0,0,2.5)),V(0,.55,0)); bricks(0,-.2,1.75,2.5,9)
        for i in range(5):
            for e in(-1,1): P(box(.22,.14,.24,'stone',(0,0,2.7)),V((i-2)*.42,.55+e*.80,0)); P(box(.14,.2,.24,'stone',(0,0,2.7)),V(e*.92,.55+(i-2)*.36,0))
        P(obj([(-.72,-.6,0),(.72,-.6,0),(.72,.6,0),(-.72,.6,0),(0,0,1.25)],[(0,1,2,3),(0,1,4),(1,2,4),(2,3,4),(3,0,4)],'roof',smooth=False),V(0,.55,2.6)); [P(capsule(1.55,.018,.018,'eye',line=0,flat=True),V(x,-.05,2.6),frame(V(-x,.6,1.25))) for x in(-.72,.72)]; P(capsule(.75,.03,.022,'leather',line=.025),V(0,.55,3.75)); s.flags.append((Sheet(8,2,'cloth',thick=.02,line=.025),V(0,.55,4.42),.95,.4))
        for x in(-.45,0,.45): P(box(.17,.05,.36,'fire2',flat=True,line=.03),V(x,-.21,1.85))
        # banners on keep
        for x in(-.62,.62): P(prism([(-.13,0),(.13,0),(.13,-.62),(0,-.78),(-.13,-.62)],.03,'cloth',line=.025),V(x,-.24,1.45))
        # gatehouse
        P(box(1.25,.62,1.55,'stone',(0,0,.775)),V(0,-1.85,0)); P(box(1.4,.75,.13,'stone2',(0,0,1.55)),V(0,-1.85,0)); bricks(0,-2.16,1.25,1.5,12)
        for i in range(4):
            for e in(-1,1): P(box(.2,.13,.2,'stone',(0,0,1.72)),V((i-1.5)*.38,-1.85+e*.32,0))
        ar=[(-.36,0),(.36,0),(.36,.62)]+[(.36*C(a),.62+.36*S(a)) for a in np.linspace(.3,pi-.3,8)]+[(-.36,.62)]
        P(prism([(x*1.22,z*1.1) for x,z in ar],.05,'stone2'),V(0,-2.17,0)); P(prism(ar,.06,'dark',line=.0),V(0,-2.19,0))
        for x in(-.2,0,.2): P(capsule(.8 if x==0 else .7,.022,.022,'steel2',line=0),V(x,-2.23,.05))
        P(box(.82,.75,.07,'wood',(0,0,0)),V(0,-2.6,.06),Rx(-.0)); [P(box(.80,.02,.075,'leather',line=0),V(0,-2.35-.17*i,.066)) for i in range(4)]
        for i,(x,y) in enumerate([(-1.95,1.75),(1.95,1.75),(-1.95,-1.75),(1.95,-1.75)]): tower(x,y,.50,1.75,1.15,i+1)
        g=rng(5)
        for i in range(9): a=g.uniform(0,2*pi); P(cone(.09,0,.2,'grass',n=5,line=.02),V(3.15*C(a),2.9*S(a),0))
        s.tf=[]
        for x in(-.78,.78): P(capsule(.3,.03,.04,'leather',line=.025),V(x,-2.24,.62)); a,b=flame(r=.12),flame(r=.065,c='fire2'); s.tf.append((x,a,b))
        s.smoke=[ball(.2,'smoke',line=.025) for _ in range(4)]; P(box(.26,.26,.6,'stone2',(0,0,.3)),V(-.55,1.05,2.5))
    def apply(s,u):
        w=2*pi*u
        for f,p,L,ph in s.flags: f.set(lambda i,j: p+V(L*i,.07*i*S(w-i*5+ph*2),-.32*(j-.5)*(1-.55*i)-.06*i+.05*i*S(w-i*4+ph))); s.sc.put(f,V(0,0,0))
        for x,a,b in s.tf: setflame(s.sc,a,(x,-2.26,.92),.50,w+x*3); setflame(s.sc,b,(x,-2.36,.93),.28,w+x*3+1)
        for i,o in enumerate(s.smoke): q=(u+i)/4; s.sc.put(o,V(-.55+.5*q*q+.08*S(q*9),1.05,3.15+1.25*q),scale=max(.05,S(pi*(q*.92+.06))**.7*(.5+.7*q)))
class Hut:
    size=512; ortho=6.6; cz=1.15; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(3); P(disc(2.85,2.55,'dark',.0,k=2,alpha=.30),V(0,0,0)); P(disc(2.65,2.4,'dirt',.01,k=4),V(0,-.05,0))
        P(obj(*lathe([(1.75,0),(1.62,.45),(1.28,1.05),(.75,1.7),(.2,2.15)],18),'fur2'),V(0,.35,0))
        # layered ragged hide
        for r0,z0,r1,z1,c in((1.82,.42,1.25,1.12,'fur'),(1.42,1.0,.72,1.75,'fur2'),(.92,1.55,.2,2.2,'fur')):
            n=30; v=[];fs=[]
            for i in range(n): a=2*pi*i/n; k=(1 if i%2 else .0)*.30+g.uniform(0,.10); v.append(((r0+.04)*C(a),(r0+.04)*S(a),z0-k))
            for i in range(n): a=2*pi*i/n; v.append((r1*C(a),r1*S(a),z1))
            P(obj(v,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],c,thick=.05),V(0,.35,0))
        def bone(a,b,r=.09):
            a,b=V(*a),V(*b); L=np.linalg.norm(b-a); R=frame(b-a); P(capsule(L,r*.75,r*.75,'bone'),a,R)
            for p in(a,b):
                for q in(-1,1): P(ball(r*1.15,'bone'),p+R@V(q*r*.75,0,0))
        bone((-.52,-1.62,.1),(-.44,-1.22,1.25),.11); bone((.52,-1.62,.1),(.44,-1.22,1.25),.11); bone((-.72,-1.36,1.28),(.72,-1.36,1.28),.10)
        P(prism([(-.42,0),(.42,0),(.36,1.22),(-.36,1.22)],.5,'dark',line=.0),V(0,-1.36,.02)); P(prism([(-.30,0),(.30,0),(.10,.55),(-.10,.55)],.02,'rage',line=0,flat=True,alpha=.45),V(0,-1.63,.02))
        for x in(-1,1): bone((x*1.60,-1.05,.12),(x*.86,-.62,1.50),.09); P(horn(.75,.13,.9),V(x*1.05,-.15,1.35),I if x>0 else Rz(pi))
        for i in range(6): a=i*pi/3; P(horn(.75,.075,.75,'bone'),V(.1*C(a),.35+.1*S(a),2.1),Rz(a))
        P(obj(*lathe([(.24,-.09),(.29,0),(.24,.09)],12),'leather'),V(0,.35,2.14))
        def skull(p,k=1.,yaw=0):
            R=Rz(yaw); P(ball(.21*k,'bone',sz=.95),V(*p),R); P(box(.22*k,.2*k,.15*k,'bone',line=.03),V(*p)+R@V(0,-.08*k,-.17*k),R)
            for x in(-1,1): P(ball(.06*k,'eye',sy=.5,line=0,flat=True),V(*p)+R@V(x*.085*k,-.195*k,-.01),R)
            for x in(-1,1): P(horn(.26*k,.055*k,.8,'horn',line=.025),V(*p)+R@V(x*.13*k,0,.12*k),R if x>0 else R@Rz(pi))
        skull((0,-1.52,1.34),1.35)
        for i,(x,y,h) in enumerate([(-2.15,-.75,1.25),(2.15,-.75,1.25),(-1.95,.85,1.35),(1.95,.85,1.35)]): P(capsule(h,.05,.04,'leather'),V(x,y,0),Rx(.0)@Ry(.08*(1 if x>0 else -1))); skull((x*1.04,y-.02,h+.1),.95,x*.12)
        skull((1.55,-1.75,.16),.8,.5); bone((-1.0,-2.02,.08),(-.55,-2.16,.08),.055); 
        for x,y in((-2.3,.1),(2.3,.05),(-1.55,1.7),(1.6,1.65)): P(horn(.6,.1,.7,'bone'),V(x,y,0),I if x<0 else Rz(pi))
        # campfire
        s.f=V(-1.45,-1.55,.05)
        for i in range(8): a=i*pi/4; P(obj(*lathe([(.05,-.06),(.12,0),(.09,.09),(.02,.12)],6),'stone2',smooth=False,line=.025),s.f+V(.34*C(a),.34*S(a),.03),Rz(i))
        for a in(.4,2.0,3.4): P(capsule(.42,.05,.05,'wood',line=.025),s.f+V(-.2*C(a),-.2*S(a),.08),frame(V(C(a),S(a),.35)))
        s.fl=[(flame(r=.17,c='rage'),(-.12,0),.62,0),(flame(r=.17,c='rage'),(.13,0),.55,2),(flame(r=.17),(0,-.06),.82,1),(flame(r=.10,c='fire2'),(0,-.18),.48,3)]; s.sp=[ball(.035,'fire',line=0,flat=True) for _ in range(6)]
        s.rag=[Sheet(5,4,'red',thick=.02,line=.025) for _ in 'LR']
    def apply(s,u):
        w=2*pi*u
        for t,(x,y),h,ph in s.fl: setflame(s.sc,t,s.f+V(x,y,.08),h,w+ph,.10)
        for i,o in enumerate(s.sp): q=(u+i*.37)%1; s.sc.put(o,s.f+V(.16*S(i*2.2+q*5),0,.5+1.1*q),scale=1.2-q)
        for t,x in zip(s.rag,(-1,1)):
            p=V(x*2.20,-.84,1.12); t.set(lambda i,j:p+V(x*.42*j+.0+.14*(i-.5)*(1-.0*j),-.02+.05*S(w-j*4),-.45*j*(1-.2*(int(round(i*5))%2)*(j>.9))+.06*j*S(w-j*3+x))); s.sc.put(t,V(0,0,0))
B=dict(Castle_Humanic=Castle,Hut_Demonic=Hut)
def bake(name,style,frames=None,out='/home/user/art/out'):
    kit.STYLE=style; c=B[name]; kit.LINE=.05; sc=Scene(c.size,c.ortho,c.cz); b=c(sc)
    for f in frames or range(c.frames): b.apply(f/c.frames); os.makedirs(f'{out}/{style}/{name}',exist_ok=True); sc.shot(f'{out}/{style}/{name}/idle_{f:02d}.png')
class Fortress:
    """데모닉 성채: black rock keep with horns, a demon skull gate and lava"""
    size=512; ortho=8.8; cz=1.65; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(11); P(disc(3.85,3.5,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(3.6,3.25,'dirt',.01,k=6),V(0,0,0))
        s.moat=disc(3.0,2.65,'rage',.02,k=8); P(s.moat,V(0,0,0)); P(disc(2.72,2.38,'dark',.03,k=9),V(0,0,0)); P(box(.8,.85,.07,'fur2'),V(0,-2.6,.07))
        def spike(x,y,z,h,r,c='dark',tilt=(0,0)): P(obj(*lathe([(r,0),(r*.6,h*.45),(.01,h)],6),c,smooth=False),V(x,y,z),Rz(g.uniform(0,6))if not tilt[0] and not tilt[1] else Rx(tilt[1])@Ry(tilt[0]))
        for i in range(34):
            a=2*pi*i/34; x,y=2.3*C(a),2.0*S(a)
            if y<-1.6 and abs(x)<1.0: continue
            spike(x,y,0,g.uniform(.8,1.5),g.uniform(.28,.38),'demon' if i%3==0 else 'dark')
            if i%2==0: P(horn(.55,.09,.8,'bone'),V(x*1.1,y*1.1,.35),I if x<0 else Rz(pi))
        def tower(x,y,h,r):
            P(obj(*lathe([(r*1.25,0),(r*.85,h*.5),(r*.95,h*.8),(r*.75,h)],7),'iron',smooth=False),V(x,y,0)); P(obj(*lathe([(r*1.05,0),(r*.5,.45),(.01,1.25)],7),'dark',smooth=False),V(x,y,h-.05))
            for q in(-1,1): P(horn(.85,.13,1.1,'bone'),V(x+q*r*.85,y,h-.15),I if q>0 else Rz(pi))
            P(box(.16,.06,.36,'rage',flat=True,line=.035),V(x,y-r*.98,h*.7))
        for x,y,h in((-1.75,1.1,2.3),(1.75,1.1,2.3),(-1.95,-.9,1.7),(1.95,-.9,1.7)): tower(x,y,h,.42)
        P(obj(*lathe([(1.45,0),(1.05,1.3),(1.1,2.0),(.8,2.8)],8),'demon',smooth=False),V(0,.55,0))
        P(obj(*lathe([(1.0,2.7),(.55,3.3),(.01,4.3)],8),'dark',smooth=False),V(0,.55,0))
        for q in(-1,1): P(horn(1.6,.24,1.25,'bone'),V(q*.8,.3,2.6),I if q>0 else Rz(pi)); P(horn(.9,.16,.4,'dark'),V(q*.55,.55,2.9),Ry(q*.45))
        for x,z in((-.42,2.25),(.42,2.25)): P(prism([(-.22,.1),(.22,-.02),(.14,-.14),(-.16,-.1)],.05,'fire2',flat=True,line=.05),V(x,-.5,z),np.diag([-1. if x<0 else 1.,1,1])@I)
        P(prism([(-.5,.14),(-.3,-.06),(-.15,.1),(0,-.08),(.15,.1),(.3,-.06),(.5,.14),(.3,-.24),(0,-.28),(-.3,-.24)],.06,'rage',flat=True,line=.05),V(0,-.55,1.75))
        # skull gate
        P(ball(.72,'bone',sz=.9,sy=.75),V(0,-1.6,1.35)); P(box(1.15,.5,.3,'bone'),V(0,-1.9,1.0))
        for x in(-.27,.27): P(ball(.19,'eye',sy=.45,line=0,flat=True),V(x,-2.13,1.4)); P(ball(.07,'rage',line=0,flat=True),V(x,-2.24,1.38))
        P(prism([(-.09,0),(.09,0),(0,.18)],.05,'eye',line=0,flat=True),V(0,-2.18,1.05))
        P(box(1.0,.5,.9,'dark',(0,0,.45),line=.0),V(0,-1.75,0)); P(prism([(-.36,0),(.36,0),(.2,.5),(-.2,.5)],.03,'rage',flat=True,line=0),V(0,-2.02,.06))
        for i,x in enumerate((-.45,-.27,-.09,.09,.27,.45)): P(cone(.075,0,.3,'white',n=6),V(x,-2.12,.9),Rx(pi))
        for q in(-1,1): P(horn(1.0,.2,1.0,'bone'),V(q*.62,-1.6,1.7),I if q>0 else Rz(pi)); P(obj(*lathe([(.22,0),(.16,1.0),(.2,1.1)],7),'iron',smooth=False),V(q*1.0,-2.05,0))
        s.tf=[((q*1.0,-2.08,1.1),flame(r=.19,c='rage'),flame(r=.10)) for q in(-1,1)]; s.emb=[ball(.04,'fire',line=0,flat=True) for _ in range(14)]; s.bub=[ball(.11,'fire2',line=.02,flat=True) for _ in range(8)]
    def apply(s,u):
        w=2*pi*u
        for p,a,b in s.tf: setflame(s.sc,a,p,.75,w+p[0]); setflame(s.sc,b,(p[0],p[1]-.12,p[2]),.42,w+p[0]+1)
        for i,o in enumerate(s.emb): q=(u+i*.37)%1; s.sc.put(o,V(2.4*S(i*2.3)+.15*S(q*7),1.6*C(i*1.7),.3+3.2*q),scale=1.2-q)
        for i,o in enumerate(s.bub): a=i*2*pi/8+.3; q=(u+i*.29)%1; s.sc.put(o,V(2.86*C(a),2.5*S(a),.06),scale=max(.05,S(pi*q)))
class Cottage:
    """휴머닉 움막: thatched plank hut with a campfire"""
    size=512; ortho=6.6; cz=1.2; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(7); P(disc(2.85,2.55,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(2.65,2.4,'grass',.01,k=4),V(0,-.05,0)); P(disc(1.6,1.1,'dirt',.02,k=5),V(-.3,-1.15,0))
        P(box(2.5,1.9,1.25,'wood',(0,0,.625)),V(0,.35,0))
        for i in range(1,10): P(box(.028,.012,1.2,'leather',line=0,flat=True),V(-1.25+i*.25,-.605,.63))
        P(prism([(-1.25,0),(1.25,0),(0,1.0)],1.88,'wood'),V(0,.35,1.25))
        for q in(-1,1):   # thatch slopes
            c=[(0,2.45),(q*1.62,1.12)]
            v=[(x,y,z) for y in(-.85,1.55) for x,z in c]; P(obj(v,[(0,1,3,2)],'rope',smooth=False,thick=.16),V(0,0,0))
            for k in range(3):
                t=.3+.3*k; x=q*1.62*t; z=2.45-1.33*t
                for j in range(9): y=-.78+j*.28+g.uniform(-.05,.05); P(prism([(-.035,.12),(.035,.12),(0,-.12)],.02,'leather',line=0),V(x+q*.07,y,z+.07),Rz(pi/2)@Ry(q*.0))
            for j in range(13): y=-.82+j*.2; P(cone(.07,0,.24,'rope',n=5,line=.02),V(q*1.62,y,1.14),Ry(q*(pi-.9)))
        P(capsule(2.55,.09,.09,'leather'),V(0,-.92,2.5),frame(V(0,1,0)))
        for q in(-1,1): P(capsule(.62,.06,.05,'leather'),V(-q*.18,-.9,2.32),Ry(q*.65))
        P(box(.72,.08,1.02,'leather',(0,0,.51)),V(-.3,-.62,0)); P(box(.54,.09,.90,'dark',(0,0,.45),line=0),V(-.3,-.63,0)); P(box(.86,.1,.12,'leather'),V(-.3,-.66,1.08))
        P(box(.46,.07,.42,'leather'),V(.68,-.62,.78)); P(box(.32,.08,.28,'fire2',flat=True),V(.68,-.63,.78)); P(box(.04,.09,.3,'leather',line=0),V(.68,-.64,.78))
        def barrel(x,y): P(obj(*lathe([(.2,0),(.27,.25),(.2,.52)],12),'wood'),V(x,y,0)); P(torus_(.255,.022,'iron'),V(x,y,.16)); P(torus_(.255,.022,'iron'),V(x,y,.38))
        barrel(1.65,-.55); barrel(1.95,-.15)
        for i,(x,z) in enumerate([(-1.9,.14),(-1.9,.4),(-1.62,.14)]): P(capsule(.9,.13,.13,'wood'),V(x,-.1,z),frame(V(0,1,0))); P(ball(.11,'rope',sy=.3),V(x,-.19,z))
        for i in range(10): a=g.uniform(0,6.28); P(cone(.09,0,.2,'grass',n=5,line=.02),V(2.35*C(a),2.1*S(a),0))
        P(box(.3,.3,.7,'stone2',(0,0,.35)),V(.7,.9,1.7)); s.smoke=[ball(.2,'smoke',line=.025) for _ in range(4)]
        s.f=V(-1.4,-1.5,.05)
        for i in range(8): a=i*pi/4; P(obj(*lathe([(.05,-.06),(.12,0),(.09,.09),(.02,.12)],6),'stone2',smooth=False,line=.025),s.f+V(.34*C(a),.34*S(a),.03),Rz(i))
        for a in(.4,2.0,3.4): P(capsule(.42,.05,.05,'wood',line=.025),s.f+V(-.2*C(a),-.2*S(a),.08),frame(V(C(a),S(a),.35)))
        s.fl=[(flame(r=.17,c='rage'),(-.12,0),.62,0),(flame(r=.17),(.13,0),.55,2),(flame(r=.14),(0,-.06),.78,1),(flame(r=.09,c='fire2'),(0,-.18),.46,3)]
        P(capsule(1.0,.04,.04,'wood'),V(1.35,-1.45,0)); s.flag=Sheet(6,3,'cloth',thick=.025,line=.025)
    def apply(s,u):
        w=2*pi*u
        for t,(x,y),h,ph in s.fl: setflame(s.sc,t,s.f+V(x,y,.08),h,w+ph,.10)
        for i,o in enumerate(s.smoke): q=(u+i)/4; s.sc.put(o,V(.7+.6*q*q+.08*S(q*9),.9,2.45+1.2*q),scale=max(.05,S(pi*(q*.92+.06))**.7*(.5+.7*q)))
        s.flag.set(lambda i,j: V(1.35+.6*i,-1.45+.07*i*S(w-i*5),1.02-.36*(j-.5)*(1-.4*i)-.20+.05*i*S(w-i*4))); s.sc.put(s.flag,V(0,0,0))
def torus_(R0,r,c): return obj(*lathe([(R0+r*C(a),r*S(a)) for a in np.linspace(0,2*pi,9)],20,False),c,line=.02)
class Deposit:
    """철 광맥"""
    size=384; ortho=4.8; cz=.8; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; g=rng(4); P(disc(2.0,1.75,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(1.82,1.6,'dirt',.01,k=4),V(0,-.05,0))
        def crystal(x,y,h,r,tx,ty,c): P(obj(*lathe([(r*.75,0),(r,h*.62),(.01,h)],6),c,smooth=False),V(x,y,0),Ry(tx)@Rx(ty))
        for x,y,h,r,tx,ty in((0,.3,1.9,.42,.06,0),(-.55,.2,1.3,.32,-.35,0),(.62,.15,1.45,.33,.38,0),(-.95,-.1,.8,.25,-.6,.15),(1.02,-.2,.75,.24,.65,.15),(.2,-.35,.9,.28,.18,.35),(-.35,-.45,.65,.22,-.22,.42),(.1,.85,1.2,.3,-.1,-.3)): crystal(x,y,h,r,tx,ty,'stone' if h>1 else 'stone2')
        for i in range(12): a=g.uniform(0,6.28); d=g.uniform(1.0,1.55); P(obj(*lathe([(.08,-.05),(.15,.04),(.02,.15)],5),'stone2',smooth=False,line=.025),V(d*C(a),d*S(a)*.85,.05),Rz(i))
        P(capsule(1.0,.04,.04,'wood'),V(.45,-1.25,.08),frame(V(1,.35,0))); P(horn(.34,.07,1.1,'steel2'),V(1.38,-.93,.08),Rx(-pi/2)@Rz(.3))
        def star(): return prism([((.16 if i%2==0 else .04)*S(i*pi/4),(.16 if i%2==0 else .04)*C(i*pi/4)) for i in range(8)],.02,'glow',flat=True,line=.015)
        s.st=[(star(),p) for p in(V(-.15,-.35,1.55),V(.95,-.4,1.1),V(-.9,-.55,.7))]
    def apply(s,u):
        for i,(o,p) in enumerate(s.st): q=(u+i/3)%1; s.sc.put(o,p,scale=max(.05,S(pi*q*2)) if q<.5 else .001,vis=q<.5)
class OilWell:
    """유전: wooden pumpjack over a black pool"""
    size=384; ortho=5.4; cz=1.0; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; P(disc(2.3,1.95,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(2.1,1.78,'dirt',.01,k=4),V(0,0,0)); P(disc(1.15,.85,'dark',.03,k=7),V(-.75,-.4,0))
        for x,y,r in((-1.6,-1.05,.2),(.35,-1.0,.15),(-.1,.35,.18)): P(disc(r,r*.8,'dark',.035,k=3),V(x,y,0))
        for y in(-.3,.3):
            for x in(.05,.95): P(capsule(1.65,.07,.06,'wood'),V(x,y+.25,0),frame(V((.5-x),-y*.9,1.55)))
        P(box(.55,.5,.45,'wood',(0,0,.22)),V(1.45,.25,0)); P(box(.62,.57,.1,'leather',(0,0,.45)),V(1.45,.25,0)); P(ball(.11,'iron'),V(.5,.25,1.6))
        s.beam=box(2.2,.16,.18,'wood'); s.head=prism([(-.26,.38),(.08,.34),(.2,-.02),(.08,-.42),(-.24,-.44),(-.06,-.02)],.2,'leather'); s.rod=Tube(2,.028,'dark',line=0,flat=True); s.rod2=Tube(2,.045,'iron',line=.02); s.drop=[ball(.09,'dark',sz=1.4,line=0,flat=True) for _ in range(3)]; s.rip=[torus_(.3,.018,'iron') for _ in range(2)]; s.bub=ball(.13,'dark',line=.02)
    def apply(s,u):
        w=2*pi*u; a=.22*S(w); piv=V(.5,.25,1.68); R=Ry(a)
        s.sc.put(s.beam,piv,R); h=piv+R@V(-1.18,0,0); s.sc.put(s.head,h,R); tip=h+V(-.08,0,-.4); base=V(-.75,-.4,.05); s.rod.set([tip,V(-.75,-.4,.4),]); s.rod.set([tip,base+V(tip[0]+.75,tip[1]+.4,0)*.1]); s.sc.put(s.rod,V(0,0,0))
        tail=piv+R@V(1.0,0,0); s.rod2.set([tail,V(1.45,.25,.5)]); s.sc.put(s.rod2,V(0,0,0))
        for i,o in enumerate(s.drop): q=(u*2+i/3)%1; s.sc.put(o,tip+(base-tip)*q*q,scale=1-.4*q)
        for i,o in enumerate(s.rip): q=(u+i/2)%1; s.sc.put(o,V(-.75,-.4,.04),scale=.4+2.0*q,vis=q<.85)
        s.sc.put(s.bub,V(-1.25,-.7,.05),scale=max(.05,S(pi*((u*2)%1))))
B.update(Castle_Demonic=Fortress,Hut_Humanic=Cottage,Resource_Iron=Deposit,Resource_Oil=OilWell)
if __name__=='__main__': bake(sys.argv[1],sys.argv[2],[int(x) for x in sys.argv[3].split(',')] if len(sys.argv)>3 else None)
