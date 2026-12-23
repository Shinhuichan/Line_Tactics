"""mounts, machines, flyers"""
from common import *
class Rig(Unit):
    """non-humanoid: draw(anim,u) places parts in root space; G/T/S set by apply"""
    ortho=5.0; cz=1.1; size=320; lw=4.2; shadow=.6; air=0.; squash=1.
    def __init__(s,sc):
        s.sc=sc; s.sh=obj([(s.shadow*C(a),s.shadow*s.squash*S(a),0) for a in np.linspace(0,2*pi,24,endpoint=False)],[tuple(range(24))],'dark',flat=True,alpha=.32,line=0); s.build()
    def apply(s,anim,u,yaw):
        sc=s.sc; sc.S=1.; sc.G=Rz(yaw); sc.T=V(0,0,0); sc.put(s.sh,V(0,0,.004),scale=1 if not s.air else .85); s.yaw=yaw; s.draw(anim,u,2*pi*u)
    def tilt(s,roll=0.,pitch=0.,z=0.,y=0.):
        s.sc.G=Rz(s.yaw)@Ry(roll)@Rx(pitch); s.sc.T=Rz(s.yaw)@V(0,y,z)
    def upright(s): s.sc.G=Rz(s.yaw); s.sc.T=V(0,0,0)
class Man:
    """small stick rider/crew for rigs"""
    def __init__(m,sc,helm=None,cloth='cloth',head='white',r=.30):
        m.sc=sc; m.r=r; m.t=capsule(.36,.10,.11,cloth); m.h=ball(r,head,n=24); m.e=[ball(.04,'eye',sz=1.7,sy=.5,line=0,flat=True) for _ in 'LR']
        m.a=[(capsule(.24,.055,.05,'limb'),capsule(.24,.05,.05,'limb'),ball(.075,'limb')) for _ in 'LR']; m.l=[(capsule(.28,.065,.06,'limb'),capsule(.28,.06,.055,'limb'),ball(.09,'limb',sy=1.4,sz=.7)) for _ in 'LR']; m.helm=helm
    def set(m,pel,hands,feet=None,lean=0.,vis=True):
        sc=m.sc; Rt=Rx(-lean); ch=pel+Rt@V(0,0,.36); Hd=ch+Rt@V(0,.03,m.r*.95); sc.put(m.t,pel,Rt,vis=vis); sc.put(m.h,Hd,Rt,vis=vis)
        for e,x in zip(m.e,(-1,1)): sc.put(e,Hd+Rt@(V(x*.12,.265,-.01)*(m.r/.30)),Rt,vis=vis)
        for (a,b,h),x,t in zip(m.a,(-1,1),hands):
            sh=ch+Rt@V(x*.16,0,-.04); k,t=ik(sh,np.array(t,float),.25,.25,(x,-.5,-.6)); sc.seg(a,sh,k,vis); sc.seg(b,k,t,vis); sc.put(h,t,vis=vis)
        for i,((a,b,f),x) in enumerate(zip(m.l,(-1,1))):
            hp=pel+V(x*.09,0,0); t=np.array(feet[i],float) if feet is not None else V(x*.14,0,0); k,t=ik(hp,t,.28,.28,(x*.4,1,0)); sc.seg(a,hp,k,vis); sc.seg(b,k,t,vis); sc.put(f,t,vis=vis)
        if m.helm: m.helm.put(sc,Hd,Rt,vis=vis)
        return Hd
