"""bake a holiday skin, including the second idle / attack / death motions:
python skinbake.py test|bake|variants SKIN NAME...    SKIN = xmas seol summer"""
import sys,os,math,numpy as np
mode,skin=sys.argv[1],sys.argv[2]
import kit,all,units,xmas,detail,holiday,variants,rigatk
kit.RICH=True; OUT=.8   # sharper sheets than the base art (.625)
from common import K
from kit import V
from PIL import Image
pi=math.pi; S=math.sin
# the part that shows the side: santa suit, jeogori, swimwear trim
if skin=='xmas': holiday.christmas()
elif skin=='seol': import seol; holiday.newyear()
else: import summer; xmas.Skin=summer.Skin
BASE='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Units'
Old=xmas.Skin
class Skin(Old):
    def __init__(k,n):
        detail.cur[0]=n; super().__init__(n)
        k.st=['']; k.un.st_=k.st
        k.rig_=any(b.__name__=='Rig' for b in type(k.un).__mro__)
        if n in variants.names(): variants.patch(n,k.un)
    def apply(k,anim,u,yaw):
        spin=getattr(k.hat,'spin',None)
        hidden=super().apply(anim,u,yaw)
        if spin is not None and k.head is not None:   # the ribbon circles while the body moves
            M=np.array(k.head.matrix_world); turns=2 if anim in('idle','walk') else 3
            L=np.eye(4); L[:3,:3]=kit.Rz(2*pi*u*turns); spin.place(M@L,not k.head.hide_render)
        return hidden
def variant(k,v,f,n_frames,yaw,path):
    n=k.n; un=k.un; k.st[0]=v
    if v=='idle2':
        u=f/n_frames
        if k.rig_:
            look=float(K(u,(0,0),(.2,.55),(.4,.55),(.6,-.55),(.75,-.55),(.9,0),(1,0))); k.shot('idle',(u*2)%1,yaw+look,path)
        else: k.shot('idle',u,yaw,path)
    elif v=='attack2':
        u=f/(n_frames-1)
        if k.rig_:
            extra=rigatk.moves(n,u); old=un.tilt
            un.tilt=lambda roll=0.,pitch=0.,z=0.,y=0.,old=old: old(roll=roll+extra[0],pitch=pitch+extra[1],z=z+extra[2],y=y+extra[3])
            k.shot('attack',u,yaw+extra[4],path); un.tilt=old
        else:
            turn=2*pi*float(K(u,(0,0),(.25,0),(.68,1),(1,1))) if n in variants.SPIN else 0; k.shot('attack',u,yaw+turn,path)
    else:
        u=f/(n_frames-1)
        if k.rig_: k.shot('death',u,yaw+1.6*pi*float(K(u,(0,0),(.55,1),(1,1)))-1.6*pi,path)
        else:
            old=un.pose
            def pose(anim,uu,old=old):
                P=old(anim,uu); P['fall']=-float(K(uu,(0,0),(.25,-.12),(.65,1.45),(.76,1.34),(1,pi/2-.08)))
                P['lift']=P['lift']+float(K(uu,(0,0),(.22,.28),(.5,0),(1,0))); return P
            un.pose=pose; k.shot('death',u,yaw+1.4*pi*float(K(u,(0,0),(.45,1),(1,1)))-1.4*pi,path); un.pose=old
    k.st[0]=''
def bake(n,only_variants):
    k=Skin(n); k.sc.sc.render.threads_mode='FIXED'; k.sc.sc.render.threads=1
    os.makedirs(xmas.R,exist_ok=True); z=int(round(k.sc.sc.render.resolution_x*OUT)); clip={}; p=f'/tmp/sk_{skin}_{n}.png'
    kinds=[] if only_variants else list(units.ANIM.items())
    kinds+=[(v,c) for v,c in variants.N.items() if os.path.exists(f'{BASE}/{n}_{v}.png')]
    for a,m in kinds:
        out=f'{xmas.R}/{n}_{a}.png'
        if os.path.exists(out) and os.path.getmtime(out)>os.path.getmtime('/home/user/art/stamp'): continue   # resumable per sheet
        s=Image.new('RGBA',(z*m,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(m):
                if a in units.ANIM: k.shot(a,all.frames(m,a,f),units.YAW[d],p)
                else: variant(k,a,f,m,units.YAW[d],p)
                i=Image.open(p).convert('RGBA'); b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{xmas.R}/{n}_{a}.png')
    print('DONE',skin,n,clip,flush=True)
def test(names,cols=6,cell=260,out=None):
    tiles=[]
    for n in names:
        k=Skin(n); p=f'/tmp/sk_{skin}_{n}.png'
        k.shot('idle',.1,units.YAW['SE'],p); tiles.append(Image.open(p).convert('RGBA').resize((cell,cell),Image.LANCZOS))
    W=Image.new('RGBA',(cols*cell,cell*((len(tiles)+cols-1)//cols)),'#c9d3b0')
    for i,t in enumerate(tiles): W.alpha_composite(t,((i%cols)*cell,(i//cols)*cell))
    W.convert('RGB').save(out or f'/home/user/art/sk_{skin}.png')
if __name__=='__main__':
    names=sys.argv[3:]
    if mode=='test': test(names)
    else:
        for n in names: bake(n,mode=='variants')
