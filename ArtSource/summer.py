"""summer-holiday (바캉스) skins: beach clothes, swim rings, straw hats; splashes instead of snow. imported by skinbake.py"""
import math,numpy as np
import kit,xmas,common,outfits,detail
from detail import *
from holiday import place
from kit import *
pi=math.pi; S=math.sin; C=math.cos
xmas.R=xmas.R.replace('/Xmas','/Summer')
xmas.BASE_PAL.update({k:(v,v) for k,v in dict(wred='#ff5a5f',wblue='#2bb6e0',wteal='#1fc7a8',wyellow='#ffd83d',wwhite='#ffffff',worange='#ff9438',
    wpink='#ff86b8',wgreen='#3fae55',wleaf='#2f8f46',wblack='#24222b',wstraw='#e8bd68',wstraw2='#c99442',wsand='#f1d39a',wbrown='#8a5a34',wwater='#9fe4ff',wlens='#24344f').items()})
xmas.BASE_PAL.update({k:(v,v) for k,v in dict(steel='#7fe3ff',steel2='#ffb03a',iron='#2bb6e0',wood='#ffcf4a',leather='#ff7a6b',gold='#ffd83d').items()})
kit.PAL.update(xmas.BASE_PAL)
xmas.SWAP=dict(humanic=dict(cloth='#2bb6e0',cloth2='#ff5a5f',leather='#a9713f',roof='#ff8a3d'),
               demonic=dict(demon='#8a58b8',demon2='#b07ad6',red='#ff5a5f',horn='#fff0c2'),
               angelic=dict(ivory='#fffaf0',aqua='#48d6f0',glow='#fff6c4',gold='#ffc23c'))
Part=xmas.Part
def flower(h,r,pos,col,R=None):
    R=np.eye(3) if R is None else R
    for i in range(5): a=2*pi*i/5; h.add(ball(r*.62,col,sy=.45,line=.012,n=8),V(*pos)+R@V(r*.62*S(a),0,r*.62*C(a)),R)
    h.add(ball(r*.42,'wyellow',line=.008,n=8),V(*pos)+R@V(0,r*.3,0),R)
def shades(h,r,col='wlens',rim='wblack'):
    for x in(-1,1):
        h.add(ball(r*.3,col,sy=.28,sz=.78,n=14),(x*r*.37,r*.95,r*.08)); h.add(ball(r*.06,'wwhite',sy=.3,line=0,flat=True),(x*r*.45,r*1.05,r*.17))
        h.add(capsule(r*.95,r*.045,r*.045,rim),(x*r*.66,r*.9,r*.14),Rx(pi/2)@Rz(0))
    h.add(box(r*.22,r*.07,r*.07,rim),(0,r*1.0,r*.18))
def straw(h,r,wide=1.45,ribbon='team'):
    h.add(obj(*lathe([(r*.6,0),(r*wide,-r*.1),(r*wide,-r*.02),(r*.6,r*.1)],26,False),'wstraw'),(0,0,r*.86))
    h.add(ball(r*.68,'wstraw',sz=.78),(0,0,r*.95)); h.add(ring(r*.68,r*.09,ribbon),(0,0,r*.98)); h.add(ring(r*wide*.9,r*.035,'wstraw2',26),(0,0,r*.8))
def visor(h,r,col):
    h.add(ball(r*.86,col,sz=.6),(0,0,r*.66)); h.add(prism([(-r*.7,0),(r*.7,0),(r*.45,r*.62),(-r*.45,r*.62)],r*.09,col),(0,r*.55,r*.74),Rx(-pi/2+.12)); h.add(ball(r*.12,'wwhite'),(0,0,r*1.2))
def snorkel(h,r):
    for x in(-1,1): h.add(ring(r*.27,r*.07,'wred',14),(x*r*.33,r*.98,r*.45),Rx(pi/2)); h.add(ball(r*.24,'wwater',sy=.3,line=0),(x*r*.33,r*.96,r*.45))
    h.add(ring(r*.98,r*.07,'wred'),(0,0,r*.45))
    h.add(capsule(r*1.3,r*.11,r*.11,'wyellow'),(r*1.08,0,r*.2)); h.add(ball(r*.15,'wred'),(r*1.08,0,r*1.55))
def pineapple(h,r):
    h.add(ball(r*.7,'wyellow',sz=.85),(0,0,r*.95))
    for i in range(10): a=2*pi*i/10; h.add(ball(r*.08,'worange',line=.008,n=8),(r*.7*S(a),r*.7*C(a),r*(.85+.22*(i%2))))
    for i in range(7):
        a=2*pi*i/7; d=V(S(a)*.7,C(a)*.7,1); h.add(cone(r*.2,0,r*.9,'wleaf',n=6,smooth=False),(r*.2*S(a),r*.2*C(a),r*1.4),frame(d))
    h.add(cone(r*.18,0,r*.95,'wgreen',n=6,smooth=False),(0,0,r*1.45))
