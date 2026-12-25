from common import *
import humanic
def horns(s,L=.26,k=1.,c='horn',r=None):
    r=r or s.hr; g=G()
    for x in(-1,1): g.add(horn(L,L*.27,.9,c),(x*r*.66,.04,r*.62),Ry(x*.5)@(I3 if x>0 else Rz(pi)))
    return s.on('head',g)
def tail(s): s.tl=Tube(12,lambda t:.042-.018*t,'demon'); s.tt=prism([(0,.2),(.1,0),(0,.05),(-.1,0)],.05,'demon')
def dotail(s,anim,u):
    w=2*pi*u; k=2 if anim=='walk' else 1
    pts=[s.pel+V(.16*j*S(w*k-j*3.5),-.10-.6*j,.0-.35*j+.75*j*j) for j in np.linspace(0,1,12)]
    s.tl.set(pts); s.sc.put(s.tl,V(0,0,0)); s.sc.put(s.tt,pts[-1],frame(pts[-1]-pts[-2],V(0,1,0)))
class D(H):
    head='demon'; hr=.38; hasTail=True
    def extra(s):
        s.att=[]
        if s.hasTail: tail(s)
        s.gearup()
    def mkeyes(s): return [prism([(-.09,.05),(.09,-.015),(.06,-.055),(-.065,-.048)],.05,'white',line=0,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)):
            a=x*.50; s.sc.put(e,Hd+Rh@(V(S(a),C(a),-.02)*s.hr),Rh@Rz(-a)@np.diag([-x*1.,1,1 if not closed else .25]))
    def dress(s,anim,u,P):
        if s.hasTail: dotail(s,anim,u)
def pick():
    t=G(); t.add(capsule(.95,.035,.035,'wood'),(0,0,-.2)); t.add(box(.12,.12,.16,'iron'),(0,0,.74)); t.add(horn(.36,.08,1.1,'steel2'),(0,.04,.74),frame(V(0,1,0),V(0,0,1))@Rz(-pi/2)); t.add(horn(.28,.07,.3,'steel2'),(0,-.04,.74),frame(V(0,-1,0))); return t
class Slave(humanic.Worker):
    """노예병: bare head, iron collar and chains"""
    def gearup(s):
        s.on('chest',torus(.19,.065,'iron'),(0,0,.02)); s.on('pelvis',cone(.23,.14,.22,'fur2',n=9),(0,0,-.13)); s.on('pelvis',belt('rope'),(0,0,.08))
        s.links=[[torus(.05,.017,'steel2',n=10,line=.015) for _ in range(6)] for _ in 'LR']
        s.tool=pick(); s.ham=pick(); s.sweat=[ball(.06,'cloth',sz=1.5,line=.015) for _ in 'ab']; s.chip=Burst(8,.07,'stone')
    def weapons(s,anim,u,P):
        super().weapons(anim,u,P)
        for i,(ls,x) in enumerate(zip(s.links,(-1,1))):
            a=s.ch+s.Rt@V(x*.16,.1,0); b=s.hp[i]
            for j,l in enumerate(ls):
                t=(j+.5)/len(ls); p=a+(b-a)*t+V(x*.05*S(pi*t),.06*S(pi*t),-.28*S(pi*t)); s.sc.put(l,p,Rx(pi/2 if j%2 else .3)@Ry(x*.4))
