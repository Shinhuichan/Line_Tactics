import sys,os,math,numpy as np
import all, kit, units
from kit import *; from units import *; from common import spiky, Blast, ring
from icons import frame_icon, shot, symbol
from props import flame,setflame
pi=math.pi; I3=np.eye(3); S=math.sin; C=math.cos
HU=('#a9cdf2','#3d6db0','#ffffff'); DE=('#e2a0b4','#5b2a4d','#ffd0c0')
def P(sc,o,x=0,z=0,y=0,a=0,s=1): sc.put(o,V(x,y,z),Ry(a),scale=s)
def arrow(sc,x,z,h,w,c,y=0,line=.05): P(sc,prism([(-w*.45,0),(w*.45,0),(w*.45,h*.55),(w,h*.55),(0,h),(-w,h*.55),(-w*.45,h*.55)],.1,c,line=line,flat=True),x,z,y)
def star(sc,x,z,r,c,y=0,n=8,line=.05): P(sc,prism([((r if i%2==0 else r*.45)*S(i*pi/n),(r if i%2==0 else r*.45)*C(i*pi/n)) for i in range(2*n)],.08,c,line=line,flat=True),x,z,y)
def heart(sc,x,z,k,c,y=0): P(sc,prism([(16*S(t)**3/16*k,(13*C(t)-5*C(2*t)-2*C(3*t)-C(4*t))/16*k) for t in np.linspace(0,2*pi,28,endpoint=False)],.1,c,line=.05),x,z,y)
def bolt(sc,x,z,k,y=-.3,a=0): P(sc,prism([(x_*k,z_*k) for x_,z_ in((.1,1),(-.45,-.05),(-.08,-.05),(-.2,-1),(.45,.15),(.08,.15),(.4,1))],.1,'fire2',line=.05,flat=True),x,z,y,a)
def shield(sc,k,c,c2,y=0,x=0,z=0):
    o=[(-.7,.8),(.7,.8),(.7,-.1),(0,-.95),(-.7,-.1)]; P(sc,prism([(a*k,b*k) for a,b in o],.16,c,line=.05),x,z,y); P(sc,prism([(a*k*.74,b*k*.74) for a,b in o],.22,c2,line=0),x,z,y)
def skull(sc,x,z,k,y=0,horns_=False):
    P(sc,ball(.45*k,'bone',sy=.5),x,z+.1*k,y); P(sc,box(.5*k,.3*k,.3*k,'bone'),x,z-.3*k,y)
    for q in(-1,1):
        P(sc,ball(.12*k,'eye',sy=.3,line=0,flat=True),x+q*.17*k,z+.07*k,y-.25*k)
        if horns_: sc.put(horn(.45*k,.11*k,1.0),V(x+q*.3*k,y,z+.35*k),(I3 if q>0 else Rz(pi))@Ry(.5))
    P(sc,prism([(-.06*k,0),(.06*k,0),(0,.13*k)],.05,'eye',line=0,flat=True),x,z-.22*k,y-.25*k)
    for i in range(4): P(sc,box(.015,.05,.16*k,'eye',line=0,flat=True),x+(i-1.5)*.11*k,z-.36*k,y-.17*k)
def crystal_shatter(sc):
    star(sc,0,0,1.15,'glow',.4,10)
    for i,(a,d,h) in enumerate([(0,.15,1.0),(1.3,.6,.65),(-1.25,.62,.7),(2.5,.6,.55),(-2.4,.6,.6),(3.14,.55,.45)]):
        sc.put(obj(*lathe([(.02,-h*.5),(h*.22,-h*.1),(h*.2,h*.2),(.01,h*.55)],6),'cloth',smooth=False),V(d*S(a),-.1*(i%2),d*C(a)),Ry(a))
def harpoon(sc):
    a=.75; R=frame(V(S(a),0,C(a)),V(0,1,0)); d=V(S(a),0,C(a)); o=-d*1.0
    sc.put(capsule(1.7,.06,.06,'wood'),o,R); sc.put(cone(.2,0,.55,'steel',n=8),o+d*1.62,R)
    for q in(-1,1): sc.put(horn(.5,.1,1.2,'steel'),o+d*1.85,R@Ry(pi-.0)@(I3 if q>0 else Rz(pi)))
    t=Tube(30,.035,'rope',line=.025); t.set([V(-.75+.55*C(q*4*pi)*(1-q*.4),-.15,-.35+.35*S(q*4*pi)-.5*q+.4) for q in np.linspace(0,1,30)]); sc.put(t,V(0,0,0))
    for i in range(3): arrow(sc,.45+i*.3,-.95+.0*i,.55,.14,'fire2',-.3)