def floppy(h,r,col):
    vs,fs=lathe([(r*.6,r*.1),(r*1.15,0),(r*1.6,-r*.22)],28,False)
    vs=[(x,y,z+(r*.09*S(5*math.atan2(y,x)) if math.hypot(x,y)>r*1.3 else 0)) for x,y,z in vs]
    h.add(obj(vs,fs,col,thick=.04),(0,0,r*.78)); h.add(ball(r*.66,col,sz=.8),(0,0,r*.95)); h.add(ring(r*.66,r*.13,'team'),(0,0,r*.98))
    flower(h,r*.3,(r*.45,r*.55,r*1.02),'wpink')
def headgear(r):
    h=Part(); ro=detail.role()
    if ro=='worker': straw(h,r); 
    elif ro=='melee': shades(h,r); h.add(ring(r*.92,r*.14,'team'),(0,0,r*.5)); h.add(box(r*.24,r*.08,r*.65,'team',(0,0,-r*.25)),(r*.2,-r*.95,r*.5),Rx(-.5))
    elif ro=='tank': snorkel(h,r)
    elif ro=='pole': visor(h,r,'team'); shades(h,r,'worange')
    elif ro=='ranged': straw(h,r,1.25,'team'); shades(h,r)
    elif ro=='caster': floppy(h,r,'wpink' if detail.cur[0] in('Healer','Succubus','Medusa','Choir','Seraph') else 'wteal' if detail.cur[0] not in('Mage',) else 'wred')
    else: pineapple(h,r); shades(h,r,'wred','wyellow')
    return h
def angel_head(r):
    h=Part(); ro=detail.role()
    cols=('wpink','wyellow','wred','wwhite','worange')
    h.add(ring(r*.68,r*.13,'team'),(0,0,r*.8))
    for i in range(6): a=2*pi*i/6; flower(h,r*.19,(r*.72*S(a),r*.72*C(a),r*.9),cols[i%5],Rz(-a))
    h.add(shell(r*.34,'wpink'),(-r*.62,r*.5,r*1.08),Ry(-.5))
    if ro in('melee','pole','ranged','worker','leader'): shades(h,r,'wblue' if ro!='leader' else 'wred','wyellow')
    return h
def demon_head(r):
    h=headgear(r)
    if detail.role() in('worker','tank','caster'): shades(h,r,'wlens','worange')
    if detail.role() in('melee','tank','caster'): 
        for x in(-1,1): h.add(cone(r*.18,0,r*.62,'horn',n=8),(x*r*.82,0,r*.55),Ry(x*.75))
    return h
def lei(r,col,col2,bell=False):
    h=Part()
    for i in range(12): a=2*pi*i/12; h.add(ball(r*.19,('wpink','wyellow','wwhite',col)[i%4],sz=.75,line=.016,n=8),(r*.66*S(a),r*.66*C(a),-r*(.9+.1*C(a))))
    h.tail=None; return h
xmas.santa=headgear; xmas.antlers=demon_head; xmas.wreath=angel_head
xmas.scarf=lambda r,col,col2,bell=False: lei(r,{'xgreen':'wred','xred':'worange','xwhite':'wblue'}[col],'wwhite')
SUIT=dict(humanic=('wred','wwhite','wred'),demonic=('wblack','worange','wteal'),angelic=('wwhite','wblue','wwhite'))
def shell(r,col):
    """a fan-shaped seashell"""
    return prism([(0,-r*.6)]+[(r*S(a),r*C(a)*.85) for a in np.linspace(-1.25,1.25,7)],r*.34,col,line=.016)
