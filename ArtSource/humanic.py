from common import *
class Worker(H):
    def gearup(s):
        h=G(); h.add(obj(*lathe([(.46,.06),(.44,.10),(.38,.20),(.27,.36),(.02,.44)],18),'gold')); h.add(box(.10,.09,.12,'glow'),(0,.40,.17)); s.on('head',h)
        s.on('pelvis',belt(),(0,0,.1)); s.on('pelvis',cone(.22,.15,.2,'cloth2',n=10),(0,0,-.1)); s.on('chest',cone(.20,.14,.2,'cloth',n=12),(0,0,-.18))
        b=G(); b.add(box(.34,.2,.34,'leather')); b.add(box(.36,.22,.07,'wood'),(0,0,.1)); s.on('chest',b,(0,-.26,-.22))
        s.tool=G(); s.tool.add(capsule(.95,.035,.035,'wood'),(0,0,-.2)); s.tool.add(box(.12,.12,.16,'steel2',(0,0,.0)),(0,0,.74))
        s.tool.add(horn(.36,.08,1.1,'steel'),(0,.04,.74),frame(V(0,1,0),V(0,0,1))@Rz(-pi/2)); s.tool.add(horn(.28,.07,.3,'steel'),(0,-.04,.74),frame(V(0,-1,0)))
        s.sweat=[ball(.06,'cloth',sz=1.5,line=.015) for _ in 'ab']; s.chip=Burst(8,.07,'stone'); s.ham=G(); s.ham.add(capsule(.6,.035,.035,'wood'),(0,0,-.12)); s.ham.add(box(.34,.18,.18,'iron'),(0,0,.5))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.20,.28,.78); d=V(.25,-.1,1)
        if anim=='idle': g=g+V(0,0,.02*S(w)); L=g+V(-.14,.02,-.14)
        if anim=='walk': g=V(.30,.06+.06*S(w),.80); d=V(.15,-.8,.7)
        if anim in('attack','special'):
            v=u if anim=='attack' else (u*2)%1
            a=K(v,(0,.2),(.45,-.9),(.55,-1.0),(.75,1.85),(.88,1.8),(1,.2)); d=V(0,S(a),C(a)); g=V(.14,.30+.14*S(max(a,0)),K(v,(0,.85),(.5,1.45),(.75,.62),(1,.85)))
            s.stance(P,1); P['lean']=K(v,(0,.1),(.5,-.15),(.75,.55),(1,.1)); L=g-d*.12+V(-.1,0,0)
            if anim=='special': P['fL']=V(-.2,.12,0)
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.35,0,.2)*k; d=V(1,-.3,.4)*k+d*(1-k)
        s.g,s.d=g,d/np.linalg.norm(d); return L,g
    def weapons(s,anim,u,P):
        sc=s.sc; R=frame(s.d,V(0,1,0.01)) if abs(s.d[1])<.95 else frame(s.d)
        s.tool.put(sc,s.hp[1],R,vis=anim!='special'); s.ham.put(sc,s.hp[1],R,vis=anim=='special')
        for i,o in enumerate(s.sweat):
            q=(u+i*.5)%1; sc.put(o,s.Hd+V((-.5-.2*q)*(1 if i==0 else -1),.1,.25-.35*q),scale=1-q*.5,vis=anim in('walk','attack','special'))
    def fx(s,anim,u,P):
        v=u if anim=='attack' else (u*2)%1; s.chip.set(s.sc,V(0,1.05,.08),(v-.75)*4,rad=.7,up=.7,vis=anim in('attack','special'))
