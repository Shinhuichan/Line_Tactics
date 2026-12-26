"""wardrobe previews: every unit and monarch seen straight from the front (low camera), one row per motion.
python front.py test SKIN NAME...   |  bake SKIN NAME...   ->  LTArt/Front[/Xmas|/Seol]/{name}_{anim}.png"""
import sys,os,math
import kit,all,units
from PIL import Image
ELEV=10; K=1.16; pi=math.pi
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Front'
LORDS=('King','DemonKing','SkyGod')
UNIT_ANIMS=('idle','walk','attack','death'); LORD_ANIMS=UNIT_ANIMS+('special','scared','flee','idle2')
skin=sys.argv[2]
_init=kit.Scene.__init__
def low(s,size,ortho,cz,elev=38,samples=12):
    if scale[0]!=1: size=int(round(size*scale[0])); ortho=ortho*scale[0]
    _init(s,size,ortho,cz,elev=ELEV,samples=samples)
kit.Scene.__init__=low; scale=[1]
if skin!='base': import skinbake, xmas   # applies the skin's costumes
def maker(n):
    """shot(anim,frame,path), motion list, scene"""
    if n in LORDS:
        import lords
        scale[0]=K
        if skin!='base': import lordbake; lordbake.setup(n,skin)
        if skin=='summer': import summer_lords; sc,un=summer_lords.make(n)
        else: sc,un=lords.make(n,skin)
        def shot(a,f,p): un.apply(a,lords.phase(a,f),pi); sc.shot(p)
        return shot,{a:lords.ANIMS[a] for a in LORD_ANIMS},sc
    if skin=='base':
        scale[0]=K; sc,un=all.make(n)
        def shot(a,f,p): un.apply(a,all.frames(units.ANIM[a],a,f),pi); sc.shot(p)
    else:
        scale[0]=1; k=skinbake.Skin(n); sc=k.sc     # skin scenes already carry the 1.16 margin
        def shot(a,f,p): k.shot(a,all.frames(units.ANIM[a],a,f),pi,p)
    return shot,{a:units.ANIM[a] for a in UNIT_ANIMS},sc
def run(mode,names):
    d=ROOT+{'base':'','xmas':'/Xmas','seol':'/Seol','summer':'/Summer'}[skin]; tiles=[]
    for n in names:
        shot,anims,sc=maker(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
        z=int(round(sc.sc.render.resolution_x*(.625 if skin=='base' else .8))); p=f'/tmp/fr_{skin}_{n}.png'; clip={}
        if mode=='test':
            shot('idle',0,p); tiles.append(Image.open(p).convert('RGBA').resize((300,300),Image.LANCZOS)); continue
        os.makedirs(d,exist_ok=True)
        for a,m in anims.items():
            s=Image.new('RGBA',(z*m,z))
            for f in range(m):
                shot(a,f,p); i=Image.open(p).convert('RGBA'); b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,0))
            s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{d}/{n}_{a}.png')
        print('DONE',n,skin,clip,flush=True)
    if tiles:
        W=Image.new('RGBA',(300*len(tiles),300),'#dfd0b0')
        for i,t in enumerate(tiles): W.alpha_composite(t,(i*300,0))
        W.convert('RGB').save(f'/home/user/art/front_{skin}.png')
if __name__=='__main__': run(sys.argv[1],sys.argv[3:])