def growth2(sc):
    for i,z in enumerate((-.95,-.45,.05)): P(sc,prism([(-.75,0),(0,.55),(.75,0),(.75,.3),(0,.9),(-.75,.3)],.12,'fire2' if i<2 else 'rage',line=.05),0,z,-.3+.05*i)
    for q in(-1,1): sc.put(horn(1.0,.2,1.0),V(q*.55,.2,.3),(I3 if q>0 else Rz(pi))@Ry(.6))
def harvest(sc):
    heart(sc,0,-.05,.85,'red',.2)
    for i in range(5):
        a=i*2*pi/5+.3; t=Tube(10,lambda q:.11*(1-q)+.015,'demon2',line=.025); t.set([V(S(a+q*1.6)*(1.25-1.05*q),-.1-.2*q,C(a+q*1.6)*(1.25-1.05*q)) for q in np.linspace(0,1,10)]); sc.put(t,V(0,0,0))
    skull(sc,0,0,.6,-.5,True)
def kamikaze(sc):
    for o,k,y in((spiky(1.0,'rage',0,.05),1,.6),(spiky(.68,'fire',1,0),1,.1),(spiky(.4,'fire2',2,0),1,-.3)): P(sc,o,0,0,y)
    for x,a in((-.2,-.4),(.2,.4)):
        P(sc,capsule(.85,.15,.15,'red'),x-S(a)*.45,-C(a)*.45,-.9,a); P(sc,torus_(.16,.035,'leather'),x,0,-.9,a); P(sc,horn(.35,.035,1.4,'rope'),x+S(a)*.5,C(a)*.5,-.9,a); star(sc,x+S(a)*.55+.17,C(a)*.5+.3,.17,'fire2',-1.0,6,.03)
def torus_(R0,r,c): return obj(*lathe([(R0+r*C(a),r*S(a)) for a in np.linspace(0,2*pi,9)],20,False),c,line=.02)
def omnivore(sc):
    P(sc,ball(1.0,'dark',sy=.25,sz=.85,flat=True),0,0,.3); P(sc,ball(.5,'red',sy=.3,sz=.5,line=0),0,-.4,.0)
    for i in range(6):
        x=-.75+i*.3; k=1-(x/1.05)**2
        P(sc,cone(.14,0,.42,'white',n=6,line=.035),x,.75*k,-.1,pi); P(sc,cone(.13,0,.34,'white',n=6,line=.035),x,-.75*k,-.1)
    heart(sc,0,.02,.3,'red',-.5)
def stench(sc):
    for x,z,r,y in((-.6,-.3,.55,.2),(.55,-.25,.6,.25),(0,.05,.7,.1),(-.35,.5,.42,.3),(.45,.5,.4,.3),(0,-.55,.55,-.05)): P(sc,ball(r,'grass'),x,z,y)
    skull(sc,0,-.05,.95,-.75,True)
    for x in(-.85,0,.85):
        t=Tube(10,.05,'grass',line=.025); t.set([V(x+.12*S(q*7),-.2,.75+.45*q) for q in np.linspace(0,1,10)]); sc.put(t,V(0,0,0))
def skeletons(sc):
    for x,z,k,y in((-.65,.45,.75,.3),(.65,.45,.75,.3),(-.42,-.5,.95,-.3),(.48,-.5,.95,-.3)): skull(sc,x,z,k,y)
def slaughter(sc):
    for i,r in enumerate((.5,.82,1.14)):
        t=Tube(10,lambda q:.02+.07*S(pi*q),'rage',line=.025); t.set([V(.05+r*C(a),.2,.1+r*S(a)) for a in np.linspace(-.6,1.3,10)]); sc.put(t,V(0,0,0))
    R=frame(V(1,0,.55),V(0,1,0)); o=V(-1.0,0,-.55)
    sc.put(capsule(.9,.09,.12,'gold'),o,R); sc.put(obj(*lathe([(.12,0),(.22,.25),(.45,.5),(.62,.62)],20,False),'gold',thick=.05),o+R@V(0,0,.82),R); sc.put(torus_(.63,.05,'gold'),o+R@V(0,0,1.45),R); sc.put(ball(.5,'dark',sz=.12,line=0,flat=True),o+R@V(0,0,1.36),R)
def venom(sc):
    t=Tube(34,lambda q:.20*(1-.6*(1-q)),'grass'); t.set([V(.75*S(q*3.4*pi)*(1-q*.6),.25-.3*q,-1.0+1.45*q) for q in np.linspace(0,1,34)]); sc.put(t,V(0,0,0))
    P(sc,ball(.45,'grass',sx=1.1,sz=.9),0,.62,-.2)
    for q in(-1,1): P(sc,prism([(-.13,.05),(.13,-.02),(.07,-.09),(-.08,-.07)],.05,'fire2',line=.02,flat=True),q*.19,.75,-.65,0); P(sc,cone(.07,0,.34,'white',n=6,line=.03),q*.18,.42,-.7,pi)
    P(sc,ball(.14,'demon2',sz=1.3),.2,-.2,-.8); P(sc,cone(.13,0,.22,'demon2',n=10),.2,-.1,-.8)
