"""Angelic concept figures: ivory plate, gold trim, aqua shield light (original designs)"""
from common import *
import props
def feather(L,w): return prism([(0,0),(L*.55,w),(L,w*.15),(L*.62,-w*.55),(L*.1,-w*.35)],.03,'ivory',line=.022)
def wing(n,L,side,lift=.0):
    g=G()
    for i in range(n):
        a=.95-i*.34+lift; M=Ry(-a)
        g.add(feather(L*(1-.11*i),L*.15),(0,-.02*i,0),(Rz(pi)@Ry(-a) if side<0 else M))
    g.add(ball(L*.09,'gold'))
    return g
def halo(s,r=.3,z=.52): s.on('head',torus(r,.035,'glow'),(0,-.06,z),Rx(-.35))
def visor(s,hr=.40): s.on('head',box(.40,.06,.09,'aqua'),(0,hr*.93,.02)); s.on('head',box(.06,.07,.30,'gold'),(0,hr*.9,.18))
class AngelBase(H):
    head='ivory'; limb='ivory'; ortho=4.4; cz=1.25
class Bulwark(AngelBase):
    sw=.36
    def gearup(s):
        halo(s,.27); visor(s)
        s.on('head',prism([(-.04,0),(.04,0),(.02,.34),(-.18,.22)],.06,'gold'),(0,0,.36),Rz(pi/2))
        for x in(-1,1): s.on('chest',ball(.19,'gold',sz=.8),(x*.34,0,.02)); s.on('chest',ball(.15,'ivory',sz=.8),(x*.38,0,.06))
        s.on('chest',cone(.30,.22,.42,'ivory',n=12),(0,0,-.36)); s.on('chest',ball(.09,'aqua'),(0,.26,-.12)); s.on('pelvis',belt('gold',.24),(0,0,.08)); s.on('pelvis',cone(.34,.22,.32,'aqua',n=8),(0,0,-.2))
        pts=[(-.36,.46),(0,.6),(.36,.46),(.32,-.2),(0,-.62),(-.32,-.2)]
        s.sh2=G(); s.sh2.add(prism(pts,.09,'gold')); s.sh2.add(prism([(x*.82,z*.82) for x,z in pts],.13,'ivory')); s.sh2.add(prism([(0,.3),(.13,0),(0,-.3),(-.13,0)],.17,'aqua',flat=True))
        s.mace=G(); s.mace.add(capsule(.8,.045,.045,'gold'),(0,0,-.2)); s.mace.add(ball(.15,'aqua',n=8,smooth=False),(0,0,.68))
    def arms_(s,anim,u,P,L,R): return V(-.30,.36,.78),V(.44,.14,.74)
    def weapons(s,anim,u,P):
        s.sh2.put(s.sc,s.hp[0]+V(-.04,.14,.02),Rz(.25)); s.mace.put(s.sc,s.hp[1],frame(V(.18,.1,1),V(0,1,0)))
class Warden(AngelBase):
    def gearup(s):
        halo(s,.24); visor(s)
        for x in(-1,1): s.on('chest',wing(4,.62,x),(x*.12,-.24,0)); s.on('chest',ball(.12,'gold',sz=.7),(x*.25,0,.03))
        s.on('chest',cone(.20,.15,.34,'ivory',n=12),(0,0,-.3)); s.on('chest',ball(.07,'aqua'),(0,.2,-.1)); s.on('pelvis',belt('gold'),(0,0,.1)); s.on('pelvis',cone(.26,.16,.26,'aqua',n=8),(0,0,-.14))
        s.bl=[G() for _ in 'LR']
        for g in s.bl:
            g.add(prism([(-.06,0),(.07,0),(.14,.55),(.04,.95),(.0,.55)],.05,'aqua',flat=True)); g.add(box(.24,.1,.08,'gold',(0,0,-.02))); g.add(capsule(.22,.04,.04,'leather'),(0,0,-.24))
    def arms_(s,anim,u,P,L,R): s.stance(P,.6); P['lean']=.22; return V(-.52,.14,.72),V(.52,.20,.78)
    def weapons(s,anim,u,P):
        for i,x in enumerate((-1,1)): s.bl[i].put(s.sc,s.hp[i],frame(V(x*.75,.15,.6),V(0,1,0)))