class Beach:
    """rash guard and swim shorts (skirted units get a swim skirt); lifeguard, tube-and-shades or seashell look by race"""
    def __init__(o,un,n,race):
        o.p=[]; arms,legs,body,L,R=outfits.limbs(un)
        if body is None: return
        fat=R>.5; top=R*.98 if fat else R*.72
        if fat: L*=.66
        def on(src,*parts):
            for p in parts: o.p.append((p,src))
        main,trim,short=SUIT[race]; tube,band=outfits.tube,outfits.band
        skirt=n in xmas.SKIRT
        if skirt: on(body,tube(R*1.5 if not fat else R*1.1,top*1.02,-.3,L*.3,short),band(R*1.45 if not fat else R*1.08,.035,-.27,trim))
        else: on(body,tube(R*1.14,top*1.05,-.14,L*.25,short),band(R*1.12,.03,-.1,trim))
        on(body,tube(top*1.13,top*.95,L*.2,L+.03,main),band(top*.96,.028,L+.02,trim))
        on(body,band(top*1.17 if not fat else top*1.14,max(.045,R*.17) if not fat else .08,L*.3,'team'))
        y=top*1.05
        for x in(-1,1): on(body,*place([(box(top*.12,top*.1,L*.72,trim,line=0),(x*top*.9,y*.42,L*.6))]))
        if race=='humanic':   # lifeguard: white cross and a whistle
            on(body,*place([(box(top*.62,top*.12,top*.2,'wwhite',line=.012),(0,y,L*.68)),(box(top*.2,top*.13,top*.62,'wwhite',line=0),(0,y+top*.01,L*.68)),
                            (ball(top*.17,'wyellow',sx=1.3,n=10),(top*.36,y*1.04,L*.3))]))
        elif race=='angelic':
            sh=shell(top*.34,'wpink'); on(body,*place([(sh,(0,y*1.04,L*.66))]))
            for i in range(7): a=-1.2+i*.4; on(body,*place([(ball(top*.11,'wwhite' if i%2 else 'wpink',n=8,line=.012),(y*S(a),y*C(a),L*.3-.02*C(a)))]))
        else: on(body,band(top*1.14,.045,L*.5,'worange'))
        if arms:
            limbset,r,ln=arms
            for up,low,hand in limbset: on(up,capsule(ln[0]*.62,r*1.75,r*1.7,main),band(r*1.66,r*.32,ln[0]*.62,trim,14))
        if legs:
            limbset,r,ln=legs
            for up,low,foot in limbset:
                if not skirt: on(up,capsule(ln[0]*.72,r*1.62,r*1.55,short),band(r*1.5,r*.3,ln[0]*.72,trim,14))
                on(foot,*place([(ball(r*1.75,'wyellow',sy=1.7,sz=.34),(0,0,-r*.55)),(ball(r*.5,'wred',sx=2.4,sy=.6),(0,r*.6,r*.35))]))
        if detail.ROLE.get(n) in(('worker','tank','caster','melee','leader') if race=='demonic' else ('worker','tank','caster')) and not (skirt and n!='Healer'):
            rad=R*1.62 if not fat else R*1.28; z=L*.12 if not fat else L*.34; w=max(.07,R*.36) if not fat else .12
            cols=('team','wwhite')
            for i in range(8): on(body,arc(rad,w,2*pi*i/8,2*pi*(i+1)/8,cols[i%2],z))
            if race=='humanic' and detail.ROLE.get(n)=='worker':
                on(body,*place([(ball(w*1.3,'wyellow'),(0,rad,z+w)),(ball(w*.9,'wyellow'),(0,rad+w*.5,z+w*2.4)),(cone(w*.45,0,w*.9,'worange',n=8),(0,rad+w*1.3,z+w*2.2)),
                               (ball(w*.22,'wblack',line=0,n=8),(w*.45,rad+w*1.2,z+w*2.8)),(ball(w*.22,'wblack',line=0,n=8),(-w*.45,rad+w*1.2,z+w*2.8))]))
        if detail.ROLE.get(n) in('ranged','pole'):   # a surfboard slung on the back
            y=-R*1.4
            on(body,*place([(ball(R*.62,'wyellow',sy=.22,sz=3.0),(0,y,L*.62)),(ball(R*.16,'wred',sy=.3,sz=10.5),(0,y-R*.1,L*.62))]))
    set=outfits.Outfit.set
xmas.OUTFIT=lambda un,n,r: Beach(un,n,r)
class Splash:
    def __init__(c,n,r,col,flat=False,line=.02): c.b=[common.Burst(6,r*1.25,k,True) for k in('wwater','wwhite','wblue')]
    def set(c,sc,p,f,rad=1.,up=.8,vis=True):
        for i,b in enumerate(c.b): b.set(sc,p,f-.05*i,rad*(1-.18*i),up*(1.1+.2*i),vis)
class Castle:
    """a sand castle builds itself"""
    def __init__(g,sc):
        g.p=[(cone(.62,.5,.3,'wsand',n=20),V(0,0,0))]
        for x,y in((-.34,-.2),(.34,-.2),(-.34,.24),(.34,.24)):
            g.p+=[(cone(.15,.13,.62,'wsand',n=12),V(x,y,0)),(cone(.17,0,.24,'wred' if x<0 else 'wblue',n=12),V(x,y,.62))]
        g.p+=[(cone(.24,.2,.72,'wsand',n=14),V(0,0,.1)),(box(.14,.04,.24,'wbrown'),V(0,.52,.14)),(capsule(.44,.025,.025,'wbrown'),V(0,0,.8)),(prism([(0,0),(.34,-.09),(0,-.18)],.03,'wyellow'),V(.02,0,1.24))]
    def put(g,sc,k,u):
        for o,p in g.p: sc.put(o,p*max(.02,k),scale=max(.02,k),vis=k>0)