class Gluttony(D):
    ortho=5.6; cz=1.2; size=352; lw=4.2; hr=.46; hip=.48; torso=.62; sw=.52; hw=.25; la=(.38,.36); ll=(.26,.26); lr=.13; ar=.11; limb='demon'; shadow=.75; step=.24
    def mkbody(s): return obj(*lathe([(.08,-.20),(.52,-.08),(.70,.18),(.66,.45),(.50,.68),(.28,.80),(.02,.84)],22,True,1.05,.95),'demon')
    def gearup(s):
        horns(s,.32); s.belly=ball(.40,'demon2',sy=.45,sz=.9,line=0); s.navel=ball(.04,'dark',line=0,flat=True)
        s.mouth=ball(.30,'dark',sy=.45,line=.025,flat=True); s.tongue=ball(.16,'red',sy=.6,sz=.55,line=0); s.teeth=[cone(.05,0,.14,'white',n=6,line=.018) for _ in range(9)]
        s.snack=G(); s.snack.add(ball(.16,'white')); s.snack.add(capsule(.24,.04,.04,'limb'),(0,0,-.38)); 
        for x in(-1,1): s.snack.add(capsule(.2,.025,.025,'limb'),(0,0,-.36),frame(V(x*.5,0,-1))); s.snack.add(capsule(.17,.022,.022,'limb'),(0,0,-.2),frame(V(x,0,.3)))
        s.bite=Burst(9,.07,'red',flat=True); s.cross=[G() for _ in range(4)]
        for g in s.cross: g.add(box(.08,.04,.24,'red',line=.022)); g.add(box(.24,.04,.08,'red',line=.022))
    def pose(s,anim,u):
        P=super().pose(anim,u)
        if anim=='walk': P['roll']=.14*C(2*pi*u); P['lean']=.1
        return P
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.72,.30,.62+.02*S(w)); R=V(.72,.30,.62+.02*S(w)); s.open=.25+.05*S(w); s.sn=False
        if anim=='walk': L=V(-.76,.18-.2*C(w),.66); R=V(.76,.18+.2*C(w),.66)
        if anim in('attack','special'):
            v=u if anim=='attack' else (u*2)%1
            k=K(v,(0,0),(.35,1),(.6,1),(.75,0),(1,0)); R=R*(1-k)+V(.34,.62,1.34)*k; L=L*(1-k)+V(-.34,.66,.9)*k; s.open=K(v,(0,.25),(.3,1),(.6,1),(.7,.1),(1,.25)); s.sn=.08<v<.66; P['head']=V(-.25*k+.45*K(v,(.6,0),(.72,1),(.85,0)),0,0); P['lean']=K(v,(0,.05),(.35,-.14),(.72,.36),(1,.05)); s.stance(P,K(v,(0,0),(.7,1),(1,0)),.16)
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,0,.4)*k; R=R+V(.3,0,.4)*k; s.open=.7
        return L,R
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)):
            a=x*.40; s.sc.put(e,Hd+Rh@(V(S(a)*C(.42),C(a)*C(.42),S(.42))*s.hr),Rh@Rz(-a)@Rx(.42)@np.diag([-x*1.,1,1 if not closed else .25]))
    def weapons(s,anim,u,P):
        sc=s.sc; Hd,Rh=s.Hd,s.Rh; o=s.open; m=Hd+Rh@V(0,s.hr*.82,-.10-.05*o)
        sc.put(s.mouth,m,Rh@np.diag([1,1,.3+.8*o])); sc.put(s.tongue,m+Rh@V(0,.10,-.17*o),Rh)
        for i,t in enumerate(s.teeth):
            top=i<5; x=((i-2)*.11 if top else (i-6.5)*.12); z=(1 if top else -1)*(.05+.21*o)*(1-.6*(x/.3)**2)
            sc.put(t,m+Rh@V(x,.13-.1*abs(x),z),Rh@(Rx(pi) if top else I3))
        s.snack.put(sc,s.hp[1]+V(0,.05,.22),I3,vis=s.sn)
        sc.put(s.belly,s.pel+s.Rt@V(0,.54,.22),s.Rt); sc.put(s.navel,s.pel+s.Rt@V(0,.74,.14))
    def fx(s,anim,u,P):
        v=u if anim=='attack' else (u*2)%1; s.bite.set(s.sc,s.Hd+V(0,.55,-.2),(v-.62)*3.5,rad=.7,up=.5,vis=anim in('attack','special'))
        for i,c in enumerate(s.cross):
            q=(u*2+i/4)%1; a=i*pi/2+.4; c.put(s.sc,V(.95*C(a),.95*S(a),.3+1.3*q),scale=max(.1,S(pi*q)),vis=anim=='special' and u>.3)
class BaseCorpse(D):
    pass
