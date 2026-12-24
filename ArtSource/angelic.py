"""Angelic units and buildings: ivory plate, gold trim, aqua shield light (original designs)"""
from common import *
from mounts import Rig
import props
def feather(L,w): return prism([(0,0),(L*.55,w),(L,w*.15),(L*.62,-w*.55),(L*.1,-w*.35)],.03,'ivory',line=.022)
def wing(n,L,side,lift=.0):
    g=G()
    for i in range(n):
        a=.95-i*.34+lift; g.add(feather(L*(1-.11*i),L*.15),(0,-.02*i,0),(Rz(pi)@Ry(-a) if side<0 else Ry(-a)))
    g.add(ball(L*.09,'gold'))
    return g
def dome(r,c='aqua',a=.28): return obj(*lathe([(r*C(t),r*S(t)) for t in np.linspace(0,pi/2-.05,8)],28,False),c,flat=True,alpha=a,line=0)
def vline(sc,t,a,b,vis=True):
    if vis: t.set([a,b])
    sc.put(t,V(0,0,0),vis=vis)
def star4(r,c='glow'): return prism([((r if i%2==0 else r*.3)*S(i*pi/4),(r if i%2==0 else r*.3)*C(i*pi/4)) for i in range(8)],.03,c,flat=True,line=.015)
class Angel(H):
    head='ivory'; limb='ivory'; ortho=4.6; cz=1.25; size=320; lw=4.2; halo_r=.26; halo_z=.52
    def gearup(s):
        s.halo=torus(s.halo_r,.035,'glow'); s.motes=Burst(12,.075,'glow',True); s.wings_=[]
        s.on('head',box(.40,.06,.09,'aqua'),(0,s.hr*.93,.02)); s.on('head',box(.06,.07,.30,'gold'),(0,s.hr*.9,.18))
        s.kit_()
    def kit_(s): pass
    def addwings(s,n,L,z,lift,flap=1.):
        for x in(-1,1): s.wings_.append((wing(n,L,x,lift),x,z,flap))
    def dress(s,anim,u,P):
        w=2*pi*u; beat={'idle':.10,'walk':.26,'attack':.20,'special':.34,'death':0}[anim]*S(w*(2 if anim=='walk' else 1))
        droop=K(u,(0,0),(.6,.7)) if anim=='death' else 0
        for g,x,z,f in s.wings_: g.put(s.sc,s.ch+s.Rt@V(x*.14,-.26,z),s.Rt@Rz(x*(beat*f)*.9)@Ry(x*droop))
    def weapons(s,anim,u,P):
        gone=anim=='death' and u>.55
        s.sc.put(s.halo,s.Hd+s.Rh@V(0,-.06,s.halo_z-(.25*K(u,(.35,0),(.75,1)) if anim=='death' else 0)),s.Rh@Rx(-.35),vis=not gone)
        s.arms_fx(anim,u,P)
    def arms_fx(s,anim,u,P): pass
    def fx(s,anim,u,P):
        s.motes.set(s.sc,V(0,-.4,.7),(u-.45)*1.8,rad=.75,up=1.2,vis=anim=='death'); s.fx2(anim,u,P)
    def fx2(s,anim,u,P): pass
class AngelServant(Angel):
    """봉사자: small worker with a floating shard of light"""
    ortho=4.2; cz=1.1; size=288; hr=.38
    def kit_(s):
        s.on('chest',cone(.24,.15,.36,'ivory',n=12),(0,0,-.32)); s.on('pelvis',belt('gold'),(0,0,.1)); s.on('pelvis',cone(.24,.15,.2,'aqua',n=10),(0,0,-.1))
        s.shard=obj(*lathe([(.01,-.24),(.12,0),(.01,.24)],6),'aqua',smooth=False); s.ray=Tube(2,.03,'glow',line=.012,flat=True); s.spark=[star4(.14) for _ in range(3)]
    def arms_(s,anim,u,P,L,R):
        if anim in('attack','special'): s.stance(P,.5); P['lean']=.18; k=S(2*pi*u*(2 if anim=='special' else 1)); return V(-.24,.46,.86+.08*k),V(.24,.46,.86-.08*k)
        return L,R
    def arms_fx(s,anim,u,P):
        work=anim in('attack','special'); w=2*pi*u
        p=V(0,.95,.75+.08*S(w*2)) if work else V(.5,.05,1.55+.07*S(w))
        if anim=='death': p=p+V(0,0,-1.3*K(u,(0,0),(.6,1)))
        s.sc.put(s.shard,p,Rz(w)); vline(s.sc,s.ray,(s.hp[0]+s.hp[1])/2,p,work)
        for i,o in enumerate(s.spark): q=(u*2+i/3)%1; s.sc.put(o,V(.35*S(i*2.4),1.0,.2+.7*q),scale=1-q*.6,vis=anim=='special')
class Warden(Angel):
    """성위병: blink-striking twin light blades"""
    halo_r=.24
    def kit_(s):
        s.addwings(4,.62,.0,0.)
        for x in(-1,1): s.on('chest',ball(.12,'gold',sz=.7),(x*.25,0,.03))
        s.on('chest',cone(.20,.15,.34,'ivory',n=12),(0,0,-.3)); s.on('chest',ball(.07,'aqua'),(0,.2,-.1)); s.on('pelvis',belt('gold'),(0,0,.1)); s.on('pelvis',cone(.26,.16,.26,'aqua',n=8),(0,0,-.14))
        s.bl=[G() for _ in 'LR']
        for g in s.bl:
            g.add(prism([(-.06,0),(.07,0),(.14,.55),(.04,.95),(.0,.55)],.05,'aqua',flat=True)); g.add(box(.24,.1,.08,'gold',(0,0,-.02))); g.add(capsule(.22,.04,.04,'leather'),(0,0,-.24))
        s.arc=Arc('glow'); s.arc2=Arc('aqua'); s.blink=[star4(.3,'aqua') for _ in range(5)]
    def arms_(s,anim,u,P,L,R):
        s.d=[V(-.75,.15,.6),V(.75,.15,.6)]
        if anim=='death': return L,R
        s.stance(P,.6); P['lean']=.22; L,R=V(-.52,.14,.72),V(.52,.20,.78)
        if anim=='walk': P['fL']=V(-.18,.3*C(2*pi*u),max(0,-.2*S(2*pi*u))); P['fR']=V(.18,-.3*C(2*pi*u),max(0,.2*S(2*pi*u))); P['lean']=.34
        if anim in('attack','special'):
            v=u if anim=='attack' else K(u,(0,0),(.35,0),(1,1))
            a=K(v,(0,0),(.3,-1),(.55,1),(.8,.7),(1,0))
            R=V(.5-.55*max(a,0)+.2*max(-a,0),.2+.42*max(a,0),.8+.55*max(-a,0)); L=V(-.5+.4*max(a,0),.2+.3*max(a,0),.75+.3*max(-a,0))
            s.d=[V(-.75+1.4*max(a,0),.15+.6*abs(a),.6-.4*max(a,0)),V(.75-1.5*max(a,0),.15+.6*abs(a),.6+.4*max(-a,0)-.5*max(a,0))]; P['lean']=.22+.3*max(a,0)
        if anim=='special': P['scale']=K(u,(0,1),(.14,.2),(.24,.2),(.38,1))
        return L,R
    def arms_fx(s,anim,u,P):
        for i in range(2): s.bl[i].put(s.sc,s.hp[i],frame(s.d[i]/np.linalg.norm(s.d[i]),V(0,1,0)),vis=not(anim=='death' and u>.6))
    def fx2(s,anim,u,P):
        v=u if anim=='attack' else K(u,(0,0),(.35,0),(1,1)); on=anim in('attack','special') and .38<v<.72
        s.arc.set(s.sc,V(0,.2,.85),I3,.5,1.15,-1.5,-1.5+3.0*K(v,(.38,0),(.55,1)),on); s.arc2.set(s.sc,V(0,.2,.7),I3,.4,.9,1.4,1.4-2.8*K(v,(.42,0),(.6,1)),on)
        for i,o in enumerate(s.blink):
            a=i*2*pi/5+u*6; r=.3+.5*abs(u-.2)*2; s.sc.put(o,V(r*C(a),r*S(a)*.6,.35+.3*i),vis=anim=='special' and .06<u<.38)
