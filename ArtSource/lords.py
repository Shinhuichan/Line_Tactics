"""The three monarchs of "protect me" (King, DemonKing, SkyGod), each with base, Christmas and new-year looks.
python lords.py test [skin] | bake NAME skin      skin: base xmas seol"""
import sys,os,math,numpy as np
import kit,units,angelic
from kit import *
from units import *
from common import K,G,H,Burst,ring,flamet,torus,belt
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos; I3=np.eye(3)
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Units'
ANIMS=dict(idle=8,walk=8,attack=10,special=10,death=10,scared=8,flee=8,idle2=12)
LOOP={'idle','walk','scared','flee','idle2'}
kit.PAL.update({k:(v,v) for k,v in dict(vred='#b4202c',vred2='#7c1520',plat='#e6ecf5',vgold='#ffc53a',vblack='#2a2434',vpurple='#9a4ff0',vviolet='#d7a8ff',
    xsnow='#eef8ff',xice='#8fd6ff',xgreen='#2f8a52',sblue='#2456b8',sgreen='#2f9a5c',syellow='#ffd23a',swhite='#fbf7ee',spink='#ff9ab8',smoon='#ffe9a8',vhot='#ffe6ff',vorange='#ff8a2a').items()})

def spikes(n,R,h,w,color,z=0.):
    g=[]
    for i in range(n):
        a=2*pi*i/n; g.append((prism([(-w,0),(w,0),(0,h)],.05,color),(R*S(a),R*C(a),z),Rz(-a)))
    return g
class Lord(H):
    size=448; ortho=6.0; cz=1.45; lw=4.6; shadow=.62; hr=.40; skin='base'; stage=None; drop=0.
    def gearup(s):
        s.dust=Burst(8,.09,'smoke'); s.sweat=[ball(.075,'xice',sz=1.5,line=.015) for _ in 'ab']; s.arc=Arc(alpha=.8); s.wave=ring('glow',.9,.14,.03); s.kit_()
    def pose(s,anim,u):
        w=2*pi*u; base={'scared':'idle','idle2':'idle','flee':'walk'}.get(anim,anim)
        P=super().pose(base,u)
        if s.stage is not None:
            k=s.stage; P['lift']=s.drop; P['lean']=-.1*k; P['head']=V(.12*k,0,.1*S(w)*k)
            P['off']=V(0,0,.02*S(w)-.02-.22*max(0,1-abs(k-.35)*4)*(s.drop<.05 and k<.99)); P['fL']=V(-s.hw*(1.3+.9*k),.05+.1*k,0); P['fR']=V(s.hw*(1.3+.9*k),-.08*k,0)
        if anim=='scared':   # knees together, shrink back and tremble
            j=.035*S(w*4); P['off']=V(j,-.05,-.13+.012*S(w*2)); P['lean']=-.2; P['head']=V(-.12,0,.25*S(w*2)); P['fL']=V(-.09,.02,0); P['fR']=V(.09,-.06,0)
        if anim=='flee':
            P['lean']=s.lean0+.36; P['off']=V(0,0,-.05+.14*abs(S(w)))
            for k,ph,x in(('fL',0,-1),('fR',pi,1)): q=w+ph; P[k]=V(x*s.hw,s.step*1.35*C(q),max(0,-.34*S(q)))
            P['head']=V(-.15,0,.4*S(w))
        if anim=='idle2':    # bored: a long yawn, then tapping a foot
            y=K(u,(0,0),(.15,1),(.45,1),(.6,0),(1,0)); P['head']=V(-.4*y,0,.3*K(u,(.6,0),(.75,1),(.9,-1),(1,0))); P['lean']=-.1*y
            if u>.6: P['fR']=V(s.hw*1.3,.06,.09*abs(S((u-.6)*pi*10)))
        return P
    def hands(s,anim,u,P):
        w=2*pi*u; sw=.2*C(w) if anim in('walk','flee') else 0
        L=V(-.42,.12-sw,.78+.02*S(w)); R=V(.42,.16+sw,.82+.02*S(w))
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.25,0,.35)*k; R=R+V(.25,0,.3)*k
        if anim=='scared': L=V(-.2,.42,1.28+.03*S(w*4)); R=V(.22,.40,1.18-.03*S(w*4))
        if anim=='flee': L=V(-.55,.05,1.55+.2*S(w)); R=V(.55,.05,1.55-.2*S(w))
        if anim=='idle2':
            y=K(u,(0,0),(.15,1),(.45,1),(.6,0),(1,0)); L=L*(1-y)+V(-.05,.48,1.45)*y
        L,R=s.arms_(anim,u,P,L,R); return dict(hL=L,hR=R,abs=True)
    def drape(s,sh,anim,u,L,w0,w1,rag=0.,y0=-.2,lift=0.):
        """cape from the shoulders; streams back when moving"""
        b={'walk':.45,'flee':.8,'attack':.32,'special':.5,'scared':.05,'death':.05}.get(anim,.12)+lift; w=2*pi*u; amp={'walk':.08,'flee':.12}.get(anim,.035)
        def f(i,j):
            x=(i-.5)*2; ln=L*(1-(rag if int(round(i*10))%2 else 0)*(j>.9)); wd=w0+(w1-w0)*j
            z=s.ch[2]-ln*j*math.sqrt(max(.2,1-(b*.8)**2))
            p=s.ch+s.Rt@V(x*wd,y0+.09*x*x*(1-j)-j*b*(.7+.4*j)+amp*j*S(w*(2 if anim in('walk','flee') else 1)-j*4+x*1.4),-.02); p[2]=max(.05,z+.4*max(0,.05-z)); return p
        sh.set(f); s.sc.put(sh,V(0,0,0))
    def fx(s,anim,u,P):
        w=2*pi*u
        for i,o in enumerate(s.sweat):
            q=(u*2+i*.5)%1; s.sc.put(o,s.Hd+V((-.55-.25*q) if i==0 else (.55+.25*q),.1,.3-.4*q),scale=1-q*.5,vis=anim in('scared','flee'))
        s.dust.set(s.sc,V(0,-.45,.08),(u*2)%1,rad=.55,up=.35,vis=anim=='flee')
        f=(u-.45)/.45; s.sc.put(s.wave,V(0,0,.02),scale=.4+2.0*max(f,0),vis=anim=='special' and 0<f<1)
        s.fx2(anim,u,P)
    def fx2(s,anim,u,P): pass