class BaseArcher(Archer):
    """garrison archer: same bowman standing behind a battlement"""
    ortho=4.4; cz=1.2
    def extra(s):
        super().extra(); s.wall=G(); s.wall.add(box(1.5,1.15,.34,'stone',(0,0,.17))); s.wall.add(box(1.62,1.27,.09,'stone2',(0,0,.36)))
        for x in(-.6,0,.6):
            for y in(-.5,.5): s.wall.add(box(.28,.16,.26,'stone',(0,0,.52)),(x,y,0))
        for y in(-.0,):
            for x in(-.6,.6): s.wall.add(box(.16,.28,.26,'stone',(0,0,.52)),(x,y,0))
        for i in range(8): s.wall.add(box(.2,.012,.03,'stone2',line=0,flat=True),(-.5+.14*i,-.58,.08+.09*(i%3)))
    def pose(s,anim,u):
        P=super().pose(anim,u); P['lift']=.36 if anim!='death' else .36*(1-K(u,(0,0),(.5,1)))
        if anim=='special': P['lift']=.36; P['off']=V(0,0,-.3*K(u,(0,0),(.3,1),(.7,1),(1,0))); P['fL']=V(-.16,0,0); P['fR']=V(.16,0,0); P['lean']=.25
        return P
    def fx(s,anim,u,P):
        super().fx('idle' if anim=='special' else anim,u,P); s.wall.put(s.sc,V(0,0,0),vis=True)
class Shielder(H):
    ortho=4.2
    def gearup(s):
        h=G(); h.add(obj(*lathe([(.43,-.02),(.44,.12),(.36,.30),(.18,.42),(.02,.45)],20),'steel')); h.add(torus(.43,.035,'cloth'),(0,0,.02)); h.add(prism([(-.04,0),(.04,0),(.02,.22),(-.02,.22)],.3,'cloth'),(0,-.05,.40)); s.on('head',h)
        s.on('chest',cone(.22,.19,.34,'steel2',n=14),(0,0,-.3)); s.on('pelvis',belt(),(0,0,.08)); s.on('pelvis',cone(.25,.17,.26,'cloth',n=10),(0,0,-.14))
        for x in(-1,1): s.on('chest',ball(.15,'steel',sz=.75),(x*.27,0,-.03))
        def shield(c,c2,sc=1.):
            g=G(); o=[(-.40,.52),(.40,.52),(.40,-.20),(0,-.60),(-.40,-.20)]; g.add(prism([(x*sc,z*sc) for x,z in o],.10,c)); g.add(prism([(x*.78*sc,z*.78*sc) for x,z in o],.14,c2,line=0)); g.add(ball(.13*sc,'gold',sy=.6),(0,.08,0)); g.add(prism([(-.05,-.38),(.05,-.38),(.05,.36),(-.05,.36)],.15,'white',line=0)); return g
        s.sh_=shield('steel','cloth'); s.wall=shield('gold','cloth2',1.2)
        s.sword=G(); s.sword.add(prism([(-.06,.1),(.06,.1),(.05,.6),(0,.74),(-.05,.6)],.035,'steel')); s.sword.add(box(.24,.06,.06,'gold',(0,0,.09))); s.sword.add(capsule(.17,.03,.03,'leather'),(0,0,-.1))
        s.r=ring('glow',.85,.16,.03); s.spark=Burst(8,.06,'fire2',flat=True)
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; sh=V(-.20,.46,.80); g=V(.40,.12,.74); d=V(.25,.35,1); s.f=V(.12,1,0); s.big=False
        if anim=='idle': sh=sh+V(0,0,.015*S(w))
        if anim=='walk': sh=V(-.24,.42,.82+.03*S(2*w)); g=g+V(0,.12*C(w),0)
        if anim=='attack':
            s.stance(P,K(u,(0,0),(.3,.3),(.55,1),(.85,1),(1,0))); g=kf(u,(0,(.40,.12,.74)),(.35,(.48,-.25,1.25)),(.55,(.15,.82,.85)),(.75,(.15,.8,.85)),(1,(.40,.12,.74))); d=kf(u,(0,(.25,.35,1)),(.35,(.1,.1,1)),(.55,(-.1,1,.0)),(.75,(-.1,1,0)),(1,(.25,.35,1))); sh=sh+V(-.15,-.08,0)*K(u,(0,0),(.55,1),(1,0))
            P['twist']=K(u,(0,0),(.35,-.5),(.55,.45),(1,0))
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.85,1),(1,0)); sh=sh*(1-k)+V(0,.55,.64)*k; s.f=V(0,1,0); s.big=k>.5; P['off']=V(0,0,-.18*k); P['fL']=V(-.3,.12*k,0); P['fR']=V(.3,-.2*k,0); P['lean']=.05+.25*k; g=g+V(.1,-.25,-.1)*k; s.k=k
        if anim=='death': k=K(u,(0,0),(.5,1)); sh=sh+V(-.55,-.1,.1)*k; s.f=V(-.3*k,1,.5*k); d=d+V(1,0,-.6)*k
        s.g,s.d=g,d/np.linalg.norm(d); s.shp=sh; return sh+V(0,-.1,0),g
    def weapons(s,anim,u,P):
        sc=s.sc; R=frame(V(0,0,1),s.f); c=s.hp[0]+s.f/np.linalg.norm(s.f)*.12
        s.sh_.put(sc,c,R,vis=not s.big); s.wall.put(sc,c,R,vis=s.big); s.sword.put(sc,s.hp[1],frame(s.d,V(0,1,.02)))
    def fx(s,anim,u,P):
        on=anim=='special' and .3<u<.9; s.sc.put(s.r,V(0,0,0),scale=.7+.35*((u*2.5)%1),vis=on); s.spark.set(s.sc,V(0,.75,.8),(u-.3)*2.2,rad=.8,up=.4,vis=anim=='special')
