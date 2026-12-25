"""registry + CLI: python all.py test NAME... | bake NAME"""
import sys,os,importlib
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import units, kit
from PIL import Image
for m in('humanic','mounts','demonic','angelic','skel'):
    try: units.UN.update(importlib.import_module(m).UNITS)
    except ModuleNotFoundError as e:
        if e.name!=m: raise
GROW=dict(Sentinel=1.3,Ballista=1.7,Balloon=1.3,BaseCorpse=1.2,Bomber=1.2,Cavalry=1.2,Corpse=1.2,FlagBearer=1.2,Harpooner=1.45,Mage=1.3,Medusa=1.4,Spearman=1.15)
BASE={k:(c.size,c.ortho,getattr(c,'lw',c.ortho)) for k,c in units.UN.items()}
def grown(n,_done={}):
    c=units.UN[n]
    if n not in _done:
        _done[n]=1; s,o,lw=BASE[n]; z=int(round(s*GROW.get(n,1)/2))*2; c.lw=lw; c.size=z; c.ortho=o*z/s
    return c
def make(n):
    c=grown(n); kit.STYLE='color'; kit.LINE=.045 if n=='Giant' else .035*getattr(c,'lw',c.ortho)/3.8
    sc=kit.Scene(c.size,c.ortho,c.cz); return sc,c(sc)
def frames(n,a,f): return f/n if a in('idle','walk') else f/(n-1)
def test(name):
    sc,un=make(name); rows=[]
    for d in['SE','S','NE']:
        row=[]
        for a,fs in {'idle':[0],'walk':[1,3],'attack':[2,4,5,7],'special':[3,5,7],'death':[4,9]}.items():
            for f in fs:
                un.apply(a,frames(units.ANIM[a],a,f),units.YAW[d]); sc.shot(f'/tmp/t_{name}.png'); row.append(Image.open(f'/tmp/t_{name}.png').convert('RGBA').resize((200,200),1))
        rows.append(row)
    W=Image.new('RGBA',(2400,600),'#c9d3b0')
    for y,r in enumerate(rows):
        for x,i in enumerate(r): W.alpha_composite(i,(x*200,y*200))
    W.convert('RGB').save(f'/home/user/art/t_{name}.png')
def bake(name):
    sc,un=make(name)
    for a,n in units.ANIM.items():
        for d in units.DIRS:
            for f in range(n):
                p=f'/home/user/art/out/color/{name}/{a}_{d}_{f:02d}.png'; os.makedirs(os.path.dirname(p),exist_ok=True); un.apply(a,frames(n,a,f),units.YAW[d]); sc.shot(p)
if __name__=='__main__':
    for n in sys.argv[2:]: (test if sys.argv[1]=='test' else bake)(n)