class Melon:
    """a watermelon splits in two"""
    def __init__(g,sc):
        g.h=[[(ball(.46,'wgreen',sx=.5),V(0,0,0)),(ball(.4,'wred',sx=.2,line=.012),V(.2,0,0))]+[(ball(.04,'wblack',line=0,n=8),V(.3,a,b)) for a,b in((-.14,.08),(.12,.14),(.02,-.12),(.2,-.04),(-.2,-.08))] for _ in 'LR']
        g.bits=common.Burst(10,.09,'wred',line=.022)
    def put(g,sc,k,u):
        v=k>0; s=max(.02,k); t=min(1,max(0,(u-.66)/.2))
        for i,half in enumerate(g.h):
            d=-1 if i==0 else 1; R_=Rz(pi if d>0 else 0)@Ry(.9*t); base=V(d*(.22+.34*t),0,.46-.12*t)
            for o,p in half: sc.put(o,(base+R_@p)*s,R_,scale=s,vis=v)
        g.bits.set(sc,V(0,0,.55),(u-.66)*2.6,rad=.9,up=1.1,vis=v)
class Parasol:
    """a beach parasol spins up into the sky"""
    def __init__(g,sc):
        g.pole=capsule(1.3,.04,.04,'wwhite'); g.seg=[]
        for i in range(8):
            a0,a1=2*pi*i/8,2*pi*(i+1)/8; pts=[(0,0,.34),(.78*C(a0),.78*S(a0),0),(.78*C((a0+a1)/2),.78*S((a0+a1)/2),-.03),(.78*C(a1),.78*S(a1),0)]
            g.seg.append(obj(pts,[(0,1,2,3)],'wpink' if i%2==0 else 'wwhite',smooth=False,thick=.035,line=.025))
        g.tip=ball(.09,'wyellow'); g.balls=[ball(.11,c,line=.02) for c in('wred','wblue','wyellow')]
    def put(g,sc,k,u):
        v=k>0; t=max(0,(u-.45)/.55); s=max(.05,k*(1-.35*t)); z=.2+1.5*t; R_=Rz(t*11)@Ry(.22)
        sc.put(g.pole,V(0,0,z-.2),R_,scale=s,vis=v)
        for o in g.seg: sc.put(o,V(0,0,z-.2)+R_@V(0,0,1.15)*s,R_,scale=s,vis=v)
        sc.put(g.tip,V(0,0,z-.2)+R_@V(0,0,1.52)*s,scale=s,vis=v)
        for i,o in enumerate(g.balls):
            a=t*7+i*2.1; sc.put(o,V(.7*C(a),.7*S(a),.12+.7*abs(S(t*9+i))),scale=max(.05,k),vis=v)
xmas.Burst=Splash
xmas.REVEAL=dict(humanic=Castle,demonic=Melon,angelic=Parasol)
class Skin(xmas.Skin):
    def motion(k,anim,u,yaw):
        w=2*pi*u; lift=roll=pitch=turn=0.; sq=1.; a=.35 if k.heavy else 1.; r=k.race; spin=not k.rig
        if anim=='idle':
            if r=='humanic': roll=.11*S(w)*a; turn=.16*S(w)*a; sq=1-.05*abs(C(w))*a          # hula
            elif r=='demonic': lift=.09*max(0,S(w*2))*a; sq=1-.09*max(0,-S(w*2))*a; roll=.07*S(w)*a
            else: lift=.12+.09*S(w); roll=.1*S(w); turn=.2*S(w)                               # floating on a wave
        elif anim=='walk':
            if r=='humanic': lift=.12*abs(S(w))*a; roll=.2*S(w)*a; sq=1-.06*(1-abs(S(w)))**2*a  # waddle in the ring
            elif r=='demonic': lift=.17*abs(S(w))*a; turn=.3*S(w)*a
            else: lift=.18+.08*S(w*2); roll=.16*S(w)*a; pitch=.1*a
        elif anim=='attack':
            strike=float(kf(u,(0,0),(.3,0),(.5,1),(.75,0),(1,0))); wind=float(kf(u,(0,0),(.3,1),(.5,0),(1,0)))
            lift=(.26 if r!='angelic' else .14)*strike*a+(.1 if r=='angelic' else 0); pitch=(.18*strike-.14*wind)*a; sq=1+.07*wind*a-.1*strike*a
        elif anim=='special':
            if r=='humanic': lift=.24*S(pi*u)*a; roll=.24*S(w*2)*a; turn=2*pi*u if spin else 0      # surfing
            elif r=='demonic': lift=.2*abs(S(w*2))*a; turn=.4*S(w*2); roll=.16*S(w*3)*a
            else: lift=.16+.28*S(pi*u); turn=2*pi*u if spin else .3*S(w); roll=.14*S(w)
        if k.air: lift*=.6
        return lift,roll,pitch,turn,sq
