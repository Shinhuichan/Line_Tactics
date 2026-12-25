"""large monarch art for the match setup screen: a looping stance and an entrance
python stage.py test|bake [NAME SKIN]"""
import sys,os,math,numpy as np
import kit,units,lords
from PIL import Image
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Stage'
pi=math.pi; SIZE=560; ORTHO=4.9; CZ=1.6; POSE=12; INTRO=10; COLS={'pose':4,'intro':5}
def make(n,skin):
    c=lords.LORDS[n]; c.skin=skin; kit.STYLE='color'; kit.LINE=.03
    sc=kit.Scene(SIZE,ORTHO,CZ,elev=16); return sc,c(sc)
def frame(sc,un,kind,f,path):
    if kind=='pose': un.stage=1.; un.drop=0.; un.apply('idle',f/POSE,pi+.38)
    else:
        u=f/(INTRO-1); un.drop=float(kit.kf(u,(0,1.9),(.3,0),(.45,.22),(.6,0),(1,0))); un.stage=float(kit.kf(u,(0,0),(.3,.15),(.55,.5),(.8,1.08),(1,1)))
        un.apply('idle',u*.75+.25,pi+.38)
    sc.shot(path)
def bake(n,skin):
    sc,un=make(n,skin); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1; os.makedirs(ROOT,exist_ok=True)
    tag='' if skin=='base' else '_'+skin; p=f'/tmp/st_{n}{tag}.png'
    for kind,m in(('pose',POSE),('intro',INTRO)):
        s=Image.new('RGBA',(SIZE*COLS[kind],SIZE*(m//COLS[kind])))
        for f in range(m): frame(sc,un,kind,f,p); s.paste(Image.open(p).convert('RGBA'),(f%COLS[kind]*SIZE,f//COLS[kind]*SIZE))
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{ROOT}/{n}{tag}_{kind}.png')
    print('DONE',n,skin,flush=True)
def test():
    W=Image.new('RGBA',(6*400,3*400),'#4a5f8a')
    for y,n in enumerate(lords.LORDS):
        sc,un=make(n,'base')
        for x,(k,f) in enumerate((('intro',1),('intro',3),('intro',6),('pose',0),('pose',4),('pose',8))):
            frame(sc,un,k,f,'/tmp/st.png'); W.alpha_composite(Image.open('/tmp/st.png').convert('RGBA').resize((400,400),Image.LANCZOS),(x*400,y*400))
    W.convert('RGB').save('/home/user/art/stage_test.png')
if __name__=='__main__':
    if sys.argv[1]=='test': test()
    else: bake(sys.argv[2],sys.argv[3])