class Radiant(AngelBase):
    def gearup(s):
        halo(s,.33,.50); visor(s); s.on('head',hood('aqua'),(0,-.07,.02))
        s.on('chest',cone(.46,.17,.95,'ivory',n=14),(0,0,-.88)); s.on('chest',cone(.24,.17,.2,'gold',n=14),(0,0,-.14)); s.on('chest',ball(.08,'aqua'),(0,.22,-.08))
        s.orb=ball(.19,'aqua',flat=True); s.orb2=ball(.09,'white',flat=True,line=0); s.rg=torus(.30,.025,'gold'); s.rays=[prism([(-.02,0),(.02,0),(0,.3)],.02,'glow',flat=True,line=.015) for _ in range(6)]
    def arms_(s,anim,u,P,L,R): return V(-.20,.42,.82),V(.20,.42,.82)
    def weapons(s,anim,u,P):
        c=V(0,.56,1.08); sc=s.sc; sc.put(s.orb,c); sc.put(s.orb2,c+V(0,-.2,.04)); sc.put(s.rg,c,Rx(1.1)@Ry(.4))
        for i,o in enumerate(s.rays): a=i*pi/3; sc.put(o,c+V(C(a)*.36,0,S(a)*.36),Ry(pi/2-a))
class Seraph(AngelBase):
    ortho=6.4; cz=1.9; shadow=.5
    def gearup(s):
        halo(s,.42,.56); s.on('head',torus(.6,.03,'gold'),(0,-.3,.1),Rx(pi/2)); visor(s)
        for x in(-1,1):
            for L,z,lift in((1.55,.12,.25),(1.25,-.12,-.35),(.95,-.34,-.95)): s.on('chest',wing(5,L,x,lift),(x*.14,-.28,z))
            s.on('chest',ball(.17,'gold',sz=.7),(x*.28,0,.02))
        s.on('chest',cone(.55,.20,1.2,'ivory',n=16),(0,0,-1.15)); s.on('chest',cone(.34,.2,.4,'aqua',n=16),(0,0,-.52)); s.on('chest',cone(.28,.2,.22,'gold',n=16),(0,0,-.14)); s.on('chest',ball(.11,'aqua',flat=True),(0,.25,-.1))
        s.sw2=G(); s.sw2.add(prism([(-.09,0),(.09,0),(.07,1.15),(0,1.4),(-.07,1.15)],.07,'glow',flat=True)); s.sw2.add(box(.5,.12,.1,'gold',(0,0,-.03))); s.sw2.add(capsule(.3,.045,.045,'leather'),(0,0,-.34))
    def pose(s,anim,u): P=super().pose(anim,u); P['lift']=.55; return P
    def arms_(s,anim,u,P,L,R): return V(-.55,.2,.95),V(.55,.25,.85)
    def weapons(s,anim,u,P): s.sw2.put(s.sc,s.hp[1],frame(V(.25,.1,1),V(0,1,0)))
class Sanctum:
    """floating citadel on a cloud bank"""
    size=1000; ortho=10.4; cz=1.9
    def __init__(s,sc):
        P=sc.put; g=np.random.default_rng(4)
        for x,y,z,r in[(-2.4,0,-.1,.75),(-1.4,-.6,-.2,.95),(0,-.8,-.35,1.15),(1.4,-.6,-.2,.95),(2.4,0,-.1,.75),(-.8,.6,0,1.0),(.9,.6,0,1.0),(-3.1,-.2,-.25,.45),(3.1,-.2,-.25,.45)]:
            P(ball(r,'white',sz=.62,n=20),V(x,y,z))
        def tower(x,y,r,h):
            P(cone(r*1.15,r*.85,h,'ivory',n=16),V(x,y,.1)); P(torus(r*.98,.07,'gold'),V(x,y,h+.1))
            P(obj(*lathe([(r*.95,0),(r*.8,r*.8),(r*.35,r*1.6),(.01,r*3.0)],16),'gold'),V(x,y,h+.12)); P(ball(r*.28,'aqua',flat=True),V(x,y,h+.2+r*3.05))
            P(box(r*.45,.05,r*1.5,'aqua',flat=True,line=.035),V(x,y-r*1.06,h*.62))
        P(cone(1.7,1.5,.55,'ivory',n=8),V(0,0,.2)); P(torus(1.55,.08,'gold'),V(0,0,.75))
        tower(-1.85,0,.36,1.5); tower(1.85,0,.36,1.5); tower(-1.05,.5,.30,2.2); tower(1.05,.5,.30,2.2); tower(0,.3,.68,2.3)
        ar=[(-.34,0),(.34,0),(.34,.55)]+[(.34*C(a),.55+.34*S(a)) for a in np.linspace(.3,pi-.3,8)]+[(-.34,.55)]
        P(prism([(x*1.25,z*1.15) for x,z in ar],.06,'gold'),V(0,-1.55,.3)); P(prism(ar,.1,'aqua',flat=True),V(0,-1.58,.3))
        P(torus(1.35,.07,'glow'),V(0,.75,4.25),Rx(pi/2-.15))
        for x,z,k in((-2.8,2.7,1.0),(2.8,2.5,1.0),(-2.2,3.7,.65),(2.15,3.8,.65)):
            P(obj(*lathe([(.01,-.45),(.2,0),(.01,.45)],6),'aqua',smooth=False),V(x,0,z),scale=k)
props.B['Sanctum']=Sanctum