class King(Lord):
    hr=.40; sw=.33; torso=.60; hip=.66
    def kit_(s):
        k=s.skin
        robe,trim,plate,cap={'base':('vred','vgold','plat','vred'),'xmas':('xsnow','xice','plat','xsnow'),'seol':('vred','vgold','vred','vred2')}[k]
        s.cape=Sheet(12,10,cap,thick=.035)
        s.on('chest',cone(.30,.24,.50,plate,n=16),(0,0,-.44)); s.on('chest',torus(.245,.04,trim),(0,0,.05)); s.on('pelvis',belt('vgold',.22),(0,0,.08))
        s.on('pelvis',cone(.40,.22,.46,robe,n=14),(0,0,-.36)); s.on('pelvis',torus(.39,.035,trim),(0,0,-.34))
        collar='swhite' if k!='seol' else 'vgold'
        for i in range(9): a=pi*.15+pi*1.7*i/8; s.on('chest',ball(.11,collar),(.30*S(a),.26*C(a),.03))
        if k=='seol':   # dragon medallion on the chest and shoulders
            for p in((0,.30,-.16),(-.40,.02,.02),(.40,.02,.02)):
                s.on('chest',ball(.14,'vgold',sy=.35),p); s.on('chest',torus(.07,.02,'sgreen'),(p[0],p[1]+.055,p[2]),Rx(pi/2))
        for x in(-1,1):
            s.on('chest',ball(.19,plate,sz=.8),(x*.36,0,-.02)); s.on('chest',torus(.15,.03,trim),(x*.36,0,-.08))
        cr=G()
        if k=='seol':   # 면류관: flat board with hanging beads
            cr.add(cone(.26,.24,.16,'vblack',n=14),(0,0,0)); cr.add(box(.56,.86,.07,'vblack'),(0,0,.21)); cr.add(box(.58,.88,.025,'vgold'),(0,0,.255))
            for y in(.42,-.42):
                for x in(-.2,-.07,.07,.2):
                    for j,c in enumerate(('vred','syellow','sgreen','sblue')): cr.add(ball(.035,c,line=.012,n=8),(x,y,.12-.09*j))
        else:
            band='vgold' if k=='base' else 'xice'
            cr.add(obj(*lathe([(.30,0),(.33,.17)],20,False),band,thick=.04))
            for o,p,r in spikes(8,.32,.34 if k=='base' else .42,.1 if k=='base' else .085,band,.15): cr.add(o,p,r)
            for i in range(8): a=2*pi*i/8; cr.add(ball(.05,'vgold' if k=='base' else 'xsnow'),(.32*S(a),.32*C(a),.5 if k=='base' else .58))
            for i,c in enumerate(('vred','sblue','vred','sgreen')): a=i*pi/2; cr.add(ball(.065,c if k=='base' else 'xice'),(.34*S(a),.34*C(a),.08))
        s.crown=cr
        sw=G(); blade='plat' if k!='seol' else 'swhite'
        sw.add(prism([(-.16,.2),(.16,.2),(.13,1.45),(0,1.72),(-.13,1.45)],.07,blade)); sw.add(prism([(-.035,.26),(.035,.26),(.025,1.4),(-.025,1.4)],.09,'vgold' if k!='xmas' else 'xice',line=0))
        sw.add(box(.66,.12,.12,'vgold',(0,0,.14))); sw.add(ball(.09,'vred' if k!='xmas' else 'xice'),(0,.06,.14))
        for x in(-1,1): sw.add(ball(.085,'vgold'),(x*.35,0,.14))
        sw.add(capsule(.42,.05,.05,'vred2'),(0,0,-.34)); sw.add(ball(.09,'vgold'),(0,0,-.38)); s.blade=sw
        s.flag=G(); s.flag.add(capsule(1.9,.045,.045,'wood'),(0,0,0)); s.flag.add(ball(.11,'vgold'),(0,0,1.98)); s.flag.add(prism([(0,1.9),(.85,1.82),(.6,1.55),(.85,1.3),(0,1.25)],.04,'vred' if k!='xmas' else 'xice')); s.flag.add(prism([((.17 if i%2==0 else .07)*S(pi*i/5)+.32,(.17 if i%2==0 else .07)*C(pi*i/5)+1.57) for i in range(10)],.07,'vgold'))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.46,.26,.82); d=V(.45,-.05,1.0)
        if anim=='walk': g=V(.48,.2+.08*S(w),.84); d=V(.3,-.35,1)
        if anim=='attack':
            a=float(kf(u,(0,.4),(.34,2.3),(.42,2.35),(.62,-1.45),(.82,-1.5),(1,.4))); el=float(kf(u,(0,.6),(.34,.45),(.6,-.05),(1,.6)))
            d=V(S(a)*C(el),C(a)*C(el),S(el)); g=V(.3*S(a)+.05,.36+.14*C(a),float(kf(u,(0,.9),(.35,1.15),(.62,.8),(1,.9))))
            P['twist']=float(kf(u,(0,0),(.36,-.6),(.62,.65),(1,0))); P['lean']=float(kf(u,(0,.05),(.36,-.08),(.62,.36),(1,.05))); s.ang=a
        if anim=='special':   # 왕의 깃발
            k=K(u,(0,0),(.35,1),(.8,1),(1,0)); R2=V(.3,.35,1.75); g=g*(1-k)+R2*k; d=d*(1-k)+V(0,0,1)*k; L=L*(1-k)+V(-.55,.3,.75)*k; P['head']=V(.22*k,0,0); P['lean']=-.1*k
        if anim in('scared','flee'): g=R; d=V(.7,-.5,.2); R=g
        if s.stage is not None:
            k=s.stage; g=g*(1-k)+V(.74,.3,1.08+.04*S(w))*k; d=d*(1-k)+V(.42,-.05,1)*k; L=L*(1-k)+V(-.62,.3,.8)*k
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.3,0,.1)*k; d=d*(1-k)+V(1,-.3,.05)*k
        if anim=='idle2' and u<.6: d=V(.15,.25,-1); g=V(.46,.34,1.05)
        s.g,s.d=g,d/np.linalg.norm(d); return (g-s.d*.22 if anim in('attack',) else L),(g if anim not in('scared','flee') else R)
    def dress(s,anim,u,P): s.drape(s.cape,anim,u,1.45,.34,.72,y0=-.24)
    def weapons(s,anim,u,P):
        fall=K(u,(.35,0),(.7,1)) if anim=='death' else 0
        cp=s.Hd+s.Rh@V(0,0,s.hr*.74)
        if fall>0: cp=cp*(1-fall)+V(.75,.1,.02)*fall
        s.crown.put(s.sc,cp,s.Rh@Ry(fall*1.9) if fall>0 else s.Rh)
        drop=anim in('scared','flee')
        s.blade.put(s.sc,s.hp[1] if not drop else s.hp[1],frame(s.d,V(0,1,.02)),vis=True)
        k=K(u,(0,0),(.25,1),(.82,1),(1,0)) if anim=='special' else 0
        if s.stage is not None: k=1. if s.stage>.45 else 0.
        s.flag.put(s.sc,V(-.72,.15,-1.9+1.9*min(1,k)),I3,vis=k>.05)
    def fx2(s,anim,u,P):
        on=anim=='attack' and .5<u<.82; a=getattr(s,'ang',0); s.arc.set(s.sc,V(0,.36,.9),np.eye(3),1.15,2.15,min(2.2,a+2.5*(1 if u<.62 else .8 if u<.72 else .45)),a,on)

