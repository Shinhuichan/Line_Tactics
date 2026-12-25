import sys,os,math,numpy as np
import kit
from kit import *
pi=math.pi; S=math.sin; C=math.cos
DIRS=['S','SE','E','NE','N','NW','W','SW']           # facing on screen
YAW={'S':pi,'SE':-3*pi/4,'E':-pi/2,'NE':-pi/4,'N':0,'NW':pi/4,'W':pi/2,'SW':3*pi/4}
ANIM={'idle':8,'walk':8,'attack':10,'special':10,'death':10}
def star(n,r0,r1): return [((r0 if i%2 else r1)*S(pi*i/n),(r0 if i%2 else r1)*C(pi*i/n)) for i in range(2*n)]
class Unit:
    # proportions
    hip=.62; torso=.52; sw=.25; hw=.13; la=(.33,.33); ll=(.34,.34); hr=.40; limb='limb'; lr=.075; ar=.065; head='white'; lean0=.05; step=.34; size=256; ortho=3.6; cz=1.05; shadow=.46
    def __init__(s,sc):
        s.sc=sc; s.build(); s.extra()
    def build(s):
        L=s.limb
        s.sh=obj([(s.shadow*C(a),s.shadow*.9*S(a),0) for a in np.linspace(0,2*pi,24,endpoint=False)],[tuple(range(24))],'dark',flat=True,alpha=.32,line=0)
        s.legs=[(capsule(s.ll[0],s.lr*1.1,s.lr,L),capsule(s.ll[1],s.lr,s.lr*.95,L),ball(s.lr*1.5,L,sy=1.55,sz=.75)) for _ in 'LR']
        s.arms=[(capsule(s.la[0],s.ar*1.05,s.ar,L),capsule(s.la[1],s.ar,s.ar*.95,L),ball(s.ar*1.45,L)) for _ in 'LR']
        s.body=s.mkbody(); s.hd=ball(s.hr,s.head,n=28)
        s.eyes=s.mkeyes()
    def mkbody(s): return capsule(s.torso,.13,.15,s.limb)
    def mkeyes(s): return [ball(.052,'eye',sz=1.7,sy=.5,line=0,flat=True) for _ in 'LR']
    def extra(s): pass
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)):
            a=x*.52; d=V(S(a)*C(-.05),C(a)*C(-.05),-.04); s.sc.put(e,Hd+Rh@(d*s.hr*1.0),Rh@Rz(-a)@(Rx(pi/2)@Rx(-pi/2) if not closed else Ry(pi/2)))
    def pose(s,anim,u):
        """returns dict of root-space targets"""
        w=2*pi*u; h=s.hip
        P=dict(off=V(0,0,0),lean=s.lean0,twist=0.,roll=0.,head=V(0,0,0),fL=V(-s.hw*1.3,.02,0),fR=V(s.hw*1.3,-.02,0),fall=0.,lift=0.,sink=0.)
        if anim=='idle': P['off']=V(0,0,.018*S(w)-.03)
        elif anim=='walk':
            for k,ph,x in(('fL',0,-1),('fR',pi,1)):
                q=w+ph; P[k]=V(x*s.hw,s.step*C(q),max(0,-.2*S(q)))
            P['off']=V(0,0,-.05+.05*abs(S(w))); P['lean']=s.lean0+.14; P['twist']=.22*C(w); P['roll']=.05*C(w)
        elif anim=='death':
            P['fall']=float(kf(u,(0,0),(.15,-.12),(.55,1.42),(.66,1.34),(.75,pi/2-.08))); P['lean']=float(kf(u,(0,s.lean0),(.2,-.3),(.6,.05)))
            P['fL']=V(-.2,.02,.0); P['fR']=V(.22,-.08,.0); P['head']=V(float(kf(u,(0,0),(.2,.35),(.6,-.2))),0,0)
        return P
    def hands(s,anim,u,P): raise NotImplementedError
    def apply(s,anim,u,yaw):
        sc=s.sc; P=s.pose(anim,u); H=s.hands(anim,u,P); P.update(H)
        F=P['fall']; sc.S=P.get('scale',1.)
        sc.G=Rz(yaw)@Rx(F); sc.T=Rz(yaw)@V(0,.55*(s.hip+s.torso+s.hr)*S(F),.19*abs(S(F))+P['lift'])  # falls backwards
        pel=V(0,0,s.hip)+P['off']; Rt=Rz(P['twist'])@Rx(-P['lean'])@Ry(P['roll'])
        ch=pel+Rt@V(0,0,s.torso); s.pel,s.ch,s.Rt=pel,ch,Rt
        for i,(o,x) in enumerate(zip(s.legs,(-1,1))):
            a=pel+Rz(P['twist']*.4)@V(x*s.hw,0,0); f=P['fL' if x<0 else 'fR']+V(0,0,s.lr); k,b=ik(a,f,*s.ll,(x*.25,1,0))
            sc.seg(o[0],a,k); sc.seg(o[1],k,b); sc.put(o[2],b+V(0,.06,-.01),Rx(-float(np.clip(f[2]-s.lr,0,.3))*1.5))
        s.hp=[]
        for i,(o,x) in enumerate(zip(s.arms,(-1,1))):
            a=ch+Rt@V(x*s.sw,0,-.05); t=np.array(P['hL' if x<0 else 'hR'],float); t=t if P.get('abs') else ch+Rt@t
            k,b=ik(a,t,*s.la,P.get('pole',V(x*1.,-.6,-.7)) if not isinstance(P.get('pole'),tuple) else P['pole'][i]); sc.seg(o[0],a,k); sc.seg(o[1],k,b); sc.put(o[2],b); s.hp.append(b)
        sc.put(s.body,pel,Rt); s.dress(anim,u,P)
        Rh=Rz(P['twist']*-.6)@Rt@Rx(P['head'][0]+.8*max(P['lean'],0)*(anim!='death'))@Rz(P['head'][2]); Hd=ch+Rt@V(0,.03,s.hr*.88); s.Rh,s.Hd=Rh,Hd
        sc.put(s.hd,Hd,Rh); s.eyeset(Hd,Rh,anim=='death' and u>.5); s.gear(anim,u,P)
        g,t,k=sc.G,sc.T,sc.S; sc.G=Rz(yaw); sc.T=V(0,0,0); m=1-min(P['lift'],1)*.4
        sc.put(s.sh,V(0,0,.004),np.diag([1,1+.9*abs(S(F)),1.]),m); s.fx(anim,u,P); sc.G,sc.T,sc.S=g,t,k
    def dress(s,anim,u,P): pass
    def gear(s,anim,u,P): pass
    def fx(s,anim,u,P): pass

