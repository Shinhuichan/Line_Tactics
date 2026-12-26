"""Christmas buildings: the base building plus snow, a light garland, a tree and gifts; lights twinkle over 8 frames.
python xmas_bld.py test|bake [NAME...]"""
import sys,os,math,numpy as np,bpy
from mathutils import Vector
import kit,props,angelic,angel_bld,xmas
from kit import *
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Buildings/Xmas'
NAMES=['Castle_Humanic','Hut_Humanic','Castle_Demonic','Hut_Demonic','Castle_Angelic','Hut_Angelic']
K=1.08
def ray(o,d):
    hit,loc,nor,*_=bpy.context.scene.ray_cast(bpy.context.evaluated_depsgraph_get(),Vector(o),Vector(d))
    return (np.array(loc),np.array(nor)) if hit else (None,None)
def decorate(sc,name,c):
    rng=np.random.default_rng(len(name)*7+ord(name[0])); wide=c.ortho*.42; zmax=c.cz*2.2
    bpy.context.view_layer.update()
    # snow settles on whatever faces up
    spots=[]; tries=0
    big='Castle' in name
    while len(spots)<(48 if big else 26) and tries<1500:
        tries+=1; x,y=rng.uniform(-wide,wide),rng.uniform(-wide*.75,wide*.75)
        p,n=ray((x,y,12),(0,0,-1))
        if p is None or p[2]<.55: continue
        if n[2]<0: n=-n   # the ink shell is wound inside out
        if n[2]<.36: continue
        spots.append((p,n))
    for p,n in spots:
        r=rng.uniform(.11,.2)*(1 if big else .85)
        sc.put(ball(r,'xsnow',sz=.3,n=12,line=.018),p+V(0,0,.02),frame(n))
    # a garland of lights hugging the walls
    lights=[]; z0=.95 if big else .75; span=2.3
    for i,a in enumerate(np.linspace(-span,span,27 if big else 19)):
        z=z0+.16*abs(S(i*pi/3))
        d=V(S(a),-C(a),0); p,n=ray(d*9+V(0,0,z),-d)
        if p is None or np.linalg.norm(p[:2])<.5: continue
        col=('xred','xgold','xice','xgreen')[i%4]
        o=ball(.1,col,line=.028,flat=True,n=10); q=p+d*.07; sc.put(o,q); lights.append((o,q,i))
    # tree and gifts stand in front, to the sides
    front=wide*.78
    def tree(x,y,h):
        sc.put(capsule(.3,.11,.09,'xbrown'),V(x,y,0))
        for j,(r,z) in enumerate(((.55,.22),(.43,.55),(.3,.88))):
            sc.put(cone(r*h,.02,r*h*1.15,'xgreen',n=10),V(x,y,z*h))
            sc.put(cone(r*h*.55,.02,r*h*.55,'xsnow',n=10,line=0),V(x,y,z*h+r*h*.66))
            for k in range(5):
                a=k*1.26+j*.7; o=ball(.075*h,('xred','xgold','xice')[(k+j)%3],flat=True,line=.02,n=8); q=V(x+r*h*.72*C(a),y+r*h*.72*S(a),z*h+r*h*.28); sc.put(o,q); lights.append((o,q,k+j*3))
        star=prism([((.2 if i%2==0 else .085)*h*S(pi*i/5),(.2 if i%2==0 else .085)*h*C(pi*i/5)) for i in range(10)],.08,'xgold'); q=V(x,y,1.42*h); sc.put(star,q); lights.append((star,q,0))
    def gift(x,y,s,col,rib):
        sc.put(box(s,s,s*.8,col),V(x,y,s*.4),Rz(x)); sc.put(box(s*.22,s*1.03,s*.83,rib),V(x,y,s*.4),Rz(x))
        for e in(-1,1): sc.put(ball(s*.17,rib,sz=.7),V(x+e*s*.15,y,s*.86))
    t=1.45 if big else 1.1
    tree(-front,-front*.62,t)
    gift(front*.82,-front*.7,.5 if big else .4,'xred','xgold'); gift(front,-front*.45,.36 if big else .3,'xgreen','xred')
    if name.endswith('Angelic'): gift(front*.55,-front*.85,.3,'xice','xwhite')
    flakes=[(ball(.055,'xsnow',line=.012,n=8),rng.uniform(-wide,wide),rng.uniform(-wide*.6,wide*.3),rng.uniform(0,1)) for _ in range(26)]
    return lights,flakes
def build(name):
    r='humanic' if name.endswith('Humanic') else 'demonic' if name.endswith('Demonic') else 'angelic'
    xmas.palette(r); c=props.B[name]; kit.STYLE='color'; kit.LINE=.05
    sc=kit.Scene(int(round(c.size*K)),c.ortho*K,c.cz); b=c(sc); b.apply(0)
    lights,flakes=decorate(sc,name,c)
    big='Castle' in name; w=c.ortho*.42*.8
    for side in(-1,1):   # two flags in the team colour
        x,y=side*w*.56,-w*.98; h=1.7 if big else 1.25
        sc.put(capsule(h,.05,.05,'xbrown'),V(x,y,0)); sc.put(ball(.11,'xgold'),V(x,y,h))
        sc.put(prism([(0,0),(.7 if big else .55,-.06),(.5 if big else .4,-.24),(.7 if big else .55,-.44),(0,-.48)],.07,'team'),V(x,y,h-.1))
    return sc,b,c,lights,flakes
def shot(sc,b,c,lights,flakes,f,path):
    u=f/8; b.apply(u)
    for o,q,i in lights: sc.put(o,q,scale=1.28 if (i+f//2)%3==0 else .82)
    for i,(o,x,y,ph) in enumerate(flakes):
        t=(u+ph)%1; sc.put(o,V(x+.15*S(2*pi*(u+ph)),y,c.cz*2.2*(1-t)+.1),scale=1 if t<.93 else .5)
    sc.shot(path)
def run(mode,names):
    os.makedirs(R,exist_ok=True); tiles=[]
    for n in names:
        a=build(n); z=int(round(a[0].sc.render.resolution_x*.75))
        if mode=='test':
            shot(*a,0,f'/tmp/xb_{n}.png'); tiles.append(Image.open(f'/tmp/xb_{n}.png').convert('RGBA').resize((420,420),Image.LANCZOS))
        else:
            s=Image.new('RGBA',(z*8,z))
            for f in range(8):
                shot(*a,f,f'/tmp/xb_{n}.png'); s.paste(Image.open(f'/tmp/xb_{n}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
            s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{R}/{n}_idle.png'); print('DONE',n,flush=True)
    if tiles:
        W=Image.new('RGBA',(1260,420*((len(tiles)+2)//3)),'#c9d3b0')
        for i,t in enumerate(tiles): W.alpha_composite(t,((i%3)*420,(i//3)*420))
        W.convert('RGB').save('/mnt/project-files/art-samples/ui/xmas-buildings.png')
if __name__=='__main__': run(sys.argv[1],sys.argv[2:] or NAMES)