class DemonKing(Lord):
    head='demon'; limb='vblack'; hr=.40; sw=.36; torso=.62; hip=.68; lr=.085; ar=.08
    def mkeyes(s): return [prism([(-.1,.055),(.1,-.015),(.065,-.06),(-.07,-.05)],.05,'fire2',line=0,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)):
            a=x*.5; s.sc.put(e,Hd+Rh@(V(S(a),C(a),-.02)*s.hr),Rh@Rz(-a)@np.diag([-x*1.,1,1 if not closed else .25]))
    def kit_(s):
        k=s.skin
        armor,edge,wingc,bone,fire={'base':('vblack','vpurple','vred2','horn','vpurple'),'xmas':('sblue','xsnow','xice','xsnow','xice'),'seol':('sblue','syellow','vred','horn','vred')}[k]
        s.on('chest',cone(.30,.25,.52,armor,n=6,smooth=False),(0,0,-.46)); s.on('pelvis',belt(edge,.23),(0,0,.08)); s.on('pelvis',cone(.38,.22,.42,armor,n=8,smooth=False),(0,0,-.32))
        s.on('chest',prism([(-.12,.02),(0,.17),(.12,.02),(0,-.13)],.07,edge),(0,.27,-.18))
        for x in(-1,1):
            s.on('chest',ball(.21,armor,sz=.8,n=8,smooth=False),(x*.40,0,-.02))
            for j,(dx,tilt) in enumerate(((.02,.35),(.13,.75),(.2,1.15))): s.on('chest',cone(.07,0,.36-.05*j,bone,n=6,smooth=False),(x*(.40+dx*.5),0,.08-j*.05),Ry(x*tilt))
        if k=='seol':   # 오방색 갑주: five colour tassets
            for i,c in enumerate(('sblue','vred','syellow','swhite','vblack')):
                a=-1.1+i*.55; s.on('pelvis',box(.17,.05,.42,c),(.36*S(a),.34*C(a),-.2),Rz(-a)@Rx(.22))
        hn=G()
        for x in(-1,1):
            R=Ry(x*.75)@(I3 if x>0 else Rz(pi)); hn.add(horn(.82,.14,1.5,bone),(x*.27,0,.24),R)
            if k=='xmas':
                for t,dz in((.35,.0),(.5,.0)): hn.add(cone(.05,0,.2,'xice',n=5,smooth=False),(x*(.42+t*.3),.06,.42+t*.4),Ry(x*pi))
        for i,x in enumerate((-.14,0,.14)): hn.add(cone(.055,0,.2+.08*(i==1),edge,n=5,smooth=False),(x,.24,.3),Rx(-.3))
        s.horns_=hn
        if k=='seol':   # 도깨비 탈
            m=G(); m.add(ball(.38,'vred',sy=.45,sz=.95),(0,.24,-.02))
            for x in(-1,1):
                m.add(ball(.11,'swhite',sy=.5),(x*.15,.42,.06)); m.add(ball(.05,'vblack',sy=.5),(x*.14,.47,.05)); m.add(prism([(-.11,0),(.11,.07),(.1,-.02)] if x>0 else [(-.11,.07),(.11,0),(-.1,-.02)],.05,'syellow'),(x*.16,.45,.18))
                m.add(cone(.04,0,.14,'swhite',n=6),(x*.13,.42,-.16),Rx(pi))
            m.add(ball(.07,'syellow'),(0,.45,-.03)); m.add(box(.3,.05,.08,'vblack'),(0,.40,-.15)); s.mask=m
        s.wing=[Sheet(10,5,wingc,thick=.035,line=.03) for _ in 'LR']; s.bone=[Tube(11,lambda t:.085*(1-.6*t),armor) for _ in 'LR']
        sc=G(); sc.add(capsule(1.95,.052,.052,'vblack'),(0,0,-.9))
        for z in(-.2,.15,.6): sc.add(torus(.062,.022,edge),(0,0,z))
        bl=[(0,1.12),(.34,1.34),(.8,1.30),(1.18,.96),(1.34,.52),(1.02,.86),(.66,1.02),(.3,1.02),(0,.9)]
        sc.add(prism([(x,z) for x,z in bl],.06,'plat' if k=='base' else 'xice' if k=='xmas' else 'swhite')); sc.add(ball(.13,edge),(0,0,1.03)); sc.add(cone(.07,0,.3,bone,n=6),(0,0,1.1))
        s.scythe=sc
        mid,core={'base':('vviolet','vhot'),'seol':('vorange','syellow'),'xmas':('xsnow','swhite')}[k]
        s.fl=[]; s.aura=[]   # no fire: flat flame shapes read as crude
        s.skulls=[]
        for _ in range(4):
            g=G(); g.add(ball(.19,'bone',sy=.8),(0,0,.04)); g.add(box(.2,.13,.11,'bone'),(0,0,-.17))
            for x in(-.075,.075): g.add(ball(.052,'vblack',sz=1.15,sy=.4,line=0,flat=True),(x,-.17,.04)); g.add(ball(.02,fire,sy=.4,line=0,flat=True),(x,-.2,.04))
            g.add(prism([(-.022,0),(.022,0),(0,.045)],.03,'vblack',line=0,flat=True),(0,-.18,-.08))
            for x in(-.045,0,.045): g.add(box(.012,.02,.07,'vblack',line=0),(x,-.075,-.18))
            s.skulls.append(g)
    def dress(s,anim,u,P):
        w=2*pi*u; open_={'idle':.45,'walk':.55,'attack':.8,'special':1.0,'flee':.75,'scared':.1,'death':.0,'idle2':.3}[anim]
        beat={'walk':.14,'flee':.3,'special':.12}.get(anim,.06)*S(w*(2 if anim in('flee',) else 1))
        if anim=='death': open_=float(K(u,(0,.45),(.6,0)))
        if s.stage is not None: open_=.35+.65*s.stage; beat=.09*S(w)
        for i,x in enumerate((-1,1)):
            root=s.ch+s.Rt@V(x*.16,-.3,0)
            def edge(t):
                a=(.5+beat+.3*open_)*(1-.4*t); return root+s.Rt@V(x*(.1+1.35*t*(.45+.55*open_)),-.25*t,(.85*S(pi*min(1,t*1.15))*(.4+.6*open_)+.15*t)*(1+beat))
            def f(a,b,edge=edge):
                drop=(1-abs(S(a*pi*3.0))*.5*b)*(1 if int(a*10)%3 else .8); p=edge(a)+V(0,-.06*b,-(.95*(1-a*.6))*b*drop); p[2]=max(.05,p[2]); return p
            s.wing[i].set(f); s.sc.put(s.wing[i],V(0,0,0)); s.bone[i].set([edge(t) for t in np.linspace(0,1,11)]); s.sc.put(s.bone[i],V(0,0,0))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.48,.24,1.0); d=V(.14,-.06,1.0); n=V(1,-.1,0)
        if anim=='walk': g=V(.50,.18+.08*S(w),1.0); d=V(.1,-.25,1)
        if anim=='attack':
            a=float(kf(u,(0,.6),(.34,2.5),(.42,2.6),(.62,-1.6),(.82,-1.7),(1,.6)))
            d=V(S(a)*.95,C(a)*.95,float(kf(u,(0,.8),(.35,.55),(.62,.05),(1,.8)))); g=V(.26*S(a)+.05,.34+.14*C(a),float(kf(u,(0,1.0),(.62,.9),(1,1.0)))); n=V(0,0,1)
            P['twist']=float(kf(u,(0,0),(.36,-.7),(.62,.75),(1,0))); P['lean']=float(kf(u,(0,.05),(.36,-.05),(.62,.4),(1,.05))); s.ang=a
        if anim=='special':   # 망자의 부름
            k=K(u,(0,0),(.35,1),(.8,1),(1,0)); g=g*(1-k)+V(.1,.4,1.7)*k; d=d*(1-k)+V(0,0,1)*k; L=L*(1-k)+V(-.6,.4,1.55)*k; P['lean']=-.14*k; P['head']=V(.25*k,0,0)
        if anim in('scared','flee'): g=R; d=V(.6,-.6,.35)
        if s.stage is not None:
            k=s.stage; g=g*(1-k)+V(.98,.2,1.12+.04*S(w))*k; d=d*(1-k)+V(.42,-.1,1)*k; L=L*(1-k)+V(-.72,.3,1.45+.06*S(w))*k
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.3,0,-.3)*k; d=d*(1-k)+V(1,-.3,.05)*k
        s.g,s.d,s.n=g,d/np.linalg.norm(d),n
        return (g-s.d*.45 if anim=='attack' else L),g
    def weapons(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        s.horns_.put(sc,s.Hd,s.Rh)
        if s.skin=='seol': s.mask.put(sc,s.Hd,s.Rh,vis=not(anim=='death' and u>.6))
        x=np.cross(s.n,s.d); x/=np.linalg.norm(x)+1e-9
        if x[0]<0 and anim!='attack': x=-x
        R=np.column_stack([x,np.cross(s.d,x),s.d]); s.scythe.put(sc,s.hp[1],R)
        lit=not(anim=='death' and u>.45)
        for i,t in enumerate(s.fl):
            q=i/4; p=s.hp[1]+R@V(.18+1.08*q,0,1.34-.62*q*q)
            t.put(sc,p+V(0,-.06,0),u*2+i*.29,scale=1-.3*q,vis=lit and anim not in('scared','flee'))
    def fx2(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        on=anim=='attack' and .5<u<.82; a=getattr(s,'ang',0); s.arc.set(sc,V(0,.34,.95),np.eye(3),1.2,2.25,min(2.4,a+2.6*(1 if u<.62 else .8 if u<.72 else .45)),a,on)
        k=K(u,(0,0),(.3,1),(.8,1),(1,0)) if anim=='special' else 0
        if s.stage is not None: k=.72*s.stage
        for i,t in enumerate(s.aura):
            q=2*pi*i/8+.3
            t.put(sc,V(1.02*C(q),1.02*S(q),.04),u*2+i*.37,scale=max(.05,k*(.8+.2*S(i*2.4+w*2))),vis=k>.2)
        for i,g in enumerate(s.skulls):
            q=w*.5+i*2*pi/4+.4; p=V(1.3*C(q),1.3*S(q),.5+1.2*k+.1*S(q*3))
            g.put(sc,p,sc.G.T,vis=k>.3)

class SkyGod(Lord):
    head='ivory'; limb='ivory'; hr=.39; sw=.30; torso=.58; hip=.72; shadow=.5
    def kit_(s):
        k=s.skin
        robe,trim,glowc={'base':('swhite','vgold','glow'),'xmas':('xsnow','xice','xsnow'),'seol':('spink','sblue','smoon')}[k]
        s.on('chest',cone(.27,.19,.44,robe,n=16),(0,0,-.38)); s.on('pelvis',cone(.58,.20,.95,robe,n=20),(0,0,-.82)); s.on('pelvis',torus(.56,.045,trim),(0,0,-.78)); s.on('pelvis',belt(trim,.21),(0,0,.08))
        for i,x in enumerate((-.1,.1)): s.on('pelvis',box(.07,.03,.72,trim),(x,.36,-.38),Rx(.36))
        s.on('chest',ball(.09,'xice' if k!='seol' else 'vred'),(0,.24,-.1)); s.on('chest',torus(.2,.035,trim),(0,0,.04))
        if k=='seol':   # 선녀: coloured sleeves and flowing ribbons
            for i,c in enumerate(('vred','syellow','sgreen')): s.on('pelvis',torus(.50-.09*i,.03,c),(0,0,-.62+.2*i))
        h=G()
        if k=='base':
            h.add(torus(.66,.07,'vgold'),(0,0,0),Rx(pi/2)); h.add(torus(.53,.028,'glow'),(0,0,0),Rx(pi/2))
            for i in range(12): a=2*pi*i/12; h.add(prism([(-.045,0),(.045,0),(0,.3 if i%2==0 else .18)],.04,'vgold'),(.72*S(a),0,.72*C(a)),Ry(a))
        elif k=='xmas':
            h.add(torus(.66,.06,'xgreen'),(0,0,0),Rx(pi/2))
            for i in range(10): a=2*pi*i/10; h.add(angelic.star4(.19 if i%2==0 else .13,'vgold' if i%2==0 else 'xice'),(.7*S(a),.03,.7*C(a)),Ry(a))
        else:   # 보름달
            h.add(ball(.70,'smoon',sy=.12),(0,0,0)); h.add(torus(.73,.045,'vgold'),(0,0,0),Rx(pi/2))
            for x,z,r in((-.25,.3,.12),(.3,.05,.09),(.05,-.35,.14)): h.add(ball(r,'syellow',sy=.3,line=0),(x,.08,z))
        s.halo=h
        s.wg=[]
        for x in(-1,1):
            for j,(z,L,lift) in enumerate(((.18,1.35,.55),(-.02,1.15,.0),(-.24,.9,-.55))):
                if k=='seol': continue
                g=G()
                if k=='base':
                    for i in range(6): a=.5-i*.2+lift; g.add(angelic.feather(L*(1-.08*i),L*.13),(0,-.02*i,0),(Rz(pi)@Ry(-a) if x<0 else Ry(-a)))
                else:   # snow crystal: a spine with side needles
                    d=V(x*C(lift),0,S(lift)); n=V(-x*S(lift),0,C(lift))
                    g.add(capsule(L,.045,.012,'xice'),(0,0,0),frame(d))
                    for t in(.3,.55,.8):
                        for e in(-1,1): g.add(capsule(L*.28*(1.1-t),.03,.01,'xsnow'),d*L*t,frame(d*.6+n*e))
                s.wg.append((g,x,z,j))
        s.rib=[Tube(16,lambda t:.075*(1-.5*t),c) for c in(('vred','sblue') if k=='seol' else ())]
        s.tiara=G()
        for o,p,r in spikes(5,.26,.22,.07,trim,.0): s.tiara.add(o,p,r)
        s.tiara.add(torus(.27,.035,trim),(0,0,0))
        s.orb=[ball(.14,glowc,flat=True,line=.025) for _ in range(3)]
        s.glint=[angelic.star4(.12,trim if k!='xmas' else 'xice') for _ in range(3)]; s.big=ball(.34,glowc,flat=True,line=.03); s.beam=Tube(2,.14,glowc,line=.02,flat=True)
        core={'base':'swhite','xmas':'xsnow','seol':'swhite'}[k]; edge={'base':'vgold','xmas':'xice','seol':'spink'}[k]
        s.rays=[]
        for i in range(12):
            L=1.0 if i%2==0 else .62; wd=.13 if i%2==0 else .09
            s.rays.append((prism([(0,0),(wd,.3*L),(0,L),(-wd,.3*L)],.05,edge,line=.026,flat=True),prism([(0,.07*L),(wd*.45,.3*L),(0,.78*L),(-wd*.45,.3*L)],.07,core,line=0,flat=True))); s.motes=Burst(14,.085,glowc,True)
    def pose(s,anim,u):
        P=super().pose(anim,u); w=2*pi*u
        if anim in('idle','walk','attack','special','idle2'):
            P['lift']=.16+.05*S(w)+(.3*K(u,(0,0),(.4,1),(.75,1),(1,0)) if anim=='special' else 0)
            if anim=='walk': P['fL']=V(-s.hw,-.05,0); P['fR']=V(s.hw,-.12,0); P['off']=V(0,0,0); P['lean']=.16; P['twist']=0; P['roll']=0
        return P
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; R=V(.55,.34,1.12+.03*S(w)); L=V(-.5,.14,.86); P['pole']=(V(-1,-.3,-.6),V(1,-.3,-.6))
        if anim in('scared','flee'):
            return (V(-.2,.42,1.34),V(.22,.4,1.24)) if anim=='scared' else (V(-.62,.05,1.55+.2*S(w)),V(.62,.05,1.55-.2*S(w)))
        if anim=='attack': k=K(u,(0,0),(.35,1),(.5,0),(1,0)); f=K(u,(0,0),(.35,0),(.52,1),(.8,1),(1,0)); R=R*(1-k-f)+V(.45,-.15,1.55)*k+V(.2,.72,1.2)*f; P['lean']=.2*f-.1*k
        if s.stage is not None:
            k=s.stage; return L*(1-k)+V(-.7,.25,1.35+.06*S(w))*k,R*(1-k)+V(.66,.22,1.85+.06*S(w))*k
        if anim=='special': k=K(u,(0,0),(.35,1),(.8,1),(1,0)); R=R*(1-k)+V(.62,.2,1.9)*k; L=L*(1-k)+V(-.62,.2,1.9)*k; P['head']=V(.25*k,0,0)
        if anim=='death': k=K(u,(0,0),(.5,1)); R=R+V(.2,0,.3)*k; L=L+V(-.2,0,.3)*k
        if anim=='idle2':
            y=K(u,(0,0),(.15,1),(.45,1),(.6,0),(1,0)); L=L*(1-y)+V(-.05,.48,1.5)*y
        return L,R
    def dress(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        beat={'idle':.10,'walk':.2,'attack':.18,'special':.3,'flee':.35,'scared':.04,'death':0,'idle2':.07}[anim]*S(w*(2 if anim=='flee' else 1))
        droop=K(u,(0,0),(.6,.8)) if anim=='death' else (.45 if anim=='scared' else 0)
        for g,x,z,j in s.wg: g.put(sc,s.ch+s.Rt@V(x*.16,-.3,z),s.Rt@Rz(x*(beat-.05*j))@Ry(x*droop))
        for i,t in enumerate(s.rib):
            x=-1 if i==0 else 1; tr={'walk':.5,'flee':.8}.get(anim,0)
            pts=[]
            for q in np.linspace(0,1,16):
                a=pi*q; p=s.ch+s.Rt@V(x*(.2+1.0*S(a*.9)+.15*q),-.3-.2*q-tr*q*q,.35+.6*S(a*1.3)-1.25*q*q)+V(.09*x*S(w+q*7),0,.1*S(w*2+q*9+i)); p[2]=max(.08,p[2]); pts.append(p)
            t.set(pts); sc.put(t,V(0,0,0))
    def weapons(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        gone=anim=='death' and u>.55
        s.halo.put(sc,s.Hd+s.Rh@V(0,-.42,.12-(.5*K(u,(.35,0),(.75,1)) if anim=='death' else 0)),I3 if anim!='death' else s.Rh,vis=not gone)
        s.tiara.put(sc,s.Hd+s.Rh@V(0,0,s.hr*.8),s.Rh,vis=not gone)
        hand=s.hp[1]+V(0,0,.3)
        for i,o in enumerate(s.orb):
            a=w*(3 if anim=='special' else 1)+i*2*pi/3; r=.3+(.45*K(u,(0,0),(.4,1),(.9,1),(1,0)) if anim=='special' else 0)
            p=hand+V(r*C(a),r*S(a),.12*S(a*2)) if anim not in('scared','flee') else s.Hd+V(.6*C(a*3),.6*S(a*3),.5)
            sc.put(o,p,scale=.8+.2*S(w*2+i),vis=not gone)
            sc.put(s.glint[i],p+sc.G.T@V(0,-.2,.12),sc.G.T@Ry(w+i),scale=.8+.25*S(w*3+i*2),vis=not gone)
        charge=K(u,(0,0),(.42,1),(.5,.8),(.56,0)) if anim=='attack' else 0
        sc.put(s.big,hand,scale=max(.05,charge),vis=charge>.08)
    def fx2(s,anim,u,P):
        sc=s.sc; hand=s.hp[1]+V(0,0,.25)
        sc.put(s.arc.sh,V(0,0,0),vis=False)
        on=anim=='attack' and .5<u<.8
        if on: h=(u-.5)*7; s.beam.set([hand+V(0,max(0,h-.9),0),hand+V(0,min(h+.3,2.0),-.2*min(h,1.5))])
        sc.put(s.beam,V(0,0,0),vis=on)
        k=K(u,(0,0),(.3,1),(.85,1),(1,0)) if anim=='special' else 0
        if s.stage is not None: k=s.stage
        top=s.ch+s.Rt@V(0,-.55,.55)
        for i,(edge,core) in enumerate(s.rays):
            a=2*pi*i/12+u*pi/3; R_=sc.G.T@Ry(a); p=top+R_@V(0,0,.82)
            for o,dy in((edge,0),(core,-.01)): sc.put(o,p+sc.G.T@V(0,dy,0),R_,scale=max(.05,k*(.95+.08*S(u*25+i))),vis=k>.2)
        s.motes.set(sc,V(0,0,1.0),(u-.45)*1.8,rad=1.0,up=1.4,vis=anim=='death')

LORDS=dict(King=King,DemonKing=DemonKing,SkyGod=SkyGod)
def make(n,skin):
    c=LORDS[n]; c.skin=skin; kit.STYLE='color'; kit.LINE=.035*c.lw/3.8
    sc=kit.Scene(c.size,c.ortho,c.cz); return sc,c(sc)
def phase(a,f): return f/ANIMS[a] if a in LOOP else f/(ANIMS[a]-1)
def test(skin):
    rows=[]
    for n in LORDS:
        sc,un=make(n,skin); row=[]
        for d,a,f in(('SE','idle',1),('NE','idle',1),('SE','walk',2),('SE','attack',3),('SE','attack',6),('SE','special',6),('SE','scared',1),('SE','flee',2),('SE','idle2',3),('SE','death',9)):
            un.apply(a,phase(a,f),units.YAW[d]); sc.shot('/tmp/lord.png'); row.append(Image.open('/tmp/lord.png').convert('RGBA').resize((300,300),Image.LANCZOS))
        rows.append(row)
    W=Image.new('RGBA',(5*300,6*300),'#c9d3b0')
    for y,r in enumerate(rows):
        for x,i in enumerate(r): W.alpha_composite(i,((x%5)*300,(y*2+x//5)*300))
    W.convert('RGB').save(f'/mnt/project-files/art-samples/ui/lords-{skin}.png')
OUT=.625
def bake(n,skin):
    sc,un=make(n,skin); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
    out=ROOT+{'base':'','xmas':'/Xmas','seol':'/Seol'}[skin]; os.makedirs(out,exist_ok=True); z=int(round(sc.sc.render.resolution_x*OUT)); clip={}
    for a,m in ANIMS.items():
        if os.path.exists(f'{out}/{n}_{a}.png') and os.path.getmtime(f'{out}/{n}_{a}.png')>os.path.getmtime('/home/user/art/stamp'): continue
        s=Image.new('RGBA',(z*m,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(m):
                p=f'/tmp/lord_{n}_{skin}.png'; un.apply(a,phase(a,f),units.YAW[d]); sc.shot(p); i=Image.open(p).convert('RGBA')
                b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{out}/{n}_{a}.png')
    print('DONE',n,skin,clip,flush=True)
if __name__=='__main__':
    if sys.argv[1]=='test': test(sys.argv[2] if len(sys.argv)>2 else 'base')
    else: bake(sys.argv[2],sys.argv[3])