class Arc:
    """slash trail: ring sector swept round a centre in a given plane"""
    def __init__(s,color='glow',alpha=.9): s.sh=Sheet(16,1,color,thick=0,line=0,flat=True,alpha=alpha)
    def set(s,sc,c,R,r0,r1,a0,a1,vis):
        if vis:
            def f(i,j):
                a=a0+(a1-a0)*i; w=S(pi*min(1,i*.92+.02))**.6*(i**.5); r=r1-(r1-r0)*(1-j)*w; return R@V(r*S(a),r*C(a),0)
            s.sh.set(f)
        sc.put(s.sh,c,vis=vis)
def cloth(s,sh,anim,u,P,L=.75,w0=.2,w1=.34,rag=.10,y0=-.17):
    """cape hanging from the shoulders; streams back when moving"""
    b={'walk':.42,'attack':.30,'special':.5,'idle':.10,'death':.05}[anim]; w=2*pi*u; amp={'idle':.03,'walk':.07}.get(anim,.05)
    def f(i,j):
        x=(i-.5)*2; ln=L*(1-(rag if int(round(i*8))%2 else 0)*(j>.95)); wd=w0+(w1-w0)*j
        return s.ch+s.Rt@V(x*wd,y0+.07*x*x*(1-j)-j*b*(.6+.4*j)+amp*j*S(w*(2 if anim=='walk' else 1)-j*4+x*1.4),-.02-ln*j*math.sqrt(max(.2,1-(b*.8)**2)))
    sh.set(f); s.sc.put(sh,V(0,0,0))