class Cavalry(Rig):
    ortho=5.8; cz=1.25; size=352; lw=4.2; shadow=.55; squash=1.7
    def build(s):
        s.body=capsule(.95,.36,.34,'white'); s.blanket=obj(*lathe([(.375,0),(.39,.25),(.37,.5)],18,False),'cloth',thick=.03); s.saddle=ball(.2,'leather',sx=1.3,sy=1.5,sz=.6)
        s.neck=capsule(.55,.20,.13,'white'); s.head=capsule(.36,.17,.11,'white'); s.nose=ball(.12,'bone'); s.ear=[cone(.07,0,.2,'white',n=8) for _ in 'LR']; s.eye=[ball(.035,'eye',line=0,flat=True) for _ in 'LR']
        s.mane=[horn(.28,.09,1.0,'hair') for _ in range(5)]; s.tail=Tube(8,lambda t:.05+.11*S(pi*min(1,t*.9)),'hair'); s.chanf=box(.12,.06,.24,'steel')
        s.legs=[(capsule(.40,.11,.08,'white'),capsule(.40,.08,.065,'white'),ball(.10,'hair',sz=.8)) for _ in range(4)]
        h=G(); h.add(obj(*lathe([(.32,.0),(.31,.12),(.22,.24),(.02,.33)],18),'steel')); h.add(horn(.4,.1,1.4,'cloth'),(0,0,.3),Rz(-pi/2)); s.man=Man(s.sc,h,r=.28)
        s.lance=G(); s.lance.add(capsule(1.7,.035,.03,'wood'),(0,0,-.6)); s.lance.add(prism([(-.09,0),(0,.36),(.09,0),(0,-.08)],.05,'steel'),(0,0,1.1)); s.lance.add(prism([(0,0),(.36,-.10),(0,-.22)],.03,'cloth'),(.02,0,1.05))
        s.shield=G(); s.shield.add(prism([(-.2,.22),(.2,.22),(.2,-.08),(0,-.28),(-.2,-.08)],.07,'cloth')); s.shield.add(ball(.07,'gold'),(0,.05,0))
        s.dust=[ball(.17,'smoke',line=.025) for _ in range(5)]; s.lines=[cone(.035,0,1.2,'glow',n=6,line=0,flat=True,alpha=.8) for _ in range(4)]; s.boom=Burst(10,.09,'fire2',flat=True)
    def draw(s,anim,u,w):
        sc=s.sc; gal=0; hop=0; lunge=0; rear=0; fall=0; bob=.012*S(w); la=K(u,(0,0))
        d=V(.05,.45,.9); g=V(.30,.20,1.55)
        if anim=='walk': gal=1; bob=.10*abs(S(w)); d=V(.03,.85,.52); g=V(.30,.22,1.55)
        if anim=='attack':
            lunge=K(u,(0,0),(.3,-.25),(.55,.55),(.72,.5),(1,0)); k=K(u,(0,0),(.3,1),(.8,1),(1,0)); d=d*(1-k)+V(-.05,1,-.05)*k; g=g*(1-k)+V(.30,.25+K(u,(0,0),(.35,-.3),(.55,.45),(.8,.35),(1,0)),1.45)*k; rear=K(u,(0,0),(.3,.3),(.5,0),(1,0))
        if anim=='special':   # 치고 빠지기: charge, hit, leap back
            lunge=K(u,(0,0),(.12,-.2),(.38,.8),(.48,.75),(.75,-.55),(1,0)); hop=.55*K(u,(.45,0),(.62,1),(.78,0)); gal=1 if (u<.45 or u>.78) else 0; w=u*4*pi; d=V(0,1,.0); g=V(.30,.35,1.45); rear=K(u,(.45,0),(.6,.35),(.76,0))
        if anim=='death': fall=K(u,(0,0),(.3,.2),(.7,1.5),(.8,1.38),(.9,pi/2-.12)); rear=K(u,(0,0),(.25,.45),(.55,0)); d=V(.6,.6,.4)
        s.tilt(roll=fall,z=.30*S(min(fall,pi/2))+hop+bob,y=lunge); R=Rx(rear)
        c=lambda p: V(0,-.55,.85)+R@(V(*p)-V(0,-.55,.85))
        sc.put(s.body,c((0,-.48,.92)),R@frame(V(0,1,0))); sc.put(s.blanket,c((0,-.20,.92)),R@frame(V(0,1,0))); sc.put(s.saddle,c((0,0,1.25)),R)
        nb=c((0,.40,1.05)); nt=c((0,.74,1.55+.04*S(w*2)*gal)); sc.seg(s.neck,nb,nt); ht=nt+R@V(0,.32,-.24); sc.seg(s.head,nt,ht); sc.put(s.nose,ht); sc.put(s.chanf,nt+R@V(0,.22,.02),R@Rx(-.65))
        for i,x in enumerate((-1,1)): sc.put(s.ear[i],nt+R@V(x*.10,-.04,.10),R@Ry(x*.35)); sc.put(s.eye[i],nt+R@V(x*.165,.06,.02))
        for i,m in enumerate(s.mane): q=i/4; p=nb*(1-q)+nt*q+R@V(0,-.17,.07); sc.put(m,p,R@frame(V(0,-1,.6+.15*S(w*2-i)*gal)))
        t0=c((0,-.72,1.05)); s.tail.set([t0+V(.10*S(w-j*4)*j,-.45*j*(1+.3*gal),.05-.6*j*j+.35*j*gal*j) for j in np.linspace(0,1,8)]); sc.put(s.tail,V(0,0,0))
        for i,(x,y) in enumerate([(-.22,.38),(.22,.38),(-.22,-.48),(.22,-.48)]):
            a=c((x,y,.86)); ph=w+(0,.5,pi,pi+.5)[i]; f=V(x*1.15,y+.34*C(ph)*gal,.10+max(0,-.30*S(ph))*gal)
            if anim=='attack' and i<2: f=V(x*1.15,y+.20*max(rear,0)*2,.10+rear*1.6+max(lunge,0)*.0)
            if hop>0: f=V(x*1.2,y+(.3 if i<2 else -.3)*min(1,hop*2),.25)
            if anim=='death': f=V(x*1.6,y+.25*S(i*2),.12+.3*(i%2)*min(fall,1))
            f[2]+=0; k,f=ik(a,f,.42,.42,(0,1 if i>=2 else -1,0) if not i<2 else (0,1,0)); o=s.legs[i]; sc.seg(o[0],a,k); sc.seg(o[1],k,f); sc.put(o[2],f)
        d=d/np.linalg.norm(d); pel=c((0,-.02,1.36)); gw=c(g); gw=gw if anim!='death' else pel+V(.5,.2,.1)
        s.man.set(pel,[c((-.20,.36,1.45)),gw],feet=[c((-.46,.14,.82)),c((.46,.14,.82))],lean=.12*gal+.2*max(lunge,0)-rear*.5)
        s.lance.put(sc,gw,frame(d,V(1,0,0))); s.shield.put(sc,c((-.45,.22,1.55)),Rz(.5))
        s.upright()
        for i,o in enumerate(s.dust):
            q=(u*2+i/5)%1; sc.put(o,V(.25*S(i*7),-.85-.8*q+lunge,.1+.22*q),scale=max(.05,1-q),vis=anim=='walk' or (anim=='special' and (u<.45 or u>.6)))
        for i,l in enumerate(s.lines): sc.put(l,V(.3+(i-1.5)*.34,-.6+lunge,1.0+.25*(i%2)),frame(V(0,-1,0)),vis=(anim=='attack' and .45<u<.66) or (anim=='special' and .2<u<.42))
        s.boom.set(sc,V(.15,2.0,1.0),((u-.54)*4 if anim=='attack' else (u-.4)*4),rad=.6,vis=anim in('attack','special'))
