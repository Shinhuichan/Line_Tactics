"""Christmas skins, one per race: python xmas.py test NAME... | bake NAME...
Same models and canvases scale as the base art; adds costumes, its own body motion and death."""
import sys,os,math,numpy as np,bpy
from mathutils import Matrix
import kit,all,units,outfits
from kit import *
from common import Burst
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos; I3=np.eye(3)
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Units/Xmas'
K=1.16   # canvas margin for hats and hops; the runtime table multiplies ortho by the same
kit.PAL.update({k:(v,v) for k,v in dict(xred='#d8343c',xgreen='#2f8a52',xwhite='#ffffff',xgold='#ffc93c',xbrown='#8a5a34',
                                        xsnow='#eef8ff',xice='#8fd6ff',xcoal='#26222c').items()})
SWAP={'humanic':dict(cloth='#d8343c',cloth2='#2f7d4a',leather='#6a3b26',roof='#c6363c'),
      'demonic':dict(demon='#3f6d58',demon2='#63957a',red='#e0323f',horn='#f3e2c0'),
      'angelic':dict(ivory='#eef7ff',aqua='#7fd0ff',glow='#ffffff',gold='#ffd25a')}
BASE_PAL=dict(kit.PAL)
DEMON={'Slave','Gluttony','Corpse','BaseCorpse','Harpooner','Bomber','Trumpeter','Medusa','Necromancer','Gargoyle','Succubus','Skirmisher','Giant','Skeleton','SkeletonArcher'}
ANGEL={'AngelServant','Warden','Radiant','Bulwark','Phantom','SkyBlade','Ark','Seraph','Choir','Guardian','Sentinel','ArkWing','Arbiter','Luminar'}
def race(n): return 'demonic' if n in DEMON else 'angelic' if n in ANGEL else 'humanic'
def palette(r):
    kit.PAL.clear(); kit.PAL.update(BASE_PAL); kit.PAL.update({k:(v,v) for k,v in SWAP[r].items()})

class Part:
    """costume piece fixed to a head-like object"""
    def __init__(p): p.l=[]
    def add(p,o,pos=(0,0,0),R=None): p.l.append((o,V(*pos),I3 if R is None else R)); return o
    def place(p,M,vis):
        for o,pos,r in p.l:
            L=np.eye(4); L[:3,:3]=r; L[:3,3]=pos
            o.matrix_world=Matrix((M@L).tolist()); o.hide_render=not vis
def santa(r):
    h=Part(); tilt=Ry(.32)
    h.add(cone(r*.76,r*.34,r*.85,'xred'),tilt@V(0,0,r*.66),tilt)
    a=2.0; L=r*1.3; h.add(horn(L,r*.36,a,'xred'),tilt@V(0,0,r*1.47),tilt)
    h.add(ball(r*.29,'team'),tilt@(V(0,0,r*1.47)+V(L*(1-C(a))/a,0,L*S(a)/a)))
    h.add(obj(*lathe([(r*.74+r*.14*C(q),r*.14*S(q)) for q in np.linspace(0,2*pi,9)],24,False),'xwhite'),tilt@V(0,0,r*.68),tilt)
    return h
def antlers(r):
    h=Part()
    for x in(-1,1):
        def seg(a,b,w): d=b-a; h.add(capsule(float(np.linalg.norm(d)),w,w*.8,'xbrown'),a,frame(d))
        base=V(x*r*.45,0,r*.7); mid=V(x*r*.95,0,r*1.35); tip=V(x*r*1.05,0,r*1.95)
        seg(base,mid,r*.11); seg(mid,tip,r*.085); seg(mid,V(x*r*1.55,0,r*1.55),r*.08); seg(V(x*r*.7,0,r*1.02),V(x*r*.45,0,r*1.55),r*.07)
    h.add(ball(r*.17,'xred'),(0,r*1.0,-r*.22))
    return h
def wreath(r):
    h=Part()
    h.add(obj(*lathe([(r*.66+r*.15*C(q),r*.15*S(q)) for q in np.linspace(0,2*pi,9)],24,False),'xgreen'),(0,0,r*.78))
    for a in(-.5,.5,2.2,-2.2,pi): h.add(ball(r*.11,'xred'),(r*.68*S(a),r*.68*C(a),r*.9))
    h.add(prism([((r*.34 if i%2==0 else r*.15)*S(pi*i/5),(r*.34 if i%2==0 else r*.15)*C(pi*i/5)) for i in range(10)],r*.1,'xgold'),(0,0,r*1.9))
    return h