def assassinate(sc):
    for q in(-1,1):
        a=q*.7; P(sc,prism([(-.14,-.2),(.16,-.2),(.2,.5),(0,1.05),(-.1,.5)],.1,'steel',line=.05),0,0,q*.1,a); P(sc,box(.55,.12,.12,'iron'),-S(a)*.27,-C(a)*.27,q*.1,a); P(sc,capsule(.42,.08,.08,'leather'),-S(a)*.75,-C(a)*.75,q*.1,a)
    skull(sc,0,.6,.55,-.4)
    for x,z in((-.8,.2),(.85,.1),(.75,-.3)): P(sc,ball(.11,'grass',sz=1.4),x,z,-.3)
def crash(sc):
    for i in range(8):
        a0=-pi/2+i*pi/8; 
        P(sc,prism([(0,0)]+[(.75*S(a),.75*C(a)) for a in np.linspace(i*2*pi/8,(i+1)*2*pi/8,5)],.2,'cloth' if i%2 else 'white',line=.03),-.35,.45,.1)
    P(sc,box(.45,.3,.4,'wood'),.28,-.42,-.2,-.7)
    for a,b in((V(-.85,0,-.05),V(.05,0,-.3)),(V(.2,0,.0),V(.5,0,-.3))): t=Tube(2,.025,'leather',line=.015); t.set([a,b]); sc.put(t,V(0,0,0))
    star(sc,.6,-.8,.55,'rage',-.4,7); star(sc,.6,-.8,.3,'fire2',-.55,7,0)
    for i in range(3): t=Tube(2,.04,'glow',line=.02); t.set([V(-.95+i*.28,0,1.15-i*.1),V(-.65+i*.28,0,.95-i*.1)]); sc.put(t,V(0,0,0))
def electric(sc):
    d=V(.72,0,.69); d/=np.linalg.norm(d); R=frame(d,V(0,1,0)); o=-d*1.05
    sc.put(capsule(1.75,.05,.05,'wood'),o,R); sc.put(cone(.19,0,.45,'steel',n=4,smooth=False),o+d*1.7,R)
    for q in(-1,1): sc.put(prism([(0,0),(.22,-.15),(.22,.24),(0,.42)],.05,'white'),o,R@np.diag([q,1.,1.]))
    bolt(sc,-.05,.62,.48,-.3,-.5); bolt(sc,.62,-.12,.48,-.35,.3)
def hitrun(sc):
    U=lambda x0,sgn,c: None
    for z,q,c in((.45,1,'fire2'),(-.5,-1,'cloth')):
        P(sc,prism([(-.95*q,-.18),(.3*q,-.18),(.3*q,-.45),(1.0*q,0),(.3*q,.45),(.3*q,.18),(-.95*q,.18)][::q],.12,c,line=.05),0,z)
    star(sc,0,0,.38,'rage',-.4,6)
def ironwall(sc):
    shield(sc,1.05,'gold','iron'); 
    for x,z in((-.45,.5),(.45,.5),(-.4,-.15),(.4,-.15),(0,-.6)): P(sc,ball(.08,'steel'),x,z,-.2)
    for z in(.25,-.15): P(sc,box(1.05,.05,.07,'steel2',line=.02),0,z,-.16)
def lava(sc):
    P(sc,ball(1.1,'rage',sz=.34,sy=.4),0,-.65,.3); P(sc,ball(.75,'fire',sz=.3,sy=.4,line=0),0,-.55,-.05)
    for i,(x,h,r) in enumerate([(-.6,1.0,.24),(0,1.6,.33),(.6,1.1,.25),(-.25,.7,.18),(.3,.75,.18)]): setflame(sc,flame(r=r,c='rage' if i<3 else 'fire'),(x,.1-.1*(i>2),-.6),h,i*1.6,.09)
    setflame(sc,flame(r=.17,c='fire2'),(0,-.35,-.6),.95,1,.06)
    for x,z,r in((-.85,.35,.12),(.8,.55,.1),(.35,.95,.08)): P(sc,ball(r,'fire'),x,z)
def protect(sc):
    P(sc,ball(1.15,'fire2',sy=.2,flat=True,alpha=.45),0,0,.4); P(sc,torus_(1.15,.07,'gold'),0,0,.3,0) if False else sc.put(torus_(1.15,.07,'gold'),V(0,.3,0),Rx(pi/2))
    shield(sc,.72,'steel','cloth',-.2); star(sc,0,.02,.26,'glow',-.45,4,.03)