class Ballista(Rig):
    ortho=5.4; cz=1.05; size=336; lw=4.2; shadow=.8; squash=1.2
    def build(s):
        s.stock=G(); s.stock.add(box(.22,1.6,.18,'wood')); s.stock.add(box(.07,1.6,.05,'leather'),(0,0,.11)); s.stock.add(box(.36,.22,.26,'iron'),(0,.66,0)); s.stock.add(torus(.14,.05,'leather'),(0,-.62,0),Rx(pi/2))
        s.bow=[Tube(9,lambda t:.085*(1-.55*t)+.01,'leather') for _ in 'LR']; s.str=Tube(3,.016,'bone',line=.012)
        s.legs=[capsule(1.0,.075,.065,'wood') for _ in range(3)]; s.piv=ball(.17,'iron'); s.wh=[]
        for x in(-1,1):
            g=G(); g.add(torus(.30,.07,'wood'),R=Ry(pi/2)); g.add(ball(.1,'iron'))
            for k in range(3): g.add(box(.05,.56,.06,'leather'),R=Rx(k*pi/3))
            s.wh.append(g)
        s.bolt=G(); s.bolt.add(capsule(1.15,.04,.04,'wood'),(0,-.55,0),frame(V(0,1,0))); s.bolt.add(cone(.11,0,.28,'steel',n=4,smooth=False),(0,.6,0),frame(V(0,1,0)))
        for q in(-1,1): s.bolt.add(prism([(0,0),(q*.16,-.1),(q*.16,.14),(0,.24)],.03,'cloth'),(0,-.55,0),frame(V(0,1,0),V(0,0,1)))
        h=G(); h.add(torus(.29,.05,'cloth'),(0,0,.1)); s.man=Man(s.sc,h)
        s.spark=[Tube(6,.022,'glow',line=.012,flat=True) for _ in range(5)]; s.fly=G(); s.fly.add(capsule(.9,.04,.04,'wood',line=.02),(0,0,0),frame(V(0,1,0))); s.fly.add(cone(.12,0,.3,'glow',n=4,flat=True),(0,.9,0),frame(V(0,1,0)))
        s.deb=Burst(8,.12,'wood')
    def draw(s,anim,u,w):
        sc=s.sc; pull=1.; rec=0; loaded=True; pitch=.02; fall=0
        if anim=='attack': pull=K(u,(0,1),(.3,1.15),(.36,0),(.55,0),(.9,1)); loaded=u<.34 or u>.62; rec=K(u,(.3,0),(.4,1),(.62,0)); pitch=.02+.10*rec
        if anim=='special': pull=K(u,(0,1),(.45,1.2),(.52,0),(.7,0),(.95,1)); loaded=u<.5 or u>.75; rec=K(u,(.48,0),(.57,1),(.8,0)); pitch=.05+.14*rec
        if anim=='death': fall=K(u,(0,0),(.6,1))
        bob=.02*abs(S(w*2)) if anim=='walk' else 0
        sc.S=1.; s.tilt(roll=.55*fall,z=bob-.12*fall,y=-.18*rec)
        top=V(0,0,.92-.45*fall); R=Rx(pitch-.35*fall)
        for i,(x,y) in enumerate([(-.55,.42),(.55,.42),(0,-.62)]): f=V(x*(1+.4*fall),y,.06); sc.put(s.legs[i],f,frame(top-f)); 
        sc.put(s.piv,top)
        for i,(g,x) in enumerate(zip(s.wh,(-1,1))): g.put(sc,V(x*(.52+.5*fall),-.05+.3*fall*x,.34-.24*fall),Rz(.2*fall*x)@Ry(x*fall*1.3)@Rx(-w/3 if anim=='walk' else 0))
        o=top+R@V(0,.02,.14); s.stock.put(sc,o,R); front=o+R@V(0,.66,0)
        tips=[]
        for i,x in enumerate((-1,1)):
            pts=[front+R@V(x*.92*t,.20*S(pi*t*.55)-.34*t*t*(.6+.4*pull),.0+.02*t) for t in np.linspace(0,1,9)]
            s.bow[i].set(pts); sc.put(s.bow[i],V(0,0,0),vis=not(anim=='death' and i==1 and u>.55)); tips.append(pts[-1])
        nock=o+R@V(0,.40-.92*pull,.15); s.str.set([tips[0],nock,tips[1]]); sc.put(s.str,V(0,0,0),vis=fall<.3)
        s.bolt.put(sc,nock+R@V(0,.55,.0),R,vis=loaded and fall<.3)
        step=.24*C(w) if anim=='walk' else 0
        man=V(0,-1.05,.55+bob); hands=[o+R@V(-.14,-.66,.02),o+R@V(.14,-.66,.02)]
        if anim in('attack','special') and .55<u<.92: hands[1]=nock+V(.08,-.02,.05)
        if anim=='death': man=V(-.4*fall,-1.05-.35*fall,.55-.4*fall); hands=[man+V(-.55,0,.6*fall),man+V(.55,0,.6*fall)]
        s.upright()
        s.man.set(man,hands,feet=[V(-.18-.2*fall,-1.05+step+.5*fall,.06+(.14*max(0,-S(w)) if anim=='walk' else 0)),V(.18+.2*fall,-1.05-step+.5*fall,.06+(.14*max(0,S(w)) if anim=='walk' else 0))],lean=.25-1.2*fall)
        f=(u-.36)/.16 if anim=='attack' else (u-.52)/.2 if anim=='special' else -1
        s.fly.put(sc,V(0,.9+1.6*f,1.12),I3,vis=0<=f<1)
        for i,t in enumerate(s.spark):
            on=anim=='special' and u>.15; a=i*2*pi/5
            if on:
                c=V(0,.5 if u<.52 else 1.3+1.6*max(f,0),1.15)
                t.set([c+V(C(a)*(.1+.45*j)+.12*(-1)**int(j*5+u*12),.2*S(i+u*9)*j,S(a)*(.1+.45*j)+.1*(-1)**int(j*5+i+u*14)) for j in np.linspace(0,1,6)])
            sc.put(t,V(0,0,0),vis=on and (int(u*14)+i)%3>0)
        s.deb.set(sc,V(0,0,.7),(u-.15)*1.6,rad=1.1,up=1.2,vis=anim=='death')