class Swordman(Unit):
    ortho=5.25; cz=1.15; size=320; lw=4.2
    def extra(s):
        s.cape=Sheet(8,8,'cloth'); s.collar=ball(.24,'cloth',sz=.55,sy=.95); s.belt=lathe_o=obj(*lathe([(.165,-.05),(.175,0),(.165,.05)],14),'leather'); s.skirt=cone(.24,.15,.24,'cloth2',n=10)
        s.pad=ball(.17,'steel',sz=.75); s.band=obj(*lathe([(.36,-.17),(.408,-.05),(.405,.06),(.36,.17)][1:3],24),'cloth',line=.02); s.tails=[Tube(6,lambda t:.045*(1-.4*t),'cloth') for _ in 'ab']
        W=.125; s.blade=prism([(-W,.30),(W,.30),(W*.92,1.30),(0,1.58),(-W*.92,1.30)],.055,'steel'); s.full=prism([(-.03,.34),(.03,.34),(.02,1.26),(-.02,1.26)],.075,'steel2',line=0)
        s.guard=box(.46,.09,.09,'gold',(0,0,.27)); s.grip=capsule(.40,.036,.036,'leather'); s.pom=ball(.065,'gold')
        s.arc=Arc(alpha=.75); s.aura=[Tube(9,lambda t:.15*(S(pi*min(1,.12+t*.88))**.8)*(1-.45*t)+.004,'rage' if i%2 else 'fire',line=0,flat=True,alpha=.88) for i in range(10)]
    def dress(s,anim,u,P):
        sc=s.sc; sc.put(s.skirt,s.pel-s.Rt@V(0,0,.13),s.Rt); sc.put(s.belt,s.pel+s.Rt@V(0,0,.1),s.Rt); sc.put(s.collar,s.ch-s.Rt@V(0,0,.0),s.Rt); sc.put(s.pad,s.ch+s.Rt@V(-.27,0,-.02),s.Rt@Ry(-.5)); cloth(s,s.cape,anim,u,P)
    def hands(s,anim,u,P):
        # grip position g, blade direction d, blade-face normal n (all root space)
        w=2*pi*u
        rest=(V(.20,.30,.72),V(.55,.12,1.0))
        if anim=='idle': g,d=rest[0]+V(0,0,.02*S(w)),rest[1]+V(.03*S(w),0,0); n=V(0,1,0)
        elif anim=='walk': g,d=V(.28,.12+.05*S(w),.66),V(.42,-.75,.62+.05*S(2*w)); n=V(1,0,.2)
        elif anim=='attack':
            a=float(kf(u,(0,.5),(.32,2.25),(.38,2.3),(.62,-1.5),(.8,-1.55),(1,.3))); el=float(kf(u,(0,.5),(.3,.35),(.6,-.02),(.85,.1),(1,.6)))
            d=V(S(a)*C(el),C(a)*C(el),S(el)); g=V(.24*S(a),.30+.12*C(a),float(kf(u,(0,.8),(.35,.95),(.6,.74),(1,.75)))); n=V(0,0,1)
            P['twist']=float(kf(u,(0,0),(.35,-.7),(.6,.7),(.82,.65),(1,0))); P['lean']=float(kf(u,(0,.05),(.35,-.05),(.6,.38),(.82,.34),(1,.05)))
            st=float(kf(u,(0,0),(.35,0),(.55,1),(.8,1),(1,0))); P['fL']=V(-.2,.05+.33*st,0); P['fR']=V(.2,-.1-.2*st,0); P['off']=V(0,.10*st,-.1*st-.03); s.ang=a
        elif anim=='special':   # 격노: plant, raise the sword, burst into flame
            k=float(kf(u,(0,0),(.35,1),(.8,1),(1,0))); g=rest[0]*(1-k)+V(.03,.10,1.62)*k; d=rest[1]*(1-k)+V(.05,-.05,1)*k; n=V(0,1,0)
            if .35<u<.85: g=g+V(.015*(-1)**int(u*10),0,0)
            P['lean']=.05-.18*k; P['fL']=V(-.3,.08,0); P['fR']=V(.3,-.06,0); P['off']=V(0,0,-.09); P['head']=V(.2*k,0,0); s.rage=k
        else:
            k=float(kf(u,(0,0),(.5,1))); g=rest[0]*(1-k)+V(.55,.18,.85)*k; d=rest[1]*(1-k)+V(.8,-.5,.55)*k; n=V(.2,1,.2)
        d=d/np.linalg.norm(d); s.g,s.d=g,d; s.n=n; P['pole']=(V(-1,-.3,-.6),V(1,-.3,-.6))
        return dict(hR=g+d*.14,hL=g-d*.10 if anim!='death' or u<.2 else V(-.6,.1,.9),abs=True)
    def gear(s,anim,u,P):
        sc=s.sc; R=frame(s.d,s.n); p=s.hp[1]-s.d*.14
        for o in(s.blade,s.full,s.guard): sc.put(o,p,R)
        sc.put(s.grip,p-s.d*.14,R); sc.put(s.pom,p-s.d*.2,R); sc.put(s.band,s.Hd+s.Rh@V(0,0,.10),s.Rh)
        w=2*pi*u*(2 if anim=='walk' else 1)
        for q,t in enumerate(s.tails):
            t.set([s.Hd+s.Rh@V((q-.5)*.12*(1+2*j),-.38-.40*j*(1 if anim!='idle' else .55),.10-.28*j*(1 if anim!='idle' else 1.6)+.05*j*S(w-j*4+q)) for j in np.linspace(0,1,6)]); sc.put(t,V(0,0,0))
    def fx(s,anim,u,P):
        on=anim=='attack' and .5<u<.8; a=getattr(s,'ang',0); s.arc.set(s.sc,V(0,.32,.80),np.eye(3),1.05,1.80,min(2.1,a+2.4*(1 if u<.6 else .85 if u<.7 else .5)),a,on)
        k=s.rage if anim=='special' else 0
        for i,t in enumerate(s.aura):
            q=2*pi*i/10+.3; hgt=.6+.35*S(i*2.4+u*2*pi*2); r=.60
            if k>.3: t.set([V(r*C(q)*(1-.25*j)+.07*S(j*6+u*18+i),r*S(q)*(1-.25*j),.04+hgt*k*1.35*j) for j in np.linspace(0,1,9)])
            s.sc.put(t,V(0,0,0),vis=k>.3)