class Corpse(D):
    """시체병: green, ribs showing, spits poison"""
    head='grass'; limb='grass'; hr=.40; lean0=.34; hasTail=False; lr=.062; ar=.055; la=(.38,.40); ortho=4.6; cz=1.0; size=320; lw=4.2
    def mkbody(s): return capsule(s.torso,.10,.14,'grass')
    def mkeyes(s): return [ball(.085,'fire2',sy=.5,line=.02,flat=True) for _ in 'LR']
    def eyeset(s,Hd,Rh,closed=False):
        for i,(e,x) in enumerate(zip(s.eyes,(-1,1))): a=x*.46; s.sc.put(e,Hd+Rh@(V(S(a),C(a),.0)*s.hr*.99),Rh@Rz(-a)@np.diag([1,1,.2 if closed else 1-.3*i]))
    def gearup(s):
        horns(s,.2); s.on('pelvis',cone(.22,.13,.26,'fur2',n=7),(0,0,-.17))
        for i in range(3):
            for x in(-1,1): s.on('chest',capsule(.15,.022,.018,'bone',line=.014),(x*.02,.145-.004*i,-.16-.09*i),frame(V(x,-.15,.18)))
        s.on('head',ball(.14,'dark',sy=.35,line=0,flat=True),(0,.375,-.17)); s.on('head',capsule(.14,.03,.05,'grass'),(.1,.36,-.2),frame(V(0,.1,-1)))
        s.cl=[cone(.03,0,.14,'bone',n=5,line=.015) for _ in range(6)]; s.vom=[ball(.13,'grass' ,line=.025) for _ in range(12)]; s.drool=ball(.06,'glow',flat=True,line=.015)
        s.cloud=[ball(.3,'grass',alpha=.45,line=0,flat=True) for _ in range(9)]; s.puddle=ring('grass',.85,.99,.02)
    def pose(s,anim,u):
        P=super().pose(anim,u)
        if anim=='walk': w=2*pi*u; P['roll']=.16*C(w); P['head']=V(0,0,.0); P['fR']=V(s.hw,-.18+.1*C(w),.02)
        return P
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.40,.26,.55+.03*S(w)); R=V(.38,.42,.66+.03*S(w+1)); s.sp=-1
        if anim=='walk': L=V(-.36,.46,.82+.08*S(w)); R=V(.36,.50,.80-.08*S(w))
        if anim=='attack':
            P['lean']=K(u,(0,.34),(.35,-.12),(.52,.75),(.8,.68),(1,.34)); k=K(u,(0,0),(.45,1),(.8,1),(1,0)); L=L*(1-k)+V(-.55,-.05,.6)*k; R=R*(1-k)+V(.55,-.05,.6)*k; s.stance(P,k,.16); s.sp=(u-.48)/.4
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.85,1),(1,0)); L=L*(1-k)+V(-.7,.05,1.05)*k; R=R*(1-k)+V(.7,.05,1.05)*k; P['lean']=.34-.45*k; P['head']=V(.3*k,0,0)
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,0,.3)*k; R=R+V(.3,0,.3)*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc
        for i,c in enumerate(s.cl):
            h=s.hp[i//3]; e=s.ch+s.Rt@V((-1 if i<3 else 1)*.25,0,-.1); d=h-e; d/=np.linalg.norm(d); R=frame(d+V(0,.2,-.2)); sc.put(c,h+R@V((i%3-1)*.05,0,.03),R@Ry((i%3-1)*.35))
        sc.put(s.drool,s.Hd+s.Rh@V(.06,.42,-.28-.08*((u*2)%1)),scale=.6+(u*2)%1*.6,vis=anim in('idle','walk'))
    def fx(s,anim,u,P):
        sc=s.sc; m=s.Hd+s.Rh@V(0,.45,-.18)
        for i,o in enumerate(s.vom):
            q=s.sp-i*.055; on=anim=='attack' and 0<=q<.75
            sc.put(o,m+V(.14*S(i*2.3)*q*2,1.55*max(q,0),.35*q-1.9*max(q,0)**2),scale=.5+1.2*max(q,0),vis=on)
        g=K(u,(0,0),(.3,0),(.6,1),(.9,1),(1,.5)); on=anim=='special' and u>.3
        for i,o in enumerate(s.cloud): a=i*2*pi/9+u*3; r=.55+.75*g*(1 if i%2 else .7); sc.put(o,V(r*C(a),r*S(a),.25+.2*S(i+u*9)),scale=max(.05,g),vis=on)
        sc.put(s.puddle,V(0,0,0),scale=max(.05,1.35*g),vis=on)
class BaseCorpse(Corpse):
    """성채 시체병: the same corpse behind a dark battlement"""
    ortho=4.8; cz=1.2
    def extra(s):
        super().extra(); s.wall=G(); s.wall.add(box(1.5,1.15,.34,'iron',(0,0,.17))); s.wall.add(box(1.62,1.27,.09,'dark',(0,0,.36)))
        for x in(-.6,0,.6):
            for y in(-.5,.5): s.wall.add(box(.28,.16,.26,'iron',(0,0,.52)),(x,y,0))
        for x in(-.6,.6): s.wall.add(box(.16,.28,.26,'iron',(0,0,.52)),(x,0,0))
        for x in(-.72,.72): s.wall.add(horn(.34,.07,.6,'bone'),(x,-.52,.42),I3 if x<0 else Rz(pi))
        s.wall.add(ball(.13,'bone'),(0,-.62,.24)); 
        for x in(-1,1): s.wall.add(ball(.035,'eye',line=0,flat=True),(x*.05,-.745,.26))
    def pose(s,anim,u):
        P=super().pose(anim,u); P['lift']=.36*(1-(K(u,(0,0),(.5,1)) if anim=='death' else 0))
        if anim=='walk': P['fL']=V(-s.hw,0,0); P['fR']=V(s.hw,0,0)
        return P
    def fx(s,anim,u,P):
        super().fx(anim,u,P); s.wall.put(s.sc,V(0,0,0))
class Harpooner(D):
    ortho=5.6; cz=1.1; size=336; lw=4.0
    def gearup(s):
        horns(s,.3); s.on('pelvis',belt(),(0,0,.08)); s.on('pelvis',cone(.21,.13,.2,'red',n=9),(0,0,-.13)); s.on('chest',torus(.17,.05,'leather'),(0,0,-.2),Ry(.7))
        s.sp=G(); s.sp.add(capsule(1.45,.03,.03,'wood'),(0,0,-.6)); s.sp.add(cone(.11,0,.34,'steel',n=8),(0,0,.83)); 
        for x in(-1,1): s.sp.add(horn(.24,.05,1.2,'steel'),(x*.02,0,.96),Ry(pi-x*.0)@(I3 if x>0 else Rz(pi)))
        s.sp.add(torus(.045,.022,'iron'),(0,0,-.55)); s.rope=Tube(16,.022,'rope',line=.012); s.coil=[torus(.13,.02,'rope',line=.012) for _ in range(3)]; s.r=[ring('rage',.9,.12,.02) for _ in range(2)]; s.hit=Burst(9,.08,'fire2',flat=True)
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; g=V(.34,.10,.92); d=V(.05,.45,1); s.th=V(0,0,0); s.thrown=False; s.d=None; L=V(-.34,.22,.72)
        if anim=='idle': g=g+V(0,0,.02*S(w))
        if anim=='walk': g=V(.34,.06+.06*S(w),1.0); d=V(.03,.9,.45)
        if anim in('attack','special'):
            v=u if anim=='attack' else u
            g=kf(v,(0,(.34,.10,.92)),(.28,(.36,-.45,1.35)),(.42,(.22,.62,1.05)),(.7,(.22,.55,1.0)),(1,(.34,.10,.92))); d=kf(v,(0,(.05,.45,1)),(.28,(.02,1,.25)),(.42,(-.03,1,.0)),(1,(.05,.45,1))); P['twist']=K(v,(0,0),(.28,-.8),(.42,.6),(.8,.3),(1,0)); P['lean']=K(v,(0,.05),(.28,-.18),(.42,.4),(1,.05)); s.stance(P,K(v,(0,0),(.3,.4),(.45,1),(.8,1),(1,0)))
            f=K(v,(.42,0),(.58,1),(.64,1),(.86,0)) if v>.4 else 0; s.thrown=.4<v<.86; s.th=V(-.05,2.0,-.1)*f
            L=V(-.14,.45,.9)*K(v,(0,0),(.4,1),(.9,1),(1,0))+L*(1-K(v,(0,0),(.4,1),(.9,1),(1,0)))
        if anim=='death': k=K(u,(0,0),(.5,1)); g=g+V(.3,0,.1)*k; d=d*(1-k)+V(1,-.2,.2)*k
        s.d=d/np.linalg.norm(d); return L,g
    def weapons(s,anim,u,P):
        sc=s.sc; d=V(-.02,1,-.03) if s.thrown else s.d; o=(V(.20,.75,1.0)+s.th) if s.thrown else s.hp[1]; s.sp.put(sc,o,frame(d,V(0,0,1) if abs(d[2])<.9 else V(0,1,0)))
        tailp=o-d/np.linalg.norm(d)*.55; a=s.hp[0]; sag=.2 if s.thrown else .45
        s.rope.set([a+(tailp-a)*t+V(.10*S(t*9+u*7)*S(pi*t),0,-sag*S(pi*t)) for t in np.linspace(0,1,16)]); sc.put(s.rope,V(0,0,0))
        for i,c in enumerate(s.coil): sc.put(c,a+V(-.02*i,.02*i,-.06-.03*i),Rx(.5+.2*i))
    def fx(s,anim,u,P):
        for i,r in enumerate(s.r):
            f=(u-.45-.18*i)/.4; s.sc.put(r,V(0,0,0),scale=.3+1.3*max(f,0),vis=anim=='special' and 0<f<1)
        s.hit.set(s.sc,V(0,2.9,.8),(u-.6)*4,rad=.6,up=.4,vis=anim=='attack')
class Bomber(D):
    ortho=4.8; cz=1.1; size=320; lw=4.2; lean0=.1
    def gearup(s):
        horns(s,.34); s.on('pelvis',belt('red'),(0,0,.1)); s.on('pelvis',cone(.2,.13,.18,'dark',n=9),(0,0,-.11))
        s.on('head',ball(.17,'dark',sy=.3,sz=.6,line=0,flat=True),(0,.34,-.15)); s.on('head',box(.2,.04,.045,'white',line=0,flat=True),(0,.385,-.115))
        def stick():
            g=G(); g.add(capsule(.34,.085,.085,'red'),(0,0,-.17)); g.add(torus(.088,.018,'leather',line=.012),(0,0,.0)); g.add(horn(.2,.018,1.4,'rope'),(0,0,.22)); return g
        s.st=[stick(),stick()]; s.pk=G()
        for x in(-.14,0,.14): s.pk.add(capsule(.3,.07,.07,'red'),(x,0,-.15))
        s.pk.add(box(.46,.2,.06,'leather',line=.02)); s.on('chest',s.pk,(0,-.24,-.2))
        s.sp=[ball(.07,'fire2',flat=True,line=.015) for _ in 'LR']; s.sp2=[ball(.028,'fire',flat=True,line=0) for _ in range(8)]
        s.blast=Blast(.8); s.boom=Burst(14,.17,'fire',flat=True); s.smoke=Burst(12,.28,'smoke'); s.deb=Burst(8,.1,'dark'); s.wv=ring('glow',.9,.16,.03)
    def pose(s,anim,u):
        P=super().pose(anim,u)
        if anim=='walk': P['lean']=.35; P['fL'][2]*=1.4; P['fR'][2]*=1.4
        return P
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.56,.22,.95+.03*S(w)); R=V(.56,.22,.95+.03*S(w+2))
        if anim=='walk': L=V(-.52,.0-.1*C(w),1.2+.05*S(2*w)); R=V(.52,.0+.1*C(w),1.2+.05*S(2*w)); P['pole']=(V(-1,0,-.4),V(1,0,-.4))
        if anim in('attack','special'):
            k=K(u,(0,0),(.25,1),(1,1)); L=L*(1-k)+V(-.16,.42,1.1)*k; R=R*(1-k)+V(.16,.42,1.1)*k; P['lean']=K(u,(0,.1),(.3,.45),(.5,-.1)); P['off']=V(0,0,-.12*K(u,(0,0),(.3,1),(.45,0)))
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.2,0,.3)*k; R=R+V(.2,0,.3)*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc
        for i,(g,h,x) in enumerate(zip(s.st,s.hp,(-1,1))):
            d=V(x*.35,.1,1); R=frame(d); g.put(sc,h,R); tip=h+R@V(.035,0,.43); sc.put(s.sp[i],tip,scale=1+.6*S(u*50+i*3)+(.8 if anim in('attack','special') else 0))
            for j in range(4): a=j*pi/2+u*25+i; sc.put(s.sp2[i*4+j],tip+V(.14*C(a),0,.14*S(a)))
    def apply(s,anim,u,yaw):
        super().apply(anim,u,yaw); sc=s.sc; hit=.44 if anim=='attack' else .46
        boom=anim in('attack','special') and u>=hit; f=(u-hit)/(1-hit) if boom else -1; big=1.25 if anim=='special' else 1.
        if boom:
            for o in sc.sc.collection.objects:
                if o.type=='MESH': o.hide_render=True
        sc.G=Rz(yaw); sc.T=V(0,0,0); sc.S=1.
        c=V(0,.3,.75); k=big*(.45+1.3*min(1,f*2.5)) if boom else 0; fade=boom and f<.55
        s.blast.set(sc,c,k*.85,yaw,vis=fade)
        s.boom.set(sc,c,f*1.5,rad=1.8*big,up=1.5,vis=boom); s.smoke.set(sc,c,(f-.3)*1.35,rad=1.0*big,up=1.6,vis=boom); s.deb.set(sc,c,f,rad=2.1*big,up=2.2,vis=boom)
        g=(u-hit)/.45; sc.put(s.wv,V(0,0,0),scale=.4+2.0*max(g,0),vis=anim=='special' and 0<g<1)