class Balloon(Rig):
    ortho=6.4; cz=2.0; size=400; lw=4.2; shadow=.55; air=1.
    def build(s):
        pr=[(.20,0),(.55,.30),(.92,.75),(1.02,1.15),(.90,1.55),(.55,1.85),(.02,1.98)]
        s.env=[]
        for i in range(10):
            v=[];fs=[]
            for r,z in pr:
                for k in range(4): a=2*pi*(i+k/3)/10; b=1+.035*S(pi*k/3); v.append((r*C(a)*b,r*S(a)*b,z))
            for j in range(len(pr)-1):
                for k in range(3): fs.append((j*4+k,j*4+k+1,j*4+4+k+1,j*4+4+k))
            s.env.append(obj(v,fs,'cloth' if i%2 else 'white',thick=.02,line=.02))
        s.band=torus(1.01,.05,'gold'); s.bas=cone(.34,.42,.5,'wood',n=14); s.rim=torus(.42,.06,'leather'); s.weave=[torus(.355+.028*i,.012,'leather',line=0,flat=True) for i in (0,1,2)]
        s.rope=[Tube(2,.018,'leather',line=.01) for _ in range(4)]; h=G(); h.add(torus(.24,.04,'gold'),(0,0,.1)); s.man=Man(s.sc,h,r=.24); s.fl=flamet('fire',.12); s.fl2=flamet('fire2',.07)
        s.bags=[ball(.13,'fur',sz=1.2) for _ in 'ab']; s.bomb=G(); s.bomb.add(ball(.20,'iron')); s.bomb.add(cone(.09,.07,.1,'iron'),(0,0,.17)); s.bomb.add(horn(.18,.02,1.5,'rope'),(0,0,.26)); s.spk=ball(.06,'fire2',flat=True,line=.015)
        s.boom=Burst(14,.2,'fire',flat=True); s.boom2=Burst(12,.26,'smoke'); s.deb=Burst(9,.12,'wood'); s.blast=Blast(.75)
    def draw(s,anim,u,w):
        sc=s.sc; z=1.0+.08*S(w); roll=.04*S(w); pitch=0; hit=0; defl=1.
        if anim=='walk': pitch=-.12; z=1.0+.05*S(2*w)
        if anim=='attack': z=1.0+.14*K(u,(0,0),(.35,0),(.5,1),(1,0))
        if anim=='special':   # 추락사고
            z=K(u,(0,1.0),(.2,1.15),(.65,.0),(1,.0)); roll=K(u,(0,0),(.2,.1),(.65,.5)); pitch=K(u,(0,0),(.2,-.2),(.65,-.6)); hit=K(u,(.63,0),(.68,1)); 
        if anim=='death': z=K(u,(0,1.0),(.75,.08),(1,0)); roll=K(u,(0,0),(1,1.0)); defl=K(u,(0,1),(.3,1),(1,.28))
        y=K(u,(0,0),(.2,0),(.65,1.1)) if anim=='special' else 0
        s.tilt(roll=roll,pitch=pitch,z=z,y=y); gone=anim=='special' and u>.68
        for i,o in enumerate(s.env): sc.put(o,V(0,0,1.45-(1-defl)*.6),np.diag([1+(1-defl)*.3,1+(1-defl)*.3,defl]),vis=not gone)
        sc.put(s.band,V(0,0,1.45-(1-defl)*.6+1.10*defl),vis=not gone); sc.put(s.bas,V(0,0,0),vis=not gone); sc.put(s.rim,V(0,0,.5),vis=not gone)
        for i,o in enumerate(s.weave): sc.put(o,V(0,0,.12+.12*i),vis=not gone)
        for i,o in enumerate(s.rope): a=pi/4+i*pi/2; o.set([V(.40*C(a),.40*S(a),.5),V(.50*C(a)*(1+(1-defl)),.50*S(a)*(1+(1-defl)),1.75-(1-defl)*.9)]); sc.put(o,V(0,0,0),vis=not gone)
        for i,o in enumerate(s.bags): sc.put(o,V((-1)**i*.47,0,.32),vis=not gone)
        hands=[V(-.44,.14,.55),V(.44,.14,.55)]
        if anim=='attack' and u<.4: k=K(u,(0,0),(.3,1)); hands[1]=V(.44,.14,.55)*(1-k)+V(.15,.45,1.05)*k
        if anim in('special','death') and u>.2: hands=[V(-.5,.1,1.05),V(.5,.1,1.05)]
        s.man.set(V(0,0,.34),hands,feet=[V(-.12,0,.05),V(.12,0,.05)],vis=not gone)
        fset(sc,s.fl,V(0,0,1.15),.42*(1+.4*S(u*6*pi)),u*30,vis=anim!='death' and not gone); fset(sc,s.fl2,V(0,-.05,1.15),.25,u*30+2,vis=anim!='death' and not gone)
        s.upright()
        if anim=='attack':
            f=K(u,(0,0),(.35,0),(1,1)); p=V(.15,.55,1.05) if u<.38 else V(.15,.55+.35*min(1,(u-.38)*3),max(.2,1.35-2.4*max(0,u-.38)))
            show=.15<u<.82
        else: p=V(.55,0,z+.12); show=anim in('idle','walk')
        s.bomb.put(sc,p,vis=show); sc.put(s.spk,p+V(.06,0,.42),scale=1+.5*S(u*40),vis=show)
        boom=anim=='special' and .66<u<.93; c=V(0,1.1,.5)
        s.blast.set(sc,c,max(.05,K(u,(.66,.2),(.76,1.3),(.9,1.0),(1,.3))),s.yaw,vis=boom)
        if anim=='special': s.boom.set(sc,c,(u-.67)*2.6,rad=1.7,up=1.6); s.boom2.set(sc,c,(u-.74)*3.4,rad=1.2,up=1.4); s.deb.set(sc,c,(u-.68)*2.4,rad=1.9,up=2.)
        else: s.boom.set(sc,V(.15,.95,.2),(u-.82)*5,rad=.9,vis=anim=='attack'); s.boom2.set(sc,V(.15,.95,.2),(u-.86)*6,rad=.6,vis=anim=='attack'); s.deb.set(sc,V(0,0,.4),(u-.72)*2.5,rad=1.0,vis=anim=='death')
