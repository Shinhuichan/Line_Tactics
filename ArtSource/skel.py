"""bone wall / necromancer skeletons as soldiers, the skeleton archer, and the Ark's little light wing"""
from common import *
from mounts import Rig
import angelic
class Skeleton(H):
    """해골병: horned skull, bare ribs, notched sword and a round shield"""
    head='bone'; limb='bone'; hr=.37; lr=.055; ar=.05; hw=.14; sw=.27; lean0=.1; ortho=4.2; cz=1.0; size=256; lw=4.0
    def mkbody(s): return capsule(s.torso,.05,.06,'bone')
    def mkeyes(s): return [ball(.1,'eye',sy=.55,line=0,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)): a=x*.46; s.sc.put(e,Hd+Rh@(V(S(a),C(a),-.02)*s.hr*.96),Rh@Rz(-a))
    def skull(s):
        for x in(-1,1):
            s.on('head',ball(.036,'rage',line=0,flat=True),(x*.165,.355,-.02))
            s.on('head',horn(.26,.075,.6,'demon2'),(x*.24,-.02,.25),Ry(x*.6)@(I3 if x>0 else Rz(pi)))
        s.on('head',ball(.05,'eye',sy=.5,line=0,flat=True),(0,.362,-.13))
        s.on('head',box(.26,.06,.09,'bone',line=.022),(0,.27,-.31))
        for x in(-1,0,1): s.on('head',box(.018,.02,.085,'eye',line=0),(x*.065,.305,-.31))
        for i,(w,z) in enumerate(((.2,-.08),(.185,-.19),(.15,-.3))): s.on('chest',torus(w,.032,'bone',24),(0,0,z))
        s.on('chest',ball(.09,'bone',sx=2.3,sz=.6),(0,0,.0)); s.on('pelvis',ball(.14,'bone',sx=1.35,sz=.8),(0,0,.02))
        s.on('pelvis',cone(.21,.15,.24,'demon2',n=6),(0,0,-.19))
    def gearup(s):
        s.skull()
        s.sword=G(); s.sword.add(capsule(.3,.035,.035,'leather'),(0,0,-.14)); s.sword.add(box(.3,.08,.07,'iron'),(0,0,.2))
        s.sword.add(prism([(-.085,.22),(.085,.22),(.085,.62),(.02,.7),(.085,.78),(.07,1.02),(0,1.18),(-.07,1.02)],.05,'steel2'))
        s.shield=G(); s.shield.add(torus(.27,.05,'iron',24),(0,0,0),Rx(pi/2)); s.shield.add(ball(.27,'demon2',sy=.2)); s.shield.add(ball(.08,'bone'),(0,.07,0))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; R=V(.38,.22,.72+.02*S(w)); L=V(-.34,.32,.80); d=V(.15,.35,1)
        if anim=='walk': R=V(.40,.10+.16*C(w),.74); d=V(.2,-.1,1)
        if anim in('attack','special'):
            k=K(u,(0,0),(.32,1),(.45,1),(.62,-1),(.8,-1),(1,0))
            R=V(.40-.12*max(-k,0),.22+.34*max(-k,0)-.18*max(k,0),.72+.62*max(k,0)-.1*max(-k,0)); d=V(.1,.35-1.0*max(k,0)+1.0*max(-k,0),1-1.05*max(-k,0))
            s.stance(P,abs(k)); P['lean']=.1-.2*max(k,0)+.4*max(-k,0); P['twist']=.45*k; L=V(-.36,.30,.86)
        if anim=='death': q=K(u,(0,0),(.5,1)); R=R+V(.3,0,.25)*q; L=L+V(-.3,0,.3)*q
        s.d=d/np.linalg.norm(d); return L,R
    def weapons(s,anim,u,P):
        s.sword.put(s.sc,s.hp[1],frame(s.d,V(1,0,0)))
        s.shield.put(s.sc,s.hp[0]+V(-.02,.1,0),Rz(.35))
        on=anim=='attack' and .5<u<.72; s.arc.set(s.sc,V(0,.25,.85),np.eye(3),.75,1.3,1.9-2.6*K(u,(.5,0),(.66,1)),2.1,on)
    def extra(s):
        s.arc=units.Arc(alpha=.7); super().extra()