def scarf(r,col,col2,bell=False):
    h=Part()
    h.add(obj(*lathe([(r*(.6 if col=='team' else .56)+r*(.25 if col=='team' else .17)*C(q),r*(.25 if col=='team' else .17)*S(q)) for q in np.linspace(0,2*pi,9)],22,False),col),(0,0,-r*.9))
    if bell: h.add(ball(r*.2,'xgold'),(0,r*.68,-r*1.1)); h.tail=None; return h
    t=Part(); t.add(box(r*.34,r*.1,r*.95,col,(0,0,-r*.45))); t.add(box(r*.36,r*.12,r*.16,col2,(0,0,-r*.86))); h.tail=t
    return h
def anchor(un):
    m=getattr(un,'man',None)
    if m is not None: return m.h
    for a in('hood','hd','head','roof','gem','core'):
        o=getattr(un,a,None)
        if o is not None and not isinstance(o,str): return o.o if hasattr(o,'o') else o
def radius(o):
    v=o.data.vertices; return float(np.clip(max(max(abs(p.co.x),abs(p.co.z)) for p in v),.16,.46))

class Snowman:
    def __init__(m,sc):
        m.p=[(ball(.42,'xsnow'),V(0,0,.34)),(ball(.3,'xsnow'),V(0,0,.86)),(ball(.23,'xsnow'),V(0,0,1.24))]
        for x in(-.08,.08): m.p.append((ball(.035,'xcoal',line=0,flat=True),V(x,.21,1.3)))
        m.nose=cone(.05,0,.22,'fire'); m.p+= [(ball(.04,'xcoal',line=0,flat=True),V(0,.3,z)) for z in(.82,.98)]
        m.arms=[capsule(.45,.028,.02,'xbrown') for _ in 'LR']; m.sc_=obj(*lathe([(.22+.06*C(q),.06*S(q)) for q in np.linspace(0,2*pi,9)],22,False),'xred'); m.hat=santa(.25)
    def put(m,sc,k,u):
        v=k>0
        for o,p in m.p: sc.put(o,p*k,scale=max(.02,k),vis=v)
        sc.put(m.nose,V(0,.2,1.22)*k,Rx(-pi/2),scale=max(.02,k),vis=v); sc.put(m.sc_,V(0,0,1.06)*k,scale=max(.02,k),vis=v)
        for o,x in zip(m.arms,(-1,1)): sc.put(o,V(x*.25,0,.9)*k,frame(V(x,0,.45+.25*S(u*14))),scale=max(.02,k),vis=v)
        M=np.eye(4); M[:3,:3]=sc.G*max(.02,k); M[:3,3]=sc.G@V(0,0,1.24*k); m.hat.place(M,v)
class Gift:
    def __init__(g,sc):
        g.box=box(.7,.7,.5,'xgreen'); g.r1=box(.16,.72,.52,'xred'); g.r2=box(.72,.16,.52,'xred'); g.lid=box(.8,.8,.16,'xgreen'); g.l1=box(.18,.82,.18,'xred')
        g.bow=[ball(.13,'xred',sz=.7) for _ in 'LR']; g.coal=Burst(9,.11,'xcoal',line=.02)
    def put(g,sc,k,u):
        v=k>0; s=max(.02,k); pop=max(0,min(1,(u-.68)/.2))
        for o in(g.box,g.r1,g.r2): sc.put(o,V(0,0,.26*s),scale=s,vis=v)
        z=.56*s+.75*S(pi*min(1,pop)*.8); Rm=Ry(1.1*pop)
        sc.put(g.lid,V(.45*pop,0,z),Rm,scale=s,vis=v); sc.put(g.l1,V(.45*pop,0,z),Rm,scale=s,vis=v)
        for o,x in zip(g.bow,(-1,1)): sc.put(o,V(.45*pop,0,z)+Rm@V(x*.14,0,.16)*s,Rm,scale=s,vis=v)
        g.coal.set(sc,V(0,0,.55),(u-.7)*2.4,rad=.9,up=1.1,vis=v)