class Skeleton(Rig):
    """해골병: a bone hound"""
    ortho=4.2; cz=.8; size=256; lw=4.0; shadow=.42; squash=1.7
    def build(s):
        s.spine=[ball(.085,'bone') for _ in range(7)]; s.rib=[obj(*lathe([(.22-.015*abs(i-1.5)+.03*C(a),.03*S(a)) for a in np.linspace(0,2*pi,7)],16,False),'bone',line=.02) for i in range(4)]; s.pelv=ball(.14,'bone',sx=1.3,sz=.8)
        h=G(); h.add(ball(.28,'bone')); h.add(capsule(.24,.15,.10,'bone'),(0,.16,-.04),frame(V(0,1,-.1))); 
        for x in(-1,1): h.add(ball(.085,'eye',sy=.6,line=0,flat=True),(x*.12,.245,.05)); h.add(ball(.035,'rage',line=0,flat=True),(x*.12,.30,.05)); h.add(horn(.24,.07,.5,'bone'),(x*.16,-.04,.20),Ry(x*.4)@(I3 if x>0 else Rz(pi))); h.add(cone(.03,0,.1,'white',n=6,line=.015),(x*.07,.36,-.12),Rx(pi))
        s.head=h; s.jaw=G(); s.jaw.add(capsule(.26,.09,.06,'bone'),(0,0,0),frame(V(0,1,0)))
        for x in(-1,1): s.jaw.add(cone(.03,0,.1,'white',n=6,line=.015),(x*.06,.24,.04))
        s.legs=[(capsule(.3,.05,.035,'bone'),capsule(.3,.04,.035,'bone'),ball(.08,'bone',sy=1.3,sz=.7),ball(.06,'bone')) for _ in range(4)]; s.tail=[ball(.055-.004*i,'bone') for i in range(8)]; s.pile=Burst(10,.09,'bone'); s.aur=ring('demon2',.6,.2,.01); s.lines=[cone(.03,0,.8,'glow',n=6,line=0,flat=True,alpha=.75) for _ in range(3)]
    def draw(s,anim,u,w):
        sc=s.sc; gal=0; lunge=0; z=0; jaw=.15; crouch=0; coll=0; bob=.015*S(w)
        if anim=='walk': gal=1; bob=.09*abs(S(w)); jaw=.3
        if anim=='attack': lunge=K(u,(0,0),(.3,-.2),(.55,.6),(.7,.55),(1,0)); z=.28*K(u,(.3,0),(.45,1),(.6,0)); jaw=K(u,(0,.15),(.35,.8),(.55,.9),(.62,0),(1,.15)); crouch=K(u,(0,0),(.3,.12),(.45,0))
        if anim=='special': lunge=K(u,(0,0),(.3,-.2),(.6,.7),(1,0)); z=.55*K(u,(.3,0),(.48,1),(.65,0)); gal=1 if u>.65 else 0; jaw=.8; crouch=K(u,(0,0),(.25,.16),(.4,0))
        if anim=='death': coll=K(u,(0,0),(.25,.05),(.7,1)); jaw=.5
        s.tilt(z=z+bob-crouch,y=lunge)
        k=coll; dz=-.45*k
        for i,o in enumerate(s.spine): y=-.42+.14*i; sc.put(o,V(.18*k*S(i*3),y*(1+.3*k),.66+.04*S(i*1.1)+dz-.05*k*(i%3)))
        for i,o in enumerate(s.rib): y=-.12+.12*i; sc.put(o,V(.35*k*S(i*5+1),y*(1+.6*k),.52+dz*.8),Rz(.8*k*S(i*4))@frame(V(0,1,.4*k*S(i))))
        sc.put(s.pelv,V(0,-.45-.2*k,.64+dz))
        hp=V(.25*k,.55+.3*k,.90-.64*k); R=Rz(.7*k)@Rx(-.1*jaw)@Ry(.5*k); s.head.put(sc,hp,R); s.jaw.put(sc,hp+R@V(0,.10,-.20),R@Rx(-jaw*.7))
        for i,o in enumerate(s.tail): q=i/7; sc.put(o,V(.10*S(w*2-i*.7)*q+.2*k*q,-.55-.45*q-.2*k*q,(.70+.40*q*q)*(1-k)+.06*k))
        for i,(x,y) in enumerate([(-.2,.24),(.2,.24),(-.2,-.44),(.2,-.44)]):
            a=V(x*(1+1.2*k),y*(1+.4*k),.55+dz); ph=w+(0,.6,pi,pi+.6)[i]; f=V(x*1.2*(1+2*k),y+.30*C(ph)*gal,.07+max(0,-.24*S(ph))*gal)
            if z>0: f=V(x*1.2,y+(.3 if i<2 else -.3)*min(1,z*3),.2)
            f[2]-=(bob-crouch); kn,f=ik(a,f,.3,.3,(0,-1,0) if i<2 else (0,1,0)); o=s.legs[i]; sc.seg(o[0],a,kn); sc.seg(o[1],kn,f); sc.put(o[2],f); sc.put(o[3],kn)
        s.upright(); sc.put(s.aur,V(0,0,0),scale=.7+.15*S(w),vis=anim!='death')
        for i,l in enumerate(s.lines): sc.put(l,V((i-1)*.25,-.6+lunge,.6+.12*(i==1)+z),frame(V(0,-1,0)),vis=anim=='special' and .35<u<.68)
