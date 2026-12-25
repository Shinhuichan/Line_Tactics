"""New-year buildings and road works: 청사초롱 strings, 오방색 banners, 복주머니, a kite and petals.
python seol_bld.py test|bake      (test writes art-samples/ui/seol-buildings.png)"""
import sys,os,math,numpy as np
import kit,props,works,seol,xmas,xmas_bld
from kit import *
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
R=xmas_bld.R.replace('/Xmas','/Seol'); xmas_bld.R=R
def lantern(sc,q,s=1.):
    """청사초롱: red top, blue bottom"""
    parts=[(cone(.13*s,.13*s,.13*s,'sred',n=10),V(0,0,0)),(cone(.13*s,.13*s,.13*s,'sblue',n=10),V(0,0,-.13*s)),
           (cone(.14*s,.1*s,.05*s,'sblack',n=10,line=.014),V(0,0,.13*s)),(cone(.02*s,.05*s,.12*s,'syellow',n=6,line=.012),V(0,0,-.25*s))]
    for o,p in parts: sc.put(o,q+p)
    return [(o,q+p) for o,p in parts]
def banner(sc,x,y,h,col):
    sc.put(capsule(h,.045,.045,'swood'),V(x,y,0)); sc.put(ball(.09,'sgold'),V(x,y,h+.08))
    sc.put(box(.36,.05,h*.55,col),V(x+.22,y,h*.7)); sc.put(box(.38,.06,.08,'sgold'),V(x+.22,y,h*.98))
def pouch(sc,x,y,s,col):
    sc.put(ball(.34*s,col,sz=.85),V(x,y,.28*s)); sc.put(obj(*lathe([(.17*s+.045*s*C(q),.045*s*S(q)) for q in np.linspace(0,2*pi,9)],18,False),'sgold'),V(x,y,.54*s))
    sc.put(cone(.15*s,.25*s,.2*s,col,n=10,smooth=False),V(x,y,.54*s)); sc.put(ball(.09*s,'sgold',sy=.35),V(x,y-.33*s,.3*s))
def kite(sc,q,s):
    for o,p in((box(.62,.05,.82,'shanji'),V(0,0,0)),(box(.62,.06,.17,'sred'),V(0,0,.34)),(box(.17,.06,.26,'sblue'),V(-.2,0,-.27)),(box(.17,.06,.26,'syellow'),V(.2,0,-.27))):
        sc.put(o,q+p*s,scale=s)
    sc.put(ball(.14,'sgreen',sy=.3),q+V(0,-.04,0)*s,scale=s)
def petals(sc,rng,wide,n=22):
    return [(ball(.06,('spink','swhite','syellow')[i%3],sz=.45,line=.012,n=8),rng.uniform(-wide,wide),rng.uniform(-wide*.6,wide*.3),rng.uniform(0,1)) for i in range(n)]
def decorate(sc,name,c):
    rng=np.random.default_rng(len(name)*7+ord(name[0])); wide=c.ortho*.42; big='Castle' in name
    kit.bpy.context.view_layer.update()
    lights=[]; z0=1.05 if big else .85; span=2.2
    for i,a in enumerate(np.linspace(-span,span,13 if big else 9)):
        z=z0+.16*abs(S(i*pi/3)); d=V(S(a),-C(a),0); p,n=xmas_bld.ray(d*9+V(0,0,z),-d)
        if p is None or np.linalg.norm(p[:2])<.5: continue
        for o,q in lantern(sc,p+d*.18,1.15 if big else 1.): lights.append((o,q,i))
    front=wide*.8; h=2.0 if big else 1.5
    for i,col in enumerate(('sred','sblue','sgreen')):
        if big or i<2: banner(sc,-front-.1+i*.5,-front*.5-i*.3,h-i*.18,col)
    pouch(sc,front*.82,-front*.72,1.15 if big else .95,'sred'); pouch(sc,front*1.02,-front*.42,.85 if big else .7,'sblue')
    if name.endswith('Angelic'): pouch(sc,front*.55,-front*.9,.65,'spink')
    kite(sc,V(front*.95,-front*.2,c.cz*2.05),1.1 if big else .9)
    return lights,petals(sc,rng,wide)