class Spearman(H):
    ortho=5.0; cz=1.15; size=320; lw=4.2
    def gearup(s):
        h=G(); h.add(obj(*lathe([(.56,.06),(.42,.14),(.30,.30),(.12,.40),(.02,.42)],20),'steel2')); h.add(torus(.44,.03,'cloth'),(0,0,.14)); s.on('head',h)
        s.on('chest',cone(.19,.14,.26,'cloth',n=12),(0,0,-.22)); s.on('pelvis',belt(),(0,0,.08)); s.on('pelvis',cone(.25,.15,.3,'cloth',n=10),(0,0,-.18)); s.on('chest',ball(.15,'steel',sz=.75),(.27,0,-.03))
        s.sp=G(); s.sp.add(capsule(2.05,.03,.03,'wood'),(0,0,-.85)); s.sp.add(prism([(-.10,0),(0,.42),(.10,0),(0,-.12)],.05,'steel'),(0,0,1.28)); s.sp.add(torus(.045,.025,'gold'),(0,0,1.12)); s.sp.add(prism([(0,0),(.28,-.06),(.20,-.14),(.26,-.24),(0,-.20)],.03,'cloth'),(.02,0,1.10))
        s.wave=[Arc('glow',.95),Arc('cloth',.7)]; s.lines=[cone(.035,0,.9,'glow',n=6,line=0,flat=True,alpha=.8) for _ in range(3)]
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.34,.14,.82); d=V(.05,.22,1); lg=None
        if anim=='idle': g=g+V(0,0,.02*S(w))
        if anim=='walk': g=V(.32,.10+.06*S(w),.92); d=V(.05,.75,.75)
        if anim=='attack':
            k=K(u,(0,0),(.3,1),(.85,1),(1,0)); t=K(u,(0,0),(.35,-.35),(.52,.55),(.7,.5),(1,0)); g=g*(1-k)+V(.20,.18+t,.84)*k; d=d*(1-k)+V(-.04,1,.02)*k
            s.stance(P,K(u,(0,0),(.35,0),(.52,1),(.75,1),(1,0))); P['twist']=K(u,(0,0),(.35,-.55),(.52,.35),(1,0)); P['lean']=K(u,(0,.05),(.35,-.05),(.52,.35),(1,.05)); lg=k
        if anim=='special':
            a=K(u,(0,0),(.3,-1.9),(.42,-2.0),(.62,1.5),(.82,1.5),(1,0)); k=K(u,(0,0),(.2,1),(.85,1),(1,0)); g=g*(1-k)+V(.22+.22*S(a),.22+.18*C(a),.9)*k; d=d*(1-k)+V(S(a),C(a),.05)*k
            s.stance(P,k); P['twist']=K(u,(0,0),(.35,-.8),(.62,.7),(1,0)); lg=k
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.3,0,.2)*k; d=d*(1-k)+V(1,-.2,.15)*k
        s.d=d/np.linalg.norm(d); s.g=g
        if lg is not None and lg>.6: L=g+s.d*.38
        return L,g
    def weapons(s,anim,u,P):
        sc=s.sc; R=frame(s.d,V(1,0,.01) if abs(s.d[0])<.9 else V(0,1,0)); s.sp.put(sc,s.hp[1],R)
    def fx(s,anim,u,P):
        sc=s.sc
        for i,l in enumerate(s.lines): sc.put(l,V(.2+(i-1)*.18,1.3,.82+.1*(i==1)),frame(V(0,1,0)),vis=anim=='attack' and .46<u<.68)
        f=(u-.52)/.42; on=anim=='special' and 0<=f<1
        for i,a in enumerate(s.wave): a.set(sc,V(0,.2+1.4*max(f,0)-.22*i,.75),I3,.55,1.05-.1*i,-1.2,1.2,on)