class Winged(Rig):
    air=1.
    def wings(s,color,col2,span,n=10):
        s.wm=[Sheet(n,4,color,thick=.03,line=.028) for _ in 'LR']; s.wb=[Tube(n+1,lambda t:.075*(1-.6*t),col2) for _ in 'LR']; s.span=span
    def flap(s,root,ang,fold=0.,vis=True,sweep=.25):
        for i,x in enumerate((-1,1)):
            def edge(t): return root+V(x*(.14+s.span*t*(1-fold*.4)*C(ang*(.5+.7*t))),-sweep*t-.0,s.span*t*S(ang*(.5+.7*t))+.30*S(pi*min(1,t*1.25))*(1-fold))
            def f(a,b): sc_=1-abs(S(a*pi*3.0))*.42*b; return edge(a)+V(0,-.10*b*a,-(.75*(1-a*.75))*b*sc_)
            s.wm[i].set(f); s.wb[i].set([edge(t) for t in np.linspace(0,1,s.wb[i].n)]); s.sc.put(s.wm[i],V(0,0,0),vis=vis); s.sc.put(s.wb[i],V(0,0,0),vis=vis)
class Gargoyle(Winged):
    ortho=6.2; cz=1.6; size=384; lw=4.2; shadow=.5
    def build(s):
        s.wings('stone2','stone',1.55); s.torso=capsule(.5,.20,.30,'stone',smooth=False); s.head=ball(.34,'stone',n=12,smooth=False); s.brow=box(.46,.12,.10,'stone2'); s.hn=[horn(.42,.09,1.0,'stone2') for _ in 'LR']; s.ear=[cone(.09,0,.3,'stone',n=5,smooth=False) for _ in 'LR']
        s.eye=[prism([(-.09,.045),(.09,-.015),(.05,-.05),(-.06,-.04)],.04,'rage',line=0,flat=True) for _ in 'LR']; s.fang=[cone(.035,0,.12,'bone',n=6,line=.015) for _ in 'LR']
        s.arm=[(capsule(.34,.11,.085,'stone',smooth=False),capsule(.34,.085,.075,'stone',smooth=False),ball(.11,'stone2',n=8,smooth=False)) for _ in 'LR']; s.leg=[(capsule(.34,.13,.09,'stone',smooth=False),capsule(.34,.09,.08,'stone',smooth=False),ball(.12,'stone2',sy=1.4,sz=.7,n=8,smooth=False)) for _ in 'LR']
        s.tail=Tube(9,lambda t:.09*(1-.8*t),'stone'); s.cr=[prism([(0,0),(.05,.10),(.02,.14),(.07,.24),(.0,.14),(.03,.10),(-.03,0)],.02,'dark',line=0) for _ in range(2)]
        s.beam=[Tube(2,.055,'rage',line=.025,flat=True) for _ in 'LR']; s.core=[Tube(2,.022,'white',line=0,flat=True) for _ in 'LR']; s.spot=ball(.18,'fire',flat=True,line=.02); s.shard=Burst(14,.13,'cloth',flat=False); s.wv=ring('glow',.9,.18,.03); s.deb=Burst(14,.16,'stone')
    def draw(s,anim,u,w):
        sc=s.sc; z=.95+.10*S(w); ang=.45*S(w)+.2; lean=.15; rise=0
        if anim=='walk': ang=.65*S(w)+.15; z=1.0+.14*S(w+pi/2); lean=.55
        if anim=='attack': ang=.35*S(w*2)+.45; lean=K(u,(0,.15),(.3,-.1),(.45,.3),(.85,.3),(1,.15))
        if anim=='special': ang=K(u,(0,.2),(.4,1.2),(.55,-.4),(.7,-.2),(1,.2)); z=.95+.5*K(u,(0,0),(.4,1),(.55,-.3),(.8,0))
        dead=anim=='death'; stone=K(u,(0,0),(.4,1)) if dead else 0
        if dead: z=K(u,(0,.95),(.4,.9),(.68,0)); ang=K(u,(0,.3),(.4,1.0),(.68,-.5)); lean=K(u,(0,.15),(.68,.7))
        gone=dead and u>.7
        s.tilt(z=z); Rt=Rx(-lean); pel=V(0,0,.35); ch=pel+Rt@V(0,0,.5); Hd=ch+Rt@V(0,.12,.36); vis=not gone
        sc.put(s.torso,pel,Rt,vis=vis); Rh=Rt@Rx(lean*.9); sc.put(s.head,Hd,Rh,vis=vis); sc.put(s.brow,Hd+Rh@V(0,.27,.08),Rh,vis=vis)
        for i,x in enumerate((-1,1)):
            sc.put(s.hn[i],Hd+Rh@V(x*.20,0,.24),Rh@Ry(x*.6)@(I3 if x>0 else Rz(pi)),vis=vis); sc.put(s.ear[i],Hd+Rh@V(x*.30,-.02,.02),Rh@Ry(x*1.5),vis=vis); sc.put(s.eye[i],Hd+Rh@V(x*.16,.325,-.01),Rh@np.diag([-x*1.,1,1]),vis=vis); sc.put(s.fang[i],Hd+Rh@V(x*.10,.29,-.17),Rh,vis=vis)
            a=ch+Rt@V(x*.32,0,-.05); t=ch+Rt@V(x*.46,.30,-.42)
            if anim=='special' and u<.55: t=ch+V(x*.55,.1,.35*K(u,(0,0),(.4,1)))
            k,t=ik(a,t,.34,.34,(x,-.6,0)); o=s.arm[i]; sc.seg(o[0],a,k,vis); sc.seg(o[1],k,t,vis); sc.put(o[2],t,vis=vis)
            a=pel+V(x*.15,0,0); t=pel+V(x*.24,-.05-.1*lean,-.48+.04*S(w+x)); k,t=ik(a,t,.34,.34,(x*.4,1,0)); o=s.leg[i]; sc.seg(o[0],a,k,vis); sc.seg(o[1],k,t,vis); sc.put(o[2],t,vis=vis)
        s.flap(ch+Rt@V(0,-.22,0),ang,vis=vis)
        s.tail.set([pel+V(.18*S(w-j*4)*j,-.18-.75*j,-.1-.35*j+.45*j*j) for j in np.linspace(0,1,9)]); sc.put(s.tail,V(0,0,0),vis=vis)
        for i,o in enumerate(s.cr): sc.put(o,ch+Rt@V(-.12+.24*i,.31,-.2),Rt,vis=vis and dead and u>.25)
        s.upright()
        k=K(u,(0,0),(.2,0),(.3,.5),(.45,1),(.8,1.4),(.9,0)); on=anim=='attack' and .25<u<.9; tgt=V(0,2.2,.25)
        for i,x in enumerate((-1,1)):
            if on:
                a=V(0,0,z)+Rh@V(x*.16,.34,0)+Hd; f=min(1,(u-.25)*5); e=a+(tgt-a)*f
                s.beam[i].r=.035+.04*k; s.beam[i].set([a,e]); s.core[i].r=.012+.018*k; s.core[i].set([a+V(0,0,.01),e+V(0,0,.01)])
            sc.put(s.beam[i],V(0,0,0),vis=on); sc.put(s.core[i],V(0,0,0),vis=on)
        sc.put(s.spot,tgt,scale=max(.1,k*(1+.2*S(u*40))),vis=on and u>.42)
        f=(u-.55)/.4; sc.put(s.wv,V(0,0,0),scale=.3+1.6*max(f,0),vis=anim=='special' and 0<f<1); s.shard.set(sc,V(0,0,.9),f,rad=1.7,up=1.0,vis=anim=='special')
        s.deb.set(sc,V(0,0,.55),(u-.68)*2.2,rad=1.1,up=1.2,vis=dead)