class Archer(Unit):
    ortho=4.0; cz=1.1
    def extra(s):
        s.hood=obj(*lathe([(.30,-.36),(.44,-.22),(.475,0),(.43,.24),(.25,.42),(.05,.56)],20),'cloth'); s.face=ball(.37,'white',sy=.62,line=.03); s.collar=cone(.33,.15,.24,'cloth2',n=12)
        s.belt=obj(*lathe([(.16,-.04),(.17,0),(.16,.04)],14),'leather'); s.skirt=cone(.23,.15,.26,'cloth',n=10); s.quiver=cone(.09,.12,.5,'leather'); s.fl=[(capsule(.2,.014,.014,'wood',line=.015),box(.075,.02,.13,'white',(0,0,.2),line=.018)) for _ in range(3)]
        s.bow=Tube(13,lambda t:.022+.028*S(pi*t),'wood'); s.str=Tube(3,.008,'eye',line=0,flat=True); s.shaft=capsule(.78,.015,.015,'wood',line=.018); s.tip=cone(.05,0,.16,'steel',n=6,line=.02); s.fle=box(.09,.02,.13,'white',(0,0,.07),line=.018)
        s.trail=cone(.03,.0,1.1,'glow',n=6,line=0,flat=True,alpha=.8); s.puff=[ball(.13,'smoke',line=.02) for _ in range(4)]
    def dress(s,anim,u,P):
        sc=s.sc; sc.put(s.skirt,s.pel-s.Rt@V(0,0,.14),s.Rt); sc.put(s.belt,s.pel+s.Rt@V(0,0,.1),s.Rt); sc.put(s.collar,s.ch-s.Rt@V(0,0,.15),s.Rt)
        d=s.Rt@V(.42,-.15,1); q=s.ch+s.Rt@V(-.12,-.24,-.48); R=frame(d,s.Rt@V(0,-1,0)); sc.put(s.quiver,q,R)
        for i,(a,b) in enumerate(s.fl):
            t=q+R@V(.05*C(i*2.1),.05*S(i*2.1),.42); sc.put(a,t,R); sc.put(b,t,R@Rz(i))
    def pose(s,anim,u):
        P=super().pose(anim,u)
        if anim=='special':   # 회피 기동: hop back, land, dust
            j=float(kf(u,(0,0),(.15,0),(.5,1),(.8,0),(1,0))); P['lift']=.55*j; c=float(kf(u,(0,0),(.13,1),(.28,0),(.72,0),(.82,1),(1,0)))
            P['off']=V(0,0,-.16*c-.03); P['lean']=.1+.35*j; P['fL']=V(-.16,.34*j,.12*j); P['fR']=V(.16,.12*j-.1,.2*j)
        return P
    def hands(s,anim,u,P):
        w=2*pi*u; s.pull=0; s.arrow=False; s.bd=V(0,0,1)   # bd: bow's long axis; aim is +Y
        if anim=='attack':
            up=float(kf(u,(0,0),(.2,1),(.82,1),(1,0))); s.pull=float(kf(u,(0,0),(.2,.05),(.5,1),(.58,1)))*(u<.6); s.arrow=.1<u<.6
            P['twist']=-.75*up; P['lean']=.0; P['fL']=V(-.12,.24*up,0); P['fR']=V(.16,-.2*up,0); P['head']=V(0,0,.30*up)
            hL=V(-.05,.62,1.16)*up+V(-.34,.22,.72)*(1-up); hR=hL*V(1,0,1)+V(.04,.50-.52*s.pull,0) if u<.6 else kf(u,(.6,V(.06,-.06,1.18)),(.75,V(.25,-.35,1.2)),(1,V(.32,.16,.72)))
            if u<.2: hR=kf(u,(0,V(.32,.16,.72)),(.1,V(.15,-.2,1.35)),(.2,V(-.01,.48,1.16)))
            s.bd=V(.35*(1-up),-.5*(1-up),1); s.rec=float(kf(u,(.58,0),(.64,1),(.8,0)))*(u>.58); hL=hL+V(0,.05*s.rec,0)
        else:
            sw=.16*C(w) if anim=='walk' else 0; hL=V(-.38,.16-sw,.72+.02*S(w)); hR=V(.36,.10+sw,.70+.02*S(w)); s.bd=V(-.12,.55,1)
            if anim=='special': hL=V(-.48,.25,.98); hR=V(.5,.02,1.05)
            if anim=='death': k=float(kf(u,(0,0),(.5,1))); hL=V(-.40-.25*k,.15,.72+.3*k); hR=V(.38+.2*k,.05,.72+.45*k)
        s.bd/=np.linalg.norm(s.bd); return dict(hL=hL,hR=hR,abs=True)
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)): s.sc.put(e,Hd+Rh@V(x*.19,.485,-.07),Rh if not closed else Rh@Ry(pi/2))
    def gear(s,anim,u,P):
        sc=s.sc; s.hd.hide_render=True; sc.put(s.hood,s.Hd+V(0,0,.0),s.Rh@Rx(.12)); sc.put(s.face,s.Hd+s.Rh@V(0,.30,-.07),s.Rh)
        h=s.hp[0]; A=V(0,1,0) if anim=='attack' else np.cross(V(1,0,0),s.bd)*-1; A=A-s.bd*A.dot(s.bd); A/=np.linalg.norm(A)
        if A[1]<0: A=-A
        B=.62-.05*s.pull; bend=.20+.13*s.pull; c=lambda t: h+s.bd*(B*S(t*1.35)/S(1.35))-A*(bend*(1-C(t*1.35))/(1-C(1.35)))+A*(.05*max(0,abs(t)-.8)*4)
        s.bow.set([c(t) for t in np.linspace(-1,1,13)]); sc.put(s.bow,V(0,0,0)); a,b=c(-1),c(1); m=s.hp[1] if s.pull>.02 else (a+b)/2; s.str.set([a,m,b]); sc.put(s.str,V(0,0,0))
        d=h-s.hp[1]; d=d/(np.linalg.norm(d)+1e-6) if s.pull>.05 else V(0,1,0); v=s.arrow and u>.18; R=frame(d); sc.put(s.shaft,s.hp[1],R,vis=v); sc.put(s.tip,s.hp[1]+d*.78,R,vis=v); sc.put(s.fle,s.hp[1],R,vis=v)
    def fx(s,anim,u,P):
        s.sc.put(s.trail,V(-.05,.8,1.15),frame(V(0,1,0)),vis=anim=='attack' and .58<u<.68)
        k=(u-.02 if u<.5 else u-.75)*4; on=anim=='special' and 0<=k<1
        for i,p in enumerate(s.puff): a=i*pi/2+.6; s.sc.put(p,V((.25+.35*k)*C(a),(.2+.3*k)*S(a),.08+.1*k),scale=max(.05,S(pi*min(1,.25+k*.75))),vis=on)

