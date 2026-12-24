"""second idle / death motions for mounts and machines"""
import sys,all,units,variants
from units import *
from common import K
from PIL import Image
R=variants.R
def run(n):
    sc,un=all.make(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
    z=int(round(sc.sc.render.resolution_x*.625)); clip=[]
    for v,k in(('idle2',12),('death2',10)):
        s=Image.new('RGBA',(z*k,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(k):
                p=f'/tmp/v_{n}.png'
                if v=='idle2':      # turns to look around, then a small shake
                    u=f/k; look=float(K(u,(0,0),(.2,.55),(.4,.55),(.6,-.55),(.75,-.55),(.9,0),(1,0)))
                    un.apply('idle',(u*2)%1,units.YAW[d]+look)
                else:               # spins out while collapsing
                    u=f/(k-1); un.apply('death',u,units.YAW[d]+1.6*pi*float(K(u,(0,0),(.55,1),(1,1)))-1.6*pi)
                sc.shot(p); i=Image.open(p).convert('RGBA'); b=i.getchannel('A').point(lambda a:255 if a>40 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip.append(v)
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/{n}_{v}.png')
    print('DONE',n,{c:clip.count(c) for c in set(clip)},flush=True)
if __name__=='__main__':
    for n in sys.argv[1:]: run(n)