class Radiant(Angel):
    """광휘병: a beam that grows stronger the longer it holds"""
    halo_r=.33; halo_z=.50
    def kit_(s):
        s.on('head',hood('aqua'),(0,-.07,.02)); s.on('chest',cone(.46,.17,.95,'ivory',n=14),(0,0,-.88)); s.on('chest',cone(.24,.17,.2,'gold',n=14),(0,0,-.14)); s.on('chest',ball(.08,'aqua'),(0,.22,-.08))
        s.orb=ball(.19,'aqua',flat=True); s.orb2=ball(.09,'white',flat=True,line=0); s.rg=torus(.30,.025,'gold'); s.rays=[prism([(-.02,0),(.02,0),(0,.3)],.02,'glow',flat=True,line=.015) for _ in range(6)]
        s.beam=Tube(2,.07,'aqua',line=.02,flat=True); s.core=Tube(2,.03,'white',line=0,flat=True); s.hit=star4(.34,'glow')
    def arms_(s,anim,u,P,L,R):
        if anim=='death': return L,R
        if anim in('attack','special'): P['lean']=.1; s.stance(P,.4)
        return V(-.20,.42,.82),V(.20,.42,.82)
    def arms_fx(s,anim,u,P):
        w=2*pi*u; sc=s.sc; c=V(0,.56,1.08+.04*S(w))
        if anim=='death': c=c+V(0,.1,-.85*K(u,(0,0),(.6,1)))
        power=K(u,(0,.3),(.8,1.3),(1,1.2)) if anim=='special' else K(u,(0,0),(.35,1),(.85,1),(1,0)) if anim=='attack' else 0
        k=1+.35*power+(.3 if anim=='special' else 0)*power
        sc.put(s.orb,c,scale=k); sc.put(s.orb2,c+V(0,-.2*k,.04),scale=k); sc.put(s.rg,c,Rx(1.1)@Ry(.4+w),scale=k)
        for i,o in enumerate(s.rays): a=i*pi/3+w/6; sc.put(o,c+V(C(a)*.36*k,0,S(a)*.36*k),Ry(pi/2-a),vis=anim!='death')
        on=(anim=='attack' and .35<u<.9) or (anim=='special' and u>.15); end=c+V(0,1.35,-.45)
        s.beam.set([c,end]) if on else None; sc.put(s.beam,V(0,0,0),vis=on); vline(sc,s.core,c+V(0,0,.0),end+V(0,-.03,.02),on)
        sc.put(s.hit,end,Ry(w*2),scale=.6+.5*power*(1.4 if anim=='special' else 1),vis=on)
class Bulwark(Angel):
    """성벽기사: tower shield that caps any single blow"""
    sw=.36; halo_r=.27; ortho=5.0; cz=1.3; size=352
    def kit_(s):
        s.on('head',prism([(-.04,0),(.04,0),(.02,.34),(-.18,.22)],.06,'gold'),(0,0,.36),Rz(pi/2))
        for x in(-1,1): s.on('chest',ball(.19,'gold',sz=.8),(x*.34,0,.02)); s.on('chest',ball(.15,'ivory',sz=.8),(x*.38,0,.06))
        s.on('chest',cone(.30,.22,.42,'ivory',n=12),(0,0,-.36)); s.on('chest',ball(.09,'aqua'),(0,.26,-.12)); s.on('pelvis',belt('gold',.24),(0,0,.08)); s.on('pelvis',cone(.34,.22,.32,'aqua',n=8),(0,0,-.2))
        pts=[(-.36,.46),(0,.6),(.36,.46),(.32,-.2),(0,-.62),(-.32,-.2)]
        s.sh2=G(); s.sh2.add(prism(pts,.09,'gold')); s.sh2.add(prism([(x*.82,z*.82) for x,z in pts],.13,'ivory')); s.sh2.add(prism([(0,.3),(.13,0),(0,-.3),(-.13,0)],.17,'aqua',flat=True))
        s.mace=G(); s.mace.add(capsule(.8,.045,.045,'gold'),(0,0,-.2)); s.mace.add(ball(.15,'aqua',n=8,smooth=False),(0,0,.68))
        s.dm=dome(1.15); s.rim=ring('aqua',.9,.08); s.boom=ring('glow',.9,.22); s.spk=Burst(9,.08,'glow',True)
    def arms_(s,anim,u,P,L,R):
        s.d=V(.18,.1,1); s.sp=V(-.30,.36,.78); s.sr=.25
        if anim=='death': s.sp=V(-.5,.2,.5); return L,R
        L,R=V(-.30,.36,.78),V(.44,.14,.74)
        if anim=='attack':
            a=K(u,(0,0),(.35,-1),(.55,1),(.75,.9),(1,0)); R=V(.42-.1*max(a,0),.14+.34*max(a,0),.74+.75*max(-a,0)-.1*max(a,0)); s.d=V(.1,1.1*a,1-.8*max(a,0)); P['lean']=.05+.3*max(a,0); s.stance(P,.8)
        if anim=='special': k=K(u,(0,0),(.3,1),(.85,1),(1,0)); L=V(-.30+.3*k,.36+.2*k,.78-.06*k); s.sr=.25*(1-k); s.stance(P,k)
        s.sp=L+V(-.04,.14,.02); return L,R
    def arms_fx(s,anim,u,P):
        sh=s.sp
        if anim=='death': sh=V(-.55,.3,.55-.45*K(u,(0,0),(.6,1))); s.sh2.put(s.sc,sh,Rx(-K(u,(0,0),(.6,1.3))))
        else: s.sh2.put(s.sc,sh,Rz(s.sr),scale=1.15 if anim=='special' and .25<u<.9 else 1.)
        s.mace.put(s.sc,s.hp[1],frame(s.d/np.linalg.norm(s.d),V(0,1,0)),vis=not(anim=='death' and u>.6))
    def fx2(s,anim,u,P):
        on=anim=='special' and .2<u<.95; k=K(u,(.2,.3),(.4,1),(.85,1.04),(.95,1.1)) if on else 1
        s.sc.put(s.dm,V(0,0,.02),scale=k,vis=on); s.sc.put(s.rim,V(0,0,.05),scale=1.18*k,vis=on)
        hit=anim=='attack' and .53<u<.85; s.sc.put(s.boom,V(0,1.0,.05),scale=.3+1.6*max(0,u-.53),vis=hit); s.spk.set(s.sc,V(0,1.05,.15),(u-.53)*3,rad=.6,up=.7,vis=anim=='attack')