class Trumpeter(D):
    ortho=5.0; cz=1.1; size=320; lw=4.2
    def gearup(s):
        horns(s,.36); s.on('pelvis',belt('gold'),(0,0,.08)); s.on('pelvis',cone(.22,.13,.22,'red',n=9),(0,0,-.13)); s.on('chest',cone(.2,.13,.18,'red',n=12),(0,0,-.16))
        s.hn=G(); s.hn.add(capsule(.62,.035,.045,'gold'),(0,0,0)); s.hn.add(obj(*lathe([(.05,0),(.09,.13),(.17,.24),(.31,.33)],18,False),'gold',thick=.025),(0,0,.58)); s.hn.add(torus(.315,.03,'gold'),(0,0,.91)); s.hn.add(ball(.2,'dark',sz=.25,line=0,flat=True),(0,0,.84)); s.hn.add(torus(.11,.028,'gold'),(0,-.09,.22),Ry(pi/2))
        s.cheek=[ball(.12,'demon2') for _ in 'LR']; s.arcs=[Arc('glow',.95) for _ in range(3)]; s.red=[Arc('rage',.95) for _ in range(3)]; s.r=[ring('rage',.85,.09,.03) for _ in range(2)]; s.note=[G() for _ in range(3)]
        for g in s.note: g.add(ball(.09,'eye',sx=1.3,sz=.8,line=0,flat=True)); g.add(box(.03,.03,.34,'eye',(0,0,0),line=0,flat=True),(.1,0,.17)); g.add(box(.14,.03,.06,'eye',line=0,flat=True),(.17,0,.32))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; blow=0; high=0
        if anim=='attack': blow=K(u,(0,0),(.3,1),(.85,1),(1,0))
        if anim=='special': blow=K(u,(0,0),(.25,1),(.9,1),(1,0)); high=blow
        o0=V(.28,.22,.78); d0=V(.3,.45,.8)
        if anim=='walk': o0=V(.30,.16+.06*S(w),.82+.03*S(2*w))
        o1=V(0,.40,1.36+.12*high); d1=V(0,1,.05+.55*high+.05*S(u*30))
        o=o0*(1-blow)+o1*blow; d=d0*(1-blow)+d1*blow; d/=np.linalg.norm(d); s.o,s.d,s.blow=o,d,blow
        P['lean']=.05-.14*high-.06*blow; P['head']=V(.3*high,0,0); 
        if blow>.5: s.stance(P,.5,.2)
        if anim=='death': k=K(u,(0,0),(.5,1)); s.o=o+V(.4,0,0)*k; s.d=V(.8,.2,.3); L=L*(1)+V(-.25,0,.3)*k; return L,s.o
        R=o+d*.12; L=o+d*.38 if blow>.3 else L
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc; s.hn.put(sc,s.hp[1]-s.d*.12,frame(s.d,V(0,0,1)))
        for c,x in zip(s.cheek,(-1,1)): sc.put(c,s.Hd+s.Rh@V(x*.2,.29,-.14),vis=s.blow>.7)
    def fx(s,anim,u,P):
        sc=s.sc; end=s.o+s.d*.9; yawR=I3
        for i in range(3):
            q=(u*3+i/3)%1; on=s.blow>.8 and anim in('attack','special')
            for a,act in((s.arcs[i],anim=='attack'),(s.red[i],anim=='special')):
                a.set(sc,end+V(0,0,0),I3,.18+.75*q,.28+.82*q,-.75,.75,on and act)
        for i,r in enumerate(s.r):
            q=(u*2+i/2)%1; sc.put(r,V(0,0,0),scale=.4+1.4*q,vis=anim=='special' and s.blow>.8)
        for i,n in enumerate(s.note):
            q=(u*2+i/3)%1; n.put(sc,V((i-1)*.6,.7+.5*q,1.2+.9*q+.1*S(q*9+i)),scale=max(.2,S(pi*q)),vis=anim=='attack' and s.blow>.8)