class Skirmisher(Unit):
    hip=.50; torso=.46; ll=(.31,.31); head='demon'; lean0=.42; ortho=3.6; cz=.85; step=.42; hr=.36
    def mkeyes(s): return [prism([(-.10,.055),(.10,-.02),(.07,-.06),(-.07,-.055)],.05,'white',line=.0,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)):
            a=x*.52; s.sc.put(e,Hd+Rh@(V(S(a),C(a),-.02)*s.hr),Rh@Rz(-a)@(np.diag([-x*1.,1,1 if not closed else .25])))
    def extra(s):
        s.spk=[horn(.40+.1*(i%2),.10,.7,'hair') for i in range(9)]; s.hn=[horn(.25,.07,.9) for _ in 'LR']; s.cl=[horn(.17,.026,.7,'horn',line=.018) for _ in range(6)]
        s.tail=Tube(12,lambda t:.045-.02*t,'demon'); s.tt=prism([(0,.22),(.11,0),(0,.05),(-.11,0)],.05,'demon'); s.loin=cone(.21,.14,.2,'red',n=9); s.scarf=Tube(7,lambda t:.07*(1-.5*t),'red'); s.neck=ball(.19,'red',sz=.5)
        s.arc=[Arc('glow' if i<1 else 'rage',.92) for i in range(6)]; s.dust=[ball(.10,'smoke',line=.018) for _ in range(3)]
    def pose(s,anim,u):
        P=super().pose(anim,u); w=2*pi*u
        if anim=='walk': P['lean']=.75; P['off']=V(0,0,-.03+.09*abs(S(w))); P['fL'][2]*=1.4; P['fR'][2]*=1.4
        if anim=='idle': P['fL']=V(-.2,.12,0); P['fR']=V(.2,-.14,0); P['off']=V(0,0,-.07+.025*S(w)); P['twist']=.08*S(w)
        if anim in('attack','special'): P['fL']=V(-.2,.22,0); P['fR']=V(.2,-.22,0); P['off']=V(0,.05,-.1)
        return P
    def hands(s,anim,u,P):
        w=2*pi*u; s.swp=[]; base=(V(-.36,.34,-.18),V(.36,.34,-.18))
        if anim=='idle': return dict(hL=base[0]+V(0,0,.03*S(w)),hR=base[1]+V(0,0,.03*S(w+1)))
        if anim=='walk': return dict(hL=V(-.38,-.30-.12*C(w),-.05),hR=V(.38,-.30+.12*C(w),-.05))
        if anim=='death': k=float(kf(u,(0,0),(.5,1))); return dict(hL=base[0]*(1-k)+V(-.6,.1,.15)*k,hR=base[1]*(1-k)+V(.6,.05,.1)*k)
        n=2 if anim=='attack' else 4     # 공격: 두 번 할퀴기 / 광란: 네 번 연속
        q=u*n; i=int(q)%2; f=q%1; H=[base[0]*.8,base[1]*.8]; x=1 if i==0 else -1
        a=float(kf(f,(0,0),(.35,-.6),(.75,1),(1,.55))); H[i^1]=V(x*(.42-.62*max(a,0)+.1*min(a,0)),.18+.40*S(max(a,0)*pi*.7)+.3*min(a,0),.25-.5*max(a,0)-.2*min(a,0))
        P['twist']=x*.55*a; P['lean']=.45+.12*a; s.swp=[(x,f,int(q))]
        if anim=='special': P['off']=V(.03*(-1)**int(u*10),.05,-.1)
        return dict(hL=H[0],hR=H[1])
    def gear(s,anim,u,P):
        sc=s.sc; Hd,Rh=s.Hd,s.Rh
        for i,o in enumerate(s.spk):
            a=(i%3-1)*.55; b=(-.05,-.65,-1.25)[i//3]; d=Rz(-a*.9)@Rx(-b)@V(0,0,1); p=Hd+Rh@(d*s.hr*.85); R=Rh@frame(d+V(0,-.5,.0),V(1,0,0))@Rz(-pi/2 if False else pi/2); sc.put(o,p,Rh@frame(d+V(0,-.35,.15),V(1,0,0)))
        for o,x in zip(s.hn,(-1,1)): sc.put(o,Hd+Rh@V(x*.24,.12,.22),Rh@Ry(x*.5)@(np.eye(3) if x>0 else Rz(pi)))
        for i,o in enumerate(s.cl):
            h=s.hp[i//3]; e=s.ch+s.Rt@V((-1 if i<3 else 1)*.3,0,-.1); d=h-e; d/=np.linalg.norm(d); d=d+V(0,.25,-.1); R=frame(d); sc.put(o,h+R@V((i%3-1)*.05,0,.05),R@Ry((i%3-1)*.35))
        w=2*pi*u; k=2 if anim in('walk','special') else 1; pts=[s.pel+V(.13*j*S(w*k-j*3.5),-.10-.62*j,.04+.35*j*j+(.15 if anim=='walk' else 0)*j) for j in np.linspace(0,1,12)]
        s.tail.set(pts); sc.put(s.tail,V(0,0,0)); sc.put(s.tt,pts[-1],frame(pts[-1]-pts[-2],V(1,0,0)@Rz(0)))
        s.scarf.set([s.ch+V(.10-.05*j+.04*S(w*2-j*4),-.15-.55*j,-.0+.08*j*(1 if anim=='walk' else -3)+.05*j*S(w*2-j*5)) for j in np.linspace(0,1,7)]); sc.put(s.scarf,V(0,0,0)); sc.put(s.neck,s.ch,s.Rt)
    def dress(s,anim,u,P): s.sc.put(s.loin,s.pel-s.Rt@V(0,0,.13),s.Rt)
    def fx(s,anim,u,P):
        act=anim in('attack','special') and s.swp and .42<s.swp[0][1]<.98
        for i,a in enumerate(s.arc):
            on=act and (i//3==(1 if anim=='special' else 0)); 
            if on: x,f,_=s.swp[0]; r=.80+(i%3)*.13; a.set(s.sc,V(0,.10,.80-.14*(i%3)),Ry(x*.5),r-.10,r,x*1.15,x*(1.15-2.3*min(1,(f-.35)*2.6)),True)
            else: a.set(s.sc,V(0,0,0),None,0,0,0,0,False)
        for i,o in enumerate(s.dust):
            f=(u*2+i/3)%1; s.sc.put(o,V((.12 if i%2 else -.12),-.35-.55*f,.07+.16*f),scale=max(.05,1-f)*1.1,vis=anim=='walk')

class Giant(Unit):
    hip=.72; torso=.95; sw=.56; hw=.27; la=(.55,.55); ll=(.40,.40); hr=.40; lr=.15; ar=.13; limb='demon'; head='demon'; lean0=.12; ortho=8.4; cz=1.75; shadow=.85; size=448; step=.36
    mkeyes=lambda s:[prism([(-.12,.06),(.12,-.02),(.08,-.07),(-.08,-.06)],.05,'fire2',line=.0,flat=True) for _ in 'LR']; eyeset=Skirmisher.eyeset
    def mkbody(s): return obj(*lathe([(.05,-.16),(.36,-.10),(.50,.18),(.50,.42),(.58,.72),(.50,.96),(.24,1.08),(.02,1.10)],20,True,1.08,.86),'demon')
    def extra(s):
        s.hn=[horn(.62,.14,1.0) for _ in 'LR']; s.jaw=ball(.30,'demon2',sz=.6); s.fang=[cone(.045,0,.16,'bone',n=6,line=.02) for _ in 'LR']; s.pl=[ball(.33,'iron',sz=.72) for _ in 'LR']; s.sp=[horn(.30,.09,0,'steel') for _ in range(4)]
        s.belt=obj(*lathe([(.50,-.09),(.55,0),(.50,.09)],20,True,1.08,.88),'leather'); s.bk=ball(.15,'bone',sy=.5); s.loin=Sheet(6,5,'red',thick=.04); s.loinb=Sheet(6,5,'red',thick=.04); s.cuff=[obj(*lathe([(.17,-.13),(.19,0),(.17,.13)],12),'iron') for _ in 'LR']
        s.club=obj(*lathe([(.07,-.3),(.075,.3),(.13,.8),(.24,1.35),(.27,1.7),(.20,1.88)],10),'wood',smooth=False); s.ring=[obj(*lathe([(r,-.05),(r*1.06,0),(r,.05)],12),'iron',line=.025) for r in(.205,.275)]; s.nail=[cone(.06,0,.24,'steel',n=7,line=.025) for _ in range(9)]
        s.arc=Arc('glow',.9); s.rk=[obj(*lathe([(.05,-.1),(.13,-.03),(.11,.08),(.02,.13)],5),'stone',smooth=False,line=.025) for _ in range(9)]
        s.wave=obj([(r*C(a),r*S(a),0) for r in(.80,1.) for a in np.linspace(0,2*pi,40,endpoint=False)],[(i,(i+1)%40,40+(i+1)%40,40+i) for i in range(40)],'glow',flat=True,alpha=.9,line=0); s.puff=[ball(.24,'smoke',line=.025) for _ in range(8)]
        s.roar=[Arc('rage',.9) for _ in range(3)]
    def pose(s,anim,u):
        P=super().pose(anim,u); w=2*pi*u
        if anim=='walk':
            for k in('fL','fR'): P[k][2]*=1.1
            P['lean']=.2; P['roll']=.10*C(w); P['off']=V(.05*C(w),0,-.05+.06*abs(S(w)))
        return P
    def hands(s,anim,u,P):
        w=2*pi*u; restL=V(-.92,.25,.95); rest=(V(.92,.30,1.02),V(.38,.10,1.)); hL=restL; s.sm=0; P['pole']=(V(-1,-.7,-.2),V(1,-.7,-.2)); g,d=rest
        if anim=='idle': g=g+V(0,0,.05*S(w)); hL=hL+V(0,0,.05*S(w)); d=d+V(.04*S(w),0,0)
        if anim=='walk': g=g+V(0,.18*C(w),0); hL=hL+V(0,-.35*C(w),0); d=V(.45,-.25+.1*S(w),1)
        if anim=='attack':   # 내려찍기
            a=float(kf(u,(0,.15),(.38,-.75),(.44,-.8),(.6,1.72),(.82,1.68),(1,.15))); d=V(.05,S(a),C(a))
            g=kf(u,(0,rest[0]),(.38,V(.28,-.02,2.45)),(.44,V(.28,-.02,2.45)),(.6,V(.16,1.05,.62)),(.82,V(.16,1.05,.62)),(1,rest[0])); k=float(kf(u,(0,0),(.25,1),(.85,1),(1,0))); hL=restL*(1-k)+(g+d*-.2+V(-.16,0,0))*k
            P['lean']=float(kf(u,(0,.12),(.4,-.28),(.6,.72),(.82,.68),(1,.12))); P['fL']=V(-.36,float(kf(u,(0,0),(.4,0),(.58,.5),(.85,.5),(1,0))),0); P['fR']=V(.36,-.18,0); P['off']=V(0,float(kf(u,(.4,0),(.6,.18),(.85,.18),(1,0))),float(kf(u,(0,0),(.4,.02),(.6,-.2),(.85,-.18),(1,0)))); s.ang=a
        if anim=='special':  # 거대화: crouch, roar, grow
            k=float(kf(u,(0,0),(.25,-.6),(.55,1),(1,1))); K=max(k,0); P['scale']=float(kf(u,(0,1),(.25,.94),(.55,1.32),(.65,1.26),(1,1.28))); P['lean']=.12-.35*k; P['off']=V(0,0,min(0,k)*.3); g=rest[0]+V(.38*K,0,.55*K); hL=restL+V(-.38*K,0,.6*K); d=rest[1]+V(.5*K,-.1,0); P['head']=V(.35*K,0,0); P['fL']=V(-.42,.05,0); P['fR']=V(.42,-.05,0)
        if anim=='death': k=float(kf(u,(0,0),(.5,1))); hL=restL+V(-.2,0,.6)*k; g=rest[0]+V(.12,0,.45)*k; d=rest[1]+V(1.1,-.3,-.3)*k
        s.d=d/np.linalg.norm(d); return dict(hL=hL,hR=g,abs=True)
    def dress(s,anim,u,P):
        sc=s.sc; w=2*pi*u; sc.put(s.belt,s.pel+s.Rt@V(0,0,.0),s.Rt); sc.put(s.bk,s.pel+s.Rt@V(0,.50,.02),s.Rt)
        for sh,y in((s.loin,1),(s.loinb,-1)):
            sh.set(lambda i,j:s.pel+V((i-.5)*(.62-.12*j),y*(.44+.05*j)+.05*j*S(w-j*3+i*2),-.04-.50*j*(1-.18*(int(round(i*6))%2)*(j>.95)))); sc.put(sh,V(0,0,0))
        for i,x in enumerate((-1,1)):
            p=s.ch+s.Rt@V(x*.60,0,.02); R=s.Rt@Ry(x*.55); sc.put(s.pl[i],p,R)
            for q in(0,1): sc.put(s.sp[i*2+q],p+R@V(0,.13 if q else -.13,.18),R@Rx(-.35 if q else .35))
    def gear(s,anim,u,P):
        sc=s.sc
        for o,x in zip(s.hn,(-1,1)): sc.put(o,s.Hd+s.Rh@V(x*.27,.05,.18),s.Rh@(np.eye(3) if x>0 else Rz(pi))@Ry(.95)@Ry(0)@np.diag([-1.,1,1]))
        sc.put(s.jaw,s.Hd+s.Rh@V(0,.17,-.20),s.Rh)
        for o,x in zip(s.fang,(-1,1)): sc.put(o,s.Hd+s.Rh@V(x*.16,.40,-.20),s.Rh)
        for i,x in enumerate((-1,1)):
            e=s.ch+s.Rt@V(x*s.sw,0,-.05); h=s.hp[i]; k,_=ik(e,h,*s.la,P['pole'][i]); sc.put(s.cuff[i],h-(h-k)*.32,frame(h-k))
        R=frame(s.d,V(0,1,0)); p=s.hp[1]; sc.put(s.club,p,R)
        for r,z in zip(s.ring,(1.15,1.58)): sc.put(r,p+s.d*z,R)
        for i,n in enumerate(s.nail): a=i*2.4; z=1.25+.5*(i/8); q=V(C(a),S(a),0); sc.put(n,p+R@(q*.21+V(0,0,z)),R@frame(q))
    def fx(s,anim,u,P):
        sc=s.sc; hit=(u-.58)/.40; on=anim=='attack' and hit>=0
        s.arc.set(sc,V(.15,.35,1.25),frame(V(1,0,0),V(0,0,1))@np.array([[0,1.,0],[1,0,0],[0,0,1]])@np.eye(3),1.2,2.35,-.6,.2,False)
        c=V(.15,2.15 if False else 1.75,.02); sc.put(s.wave,c,scale=.35+1.05*max(hit,0)**.6,vis=on and hit<.62)
        for i,o in enumerate(s.rk): a=i*2*pi/9; q=max(hit,0); sc.put(o,c+V((.3+.8*q)*C(a),(.3+.8*q)*S(a),max(0,.1+2.2*q*(1-q*1.25))*(.7+.3*S(i*3))),Rx(q*6+i)@Rz(i),vis=on and hit<.85)
        g=anim=='special' and .4<u<.95; f=(u-.4)/.55
        for i,o in enumerate(s.puff):
            a=i*pi/4; 
            if on: sc.put(o,c+V((.45+.5*hit)*C(a),(.45+.5*hit)*S(a),.1+.2*hit),scale=max(.05,1-hit),vis=True)
            else: sc.put(o,V((.8+.7*f)*C(a),(.8+.7*f)*S(a),.12+.2*f),scale=max(.05,1.1-f),vis=g)
        for i,r in enumerate(s.roar): r.set(sc,V(0,0,.05+.02*i),np.eye(3),.1,.2,0,1,False)
UN=dict(Swordman=Swordman,Archer=Archer,Skirmisher=Skirmisher,Giant=Giant)
def bake(name,style,dirs,anims=None,frames=None,out='/home/user/art/out',res=None):
    kit.STYLE=style; c=UN[name]; kit.LINE=.035*getattr(c,"lw",c.ortho)/3.8 if name!='Giant' else .045
    sc=Scene(res or c.size,c.ortho,c.cz); un=c(sc)
    for an,n in (anims or ANIM).items():
        for d in dirs:
            for f in (frames or range(n)):
                if f>=n: continue
                u=f/n if an in('idle','walk') else f/(n-1); un.apply(an,u,YAW[d]); p=f'{out}/{style}/{name}/{an}_{d}_{f:02d}.png'; os.makedirs(os.path.dirname(p),exist_ok=True); sc.shot(p)
if __name__=='__main__':
    a=sys.argv; bake(a[1],a[2],a[3].split(','))