class Phantom(Angel):
    """잔영무사: sends a decoy ahead and slips behind"""
    halo_r=.20; lean0=.2
    def kit_(s):
        s.on('head',hood('cloth2'),(0,-.07,.02)); s.on('chest',cone(.20,.15,.34,'cloth2',n=12),(0,0,-.3)); s.on('pelvis',belt('gold'),(0,0,.1)); s.on('pelvis',cone(.24,.16,.22,'ivory',n=8),(0,0,-.12))
        s.scarf=[Sheet(8,2,'aqua',thick=.02,line=.022) for _ in 'ab']; s.kat=G(); s.kat.add(prism([(-.04,0),(.05,0),(.09,.7),(.03,1.05),(-.02,.7)],.04,'ivory')); s.kat.add(torus(.09,.03,'gold',12)); s.kat.add(capsule(.3,.04,.04,'leather'),(0,0,-.3))
        gh=lambda o:o
        s.gb=cone(.30,.14,.75,'aqua',n=12,alpha=.45,line=0); s.gh=ball(.38,'aqua',alpha=.45,line=0); s.gk=prism([(-.05,0),(.05,0),(.06,.8),(0,1.0)],.04,'aqua',alpha=.55,flat=True,line=0); s.arc=Arc('aqua')
    def arms_(s,anim,u,P,L,R):
        s.d=V(.5,-.55,.45)
        if anim=='death': return L,R
        s.stance(P,.8); L,R=V(-.40,.30,.80),V(.46,-.08,.66)
        if anim=='walk': P['fL']=V(-.16,.36*C(2*pi*u),max(0,-.24*S(2*pi*u))); P['fR']=V(.16,-.36*C(2*pi*u),max(0,.24*S(2*pi*u))); P['lean']=.5; L=V(-.45,-.2,.75)
        if anim in('attack','special'):
            v=u if anim=='attack' else K(u,(0,0),(.55,0),(1,1))
            a=K(v,(0,0),(.3,-1),(.55,1),(.8,.7),(1,0)); R=V(.46-.6*max(a,0),-.08+.6*max(a,0)-.1*max(-a,0),.66+.6*max(-a,0)+.1*max(a,0)); s.d=V(.5-1.3*max(a,0),-.55+1.3*abs(a),.45+.5*max(-a,0)-.4*max(a,0)); P['lean']=.2+.3*max(a,0)
        return L,R
    def arms_fx(s,anim,u,P):
        s.kat.put(s.sc,s.hp[1],frame(s.d/np.linalg.norm(s.d),V(0,1,0)),vis=not(anim=='death' and u>.6))
        w=2*pi*u; fly={'walk':.9,'attack':.6,'special':.7,'idle':.25,'death':.1}[anim]
        for i,sh in enumerate(s.scarf):
            x=(i*2-1)*.14; base=s.ch+s.Rt@V(x,-.2,.02)
            sh.set(lambda a,b:base+V(x*a*.8+.09*S(w*2-a*5+i)*a,-(.1+fly*a),-.5*a*(1-fly)+.12*(b-.5)*(1-a*.6)+.07*S(w*2-a*6)*a)); s.sc.put(sh,V(0,0,0))
    def fx2(s,anim,u,P):
        on=anim=='special' and .08<u<.8; y=K(u,(.08,.2),(.45,1.25),(.8,1.3))
        sc=s.sc; sc.put(s.gb,V(0,y,.15),vis=on); sc.put(s.gh,V(0,y+.05,1.2),vis=on); sc.put(s.gk,V(.42,y+.1,.6),Ry(.6),vis=on)
        v=u if anim=='attack' else K(u,(0,0),(.55,0),(1,1)); s.arc.set(sc,V(0,.2,.8),I3,.5,1.2,1.5,1.5-3.0*K(v,(.38,0),(.55,1)),anim in('attack','special') and .4<v<.7)
class SkyBlade(Angel):
    """천검사: flying duellist that hunts other flyers"""
    halo_r=.25; ortho=6.0; cz=1.85; size=384; shadow=.4
    def kit_(s):
        s.addwings(5,1.15,.05,.15,1.6); s.on('chest',cone(.24,.17,.4,'ivory',n=12),(0,0,-.34)); s.on('chest',ball(.09,'aqua'),(0,.2,-.1)); s.on('pelvis',cone(.3,.18,.34,'aqua',n=8),(0,0,-.18))
        for x in(-1,1): s.on('chest',ball(.14,'gold',sz=.75),(x*.27,0,.03))
        s.gs=G(); s.gs.add(prism([(-.1,0),(.1,0),(.09,1.1),(0,1.4),(-.09,1.1)],.06,'aqua',flat=True)); s.gs.add(box(.55,.12,.1,'gold',(0,0,-.03))); s.gs.add(capsule(.34,.045,.045,'leather'),(0,0,-.38))
        s.arc=Arc('glow'); s.streak=[Tube(2,.035,'glow',line=0,flat=True) for _ in range(4)]
    def pose(s,anim,u):
        P=super().pose(anim,u); w=2*pi*u
        P['lift']=.85+.08*S(w); P['off']=V(0,0,0); P['fL']=V(-.14,-.12,.14); P['fR']=V(.16,-.3,.24); P['twist']=0; P['roll']=0
        if anim=='walk': P['lean']=.6
        if anim=='special': P['lean']=K(u,(0,0),(.25,-.2),(.45,.8),(.8,.5),(1,0))
        if anim=='death': P['lift']=.85*(1-K(u,(0,0),(.55,1)))
        return P
    def arms_(s,anim,u,P,L,R):
        s.d=V(.7,-.2,.55); L,R=V(-.45,.1,.8),V(.45,.25,.72)
        if anim=='walk': R=V(.45,-.2,.7); s.d=V(.35,-1,.2)
        if anim in('attack','special'):
            a=K(u,(0,0),(.3,-1),(.55,1),(.8,.7),(1,0)); R=V(.45-.45*max(a,0),.25+.3*abs(a),.72+.8*max(-a,0)); L=R+V(-.3,-.06,-.12); s.d=V(.4-1.0*max(a,0),.2+1.0*max(a,0),.9*(1-max(a,0))+.9*max(-a,0)-.2)
        return L,R
    def arms_fx(s,anim,u,P): s.gs.put(s.sc,s.hp[1],frame(s.d/np.linalg.norm(s.d),V(0,1,0)),vis=not(anim=='death' and u>.6))
    def fx2(s,anim,u,P):
        on=anim in('attack','special') and .4<u<.75; z=1.75
        s.arc.set(s.sc,V(0,.2,z),I3,.6,1.6,-1.7,-1.7+3.4*K(u,(.4,0),(.58,1)),on)
        for i,t in enumerate(s.streak):
            x=(i-1.5)*.35; a=V(x,-.5,1.3+.28*((i*3)%4)); vline(s.sc,t,a,a+V(0,-.9,0),anim=='special' and .4<u<.85)