class Medusa(D):
    ortho=4.8; cz=1.15; size=320; lw=4.2; hip=.66
    def gearup(s):
        s.on('pelvis',robe('dark',.42,.14,.74),(0,0,-.62)); s.on('chest',cone(.19,.13,.34,'dark',n=14),(0,0,-.32)); s.on('pelvis',belt('gold',.16),(0,0,.1)); s.on('chest',torus(.14,.03,'gold'),(0,0,-.02))
        s.snk=[Tube(8,lambda t:.075*(1-.3*t),'grass',line=.022) for _ in range(9)]; s.snh=[ball(.1,'grass',sy=1.25,sz=.8,line=.022) for _ in range(9)]; s.se=[ball(.028,'fire2',flat=True,line=0) for _ in range(18)]
        s.gaze=[Tube(2,lambda t:.04+.14*t,'glow',line=0,flat=True) for _ in 'LR']; s.g2=ball(.3,'glow',flat=True,line=0,alpha=.8); s.st=[obj(*lathe([(.07,-.13),(.17,-.04),(.15,.1),(.03,.19)],5),'stone',smooth=False,line=.025) for _ in range(9)]; s.r=ring('grass',.9,.14,.02)
    def mkeyes(s): return [prism([(-.09,.05),(.09,-.015),(.06,-.055),(-.065,-.048)],.05,'glow',line=.012,flat=True) for _ in 'LR']
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.34,.18,.82+.02*S(w)); R=V(.34,.18,.82+.02*S(w)); s.gz=0; s.wild=0
        if anim=='walk': L=V(-.36,.14-.1*C(w),.8); R=V(.36,.14+.1*C(w),.8)
        if anim=='attack':
            k=K(u,(0,0),(.35,1),(.85,1),(1,0)); R=R*(1-k)+V(.62,.25,1.25)*k; L=L*(1-k)+V(-.62,.25,1.25)*k; P['lean']=.05+.18*k; s.gz=K(u,(0,0),(.38,0),(.52,1),(.85,1),(.95,0)); s.wild=k
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.85,1),(1,0)); s.wild=k; R=R*(1-k)+V(.2,.75,1.2)*k; P['lean']=.05+.3*k; L=L*(1-k)+V(-.6,.1,1.1)*k
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,0,.3)*k; R=R+V(.3,0,.3)*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        for i in range(9):
            a=i*2*pi/9+.35; lift=.55+.3*((i*4)%3)/2
            base=V(.28*S(a),.28*C(a),.20)
            if C(a)>.6: base=V(.28*S(a),.20*C(a),.30)
            strike=1 if (anim=='special' and i in(0,8,1)) else 0; wd=S(w*2+i*1.7)
            pts=[]
            for j in np.linspace(0,1,8):
                r=.30*j+.20*s.wild*j
                p=base+V(S(a)*r+.09*S(j*7+w+i)*j*C(a),C(a)*r-.09*S(j*7+w+i)*j*S(a),lift*S(j*2.4)*.55+.06*wd*j)
                if strike: q=K(u,(0,0),(.3,0),(.55,1),(.75,1),(1,0)); p=p+V(-S(a)*.2*j,1.25*q*j*j,-.35*q*j)
                pts.append(s.Hd+s.Rh@p)
            s.snk[i].set(pts); sc.put(s.snk[i],V(0,0,0)); d=pts[-1]-pts[-2]; d/=np.linalg.norm(d)+1e-6; R=frame(d,V(0,0,1)); h=pts[-1]+d*.07; sc.put(s.snh[i],h,s.Rh@Rz(-a))
            F=s.Rh@Rz(-a)
            for k,x in enumerate((-1,1)): sc.put(s.se[i*2+k],h+F@V(x*.052,.11,.035))
    def fx(s,anim,u,P):
        sc=s.sc; tgt=V(0,2.1,.7)
        for i,(t,x) in enumerate(zip(s.gaze,(-1,1))):
            on=s.gz>.05 and anim=='attack'; a=s.Hd+s.Rh@V(x*.19,.36,-.02)
            if on: t.set([a,a+(tgt+V(x*.25,0,0)-a)*s.gz])
            sc.put(t,V(0,0,0),vis=on)
        sc.put(s.g2,tgt,scale=max(.1,s.gz),vis=anim=='attack' and s.gz>.7)
        f=(u-.55)/.4
        for i,o in enumerate(s.st): a=i*2*pi/9; sc.put(o,tgt+V(.55*C(a),.55*S(a),-.62+.1*S(i*3)),Rz(i)@Rx(.2*S(i)),scale=max(.1,min(1,f*4)),vis=anim=='attack' and f>0)
        sc.put(s.r,V(0,1.4,0),scale=max(.2,f),vis=anim=='special' and 0<f<1)