xmas_bld.decorate=decorate
def build_work(n):
    xmas.palette(dict(Work_Turret='demonic',Work_Shrine='angelic').get(n,'humanic')); c=props.B[n]; kit.STYLE='color'; kit.LINE=.05
    if n=='Work_PostBlue': kit.PAL['cloth']=xmas.BASE_PAL['cloth']   # team flag stays blue
    sc=kit.Scene(int(round(c.size*xmas_bld.K)),c.ortho*xmas_bld.K,c.cz); b=c(sc); b.apply(0); lights=[]
    def ring(r,p,col,w=.06): sc.put(obj(*lathe([(r+w*C(q),w*S(q)) for q in np.linspace(0,2*pi,9)],18,False),col,line=.022),V(*p))
    def lamp(p,i,s=1.):
        for o,q in lantern(sc,V(*p),s): lights.append((o,q,i))
    if 'Post' in n:
        posts=[(-.2,.02,.7),(.18,-.06,1.05)] if 'Broken' in n else [(-.21,.06,1.5),(.2,.04,1.66),(0,-.12,1.32)]
        if 'Broken' not in n:
            for x,y,h in posts:
                for z,col in((.62,'sred'),(.74,'syellow'),(.86,'sgreen'),(.98,'swhite'),(1.1,'sblue')): ring(.215,(x,y,z),col)
                sc.put(ball(.15,'sgold',sz=.7),V(x,y,h+.4))
            lamp((-.3,-.36,.45),0); lamp((.3,-.36,.45),1)
        else: pouch(sc,.32,-.24,.6,'sred')
    elif n=='Work_Turret':
        for i,a in enumerate(np.linspace(-1.9,1.9,7)): lamp((.82*S(a),-.82*C(a),1.3+.14*abs(S(i*pi/2.5))),i,1.25)
        pouch(sc,.95,-.6,.9,'sred'); pouch(sc,-.95,-.6,.75,'sblue')
    else:
        for i,a in enumerate(np.linspace(-2.6,2.6,9)): lamp((1.4*S(a),-1.4*C(a),2.05-.16*abs(S(i*pi/3))),i,1.3)
        ring(1.3,(0,0,2.14),'sred',.07); ring(1.36,(0,0,2.26),'sblue',.05)
        sc.put(ball(.34,'syellow',sy=.3),V(0,0,3.85)); pouch(sc,1.2,-.9,.9,'spink')
    return sc,b,c,lights
def build(name):
    r='humanic' if name.endswith('Humanic') else 'demonic' if name.endswith('Demonic') else 'angelic'
    xmas.palette(r); c=props.B[name]; kit.STYLE='color'; kit.LINE=.05
    sc=kit.Scene(int(round(c.size*xmas_bld.K)),c.ortho*xmas_bld.K,c.cz); b=c(sc); b.apply(0)
    lights,flakes=decorate(sc,name,c); return sc,b,c,lights,flakes
def shot(sc,b,c,lights,flakes,f,path):
    u=f/8; b.apply(u)
    for o,q,i in lights: sc.put(o,q+V(.035*S(2*pi*u+i*1.3),0,0))   # lanterns swing
    for i,(o,x,y,ph) in enumerate(flakes):
        t=(u+ph)%1; sc.put(o,V(x+.3*S(2*pi*(u+ph)),y,c.cz*2.2*(1-t)+.1),scale=1 if t<.93 else .5)
    sc.shot(path)
def run(mode):
    os.makedirs(R,exist_ok=True); tiles=[]
    works_=['Work_Post','Work_PostBroken','Work_PostBlue','Work_PostRed','Work_Turret','Work_Shrine']
    for n in xmas_bld.NAMES+works_:
        work=n in works_
        if work: sc,b,c,lights=build_work(n); a=(sc,b,c,lights,[])
        else: a=build(n)
        z=int(round(a[0].sc.render.resolution_x*.75)); frames=8 if (not work or a[2].frames==8) else 1
        if mode=='test':
            shot(*a,0,f'/tmp/sb_{n}.png'); tiles.append(Image.open(f'/tmp/sb_{n}.png').convert('RGBA').resize((420,420),Image.LANCZOS))
        else:
            s=Image.new('RGBA',(z*frames,z))
            for f in range(frames):
                shot(*a,f,f'/tmp/sb_{n}.png'); s.paste(Image.open(f'/tmp/sb_{n}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
            s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{R}/{n}_idle.png'); print('DONE',n,flush=True)
    if tiles:
        W=Image.new('RGBA',(1260,420*((len(tiles)+2)//3)),'#c9d3b0')
        for i,t in enumerate(tiles): W.alpha_composite(t,((i%3)*420,(i//3)*420))
        W.convert('RGB').save('/mnt/project-files/art-samples/ui/seol-buildings.png')
if __name__=='__main__': run(sys.argv[1])