class Seraph(Angel):
    """세라핌: six-winged champion that rises once from a cocoon of light"""
    halo_r=.42; halo_z=.56; ortho=6.8; cz=1.9; size=448; shadow=.55
    def kit_(s):
        s.on('head',torus(.6,.03,'gold'),(0,-.3,.1),Rx(pi/2))
        for L,z,lift,f in((1.55,.12,.25,1.),(1.25,-.12,-.35,.7),(.95,-.34,-.95,.5)): s.addwings(5,L,z,lift,f)
        for x in(-1,1): s.on('chest',ball(.17,'gold',sz=.7),(x*.28,0,.02))
        s.on('chest',cone(.55,.20,1.2,'ivory',n=16),(0,0,-1.15)); s.on('chest',cone(.34,.2,.4,'aqua',n=16),(0,0,-.52)); s.on('chest',cone(.28,.2,.22,'gold',n=16),(0,0,-.14)); s.on('chest',ball(.11,'aqua',flat=True),(0,.25,-.1))
        s.sw2=G(); s.sw2.add(prism([(-.09,0),(.09,0),(.07,1.15),(0,1.4),(-.07,1.15)],.07,'glow',flat=True)); s.sw2.add(box(.5,.12,.1,'gold',(0,0,-.03))); s.sw2.add(capsule(.3,.045,.045,'leather'),(0,0,-.34))
        s.egg=ball(.95,'glow',sz=1.35,alpha=.75); s.egr=torus(1.0,.04,'gold'); s.wave=ring('glow',.9,.12); s.arc=Arc('glow')
    def pose(s,anim,u):
        P=super().pose(anim,u); P['lift']=.55+.07*S(2*pi*u); P['off']=V(0,0,0); P['lean']=.05; P['twist']=0; P['roll']=0
        if anim=='death': P['fall']=0; P['lift']=.55*(1-K(u,(0,0),(.6,1))); P['scale']=K(u,(0,1),(.45,1),(.75,.15))
        if anim=='special': P['scale']=K(u,(0,1),(.25,.55),(.55,.55),(.75,1.12),(1,1))
        return P
    def arms_(s,anim,u,P,L,R):
        s.d=V(.25,.1,1); L,R=V(-.55,.2,.95),V(.55,.25,.85)
        if anim=='attack':
            a=K(u,(0,0),(.35,-1),(.55,1),(.8,.8),(1,0)); R=V(.55-.45*max(a,0),.25+.4*max(a,0),.85+.7*max(-a,0)); s.d=V(.25-.5*max(a,0),1.1*a,1-.85*max(a,0))
        return L,R
    def arms_fx(s,anim,u,P): s.sw2.put(s.sc,s.hp[1],frame(s.d/np.linalg.norm(s.d),V(0,1,0)),vis=not(anim=='death' and u>.6))
    def fx2(s,anim,u,P):
        sc=s.sc; cocoon=(anim=='special' and .2<u<.68) or (anim=='death' and u>.5)
        k=K(u,(.5,.3),(.7,1),(1,1)) if anim=='death' else K(u,(.2,.6),(.4,1),(.6,1.05),(.68,1.2))
        c=V(0,0,1.35*k if anim=='death' else 1.5); sc.put(s.egg,c,scale=k,vis=cocoon); sc.put(s.egr,c,Rx(.3)@Ry(u*7),scale=k,vis=cocoon)
        sc.put(s.wave,V(0,0,.06),scale=.4+4.0*max(0,u-.68),vis=anim=='special' and .68<u<.95)
        s.arc.set(sc,V(0,.3,1.5),I3,.6,1.55,-1.6,-1.6+3.2*K(u,(.42,0),(.6,1)),anim=='attack' and .42<u<.75)
class Choir(Angel):
    """성가대: song that quickens nearby allies; never attacks"""
    halo_r=.30
    def kit_(s):
        s.addwings(3,.6,-.05,-.3,.6); s.on('head',obj(*lathe([(.40,-.04),(.37,.18),(.22,.33),(.02,.38)],18),'gold'))
        s.on('chest',cone(.42,.16,.95,'ivory',n=14),(0,0,-.88)); s.on('chest',cone(.26,.17,.28,'cloth',n=14),(0,0,-.24)); s.on('pelvis',belt('gold',.24),(0,0,.0))
        s.book=G(); s.book.add(box(.24,.05,.32,'gold'),(-.13,0,0),Rz(.35)); s.book.add(box(.24,.05,.32,'gold'),(.13,0,0),Rz(-.35)); s.book.add(box(.4,.03,.27,'white'),(0,.04,0))
        s.mouth=ball(.075,'eye',sz=1.1,sy=.4,flat=True,line=0); s.note=[G() for _ in range(4)]
        for g in s.note: g.add(ball(.09,'aqua',sz=.75,flat=True)); g.add(box(.03,.03,.3,'aqua',(.07,0,.14),flat=True,line=.015)); g.add(box(.14,.03,.05,'aqua',(.12,0,.28),flat=True,line=.015))
        s.r1=ring('glow',.85,.08); s.r2=ring('aqua',.8,.07)
    def arms_(s,anim,u,P,L,R):
        if anim=='death': return L,R
        w=2*pi*u; up=K(u,(0,0),(.35,1),(.8,1),(1,0)) if anim=='special' else 0
        P['head']=V(-.15*up,0,.12*S(w)); P['roll']=.07*S(w)
        return V(-.18-.3*up,.42,.80+.55*up),V(.18+.3*up,.42,.80+.55*up)
    def arms_fx(s,anim,u,P):
        sc=s.sc; up=anim=='special' and .2<u<.9
        sc.put(s.mouth,s.Hd+s.Rh@V(0,s.hr*.94,-.15),s.Rh,scale=1.3 if anim in('attack','special') else .7,vis=not(anim=='death'))
        if anim!='death': s.book.put(sc,(s.hp[0]+s.hp[1])/2+V(0,.06,.05+(.35 if up else 0)),Rx(-.3))
        else: s.book.put(sc,V(0,.55,.1+.7*(1-K(u,(0,0),(.5,1)))),Rx(-1.2*u))
        for i,g in enumerate(s.note):
            q=(u+i/4)%1; a=i*1.9+q*2; g.put(sc,V(C(a)*(.55+.4*q),S(a)*(.4+.3*q),1.2+1.0*q),scale=(1.3 if anim=='special' else 1)*(1-.5*q),vis=anim in('attack','special'))
    def fx2(s,anim,u,P):
        for o,ph in((s.r1,0),(s.r2,.5)): q=(u+ph)%1; s.sc.put(o,V(0,0,.05),scale=.5+1.1*q,vis=anim in('attack','special'))