class Necromancer(D):
    ortho=4.8; cz=1.15; size=320; lw=4.2; hip=.64
    def gearup(s):
        s.on('head',hood('dark'),(0,-.01,0),Rx(.14)); s.on('head',ball(.37,'eye',sy=.62,flat=True,line=.02),(0,.28,-.07))
        s.on('pelvis',robe('dark',.46,.16,.74),(0,0,-.6)); s.on('chest',cone(.21,.15,.4,'dark',n=14),(0,0,-.36)); s.on('pelvis',belt('rope',.18),(0,0,.1)); s.on('chest',cone(.34,.13,.22,'demon',n=12),(0,0,-.14))
        s.bk=G(); 
        for x in(-1,1): s.bk.add(box(.26,.06,.36,'demon2'),(x*.13,0,0),Rz(x*.35)); s.bk.add(box(.22,.05,.31,'bone',line=.015),(x*.12,-.035,0),Rz(x*.35))
        s.aur=ball(.3,'demon2',flat=True,alpha=.3,line=0); s.wisp=[flamet('demon2',.09) for _ in range(5)]; s.circ=[ring('demon2',.95,.07,.03),ring('rage',.9,.05,.035)]
        s.star=[box(.055,2.0,.008,'demon2',(0,0,.03),line=0,flat=True) for _ in range(3)]; s.skulls=[G() for _ in range(3)]
        for g in s.skulls:
            g.add(ball(.19,'bone')); g.add(box(.2,.18,.12,'bone',line=.022),(0,.05,-.16))
            for x in(-1,1): g.add(ball(.055,'eye',sy=.5,line=0,flat=True),(x*.075,.175,0))
    def eyeset(s,Hd,Rh,closed=False):
        for e,x in zip(s.eyes,(-1,1)): s.sc.put(e,Hd+Rh@V(x*.17,.515,-.07),Rh@np.diag([-x*1.,1,1 if not closed else .25]))
    def arms_(s,anim,u,P,L,R):
        w=2*pi*u; L=V(-.26,.44,.90+.02*S(w)); R=V(.38,.16,.72)
        if anim=='walk': R=V(.38,.14+.12*C(w),.74)
        if anim=='attack':   # 소환
            k=K(u,(0,0),(.3,1),(.8,1),(1,0)); R=R*(1-k)+V(.45,.45,1.35+.25*K(u,(.3,0),(.5,1),(.7,0)))*k; P['lean']=-.08*k
        if anim=='special':
            k=K(u,(0,0),(.3,1),(.85,1),(1,0)); R=R*(1-k)+V(.42,.1,1.75)*k; L=L*(1-k)+V(-.42,.1,1.75)*k; P['head']=V(.25*k,0,0)
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.3,-.2,.2)*k; R=R+V(.3,0,.3)*k
        return L,R
    def weapons(s,anim,u,P):
        sc=s.sc; b=s.hp[0]+V(0,.03,.20)
        if anim=='death': b=V(-.75,.4,max(.15,1.0-1.2*u))
        s.bk.put(sc,b,Rx(-.55)); sc.put(s.aur,b+V(0,.12,0),scale=1+.15*S(u*4*pi),vis=anim!='death')
    def fx(s,anim,u,P):
        sc=s.sc; w=2*pi*u
        for i,t in enumerate(s.wisp):
            a=w+i*2*pi/5; p=V(.75*C(a),.75*S(a),.35+.2*S(a*2)); on=anim!='death'
            if anim=='attack' and u>.4: p=V(.3*C(a*3),1.25+.3*S(a*3),.1+.3*i*.2)
            fset(sc,t,p,.3 if anim in('idle','walk') else .55,w*3+i,vis=on and (i<2 or anim in('attack','special')))
        g=K(u,(0,0),(.3,0),(.55,1),(.85,1),(1,0)); on=anim=='attack' and g>.02; c=V(0,1.35,0)
        for r in s.circ: sc.put(r,c,scale=max(.05,g*.85),vis=on)
        for i,b in enumerate(s.star): sc.put(b,c,Rz(i*pi/3+u*3),scale=max(.05,g*.8),vis=on)
        sc.put(s.skulls[0].p[0][0],V(0,0,0),vis=False)
        for i,sk in enumerate(s.skulls):
            a=i*2*pi/3+w
            if anim=='special': q=K(u,(0,0),(.35,1),(.9,1),(1,0)); sk.put(sc,V(1.0*C(a)*q,1.0*S(a)*q,1.2+.9*q+.1*S(a*2)),Rz(pi-s.sc_yaw),scale=max(.1,q),vis=q>.05)
            elif anim=='attack' and i==0: q=K(u,(0,0),(.45,0),(.7,1)); sk.put(sc,c+V(0,0,-.1+.55*q),Rz(pi-s.sc_yaw),scale=max(.1,q),vis=.45<u<.95)
            else: sk.put(sc,V(0,0,0),vis=False)
        pass
    def apply(s,anim,u,yaw): s.sc_yaw=yaw; super().apply(anim,u,yaw)
UNITS=dict(Slave=Slave,Gluttony=Gluttony,Corpse=Corpse,BaseCorpse=BaseCorpse,Harpooner=Harpooner,Bomber=Bomber,Trumpeter=Trumpeter,Medusa=Medusa,Necromancer=Necromancer)
