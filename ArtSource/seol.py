"""New-year (설날) skins: hanbok-style costumes, their own motion and death per race.
python seol.py test NAME... | bake NAME..."""
import sys,math,numpy as np
import kit,xmas,common
from kit import *
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
xmas.R=xmas.R.replace('/Xmas','/Seol')
xmas.BASE_PAL.update({k:(v,v) for k,v in dict(sred='#d8343c',sblue='#2456b8',sgreen='#2f9a5c',syellow='#ffd23a',swhite='#fbf7ee',sblack='#2a2630',
    spink='#ff9ab8',sgold='#ffc53a',swood='#a86b3a',shanji='#fff1cf').items()})
kit.PAL.update(xmas.BASE_PAL)
xmas.SWAP=dict(humanic=dict(cloth='#2f62c4',cloth2='#d8343c',leather='#5a3550',roof='#31456e'),
               demonic=dict(demon='#6b3f8f',demon2='#8e62b0',red='#e2402f',horn='#ffd23a'),
               angelic=dict(ivory='#fff4ea',aqua='#ff9ab8',glow='#fff0c0',gold='#ffc53a'))
Part=xmas.Part
def ring(r,w,col,n=22): return obj(*lathe([(r+w*C(q),w*S(q)) for q in np.linspace(0,2*pi,9)],n,False),col)
def gat(r):
    h=Part()
    h.add(obj(*lathe([(r*.55,0),(r*1.22,-r*.04),(r*1.22,r*.04),(r*.55,r*.08)],26,False),'sblack'),(0,0,r*1.02))
    h.add(cone(r*.62,r*.48,r*.72,'sblack',n=18),(0,0,r*1.04))
    h.add(ring(r*.6,r*.07,'sred'),(0,0,r*1.14))
    for x in(-1,1):
        for i,z in enumerate((.82,.5,.16,-.2,-.55)): h.add(ball(r*.085,('sred','syellow')[i%2],line=.014,n=8),(x*r*.93,r*.3,r*z))
    return h
def dokkaebi(r):
    h=Part()
    h.add(cone(r*.3,0,r*1.15,'syellow',n=8,smooth=False),(0,r*.12,r*.82))
    for x in(-1,1): h.add(cone(r*.17,0,r*.6,'syellow',n=8,smooth=False),(x*r*.66,0,r*.6),Ry(x*.6))
    for i,z in enumerate((.95,1.12)): h.add(ring(r*(.24-.09*i),r*.05,'sred',14),(0,r*.12,r*z))
    for i in range(9):   # flame-like tufts round the back
        a=pi*.55+pi*.9*i/8; c=('sgreen','sblue','sred')[i%3]
        h.add(cone(r*.24,0,r*.62,c,n=6,smooth=False),(r*.82*S(a),r*.82*C(a),r*.28),frame(V(S(a),C(a),.75)))
    return h
def jokduri(r):
    h=Part()
    h.add(cone(r*.42,r*.56,r*.45,'sblack',n=6,smooth=False),(0,0,r*.78))
    h.add(ball(r*.17,'sred'),(0,0,r*1.3))
    for a,c in((0,'syellow'),(pi/2,'sgreen'),(pi,'spink'),(-pi/2,'sblue')): h.add(ball(r*.12,c,line=.016,n=8),(r*.34*S(a),r*.34*C(a),r*1.24))
    h.add(capsule(r*2.3,r*.06,r*.06,'sgold'),(-r*1.15,-r*.35,r*.62),Ry(pi/2))
    for x in(-1,1): h.add(ball(r*.14,'sred'),(x*r*1.2,-r*.35,r*.62))
    return h
def goreum(r,col,col2,bell=False):
    """white collar band and two hanging ribbons"""
    h=Part(); h.add(ring(r*.56,r*.14,'swhite'),(0,0,-r*.9))
    h.add(ball(r*.15,col),(r*.1,r*.66,-r*.98))
    t=Part()
    for i,(x,L) in enumerate(((-.14,1.15),(.14,.9))):
        t.add(box(r*.24,r*.08,r*L,col,(r*x*1.3,0,-r*L*.5))); t.add(box(r*.26,r*.1,r*.13,col2,(r*x*1.3,0,-r*L*.92)))
    h.tail=t; return h
# the base code asks for these by race
xmas.santa=gat; xmas.antlers=dokkaebi; xmas.wreath=jokduri
xmas.scarf=lambda r,col,col2,bell=False: goreum(r,*{('xgreen','xwhite'):('sred','syellow'),('xred','xwhite'):('syellow','sred'),('xwhite','xice'):('spink','sblue')}[(col,col2)])
class Confetti:
    """five-colour paper bits instead of snow"""
    def __init__(c,n,r,col,flat=False,line=.02): c.b=[common.Burst(5,r*1.05,k,True) for k in('sred','syellow','sgreen','spink')]
    def set(c,sc,p,f,rad=1.,up=.8,vis=True):
        for i,b in enumerate(c.b): b.set(sc,p,f-.04*i,rad*(1-.14*i),up*(1+.12*i),vis)