class FlagBearer(H):
    ortho=4.6; cz=1.3; size=320; lw=4.2
    def gearup(s):
        h=G(); h.add(torus(.40,.045,'gold'),(0,0,.14)); h.add(prism([(-.05,0),(.05,0),(.12,.34),(0,.26),(-.06,.36)],.04,'cloth'),(0,.0,.38)); s.on('head',h)
        s.on('chest',cone(.20,.15,.3,'white',n=14),(0,0,-.26)); s.on('chest',prism([(-.09,0),(.09,0),(.09,-.3),(0,-.37),(-.09,-.3)],.03,'cloth'),(0,.19,.02)); s.on('pelvis',belt('gold'),(0,0,.08)); s.on('pelvis',cone(.26,.17,.26,'cloth',n=12),(0,0,-.14))
        s.pole=G(); s.pole.add(capsule(2.1,.032,.032,'wood'),(0,0,-.55)); s.pole.add(ball(.09,'gold'),(0,0,1.62)); s.pole.add(prism([(-.06,0),(0,.2),(.06,0)],.04,'gold'),(0,0,1.66))
        s.flag=Sheet(12,6,'cloth',thick=.03,line=.028); s.stripe=Sheet(12,1,'white',thick=.045,line=0); s.r=[ring('fire2',.8,.10,.02) for _ in 'ab']; s.dome=torus(1.15,.05,'fire2',line=0,flat=True,alpha=.9); s.dome2=ball(1.15,'glow',sz=.9,line=0,flat=True,alpha=.22)
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.36,.22,.86); d=V(.05,-.02,1); s.ph=w
        if anim=='idle': L=V(-.36,.1,.68)
        if anim=='walk': g=V(.30,.20,.90+.03*S(2*w)); d=V(.04,-.18,1)
        if anim=='attack':   # 깃발 흔들기 (응원)
            d=V(.45*S(w),.05,1); g=V(.30+.12*S(w),.24,1.05); L=g+V(-.2,0,-.25); s.ph=2*w
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.82,1),(1,0)); g=g*(1-k)+V(.06,.34,1.35)*k; d=d*(1-k)+V(0,0,1)*k; L=L*(1-k)+(g+V(-.06,0,-.3))*k; P['lean']=-.1*k; P['head']=V(.2*k,0,0)
            if u>.38: P['off']=V(0,0,-.08); g=g+V(0,0,-.2); L=L+V(0,0,-.2)
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.25,0,0)*k; d=d*(1-k)+V(.9,-.2,.3)*k
        s.d=d/np.linalg.norm(d); return L,g
    def weapons(s,anim,u,P):
        sc=s.sc; R=frame(s.d,V(0,1,.02)); h=s.hp[1]; s.pole.put(sc,h,R); top=h+s.d*1.55; ph=s.ph
        back=V(-.88,-.48,0) if anim!='walk' else V(-.35,-.93,0); nrm=np.cross(back,V(0,0,1))
        def f(i,j,dz=0.,sq=1.): return top-s.d*(.08+.66*j+dz)+back*.98*i+nrm*.11*S(i*6-ph)*i+V(0,0,-.10*i*i+.05*S(i*5-ph)*i)
        s.flag.set(lambda i,j:f(i,j)*1.0 if not(j>.3 and j<.7 and i>.92) else f(i-.14*(1-abs(j-.5)*5),j)); s.stripe.set(lambda i,j:f(i*.86,.38+.22*j)); sc.put(s.flag,V(0,0,0)); sc.put(s.stripe,V(0,0,0))
    def fx(s,anim,u,P):
        sc=s.sc
        for i,r in enumerate(s.r): q=(u+i*.5)%1; sc.put(r,V(0,0,0),scale=.45+.85*q,vis=anim in('idle','attack') and q<.85)
        f=K(u,(0,0),(.38,0),(.55,1),(1,1)); on=anim=='special' and .4<u<.95; sc.put(s.dome,V(0,0,.05),scale=max(.1,f),vis=on); sc.put(s.dome2,V(0,0,.1),scale=max(.1,f),vis=on)