class Succubus(Winged):
    ortho=6.0; cz=1.55; size=352; lw=4.2; shadow=.42
    def build(s):
        s.wings('demon','dark',1.3); s.torso=capsule(.46,.11,.13,'limb'); s.top=cone(.16,.13,.2,'red',n=12); s.skirt=cone(.24,.12,.22,'red',n=8); s.head=ball(.36,'demon2',n=24); s.hn=[horn(.3,.08,1.1,'horn') for _ in 'LR']
        s.hair=[Tube(7,lambda t:.14*(1-.75*t),'hair') for _ in range(3)]; s.cap=obj(*lathe([(.385,-.05),(.36,.18),(.22,.32),(.02,.38)],18),'hair'); s.eye=[ball(.05,'white',sz=1.3,sy=.5,line=.012,flat=True) for _ in 'LR']
        s.arm=[(capsule(.3,.055,.05,'limb'),capsule(.3,.05,.048,'limb'),ball(.075,'demon2')) for _ in 'LR']; s.leg=[(capsule(.34,.07,.06,'limb'),capsule(.34,.06,.05,'limb'),ball(.08,'red',sy=1.4,sz=.7)) for _ in 'LR']
        s.tail=Tube(12,lambda t:.04-.018*t,'demon'); s.tt=prism([(0,.2),(.11,.03),(.04,-.04),(0,.02),(-.04,-.04),(-.11,.03)],.05,'red')
        def heart(c,k=1.):
            pts=[(16*S(t)**3/100*k,(13*C(t)-5*C(2*t)-2*C(3*t)-C(4*t))/100*k) for t in np.linspace(0,2*pi,20,endpoint=False)]
            return prism(pts,.06,c,line=.025)
        s.hearts=[heart('red',1.0) for _ in range(5)]; s.orbs=[ball(.11,'demon2',flat=True,line=.025) for _ in range(5)]; s.r=ring('red',.8,.1,.02)
    def draw(s,anim,u,w):
        sc=s.sc; z=1.05+.12*S(w); ang=.5*S(w)+.25; lean=.1; kiss=0
        if anim=='walk': ang=.7*S(w)+.2; z=1.05+.15*S(w+pi/2); lean=.5
        if anim=='attack': kiss=K(u,(0,0),(.3,1),(.75,1),(1,0)); lean=.1+.15*kiss
        if anim=='special': kiss=K(u,(0,0),(.25,1),(.8,1),(1,0))
        dead=anim=='death'
        if dead: z=K(u,(0,1.05),(.2,1.15),(.7,.05)); ang=K(u,(0,.3),(.3,1.1),(.75,-.7)); lean=K(u,(0,.1),(.7,1.35))
        s.tilt(z=z); Rt=Rx(-lean if not dead else lean); pel=V(0,0,.3 if not dead else .25); ch=pel+Rt@V(0,0,.46); Hd=ch+Rt@V(0,.05,.35); Rh=Rt@Rx((lean*.8) if not dead else -.3)
        sc.put(s.torso,pel,Rt); sc.put(s.top,ch+Rt@V(0,0,-.2),Rt); sc.put(s.skirt,pel+Rt@V(0,0,-.12),Rt); sc.put(s.head,Hd,Rh); sc.put(s.cap,Hd+Rh@V(0,-.05,.03),Rh@Rx(.25))
        for i,x in enumerate((-1,1)):
            sc.put(s.hn[i],Hd+Rh@V(x*.2,.06,.28),Rh@Ry(x*.5)@(I3 if x>0 else Rz(pi))); sc.put(s.eye[i],Hd+Rh@V(x*.14,.33,-.03),Rh@(np.diag([1,1,.2]) if (dead and u>.4) else I3))
            a=ch+Rt@V(x*.17,0,-.05); t=ch+Rt@V(x*.34,.12,-.36)
            if x>0 and kiss: t=t*(1-kiss)+(ch+Rt@V(.12,.46,.14))*kiss
            if x<0 and kiss and anim=='special': t=t*(1-kiss)+(ch+Rt@V(-.12,.46,.14))*kiss
            if dead: t=ch+V(x*.45,0,.2)
            k,t=ik(a,t,.3,.3,(x,-.6,-.4)); o=s.arm[i]; sc.seg(o[0],a,k); sc.seg(o[1],k,t); sc.put(o[2],t)
            a=pel+V(x*.1,0,0); t=pel+V(x*.13,(.22 if x>0 else -.08)+.03*S(w),(-.42 if x>0 else -.60)); k,t=ik(a,t,.34,.34,(x*.3,1,0)); o=s.leg[i]; sc.seg(o[0],a,k); sc.seg(o[1],k,t); sc.put(o[2],t)
        for i,o in enumerate(s.hair): x=(i-1)*.2; o.set([Hd+Rh@V(x*(1+j),-.28-.22*j,.05-.55*j+.08*S(w-j*4+i)) for j in np.linspace(0,1,7)]); sc.put(o,V(0,0,0))
        s.flap(ch+Rt@V(0,-.14,0),ang,fold=K(u,(.5,0),(.8,.8)) if dead else 0)
        pts=[pel+V(.45*S(j*2.6)*j+.08*S(w-j*4)*j,-.12-.55*j,-.05-.45*j+.75*j*j) for j in np.linspace(0,1,12)]; s.tail.set(pts); sc.put(s.tail,V(0,0,0)); sc.put(s.tt,pts[-1],frame(pts[-1]-pts[-2],V(0,1,0)))
        s.upright()
        for i,o in enumerate(s.hearts):
            q=(u-.3)*2.0-i*.14; on=anim=='attack' and 0<=q<1
            sc.put(o,V(.16*S(q*7+i),.6+1.8*max(q,0),z+.75-.7*max(q,0)),Rz(-s.yaw)@Rz(0),scale=.6+.6*max(q,0),vis=on)
        for i,o in enumerate(s.orbs):   # 수확
            q=(u-.2)*1.6-i*.08; on=anim=='special' and 0<=q<1; a=i*2*pi/5; st=V(1.5*C(a),1.5*S(a),.15); e=V(0,0,z+.55); p=st+(e-st)*q**1.5 if on else V(0,0,0); sc.put(o,p+V(0,0,.5*S(pi*max(q,0))),scale=1-.5*max(q,0),vis=on)
        f=(u-.2)/.7; sc.put(s.r,V(0,0,0),scale=max(.2,1.6*(1-f)),vis=anim=='special' and 0<f<1)
UNITS=dict(Cavalry=Cavalry,Ballista=Ballista,Balloon=Balloon,Skeleton=Skeleton,Gargoyle=Gargoyle,Succubus=Succubus)