class Guardian(Angel):
    """수호자: refills allied shields in the thick of battle"""
    sw=.32; halo_r=.28; ortho=5.0; cz=1.4; size=352
    def kit_(s):
        s.on('head',obj(*lathe([(.43,.0),(.46,.1),(.3,.3),(.03,.42)],16),'ivory')); s.on('chest',cone(.40,.2,.85,'ivory',n=12),(0,0,-.8)); s.on('chest',cone(.30,.22,.3,'aqua',n=12),(0,0,-.2))
        for x in(-1,1): s.on('chest',ball(.18,'gold',sz=.8),(x*.32,0,.02))
        s.staff=G(); s.staff.add(capsule(1.55,.045,.045,'gold'),(0,0,-.7)); s.staff.add(torus(.24,.045,'gold',20),(0,0,1.05),Rx(pi/2)); s.gem=obj(*lathe([(.01,-.2),(.13,0),(.01,.2)],6),'aqua',smooth=False)
        s.pl=[G() for _ in range(3)]
        for g in s.pl: g.add(prism([(-.13,.17),(.13,.17),(.11,-.08),(0,-.2),(-.11,-.08)],.05,'aqua',alpha=.75,flat=True))
        s.dm=dome(1.35,'aqua',.25); s.rim=ring('glow',.9,.07); s.wave=ring('aqua',.9,.14)
    def arms_(s,anim,u,P,L,R):
        s.st=V(.50,.14,.70); s.lift=0
        if anim=='death': return L,R
        k=K(u,(0,0),(.35,1),(.8,1),(1,0)) if anim in('attack','special') else 0; s.lift=k
        s.st=V(.50-.2*k,.14+.26*k,.70+.45*k); return V(-.42+.1*k,.12+.3*k,.70+.45*k),s.st
    def arms_fx(s,anim,u,P):
        sc=s.sc; w=2*pi*u; g=s.hp[1]
        if anim=='death': k=K(u,(0,0),(.55,1)); R=frame(V(k,0,1-k*.95),V(0,1,0)); g=g*(1-k)+V(.5,.2,.1)*k; s.staff.put(sc,g,R)
        else: s.staff.put(sc,g,frame(V(0,.12*s.lift,1),V(0,1,0)))
        if anim!='death': sc.put(s.gem,g+V(0,0,1.05+.12*s.lift),Rz(w),scale=1+.4*s.lift)
        else: sc.put(s.gem,g+V(.8,0,.05),vis=u<.6)
        for i,pl in enumerate(s.pl):
            a=w/3*(2 if anim=='special' else 1)+i*2*pi/3; p=V(C(a)*.85,S(a)*.75,1.0+.08*S(w+i*2))
            if anim=='death': p[2]-=K(u,(0,0),(.6,1))*p[2]-.05
            pl.put(sc,p,Rz(a-pi/2),vis=not(anim=='death' and u>.7))
    def fx2(s,anim,u,P):
        on=anim=='special' and .25<u<.92; k=K(u,(.25,.3),(.45,1),(.85,1.05),(.92,1.12))
        s.sc.put(s.dm,V(0,0,.02),scale=k,vis=on); s.sc.put(s.rim,V(0,0,.05),scale=1.4*k,vis=on)
        s.sc.put(s.wave,V(0,0,.06),scale=.4+2.2*max(0,u-.35),vis=anim=='attack' and .35<u<.9)
class Sentinel(Angel):
    """성소 파수꾼: the stationary defender of an angelic base"""
    ortho=4.8; cz=1.3; size=320; halo_r=.26
    def kit_(s):
        s.on('chest',cone(.24,.17,.4,'ivory',n=12),(0,0,-.34)); s.on('chest',cone(.26,.17,.2,'gold',n=12),(0,0,-.14)); s.on('chest',ball(.08,'aqua'),(0,.22,-.08)); s.addwings(3,.55,.0,-.1,.5)
        s.plinth=G(); s.plinth.add(cone(.62,.52,.42,'ivory',n=8),(0,0,0)); s.plinth.add(torus(.55,.06,'gold',8),(0,0,.42)); s.plinth.add(prism([(0,.14),(.1,0),(0,-.14),(-.1,0)],.06,'aqua',flat=True),(0,.58,.2))
        s.bow=Tube(11,lambda t:.035+.04*S(pi*t),'gold'); s.str=Tube(3,.014,'glow',line=.012,flat=True); s.arrow=Tube(2,.035,'aqua',line=.015,flat=True); s.tip=star4(.17,'aqua')
    def pose(s,anim,u):
        P=super().pose(anim,u); P['lift']=.42; P['off']=V(0,0,-.03); P['fL']=V(-.16,.02,0); P['fR']=V(.16,-.04,0); P['fall']=0; P['lean']=.04; P['twist']=0; P['roll']=0
        if anim=='death': k=K(u,(0,0),(.6,1)); P['lift']=.42-.35*k; P['scale']=1-.75*k
        return P
    def arms_(s,anim,u,P,L,R):
        s.pull=0
        if anim=='death': return L,R
        if anim in('attack','special'): s.pull=K(u,(0,0),(.45,1),(.55,1),(.6,0),(1,0))
        return V(-.16,.52,1.02),V(.10-.0*s.pull,.46-.44*s.pull,1.02)
    def arms_fx(s,anim,u,P):
        sc=s.sc; o=V(-.14,.54,1.02+.42)
        pts=[o+V(0,-.22*t*t*(1+s.pull*.5),t*.62) for t in np.linspace(-1,1,11)]; s.bow.set(pts)
        sc.put(s.bow,V(0,0,0),vis=anim!='death'); nock=o+V(0,-.22-.4*s.pull,0); s.str.set([pts[0],nock,pts[-1]]); sc.put(s.str,V(0,0,0),vis=anim!='death')
        big=1.9 if anim=='special' else 1
        ready=anim in('attack','special') and u<.58; fly=anim in('attack','special') and .58<=u<.9; y=(u-.58)*5 if fly else 0
        a=nock+V(0,y,0); vline(sc,s.arrow,a,a+V(0,.75,0),ready or fly); sc.put(s.tip,a+V(0,.8,0),Ry(u*9),scale=big,vis=ready or fly)
    def fx2(s,anim,u,P): s.plinth.put(s.sc,V(0,0,0),vis=not(anim=='death' and u>.85))
