"""summer-holiday monarchs: the base models in swimwear. python summer_lords.py test|bake NAME..."""
import sys,os,math,numpy as np
import kit,units,lords,summer
from kit import *
from common import G,torus
from detail import ring,arc,star
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos; I3=np.eye(3)
BASEPAL=dict(kit.PAL)
def pal(**k): kit.PAL.clear(); kit.PAL.update(BASEPAL); kit.PAL.update({a:(v,v) for a,v in k.items()})
def strip(s):
    """take the armour and robes off the torso (the parts stay hidden)"""
    for a,o,p,R in s.att:
        if a in('chest','pelvis'):
            for q in([x for x,_,_ in o.p] if isinstance(o,G) else [o]): q.hide_render=True
    s.att=[t for t in s.att if t[0] not in('chest','pelvis')]
def suit(s,main,trim,short,skirt=False):
    s.on('chest',cone(.30,.235,.50,main,n=18),(0,0,-.44)); s.on('chest',torus(.236,.035,trim),(0,0,.05)); s.on('chest',torus(.29,.03,trim),(0,0,-.2))
    if skirt: s.on('pelvis',cone(.44,.23,.42,short,n=18),(0,0,-.34)); s.on('pelvis',torus(.43,.035,trim),(0,0,-.32))
    else: s.on('pelvis',cone(.31,.24,.30,short,n=16),(0,0,-.2)); s.on('pelvis',torus(.305,.03,trim),(0,0,-.17))
    for i in range(12):
        a=2*pi*i/12; s.on('chest',ball(.085,('wpink','wyellow','wwhite','wred')[i%4],sz=.75,line=.016,n=8),(.29*S(a),.27*C(a),.04-.07*max(0,C(a))))
def tube(s,c1,c2,R=.5,w=.11,z=.04):
    g=G()
    for i in range(8): g.add(arc(R,w,2*pi*i/8,2*pi*(i+1)/8,(c1,c2)[i%2]))
    s.on('pelvis',g,(0,0,z)); return g
def shades(s,rim='wblack'):
    h=G(); summer.shades(h,s.hr,'wlens',rim); s.on('head',h)
class King(lords.King):
    def kit_(s):
        super().kit_(); strip(s)
        suit(s,'wred','wwhite','wred')
        s.on('chest',box(.17,.05,.055,'wwhite',line=.012),(0,.27,-.1)); s.on('chest',box(.055,.052,.17,'wwhite',line=0),(0,.275,-.1))
        tube(s,'team','wyellow',.47,.12)
        duck=G()   # a duck head on the ring
        duck.add(capsule(.14,.08,.07,'wyellow'),(0,.5,.08),Rx(-.25)); duck.add(ball(.14,'wyellow'),(0,.56,.29)); duck.add(cone(.06,0,.13,'worange',n=8),(0,.66,.27),Rx(-pi/2))
        for x in(-.07,.07): duck.add(ball(.028,'wblack',line=0,n=8),(x,.68,.34))
        s.on('pelvis',duck); shades(s,'wred')
        h=G(); summer.flower(h,.11,(.27,.27,.34),'wpink'); s.on('head',h)
class DemonKing(lords.DemonKing):
    def kit_(s):
        super().kit_(); strip(s)
        suit(s,'wblack','worange','wteal'); tube(s,'team','wwhite',.5,.12)
        shades(s,'worange')
        h=G(); summer.flower(h,.15,(-.36,.2,.34),'wred'); s.on('head',h)
class SkyGod(lords.SkyGod):
    def kit_(s):
        super().kit_(); strip(s)
        suit(s,'wwhite','wblue','wblue',True)
        sh=summer.shell(.13,'wpink'); s.on('chest',sh,(0,.29,-.17))
        for o,_,_ in s.halo.p: o.hide_render=True
        h=G()                      # the halo is a huge doughnut float with sprinkles
        for i in range(10): h.add(arc(.6,.14,2*pi*i/10,2*pi*(i+1)/10,('team','wwhite')[i%2]),(0,0,0),Rx(pi/2))
        rng=np.random.default_rng(3)
        for i in range(26):
            a=2*pi*i/26; r=.6+rng.uniform(-.08,.08); h.add(capsule(.05,.022,.022,('wyellow','wblue','wred','wgreen')[i%4],line=.008),(r*C(a),.14,r*S(a)),Ry(rng.uniform(0,pi)))
        s.halo=h
        for i,(c) in enumerate(('wpink','wyellow','wwhite','worange','wred')):
            a=-1.2+i*.6; summer.flower(s.tiara,.085,(.27*S(a),.27*C(a),.08),c,Rz(-a))
LORDS=dict(King=King,DemonKing=DemonKing,SkyGod=SkyGod)
PALETTE=dict(King=dict(vred='#2bb6e0',vred2='#ff8a3d',plat='#8ee9ff',wood='#ffcf4a'),
             DemonKing=dict(vblack='#3a2d55',vred2='#1fc7a8',vpurple='#ff9438',plat='#7fe3ff'),
             SkyGod=dict(vgold='#ffc23c'))
def make(n):
    pal(**PALETTE[n]); c=LORDS[n]; c.skin='base'; kit.STYLE='color'; kit.LINE=.035*c.lw/3.8
    sc=kit.Scene(c.size,c.ortho,c.cz); return sc,c(sc)
def test(names):
    rows=[]
    for n in names:
        sc,un=make(n); row=[]
        for d,a,f in(('S','idle',1),('SE','idle',1),('NE','idle',1),('SE','walk',2),('SE','attack',6),('SE','special',6),('SE','death',4)):
            un.apply(a,lords.phase(a,f),units.YAW[d]); sc.shot('/tmp/slord.png'); row.append(Image.open('/tmp/slord.png').convert('RGBA').resize((300,300),Image.LANCZOS))
        rows.append(row)
    W=Image.new('RGBA',(7*300,len(rows)*300),'#c9d3b0')
    for y,r in enumerate(rows):
        for x,i in enumerate(r): W.alpha_composite(i,(x*300,y*300))
    W.convert('RGB').save('/mnt/project-files/art-samples/ui/lords-summer.png')
def bake(n):
    sc,un=make(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
    out=lords.ROOT+'/Summer'; os.makedirs(out,exist_ok=True); z=int(round(sc.sc.render.resolution_x*lords.OUT)); clip={}
    for a,m in lords.ANIMS.items():
        s=Image.new('RGBA',(z*m,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(m):
                p=f'/tmp/slord_{n}.png'; un.apply(a,lords.phase(a,f),units.YAW[d]); sc.shot(p); i=Image.open(p).convert('RGBA')
                b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{out}/{n}_{a}.png')
    print('DONE',n,'summer',clip,flush=True)
if __name__=='__main__':
    if sys.argv[1]=='test': test(sys.argv[2:] or list(LORDS))
    else:
        for n in sys.argv[2:]: bake(n)
