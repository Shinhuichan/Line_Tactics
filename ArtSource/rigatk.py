"""second attack for mounts, machines and flyers: the same strike with a different body movement"""
import sys,all,units,variants
from units import *
from common import K
from PIL import Image
R=variants.R
def moves(n,u):
    """extra roll, pitch, height, forward and turn layered on the attack"""
    air=float(K(u,(0,0),(.18,0),(.4,1),(.56,0),(1,0))); hit=float(K(u,(0,0),(.45,0),(.58,1),(.82,.5),(1,0))); wind=float(K(u,(0,0),(.35,1),(.55,0),(1,0)))
    sweep=float(K(u,(0,0),(.3,.6),(.62,-.55),(.8,-.4),(1,0)))
    if n=='Cavalry':  return 0,.22*air-.1*hit,.34*air,.12*hit,sweep          # leaps and sweeps the lance across
    if n=='Ballista': return 0,.3*wind+.12*hit,0,-.14*hit,0                    # high lob
    if n=='Luminar':  return 0,.2*wind-.1*hit,-.16*wind+.12*hit,-.2*hit,0      # braces low, then heaves
    if n=='Balloon':  return .22*sweep,0,.12*air,0,.5*sweep                    # swings round to throw
    if n=='Gargoyle': return 0,-.4*hit+.15*wind,.3*wind-.35*hit,.3*hit,0       # dives
    if n=='Succubus': return .12*sweep,-.1*hit,.22*air,0,2*pi*float(K(u,(0,0),(.2,0),(.6,1),(1,1)))  # twirls
    return 0,-.25*hit,.2*wind-.25*hit,.25*hit,sweep*.6                         # Ark, ArkWing: swoop
NAMES=['Cavalry','Ballista','Luminar','Balloon','Gargoyle','Succubus','ArkWing']
def run(n):
    sc,un=all.make(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
    z=int(round(sc.sc.render.resolution_x*.625)); clip=0; extra=[0,0,0,0,0]; old=un.tilt
    def tilt(roll=0.,pitch=0.,z=0.,y=0.): old(roll=roll+extra[0],pitch=pitch+extra[1],z=z+extra[2],y=y+extra[3])
    un.tilt=tilt; s=Image.new('RGBA',(z*10,z*8))
    for row,d in enumerate(units.DIRS):
        for f in range(10):
            u=f/9; extra[:]=moves(n,u); p=f'/tmp/v_{n}.png'
            un.apply('attack',u,units.YAW[d]+extra[4]); sc.shot(p); i=Image.open(p).convert('RGBA'); b=i.getchannel('A').point(lambda a:255 if a>40 else 0).getbbox()
            if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip+=1
            s.paste(i.resize((z,z),Image.LANCZOS),(f*z,row*z))
    s.save(f'{R}/{n}_attack2.png'); print('DONE',n,clip,flush=True)
if __name__=='__main__':
    for n in sys.argv[1:]: run(n)