class Ark(Rig):
    """방주: flying mothership that launches little light wings"""
    ortho=7.4; cz=1.9; size=448; lw=4.2; shadow=.8; air=1.; squash=1.5
    def build(s):
        hull=[(.04,-.02),(.45,.12),(.74,.42),(.8,.66),(.6,.72),(.02,.76)]
        s.hull=obj(*lathe(hull,8),'ivory',smooth=False); s.trim=torus(.79,.07,'gold',8); s.deck=cone(.45,.3,.3,'ivory',n=8); s.tw=cone(.26,.2,.55,'ivory',n=10); s.roof=obj(*lathe([(.3,0),(.2,.22),(.01,.6)],10),'gold')
        s.prow=obj(*lathe([(.22,0),(.14,.3),(.01,.75)],6),'gold',smooth=False); s.gem=ball(.16,'aqua',flat=True); s.core=obj(*lathe([(.01,-.45),(.24,0),(.01,.2)],6),'aqua',smooth=False)
        s.halo=torus(.75,.05,'glow'); s.wg=[wing(5,1.5,x,.1) for x in(-1,1)]
        s.fl=[G() for _ in range(5)]
        for g in s.fl: g.add(prism([(0,.3),(.09,-.02),(.3,-.14),(.07,-.1),(0,-.2),(-.07,-.1),(-.3,-.14),(-.09,-.02)],.05,'aqua',flat=True),R=Rx(pi/2))
        s.zap=[Tube(2,.03,'glow',line=.012,flat=True) for _ in range(5)]; s.boom=Burst(16,.17,'glow',True); s.wreck=Burst(12,.14,'ivory')
    def draw(s,anim,u,w):
        sc=s.sc; z=1.35+.09*S(w); pitch=0; roll=.03*S(w)
        if anim=='walk': pitch=-.1; z=1.35+.07*S(2*w)
        if anim=='death': k=K(u,(0,0),(.7,1)); z=1.35*(1-k)+.05*k; roll=.6*k; pitch=.4*k
        s.tilt(roll,pitch,z)
        gone=anim=='death' and u>.72
        put=lambda o,p=(0,0,0),R=I3,**k:sc.put(o,V(*p),R,vis=not gone,**k)
        put(s.hull); put(s.trim,(0,0,.66)); put(s.deck,(0,-.1,.72)); put(s.tw,(0,-.3,.95)); put(s.roof,(0,-.3,1.48)); put(s.gem,(0,.76,.6)); put(s.prow,(0,.66,.5),Rx(-pi/2)); put(s.core,(0,0,0))
        beat={'idle':.14,'walk':.3,'attack':.2,'special':.4,'death':0}[anim]*S(w)
        for g,x in zip(s.wg,(-1,1)): g.put(sc,V(x*.68,-.1,.5),Rz(x*beat),vis=not gone)
        put(s.halo,(0,-.3,2.35),Rx(-.3))
        s.upright()
        n=5 if anim=='special' else 3
        for i,g in enumerate(s.fl):
            a=w/1+i*2*pi/n; p=V(C(a)*1.55,S(a)*1.1,z+.5+.18*S(w*2+i*2)); yaw=Rz(a)
            if anim in('attack','special'):
                k=K(u,(0,0),(.4,1),(.8,1),(1,0)); q=V((i-(n-1)/2)*.55,1.9+.1*(i%2),z-.35+.25*(i%2)); p=p*(1-k)+q*k; yaw=Rz(a*(1-k))
            g.put(sc,p,yaw,vis=i<n and anim!='death',scale=1.15)
            vline(sc,s.zap[i],p+V(0,.2,0),p+V(0,.95,-.3),anim in('attack','special') and i<n and .42<u<.8 and (int(u*20)+i)%2==0)
        s.boom.set(sc,V(0,0,.55),(u-.6)*2.2,rad=1.3,up=1.3,vis=anim=='death'); s.wreck.set(sc,V(0,0,.4),(u-.65)*2.0,rad=1.6,up=.7,vis=anim=='death')