class Ascend:
    def __init__(a,sc):
        a.star=prism([((.42 if i%2==0 else .18)*S(pi*i/5),(.42 if i%2==0 else .18)*C(pi*i/5)) for i in range(10)],.12,'xgold')
        a.flakes=[ball(.075,'xsnow',line=.015) for _ in range(12)]
    def put(a,sc,k,u):
        v=k>0; t=max(0,(u-.45)/.55)
        sc.put(a.star,V(0,0,.6+1.3*t),Rz(t*7),scale=max(.05,k*(1-.4*t)),vis=v)
        for i,o in enumerate(a.flakes):
            q=i*2.4+t*6; r=.25+.5*((i*5)%7)/7
            sc.put(o,V(r*C(q),r*S(q),.15+1.8*((t+i/12)%1)),scale=1-.6*t,vis=v)
REVEAL=dict(humanic=Snowman,demonic=Gift,angelic=Ascend)

def make(n):
    r=race(n); palette(r); c=all.grown(n); kit.STYLE='color'; kit.LINE=.045 if n=='Giant' else .035*getattr(c,'lw',c.ortho)/3.8
    sc=kit.Scene(int(round(c.size*K)),c.ortho*K,c.cz); un=c(sc); return sc,un,r
SKIRT={'Healer','Mage','FlagBearer','Succubus','Medusa','Necromancer','Choir','Seraph','Radiant','AngelServant','Sentinel'}
def OUTFIT(un,n,r): return outfits.Outfit(un,'santa',r,False)
class Skin:
    def __init__(k,n):
        k.n=n; k.sc,k.un,k.race=make(n); un=k.un
        k.head=anchor(un); rad=radius(k.head) if k.head is not None else .3
        if getattr(un,'man',None) is not None and un.man.helm is not None: rad*=1.3   # over the rider's helmet
        if hasattr(un,'hood'): rad=.46
        k.rad=rad; k.outfit=OUTFIT(un,n,k.race)
        machine=not (hasattr(un,'hd') or getattr(un,'man',None) is not None or n in('Gargoyle','Succubus'))
        if k.race=='humanic': k.hat=santa(rad); k.neck=scarf(rad,'xgreen','xwhite')
        elif k.race=='demonic': k.hat=antlers(rad); k.neck=scarf(rad,'xred','xwhite',True)
        else: k.hat=wreath(rad); k.neck=None if machine else scarf(rad,'xwhite','xice')
        if machine and k.neck is not None: k.neck=None
        k.reveal=REVEAL[k.race](k.sc); k.snow=Burst(12,.07,'xsnow',flat=True)
        k.rig=any(b.__name__=='Rig' for b in type(un).__mro__); k.air=getattr(un,'air',0)>0
        k.heavy=n in('Ballista','Luminar','Ark','Cavalry')
    def motion(k,anim,u,yaw):
        """whole-body motion on top of the base pose: (lift, roll, pitch, turn, squash)"""
        w=2*pi*u; lift=roll=pitch=turn=0.; sq=1.; a=.35 if k.heavy else 1.
        r=k.race
        if anim=='idle':
            if r=='humanic': hop=abs(S(w*2)); lift=.06*hop*a*(u<.5); sq=1-.05*(1-hop)*(u<.5); turn=.06*S(w)
            elif r=='demonic': roll=.15*S(w)*a; turn=.3*S(w)*a; lift=.04*abs(S(w))*a
            else: lift=.11+.07*S(w); turn=.14*S(w)
        elif anim=='walk':
            if r=='humanic': hop=abs(S(w)); lift=.19*hop*a; sq=1-.09*(1-hop)**3*a
            elif r=='demonic': roll=.2*S(w)*a; turn=.16*C(w)*a; lift=.05*abs(S(w))*a
            else: lift=.17+.04*S(w*2); pitch=.13*a
        elif anim=='attack':
            strike=float(kf(u,(0,0),(.3,0),(.5,1),(.75,0),(1,0)))
            if r=='humanic': lift=.22*strike*a
            elif r=='demonic': wind=float(kf(u,(0,0),(.3,1),(.5,0),(1,0))); sq=1+.1*wind*a-.14*strike*a; pitch=.14*strike*a
            else: lift=.12+.16*strike; turn=2*pi*float(kf(u,(0,0),(.15,0),(.55,1),(1,1))) if not k.rig else 0
        elif anim=='special':
            if r=='humanic': lift=.2*abs(S(w*2))*a
            elif r=='demonic': roll=.18*S(w*3)*a
            else: lift=.14+.2*S(pi*u); turn=2*pi*u if not k.rig else .3*S(w)
        if k.air: lift*=.6
        return lift,roll,pitch,turn,sq
    def apply(k,anim,u,yaw):
        sc=k.sc; un=k.un; shadow=un.sh
        un.apply(anim,u,yaw)
        dead=anim=='death'; vis=True
        if k.head is not None:
            vis=not k.head.hide_render; M=np.array(k.head.matrix_world)
            k.hat.place(M,vis)
            if k.neck is not None:
                k.neck.place(M,vis)
                if k.neck.tail is not None:
                    swing={'walk':.9,'attack':.6,'special':.8}.get(anim,.25)+.18*S(2*pi*u*(2 if anim=='walk' else 1))
                    L=np.eye(4); L[:3,:3]=Rx(-swing)@Ry(.2); L[:3,3]=(k.rad*.32,-k.rad*.66,-k.rad*.9); k.neck.tail.place(M@L,vis)
        k.outfit.set()
        lift,roll,pitch,turn,sq=k.motion(anim,u,yaw)
        shrink=float(kf(u,(0,1),(.36,1),(.52,0))) if dead else 1.
        if dead: lift=float(kf(u,(0,0),(.18,.28),(.36,0),(1,0))) if not k.air else 0; turn=2*pi*float(kf(u,(0,0),(.45,1),(1,1)))
        X=np.eye(4); Z=np.diag([1/math.sqrt(sq),1/math.sqrt(sq),sq])
        X[:3,:3]=Rz(yaw)@Ry(roll)@Rx(-pitch)@Z@Rz(turn)@Rz(-yaw)*max(.001,shrink); X[2,3]=lift
        hidden=[]
        for o in list(bpy.context.scene.collection.objects):
            if o.type!='MESH' or o==shadow: continue
            o.matrix_world=Matrix((X@np.array(o.matrix_world)).tolist())
            if dead and shrink<=0 and not o.hide_render: o.hide_render=True; hidden.append(o)
        sc.G=Rz(yaw); sc.T=V(0,0,0); sc.S=1.
        rk=float(kf(u,(0,0),(.4,0),(.58,1.18),(.68,.92),(.78,1),(1,1))) if dead else 0
        k.reveal.put(sc,rk,u)
        if anim=='attack': k.snow.set(sc,V(0,.85,.55),(u-.5)*2.6,rad=.55,up=.9,vis=.5<=u<.9)
        elif anim=='special': k.snow.set(sc,V(0,0,.5),(u-.35)*1.7,rad=1.15,up=1.3,vis=.35<=u<.95)
        elif anim=='walk' and not k.air: k.snow.set(sc,V(0,-.35,.08),(u*2%1),rad=.3,up=.3,vis=not k.heavy and k.race=='humanic')
        else: k.snow.set(sc,V(0,-.3,.5),(u-.15)*1.4,rad=.7,up=.9,vis=dead and .15<u<.85)
        return hidden
    def shot(k,anim,u,yaw,path):
        hidden=k.apply(anim,u,yaw); k.sc.shot(path)
        for o in hidden: o.hide_render=False
