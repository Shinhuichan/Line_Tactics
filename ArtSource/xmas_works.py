"""Christmas road works (palisade posts, turret, shrine): python xmas_works.py test|bake"""
import sys,os,math,numpy as np
import kit,props,works,xmas,xmas_bld
from kit import *
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
R=xmas_bld.R; K=xmas_bld.K
RACE=dict(Work_Post='humanic',Work_PostBroken='humanic',Work_PostBlue='humanic',Work_PostRed='humanic',Work_Turret='demonic',Work_Shrine='angelic')
def band(sc,r,p,col,w=.06):
    sc.put(obj(*lathe([(r+w*C(q),w*S(q)) for q in np.linspace(0,2*pi,9)],18,False),col,line=.022),V(*p))
def build(n):
    xmas.palette(RACE[n]); c=props.B[n]; kit.STYLE='color'; kit.LINE=.05
    if n=='Work_PostBlue': kit.PAL['cloth']=xmas.BASE_PAL['cloth']   # team flag stays blue
    sc=kit.Scene(int(round(c.size*K)),c.ortho*K,c.cz); b=c(sc); b.apply(0); lights=[]
    def light(p,i,r=.1):
        o=ball(r,('xred','xgold','xice','xgreen')[i%4],flat=True,line=.026,n=10); sc.put(o,V(*p)); lights.append((o,V(*p),i))
    if 'Post' in n:
        posts=[(-.2,.02,.7),(.18,-.06,1.05)] if 'Broken' in n else [(-.21,.06,1.5),(.2,.04,1.66),(0,-.12,1.32)]
        for k,(x,y,h) in enumerate(posts):
            if 'Broken' not in n:
                for z,col in((.72,'xred'),(1.0,'xwhite'),(1.2,'xred')): band(sc,.215,(x,y,min(z,h-.1)),col)
                sc.put(ball(.17,'xsnow',sz=.55,line=.028),V(x,y,h+.4))
            else: sc.put(ball(.19,'xsnow',sz=.4,line=.025),V(x,y,h+.12))
        for i,x in enumerate((-.3,0,.3)): light((x,-.38,.42-.08*(i==1)),i)
        sc.put(ball(.3,'xsnow',sz=.35),V(.3,-.2,.05))
    elif n=='Work_Turret':
        for i,a in enumerate(np.linspace(-2.1,2.1,11)): light((.72*S(a),-.72*C(a),1.22+.14*abs(S(i*pi/2.5))),i,.13)
        for i in range(9):
            a=2*pi*i/9; sc.put(ball(.2,'xsnow',sz=.4),V(1.15*C(a),.92*S(a),.62))
        band(sc,.7,(0,0,2.76),'xsnow',.13); sc.put(ball(.2,'xred'),V(0,-.86,.98)); sc.put(ball(.17,'xgold'),V(0,-.7,2.12))
    else:
        band(sc,1.22,(0,0,2.14),'xgreen',.13)
        for i,a in enumerate(np.linspace(-2.6,2.6,13)): light((1.37*S(a),-1.37*C(a),2.14-.16*abs(S(i*pi/3))),i,.12)
        for i in range(10):
            a=2*pi*i/10; sc.put(ball(.2,'xsnow',sz=.4),V(1.5*C(a),1.5*S(a),.3))
        star=prism([((.3 if i%2==0 else .13)*S(pi*i/5),(.3 if i%2==0 else .13)*C(pi*i/5)) for i in range(10)],.1,'xgold'); sc.put(star,V(0,0,3.78)); lights.append((star,V(0,0,3.78),0))
    return sc,b,c,lights
def shot(sc,b,c,lights,f,path):
    b.apply(f/8)
    for o,q,i in lights: sc.put(o,q,scale=1.25 if (i+f//2)%3==0 else .85)
    sc.shot(path)
def run(mode):
    os.makedirs(R,exist_ok=True); tiles=[]
    for n in RACE:
        a=build(n); z=int(round(a[0].sc.render.resolution_x*.75)); frames=8 if a[2].frames==8 else 1
        if mode=='test':
            shot(*a,0,f'/tmp/xw_{n}.png'); tiles.append(Image.open(f'/tmp/xw_{n}.png').convert('RGBA').resize((300,300),Image.LANCZOS))
        else:
            s=Image.new('RGBA',(z*frames,z))
            for f in range(frames):
                shot(*a,f,f'/tmp/xw_{n}.png'); s.paste(Image.open(f'/tmp/xw_{n}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
            s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{R}/{n}_idle.png'); print('DONE',n,flush=True)
    if tiles:
        W=Image.new('RGBA',(1800,300),'#c9d3b0')
        for i,t in enumerate(tiles): W.alpha_composite(t,(i*300,0))
        W.convert('RGB').save('/mnt/project-files/art-samples/ui/xmas-works.png')
if __name__=='__main__': run(sys.argv[1])