class Arbiter(Angel):
    """심판관: calls down a pillar of light on the target (area damage)"""
    halo_r=.34; halo_z=.62; ortho=5.91; cz=1.45; size=416
    def kit_(s):
        s.on('head',obj(*lathe([(.34,.0),(.31,.16),(.17,.42),(.02,.52)],4),'ivory',smooth=False),(0,0,.27)); s.on('head',torus(.34,.04,'gold',20),(0,0,.3))
        s.on('chest',cone(.52,.17,1.0,'ivory',n=12),(0,0,-.92)); s.on('chest',cone(.53,.50,.09,'gold',n=12),(0,0,-.92)); s.on('chest',box(.16,.05,.82,'gold',(0,0,-.45)),(0,.31,-.05))
        for x in(-1,1): s.on('chest',prism([(0,.05),(x*.5,.24),(x*.42,-.1),(0,-.16)],.12,'gold'),(x*.14,-.03,.04))
        s.on('chest',ball(.09,'aqua',flat=True),(0,.3,-.02))
        s.staff=G(); s.staff.add(capsule(1.75,.045,.045,'gold'),(0,0,-.75)); s.staff.add(box(.86,.06,.06,'gold',(0,0,0)),(0,0,.98))
        for q in(-1,1):
            for e in(-.14,.14): s.staff.add(capsule(float(np.hypot(e,.4)),.012,.012,'gold',line=.012),(q*.4+e,0,.58),frame(V(-e,0,.4)/np.hypot(e,.4)))
            s.staff.add(obj(*lathe([(.02,-.08),(.13,-.04),(.18,.03)],12,False),'gold'),(q*.4,0,.58)); s.staff.add(ball(.065,'aqua',flat=True),(q*.4,0,.98))
        s.orb=ball(.17,'glow',flat=True); s.orbc=ball(.08,'white',flat=True,line=0)
        s.pillar=obj(*lathe([(.34,0),(.3,1.2),(.42,2.35)],16,False),'glow',flat=True,alpha=.7,line=0); s.inner=obj(*lathe([(.16,0),(.13,1.2),(.2,2.35)],12,False),'white',flat=True,line=0)
        s.r1=ring('glow',.9,.16); s.r2=ring('aqua',.9,.08); s.spk=Burst(12,.08,'glow',True)
    def pose(s,anim,u):
        P=super().pose(anim,u); w=2*pi*u
        P['lift']=.3+.06*S(w); P['off']=V(0,0,0); P['fL']=V(-.12,-.05,.08); P['fR']=V(.12,-.14,.12); P['twist']=0; P['roll']=0
        if anim=='walk': P['lean']=.2
        if anim=='death': P['lift']=.3*(1-K(u,(0,0),(.5,1)))
        return P
    def arms_(s,anim,u,P,L,R):
        s.st=V(.52,.16,.72); s.d=V(0,0,1)
        if anim=='death': return L,R
        k=K(u,(0,0),(.35,1),(.75,1),(1,0)) if anim in('attack','special') else 0
        s.st=V(.52-.14*k,.16+.22*k,.72+.5*k); s.d=V(0,.45*K(u,(0,0),(.35,-.4),(.5,1),(.75,1),(1,0)) if k else 0,1)
        if k: s.stance(P,.5*k)
        return V(-.34-.1*k,.2+.3*k,.72+.45*k),s.st
    def arms_fx(s,anim,u,P):
        sc=s.sc; w=2*pi*u; g=s.hp[1]; d=s.d/np.linalg.norm(s.d)
        if anim=='death':
            k=K(u,(0,0),(.55,1)); d=V(k,0,1-.95*k); d/=np.linalg.norm(d); g=g*(1-k)+V(.45,.2,.1)*k
        s.staff.put(sc,g,frame(d,V(0,1,0))); c=g+d*1.18
        big=1+.6*(K(u,(0,0),(.35,1),(.75,1),(1,0)) if anim in('attack','special') else 0)+.06*S(w*2)
        sc.put(s.orb,c,scale=big,vis=not(anim=='death' and u>.6)); sc.put(s.orbc,c+V(0,-.16*big,.03),scale=big,vis=not(anim=='death' and u>.6))
    def fx2(s,anim,u,P):
        sc=s.sc; a,b=(.42,.88) if anim=='attack' else (.3,.92); on=anim in('attack','special') and a<u<b
        k=K(u,(a,.25),(a+.1,1.15),(b-.14,1),(b,.1)) if on else 1; wide=1.5 if anim=='special' else 1.
        at=V(0,1.45,0); sc.put(s.pillar,at,scale=k*wide*.9,vis=on); sc.put(s.inner,at,scale=k*wide*.9,vis=on)
        warn=anim in('attack','special') and .15<u<b
        sc.put(s.r1,at+V(0,0,.05),scale=(.45+.35*K(u,(a,0),(b,1)))*wide,vis=warn); sc.put(s.r2,at+V(0,0,.07),scale=.45*wide*(1.6-u),vis=warn)
        s.spk.set(sc,at+V(0,0,.12),(u-a-.08)*2.6,rad=.8*wide,up=1.1,vis=on)
class Luminar(Rig):
    """광휘포: four-legged white and gold battery behind a great crystal lens; slow siege"""
    ortho=6.4; cz=1.5; size=416; lw=4.2; shadow=.85; squash=1.25
    def build(s):
        s.hull=obj(*lathe([(.04,-.3),(.55,-.24),(.72,.02),(.52,.24),(.02,.3)],8),'ivory',smooth=False); s.trim=torus(.73,.085,'gold',8); s.gem=ball(.15,'aqua',flat=True)
        s.legs=[(capsule(.66,.15,.11,'ivory'),capsule(.74,.11,.08,'gold'),ball(.15,'gold'),obj(*lathe([(.24,0),(.16,.12),(.05,.17)],8),'ivory',smooth=False)) for _ in range(4)]
        s.yoke=[prism([(-.2,0),(.2,0),(.1,.9),(-.08,.9)],.13,'gold') for _ in 'LR']; s.pin=[ball(.13,'ivory') for _ in 'LR']
        s.rim=torus(.72,.11,'gold',32); s.rim2=torus(.83,.04,'ivory',32); s.lens=ball(.66,'aqua',sy=.3); s.glint=ball(.17,'white',sx=.7,sy=.2,sz=1.5,flat=True,line=0)
        s.prong=[obj(*lathe([(.11,0),(.01,.4)],6),'gold',smooth=False) for _ in range(4)]
        s.tail=obj(*lathe([(.34,0),(.22,.3),(.02,.62)],6),'gold',smooth=False); s.halo=torus(.5,.045,'glow')
        s.charge=ball(.3,'glow',flat=True); s.core=ball(.15,'white',flat=True,line=0); s.beam=Tube(2,.18,'glow',line=.02,flat=True); s.beam2=Tube(2,.08,'white',line=0,flat=True)
        s.flash=torus(.5,.07,'white'); s.wreck=Burst(12,.14,'ivory'); s.boom=Burst(14,.15,'glow',True)
    def draw(s,anim,u,w):
        sc=s.sc; z=.82+.015*S(w); fire=anim in('attack','special'); recoil=0; k=0
        if anim=='walk': z=.82+.035*abs(S(w))
        if fire: recoil=K(u,(0,0),(.5,0),(.58,1),(.85,.4),(1,0)); z-=.1*recoil
        if anim=='death': k=K(u,(0,0),(.6,1)); z=.82-.5*k
        gone=anim=='death' and u>.75
        s.upright()
        for i,(x,y) in enumerate(((-1,1),(1,1),(1,-1),(-1,-1))):
            th,sh,knee,foot=s.legs[i]; hip=V(x*.5,y*.42,z-.05); ft=V(x*1.02,y*.86,0)
            if anim=='walk':
                ph=w+(0 if i in(0,2) else pi); ft=V(x*1.02,y*.86+.2*C(ph),.2*max(0,-S(ph)))
            if anim=='death': ft=V(x*(1.02+.35*k),y*(.86+.3*k),0)
            kn=(hip+ft)/2+V(x*.2,y*.16,.36*(1-.6*k))
            sc.seg(th,hip,kn,not gone); sc.seg(sh,kn,ft+V(0,0,.1),not gone); sc.put(knee,kn,vis=not gone); sc.put(foot,ft,vis=not gone)
        s.tilt(.35*k,-.1*recoil-.2*k,z,-.18*recoil)
        put=lambda o,p=(0,0,0),R=I3,**kw:sc.put(o,V(*p),R,vis=not gone,**kw)
        put(s.hull); put(s.trim,(0,0,.03)); put(s.gem,(0,-.66,.12)); put(s.tail,(0,-.55,.18),Rx(1.05))
        for i,x in enumerate((-1,1)): put(s.yoke[i],(x*.82,.18,.05),Rz(pi/2)); put(s.pin[i],(x*.82,.18,.95))
        c=V(0,.2,.98); tilt=Rx(.12)
        put(s.rim,tuple(c),Rx(pi/2+.12)); put(s.rim2,tuple(c+V(0,-.07,0)),Rx(pi/2+.12)); put(s.lens,tuple(c),tilt)
        put(s.glint,tuple(c+V(-.26,.2,.2)),Ry(.6))
        for i,o in enumerate(s.prong): a=i*pi/2+pi/4; put(o,tuple(c+V(.76*C(a),.05,.76*S(a))),Ry(pi/2-a))
        put(s.halo,(0,-.25,1.95),Rx(-.3))
        charge=K(u,(0,0),(.45,1),(.55,.3),(.62,0),(1,0)) if fire else 0
        tip=c+V(0,.42,0)
        sc.put(s.charge,tip,scale=max(.05,charge*(1.5 if anim=='special' else 1.05)),vis=charge>.05); sc.put(s.core,tip+V(0,.25,.05),scale=max(.05,charge),vis=charge>.3)
        on=fire and .52<u<.82; head=(u-.52)*9.0
        if on:
            a=tip+V(0,max(0,head-1.7),0); b=tip+V(0,min(head+.3,2.3 if anim=='attack' else 2.7),0); s.beam.set([a,b]); s.beam2.set([a+V(0,-.02,.02),b+V(0,-.02,.02)])
        sc.put(s.beam,V(0,0,0),vis=on); sc.put(s.beam2,V(0,0,0),vis=on)
        sc.put(s.flash,tip,Rx(pi/2),scale=.5+2.6*max(0,u-.52),vis=fire and .52<u<.68)
        s.upright()
        s.boom.set(sc,V(0,0,.55),(u-.6)*2.4,rad=1.1,up=1.1,vis=anim=='death'); s.wreck.set(sc,V(0,0,.3),(u-.66)*2.2,rad=1.4,up=.6,vis=anim=='death')