class Healer(H):
    ortho=4.2
    def gearup(s):
        h=G(); h.add(obj(*lathe([(.30,-.50),(.45,-.25),(.455,.05),(.38,.27),(.22,.39),(.02,.43)],20),'gold'),(0,-.07,.0)); h.add(torus(.36,.035,'white'),(0,.02,.22)); s.on('head',h)
        s.hairmask=True; s.on('chest',ball(.0,'gold',line=0))
        s.on('pelvis',robe('white',.40,.15,.70),(0,0,-.56)); s.on('chest',cone(.17,.13,.36,'white',n=14),(0,0,-.34)); s.on('pelvis',belt('gold',.165),(0,0,.1)); s.on('chest',cone(.27,.11,.18,'cloth',n=14),(0,0,-.13))
        s.on('chest',box(.05,.03,.16,'red'),(0,.19,-.2)); s.on('chest',box(.14,.03,.05,'red'),(0,.19,-.2))
        s.orb=ball(.16,'cloth',flat=True,line=.02); s.halo=ball(.27,'white',flat=True,alpha=.45,line=0); s.sat=[ball(.045,'glow',flat=True,line=.012) for _ in range(4)]
        def cross(c):
            g=G(); g.add(box(.09,.04,.28,c,line=.025)); g.add(box(.28,.04,.09,c,line=.025)); return g
        s.cr=[cross('grass') for _ in range(6)]; s.r=ring('glow',.9,.14,.02); s.r2=ring('fire2',.8,.08,.03)
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)): s.sc.put(e,Hd+Rh@V(x*.17,.37,-.05),Rh if not closed else Rh@Ry(pi/2))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; s.o=V(.42,.36,1.18+.05*S(w)); s.size=1.; R=V(.36,.28,.92); L=V(-.30,.16,.74)
        if anim=='walk': L=V(-.36,.1-.14*C(w),.72)
        if anim=='attack':   # 치유
            k=K(u,(0,0),(.35,1),(.75,1),(1,0)); R=R*(1-k)+V(.14,.55,1.10)*k; L=L*(1-k)+V(-.14,.55,1.10)*k; s.o=s.o*(1-k)+V(0,.82,1.14)*k; s.size=1+.6*S(pi*min(1,u*1.3)); P['lean']=.05+.15*k
        if anim=='special':
            k=K(u,(0,0),(.35,1),(.8,1),(1,0)); R=R*(1-k)+V(.34,.12,1.55)*k; L=L*(1-k)+V(-.34,.12,1.55)*k; s.o=s.o*(1-k)+V(0,.1,2.15)*k; s.size=1+.9*k; P['head']=V(.25*k,0,0); P['lean']=-.08*k
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,0,.3)*k; R=R+V(.3,0,.2)*k; s.o=V(.7,.3,1.0-.8*k); s.size=1-.8*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc; o=s.o; sc.put(s.orb,o,scale=s.size); sc.put(s.halo,o,scale=s.size*(1+.12*S(u*4*pi)))
        for i,b in enumerate(s.sat): a=2*pi*(u+i/4); sc.put(b,o+V(.30*C(a)*s.size,.30*S(a)*s.size,.12*S(a*2)))
    def fx(s,anim,u,P):
        sc=s.sc; on=(anim=='attack' and .35<u<.95) or (anim=='special' and .35<u<.95)
        for i,c in enumerate(s.cr):
            q=(u*2+i/6)%1
            if anim=='special': a=i*pi/3; p=V(1.0*C(a),1.0*S(a),.25+1.2*q)
            else: p=V((-.3 if i%2 else .3)*(1+.3*S(i)),1.05+.2*C(i*2),.5+1.0*q)
            c.put(sc,p,vis=on and (anim=='special' or i<3),scale=max(.1,S(pi*q)))
        f=(u-.35)/.6; sc.put(s.r,V(0,0,0),scale=.3+1.25*max(f,0),vis=anim=='special' and 0<f<1); sc.put(s.r2,V(0,0,0),scale=.3+.9*max(f-.15,0),vis=anim=='special' and .15<f<1)