class SkeletonArcher(Skeleton):
    """해골 궁수: the same bones with a hood and a bone bow"""
    def gearup(s):
        s.skull()
        s.on('head',obj(*lathe([(.38,.16),(.36,.26),(.24,.39),(.03,.47)],14),'demon2'))
        s.quiver=cone(.08,.11,.45,'leather'); s.fl=[box(.07,.02,.12,'rage',line=.018) for _ in range(3)]
        s.bow=Tube(13,lambda t:.03+.035*S(pi*t),'rope'); s.str=Tube(3,.008,'eye',line=0,flat=True); s.shaft=capsule(.72,.018,.018,'bone',line=.018); s.tip=cone(.05,0,.15,'iron',n=6,line=.02)
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.38,.24,.80+.02*S(w)); R=V(.36,.10,.72); s.pull=0.; s.aim=0.
        if anim=='walk': L=V(-.40,.2+.05*S(w),.80); R=V(.36,.10+.16*C(w),.74)
        if anim in('attack','special'):
            s.aim=K(u,(0,0),(.22,1),(.8,1),(1,0)); s.pull=K(u,(0,0),(.22,.2),(.55,1),(.6,0),(1,0))
            L=L*(1-s.aim)+V(-.08,.62,1.12)*s.aim; R=R*(1-s.aim)+(V(-.02,.50-.46*s.pull,1.12))*s.aim
            P['twist']=.5*s.aim; s.stance(P,s.aim,.18)
        if anim=='death': q=K(u,(0,0),(.5,1)); R=R+V(.3,0,.25)*q; L=L+V(-.3,0,.3)*q
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc; q=s.ch+s.Rt@V(.1,-.2,-.4); d=s.Rt@V(.35,-.1,1); d/=np.linalg.norm(d); R=frame(d)
        sc.put(s.quiver,q,R)
        for i,a in enumerate(s.fl): sc.put(a,q+R@V(.05*C(i*2.1),.05*S(i*2.1),.52),R@Rz(i))
        h=s.hp[0]; tilt=1-s.aim
        pts=[h+V(0,-.2*(2*t-1)**2+.02,(2*t-1)*.52) for t in np.linspace(0,1,13)]
        s.bow.set(pts); sc.put(s.bow,V(0,0,0))
        nock=s.hp[1] if s.aim>.6 and u<.6 else (pts[0]+pts[-1])/2
        s.str.set([pts[0],nock,pts[-1]]); sc.put(s.str,V(0,0,0),vis=anim!='death' or u<.3)
        show=anim=='attack' and .2<u<.6; a=nock; b=a+V(0,.72,0)
        sc.put(s.shaft,a,frame(V(0,1,0)),vis=show); sc.put(s.tip,b,frame(V(0,1,0)),vis=show)
    def extra(s): H.extra(s)
class ArkWing(Rig):
    """빛날개: a small crystal with two feather blades that circles the Ark and strikes on its own"""
    ortho=3.0; cz=1.0; size=192; lw=3.4; shadow=.28; air=1.
    def build(s):
        s.core=obj(*lathe([(.01,-.3),(.17,0),(.01,.3)],6),'aqua',smooth=False); s.cap=torus(.17,.035,'gold'); s.halo=torus(.17,.028,'glow'); s.eye=ball(.075,'white',flat=True)
        s.wings=[angelic.wing(3,.62,x) for x in(-1,1)]; s.bolt=Tube(2,.06,'glow',line=.015,flat=True); s.flash=ball(.15,'glow',flat=True); s.shards=Burst(10,.09,'aqua'); s.motes=Burst(10,.06,'glow',True)
    def draw(s,anim,u,w):
        sc=s.sc; z=1.0+.08*S(w); pitch=0; fire=anim in('attack','special'); recoil=0
        beat=S(w*2)*(.5 if anim=='walk' else .28)
        if anim=='walk': pitch=-.3
        if fire: recoil=K(u,(0,0),(.45,0),(.55,1),(1,0)); pitch=-.2*K(u,(0,0),(.4,1),(1,0))
        gone=anim=='death' and u>.45
        if anim=='death': z=1.0-.6*K(u,(0,0),(.5,1))
        s.tilt(pitch=pitch,z=z,y=-.14*recoil)
        sc.put(s.core,V(0,0,0),vis=not gone); sc.put(s.cap,V(0,0,.05),vis=not gone); sc.put(s.halo,V(0,0,.46),vis=not gone); sc.put(s.eye,V(0,-.16,.04),vis=not gone)
        for g,x in zip(s.wings,(-1,1)):
            if not gone: g.put(sc,V(x*.16,-.02,.06),Rz(x*beat)@Ry(x*(-.15+beat*.5)))
            else: g.put(sc,V(x*(.16+(u-.45)),-.02,.06-(u-.45)),Ry(x*(u-.45)*4),vis=False)
        s.upright()
        charge=K(u,(0,0),(.45,1),(.56,0)) if fire else 0
        sc.put(s.flash,V(0,.36,z),scale=max(.05,charge*1.2),vis=charge>.08)
        head=(u-.52)*6.0; on=fire and .52<u<.78
        if on: s.bolt.set([V(0,.3+max(0,head-.7),z),V(0,.3+min(head+.2,1.35),z)])
        sc.put(s.bolt,V(0,0,0),vis=on)
        s.shards.set(sc,V(0,0,.55),(u-.42)*1.8,rad=.8,up=.8,vis=anim=='death'); s.motes.set(sc,V(0,0,.55),(u-.5)*1.8,rad=.5,up=1.,vis=anim=='death')
import units
UNITS=dict(Skeleton=Skeleton,SkeletonArcher=SkeletonArcher,ArkWing=ArkWing)