def shockwave(sc):
    for i,(k,c) in enumerate(((1.0,'glow'),(.72,'cloth'),(.46,'glow'))):
        a=np.linspace(-1.15,1.15,18); top=[(1.25*k*S(q),1.25*k*C(q)-.45) for q in a]; bot=[(1.25*k*S(q),1.25*k*C(q)*.62-.45+(.0)) for q in a[::-1]]
        P(sc,prism(top+bot,.08,c,line=.05,flat=True),0,.15*k+(i*-.05),-.1*i)
    P(sc,prism([(-.12,0),(0,.55),(.12,0),(0,-.15)],.1,'steel'),0,-.55,-.4); P(sc,capsule(.6,.05,.05,'wood'),0,-1.25,-.4)
def cure(sc):
    P(sc,ball(1.1,'white',sy=.2,flat=True,line=.05),0,0,.4); P(sc,box(.5,.15,1.5,'grass'),0,0,0); P(sc,box(1.5,.15,.5,'grass'),0,0,0)
    for x,z,r in((-.8,.75,.28),(.82,.7,.2),(.75,-.75,.26)): star(sc,x,z,r,'fire2',-.3,4,.035)
def mining(n):
    def f(sc):
        def crys(x,z,h,y=0,a=0): sc.put(obj(*lathe([(h*.2,0),(h*.26,h*.65),(.01,h)],6),'stone',smooth=False),V(x,y,z),Ry(a))
        crys(-.45,-1.0,1.1,.1,-.3); crys(0,-1.0,1.55,0); crys(.45,-1.0,1.0,.1,.35)
        for i in range(n): arrow(sc,.82 if n==1 else .55+i*.45,-.2+i*.25,.95,.25,'fire2',-.45)
        a=-.8; P(sc,capsule(1.5,.07,.07,'wood'),-.2-S(a)*.75,.1-C(a)*.75,-.6,a); sc.put(horn(.65,.14,1.1,'steel'),V(.34,-.6,.62),Ry(a-pi/2)); sc.put(horn(.55,.13,.5,'steel'),V(.34,-.6,.62),Ry(a+pi/2))
    return f
UP=dict(CrystalShatter=(crystal_shatter,DE),EnhancedHarpoon=(harpoon,DE),GiantGrowth_2=(growth2,DE),Harvest=(harvest,DE),Kamikaze=(kamikaze,DE),Omnivore=(omnivore,DE),RottenStench=(stench,DE),SkeletonMastery=(skeletons,DE),SlaughterHorn=(slaughter,DE),ViperVenom=(venom,DE),
    Assassination=(assassinate,HU),CrashLanding=(crash,HU),ElectricArrow=(electric,HU),HitAndRun=(hitrun,HU),IronWall=(ironwall,HU),LavaHell=(lava,HU),Protection=(protect,HU),Shockwave=(shockwave,HU),StatusCure=(cure,HU),Mining_1=(mining(1),HU),Mining_2=(mining(2),HU))
# unit portraits: (palette, framing)  framing None = head of a humanoid; else (point, ortho)
HUM='Worker BaseArcher Shielder Spearman FlagBearer Healer Mage Assassin'.split(); DEM='Slave Gluttony Corpse BaseCorpse Harpooner Bomber Trumpeter Medusa Necromancer Skeleton Gargoyle Succubus'.split()
SPECIAL=dict(Cavalry=((-.25,-.35,1.6),3.0,'SE'),Ballista=((0,-.1,.9),3.3,'SE'),Balloon=((0,0,2.0),3.9,'S'),Skeleton=((.25,-.2,.8),1.7,'SE'),Gargoyle=((0,0,1.85),2.3,'S'),Succubus=((0,0,1.75),2.0,'S'))
def portrait(n,path):
    c=units.UN[n]; sp=SPECIAL.get(n)
    kit.STYLE='color'; o=sp[1] if sp else getattr(c,'hr',.4)*5.2; kit.LINE=.022*o/1.6
    sc=Scene(512,o,0,elev=14); un=c(sc); d=sp[2] if sp else 'SE'; un.apply('idle',0,YAW[d]); 
    if hasattr(un,'sh'): un.sh.hide_render=True
    p=V(*sp[0]) if sp else Rz(YAW[d])@un.Hd+V(0,0,-.18*o/2)
    e=math.radians(14); sc.sc.camera.location=tuple(p+V(0,-math.cos(e),math.sin(e))*30)
    frame_icon(shot(sc),*(DE if n in DEM else HU)[:3],path)
if __name__=='__main__':
    o='out/color/icons'; names=sys.argv[1:] or list(UP)+HUM+['Cavalry','Ballista','Balloon']+DEM
    for n in names:
        kit.STYLE='color'
        if n in UP: f,(a,b,r)=UP[n]; frame_icon(symbol(f,2.7),a,b,r,f'{o}/Upgrade_{n}.png')
        else: portrait(n,f'{o}/Unit_{n}.png')