class Mage(H):
    ortho=4.6; cz=1.2; size=320; lw=4.2; hip=.6
    def gearup(s):
        h=G(); h.add(torus(.50,.07,'cloth2'),(0,0,.20)); h.add(cone(.52,.50,.05,'cloth'),(0,0,.19)); h.add(obj(*lathe([(.40,.20),(.30,.45),(.19,.68),(.09,.86)],18),'cloth')); h.add(horn(.36,.09,1.2,'cloth'),(0,0,.86),Rz(-pi/2)); h.add(torus(.385,.035,'gold'),(0,0,.27)); s.on('head',h,(0,-.02,0),Rx(.12))
        b=G(); b.add(cone(.02,.17,.42,'white',n=10),(0,0,-.40)); b.add(ball(.16,'white',sz=.6),(0,0,.0)); s.on('head',b,(0,.30,-.20),Rx(.18))
        s.on('pelvis',robe('cloth',.45,.17,.72),(0,0,-.56)); s.on('chest',cone(.20,.15,.4,'cloth',n=14),(0,0,-.36)); s.on('pelvis',belt('gold',.18),(0,0,.1)); s.on('chest',cone(.30,.12,.2,'cloth2',n=14),(0,0,-.13))
        s.st=G(); s.st.add(capsule(1.55,.04,.035,'wood'),(0,0,-.75)); s.st.add(horn(.34,.05,1.9,'wood'),(.02,0,.76)); s.st.add(horn(.34,.05,1.9,'wood'),(-.02,0,.76),Rz(pi)); s.orb=ball(.13,'cloth',flat=True,line=.02); s.glow=ball(.24,'white',flat=True,alpha=.45,line=0)
        s.fb=ball(.2,'fire',flat=True,line=.03); s.fbt=flamet('rage',.18); s.boom=Burst(14,.14,'fire',flat=True); s.boom2=Burst(10,.2,'smoke')
        s.pool=ring('rage',.85,.99,.03); s.pool2=ring('fire',.9,.99,.05); s.fl=[flamet('fire' if i%2 else 'rage',.13) for i in range(9)]
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.40,.22,.86); d=V(.04,.05,1)
        if anim=='walk': g=V(.40,.22+.14*S(w),.86+.03*S(2*w)); d=V(.04,.15*S(w),1)
        if anim=='attack':
            g=kf(u,(0,(.40,.22,.86)),(.35,(.34,-.1,1.35)),(.55,(.18,.55,1.05)),(.8,(.18,.55,1.05)),(1,(.40,.22,.86))); d=kf(u,(0,(.04,.05,1)),(.35,(0,-.45,1)),(.55,(-.05,.85,.55)),(.8,(-.05,.85,.55)),(1,(.04,.05,1))); L=kf(u,(0,L),(.35,(-.5,.05,1.05)),(.55,(-.18,.6,.95)),(.8,(-.18,.6,.95)),(1,L)); P['lean']=K(u,(0,.05),(.35,-.15),(.55,.25),(1,.05)); s.stance(P,K(u,(0,0),(.5,1),(.8,1),(1,0)),.14)
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.82,1),(1,0)); g=g*(1-k)+V(.14,.3,1.55)*k; d=d*(1-k)+V(0,0,1)*k; L=L*(1-k)+V(-.45,.2,1.5)*k; P['head']=V(.2*k,0,0); P['lean']=-.1*k
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.3,0,0)*k; d=d*(1-k)+V(.9,0,.2)*k
        s.d=d/np.linalg.norm(d); return L,g
    def weapons(s,anim,u,P):
        sc=s.sc; h=s.hp[1]; s.st.put(sc,h,frame(s.d,V(0,1,.02))); o=h+s.d*1.02; k=1+.15*S(u*6*pi)
        if anim=='attack': k*=K(u,(0,1),(.35,1.9),(.55,.6),(1,1))
        if anim=='special': k*=K(u,(0,1),(.4,2.0),(.85,1.6),(1,1))
        sc.put(s.orb,o,scale=k); sc.put(s.glow,o,scale=k)
    def fx(s,anim,u,P):
        sc=s.sc; w=2*pi*u; f=(u-.52)/.26; on=anim=='attack' and 0<=f<1; p=V(0,.8+1.1*max(f,0),1.25-1.0*max(f,0))
        sc.put(s.fb,p,vis=on)
        if on: s.fbt.set([p+V(0,-.6*j,.5*j*.6+.05*S(j*9)) for j in np.linspace(0,1,s.fbt.n)])
        sc.put(s.fbt,V(0,0,0),vis=on); s.boom.set(sc,V(0,1.9,.25),(u-.76)*4,rad=.85,vis=anim=='attack'); s.boom2.set(sc,V(0,1.9,.2),(u-.82)*4,rad=.6,up=1.,vis=anim=='attack')
        g=K(u,(0,0),(.35,0),(.55,1),(.9,1),(1,.3)); on=anim=='special' and u>.38; c=V(0,1.45,0)
        sc.put(s.pool,c,scale=max(.05,g),vis=on); sc.put(s.pool2,c+V(0,0,.01),scale=max(.05,g*.62),vis=on)
        for i,t in enumerate(s.fl): a=i*2.4; r=.75*((i*5)%9)/9+.1; fset(sc,t,c+V(r*C(a),r*S(a),.05),(.35+.25*S(i+u*19))*g,u*30+i,vis=on)