UNITS={c.__name__:c for c in(Arbiter,Luminar,AngelServant,Warden,Radiant,Bulwark,Phantom,SkyBlade,Ark,Seraph,Choir,Guardian,Sentinel)}
class Sanctum:
    """floating citadel on a cloud bank"""
    size=512; ortho=9.2; cz=1.9; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; P(props.disc(3.0,2.6,'dark',.0,k=2,alpha=.25),V(0,0,0)); s.gems=[]; s.puff=[]
        for x,y,z,r in[(-2.4,0,.15,.75),(-1.4,-.6,.1,.95),(0,-.8,.0,1.15),(1.4,-.6,.1,.95),(2.4,0,.15,.75),(-.8,.6,.2,1.0),(.9,.6,.2,1.0),(-3.1,-.2,0,.45),(3.1,-.2,0,.45)]:
            o=ball(r,'white',sz=.62,n=20); P(o,V(x,y,z)); s.puff.append((o,V(x,y,z)))
        def tower(x,y,r,h):
            P(cone(r*1.15,r*.85,h,'ivory',n=16),V(x,y,.35)); P(torus(r*.98,.07,'gold'),V(x,y,h+.35))
            P(obj(*lathe([(r*.95,0),(r*.8,r*.8),(r*.35,r*1.6),(.01,r*3.0)],16),'gold'),V(x,y,h+.37)); P(ball(r*.28,'aqua',flat=True),V(x,y,h+.45+r*3.05))
            P(box(r*.45,.05,r*1.5,'aqua',flat=True,line=.035),V(x,y-r*1.06,.25+h*.62))
        P(cone(1.7,1.5,.55,'ivory',n=8),V(0,0,.45)); P(torus(1.55,.08,'gold'),V(0,0,1.0))
        tower(-1.85,0,.36,1.5); tower(1.85,0,.36,1.5); tower(-1.05,.5,.30,2.2); tower(1.05,.5,.30,2.2); tower(0,.3,.68,2.3)
        ar=[(-.34,0),(.34,0),(.34,.55)]+[(.34*C(a),.55+.34*S(a)) for a in np.linspace(.3,pi-.3,8)]+[(-.34,.55)]
        P(prism([(x*1.25,z*1.15) for x,z in ar],.06,'gold'),V(0,-1.55,.55)); P(prism(ar,.1,'aqua',flat=True),V(0,-1.58,.55))
        s.halo=torus(1.35,.07,'glow'); P(s.halo,V(0,.75,4.45),Rx(pi/2-.15))
        for x,z,k in((-2.8,2.9,1.0),(2.8,2.7,1.0),(-2.2,3.9,.65),(2.15,4.0,.65)):
            o=obj(*lathe([(.01,-.45),(.2,0),(.01,.45)],6),'aqua',smooth=False); P(o,V(x,0,z),scale=k); s.gems.append((o,V(x,0,z),k))
    def apply(s,u):
        w=2*pi*u
        for i,(o,p,k) in enumerate(s.gems): s.sc.put(o,p+V(0,0,.18*S(w+i*1.6)),Rz(w/2),scale=k)
        for i,(o,p) in enumerate(s.puff): s.sc.put(o,p,scale=1+.035*S(w+i*2.1))
class Shrine:
    """엔젤릭 움막: a small shrine with a floating crystal"""
    size=384; ortho=6.6; cz=1.2; frames=8
    def __init__(s,sc):
        s.sc=sc; P=sc.put; P(props.disc(2.6,2.3,'dark',0,k=2,alpha=.28),V(0,0,0)); P(props.disc(2.45,2.15,'white',.01,k=5),V(0,0,0))
        P(cone(1.55,1.4,.3,'ivory',n=8),V(0,0,0)); P(torus(1.42,.06,'gold',8),V(0,0,.3))
        for a in np.linspace(0,2*pi,6,endpoint=False)+pi/6:
            x,y=1.15*C(a),1.0*S(a); P(cone(.13,.11,1.35,'ivory',n=10),V(x,y,.3)); P(ball(.14,'gold',sz=.6),V(x,y,1.68))
        P(obj(*lathe([(1.4,0),(1.15,.35),(.6,.7),(.02,1.15)],8),'gold',smooth=False),V(0,.15,1.68)); P(ball(.16,'aqua',flat=True),V(0,.15,2.9))
        for x in(-1.9,1.9): P(cone(.2,.12,.8,'ivory',n=8),V(x,-.9,0)); P(ball(.17,'aqua',flat=True),V(x,-.9,.95))
        s.cr=obj(*lathe([(.01,-.55),(.32,0),(.01,.55)],6),'aqua',smooth=False); s.rg=torus(.55,.035,'glow'); s.halo=torus(.8,.05,'glow')
    def apply(s,u):
        w=2*pi*u; z=.95+.12*S(w); s.sc.put(s.cr,V(0,-.1,z),Rz(w/2)); s.sc.put(s.rg,V(0,-.1,z),Rx(.35)@Ry(.2*S(w))); s.sc.put(s.halo,V(0,.15,3.45+.08*S(w)),Rx(-.1))
props.B.update(Sanctum=Sanctum,Castle_Angelic=Sanctum,Hut_Angelic=Shrine)