class Pouch:
    """복주머니 pops up and spills coins"""
    def __init__(g,sc):
        g.p=[(ball(.4,'sred',sz=.85),V(0,0,.34)),(ring(.2,.055,'sgold'),V(0,0,.66)),(cone(.17,.3,.24,'sred',n=10,smooth=False),V(0,0,.66)),
             (ball(.11,'sgold',sy=.35),V(0,.39,.36)),(ball(.07,'sgreen'),V(-.24,.14,.66)),(ball(.07,'syellow'),V(.24,.14,.66))]
        g.coins=common.Burst(12,.1,'sgold',line=.024)
    def put(g,sc,k,u):
        v=k>0; s=max(.02,k)
        for o,p in g.p: sc.put(o,p*s,scale=s,vis=v)
        g.coins.set(sc,V(0,0,.85),(u-.66)*2.4,rad=.95,up=1.2,vis=v)
class Yut:
    """four 윷 sticks are tossed and land"""
    def __init__(g,sc):
        g.s=[(capsule(.62,.085,.085,'swood'),[box(.05,.02,.1,'sblack',(0,.09,z),line=0) for z in(.14,.3,.46)]) for _ in range(4)]
    def put(g,sc,k,u):
        v=k>0; t=min(1,max(0,(u-.42)/.45))
        for i,(o,marks) in enumerate(g.s):
            a=i*1.7+.6; land=V(.5*C(a),.4*S(a),.1)
            p=V(land[0]*(.3+.7*t),land[1]*(.3+.7*t),.1+1.5*S(pi*t)*(1+.12*i)); R_=Rz(a)@Ry(pi/2*min(1,t*1.1)+(1-t)*t*14)
            base=p-R_@V(0,0,.31)
            sc.put(o,base,R_,vis=v)
            for m in marks: sc.put(m,base,R_,vis=v)
class Kite:
    """a 방패연 rises with its tails"""
    def __init__(g,sc):
        g.k=[(box(.62,.06,.82,'shanji'),V(0,0,0)),(box(.62,.07,.17,'sred'),V(0,0,.34)),(ring(.15,.04,'sblue'),V(0,.05,0)),
             (box(.17,.07,.26,'sblue'),V(-.2,0,-.27)),(box(.17,.07,.26,'syellow'),V(.2,0,-.27))]
        g.t=[ball(.075,c,line=.016,n=8) for c in('sred','syellow','sgreen','sblue')*3]
    def put(g,sc,k,u):
        v=k>0; t=max(0,(u-.45)/.55); c=V(.2*S(t*7),0,.8+1.2*t); R_=Ry(.3*S(t*9)); s=max(.05,k*(1-.3*t))
        for i,(o,p) in enumerate(g.k): sc.put(o,c+R_@p*s,R_@Rx(pi/2) if i==2 else R_,scale=s,vis=v)
        for i,o in enumerate(g.t):
            j=i//2; x=-.22 if i%2==0 else .22
            sc.put(o,c+V(x+.1*S(t*14+j+i),0,-.5-.13*j)*s,scale=s*(1-.08*j),vis=v)
xmas.Burst=Confetti
xmas.OUTFIT=lambda un,n,r: xmas.outfits.Outfit(un,'hanbok',r,n in xmas.SKIRT)
xmas.REVEAL=dict(humanic=Pouch,demonic=Yut,angelic=Kite)
class Skin(xmas.Skin):
    def motion(k,anim,u,yaw):
        w=2*pi*u; lift=roll=pitch=turn=0.; sq=1.; a=.35 if k.heavy else 1.; r=k.race
        spin=not k.rig
        if anim=='idle':
            if r=='humanic': beat=abs(S(w*2)); lift=.07*beat*a; roll=.09*S(w)*a                 # 어깨춤
            elif r=='demonic': crouch=max(0,S(w*2)); sq=1-.11*crouch*a; turn=.2*S(w)*a          # 사자춤
            else: lift=.1+.05*S(w); turn=.38*S(w); roll=.05*C(w)                                # 부채춤
        elif anim=='walk':
            if r=='humanic': lift=.1*abs(S(w))*a; roll=.15*S(w)*a; turn=.12*S(w)*a
            elif r=='demonic': lift=.24*abs(S(w))*a; turn=.24*S(w)*a; sq=1-.1*(1-abs(S(w)))**3*a
            else: lift=.17+.06*S(w); turn=.25*S(w); roll=.08*C(w)*a
        elif anim=='attack':
            strike=float(kf(u,(0,0),(.3,0),(.5,1),(.75,0),(1,0)))
            if r=='humanic': lift=.14*strike*a; roll=.2*float(kf(u,(0,0),(.3,-1),(.55,1),(1,0)))*a
            elif r=='demonic': lift=.34*strike*a; pitch=.2*strike*a
            else: lift=.12+.14*strike; turn=-2*pi*float(kf(u,(0,0),(.2,0),(.6,1),(1,1))) if spin else 0
        elif anim=='special':
            if r=='humanic': lift=.26*abs(S(w*2))*a; turn=2*pi*u if spin else 0
            elif r=='demonic': roll=.24*S(w*2)*a; lift=.18*abs(S(w*2))*a; sq=1-.08*max(0,-S(w*4))
            else: lift=.14+.3*S(pi*u); turn=-4*pi*u if spin else .3*S(w)
        if k.air: lift*=.6
        return lift,roll,pitch,turn,sq
xmas.Skin=Skin
if __name__=='__main__':
    if sys.argv[1]=='test': xmas.test(sys.argv[2:]); Image.open('/home/user/art/xmas_test.png').save('/home/user/art/seol_test.png')
    else:
        for n in sys.argv[2:]: xmas.bake(n)