class Assassin(H):
    ortho=4.0; lean0=.25
    def gearup(s):
        s.on('head',hood('dark'),(0,-.01,0),Rx(.15)); s.on('head',ball(.37,'eye',sy=.62,flat=True,line=.02),(0,.28,-.07))
        s.on('chest',cone(.34,.16,.22,'dark',n=12),(0,0,-.16)); s.on('chest',cone(.19,.14,.3,'dark',n=12),(0,0,-.3)); s.on('pelvis',belt('red',.17),(0,0,.08)); s.on('pelvis',cone(.24,.15,.28,'dark',n=8),(0,0,-.18))
        def dag():
            g=G(); g.add(prism([(-.05,.08),(.06,.08),(.07,.34),(.0,.62),(-.04,.34)],.03,'steel')); g.add(box(.2,.06,.05,'iron',(0,0,.07))); g.add(capsule(.15,.028,.028,'leather'),(0,0,-.08)); return g
        s.dg=[dag(),dag()]; s.tail=Tube(8,lambda t:.09*(1-.6*t),'red'); s.arc=[Arc('glow',.9),Arc('rage',.9)]; s.pf=Burst(12,.2,'smoke'); s.drip=Burst(8,.055,'grass',flat=True)
    def mkeyes(s): return [prism([(-.09,.05),(.09,-.01),(.06,-.05),(-.06,-.045)],.05,'white',line=0,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)): s.sc.put(e,Hd+Rh@V(x*.17,.505,-.07),Rh@np.diag([-x*1.,1,1 if not closed else .25]))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.40,.20,.66+.02*S(w)); R=V(.40,.26,.72+.02*S(w)); s.dL,s.dR=V(-.6,.4,-.5),V(.4,.7,.4); s.sl=None
        if anim=='walk': P['lean']=.6; L=V(-.40,-.28-.1*C(w),.78); R=V(.40,-.28+.1*C(w),.78); s.dL=V(-.2,-1,.1); s.dR=V(.2,-1,.1); P['off']=V(0,0,-.08+.06*abs(S(w)))
        if anim=='attack':
            a=K(u,(0,0),(.25,-.6),(.45,1),(.6,.8),(1,0)); b=K(u,(0,0),(.45,-.5),(.68,1),(.82,.8),(1,0))
            R=V(.40-.55*max(a,0),.26+.5*max(a,0)+.3*min(a,0),.9-.25*max(a,0)-.3*min(a,0)); L=V(-.40+.55*max(b,0),.2+.55*max(b,0)+.3*min(b,0),.85-.2*max(b,0))
            s.dR=V(-.6*max(a,0)+.2,1,.1); s.dL=V(.6*max(b,0)-.2,1,.1); s.stance(P,K(u,(0,0),(.45,1),(.8,1),(1,0)),.3); P['twist']=.5*a-.5*b; s.sl=(1,(u-.34)/.2) if .34<u<.54 else (-1,(u-.56)/.2) if .56<u<.78 else None
        if anim=='special':   # 은신 기습
            j=K(u,(0,0),(.3,0),(.42,1),(.6,1),(1,0)); P['lift']=.5*K(u,(.4,0),(.55,1),(.7,0)); s.stance(P,j,.35); g=K(u,(.4,0),(.55,1),(.7,1.4),(1,0))
            R=V(.3,.3+.2*g,1.5-.9*min(g,1)); L=V(-.3,.3+.2*g,1.5-.9*min(g,1)); s.dR=V(0,g*.9,1-g); s.dL=s.dR.copy(); s.sl=(1,(u-.55)/.22) if .55<u<.77 else None
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,0,.4)*k; R=R+V(.3,0,.35)*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc
        for g,h,d in zip(s.dg,s.hp,(s.dL,s.dR)): d=d/np.linalg.norm(d); g.put(sc,h,frame(d,V(0,0,1) if abs(d[2])<.9 else V(0,1,0)))
        w=2*pi*u*2; st=1 if anim in('walk','special') else .4
        s.tail.set([s.ch+V(-.08-.04*j+.07*S(w-j*5),-.2-.75*j*st,.02+.12*j*st-.4*j*j*(1-st)+.05*j*S(w-j*4)) for j in np.linspace(0,1,8)]); sc.put(s.tail,V(0,0,0))
    def apply(s,anim,u,yaw):
        super().apply(anim,u,yaw)
        if anim=='special' and .22<u<.40:   # vanish
            for o in s.sc.sc.collection.objects:
                if o.type=='MESH': o.hide_render=True
            s.sc.G=Rz(yaw); s.sc.T=V(0,0,0); s.sc.S=1.; s.pf.set(s.sc,V(0,0,.7),(u-.2)*4.2,rad=.8,up=.3)
        else: s.sc.G=Rz(yaw); s.sc.T=V(0,0,0); s.sc.S=1.; s.pf.set(s.sc,V(0,0,.7),(u-.40)*3.5,rad=.8,up=.3,vis=anim=='special')
    def fx(s,anim,u,P):
        sc=s.sc
        for i,a in enumerate(s.arc):
            on=s.sl is not None and ((i==1)==(anim=='special'))
            if on: x,f=s.sl; a.set(sc,V(0,.25,.82),Ry(x*.6),.55,1.2,x*1.3,x*(1.3-2.6*min(1,f*1.5)),True)
            else: a.set(sc,V(0,0,0),None,0,0,0,0,False)
        s.drip.set(sc,V(0,.95,.7),(u-.62)*3,rad=.5,up=.4,vis=anim=='special')
UNITS=dict(Worker=Worker,BaseArcher=BaseArcher,Shielder=Shielder,Spearman=Spearman,FlagBearer=FlagBearer,Healer=Healer,Mage=Mage,Assassin=Assassin)