def test(names):
    rows=[]
    for n in names:
        k=Skin(n); row=[]
        for a,f in(('idle',1),('walk',1),('walk',2),('attack',3),('attack',5),('special',5),('death',4),('death',7),('death',9)):
            k.shot(a,all.frames(units.ANIM[a],a,f),units.YAW['SE'],f'/tmp/x_{n}.png'); row.append(Image.open(f'/tmp/x_{n}.png').convert('RGBA').resize((230,230),Image.LANCZOS))
        rows.append(row)
    W=Image.new('RGBA',(9*230,len(rows)*230),'#c9d3b0')
    for y,r in enumerate(rows):
        for x,i in enumerate(r): W.alpha_composite(i,(x*230,y*230))
    W.convert('RGB').save('/home/user/art/xmas_test.png')
def bake(n):
    k=Skin(n); k.sc.sc.render.threads_mode='FIXED'; k.sc.sc.render.threads=1
    os.makedirs(R,exist_ok=True); size=k.sc.sc.render.resolution_x; z=int(round(size*.625)); clip={}
    for a,m in units.ANIM.items():
        s=Image.new('RGBA',(z*m,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(m):
                p=f'/tmp/x_{n}.png'; k.shot(a,all.frames(m,a,f),units.YAW[d],p); i=Image.open(p).convert('RGBA')
                b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{R}/{n}_{a}.png')
    print('DONE',n,race(n),clip,flush=True)
if __name__=='__main__':
    if sys.argv[1]=='test': test(sys.argv[2:])
    else:
        for n in sys.argv[2:]: bake(n)
