"""second idle / attack / death motions for every jointed unit: python variants.py NAME..."""
import sys,os,all,units,kit
from units import *
from common import K
from PIL import Image
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Units'
N={'idle2':12,'attack2':10,'death2':10}
SPIN={'Swordman','SkyBlade','Warden','Assassin','Skeleton','Skirmisher','Phantom'}
LEAP={'Shielder','Spearman','Giant','Gluttony','Corpse','BaseCorpse','Bulwark','Guardian','AngelServant_'}
SHOT={'SkeletonArcher','Archer','BaseArcher','Mage','Trumpeter','Medusa','Necromancer','Harpooner','Succubus','Gargoyle','Radiant','Seraph','Arbiter','Choir','Sentinel'}
SKIP={'Bomber'}
def names():
    return [n for n,c in units.UN.items() if issubclass(c,units.Unit) and hasattr(c,'hands') and c.apply is not None and n not in SKIP and not any(b.__name__=='Rig' for b in c.__mro__)]
def patch(n,un):
    orig=un.hands; st=un.st_
    def hands(anim,u,P):
        H=orig(anim,u,P); v=st[0]
        if v=='idle2':       # look left, right, small stretch
            look=float(K(u,(0,0),(.18,.85),(.38,.85),(.55,-.85),(.75,-.85),(.9,0),(1,0)))
            P['head']=P['head']+V(float(K(u,(0,0),(.75,0),(.86,-.28),(1,0))),0,look); P['twist']=P['twist']+look*.28
            P['lift']=P['lift']+float(K(u,(0,0),(.8,0),(.88,.09),(.96,0),(1,0)))
        elif v=='attack2' and n in LEAP:
            air=float(K(u,(0,0),(.12,0),(.32,1),(.45,.8),(.56,0),(1,0)))
            P['lift']=P['lift']+.34*air; P['lean']=P['lean']+float(K(u,(0,0),(.32,-.18),(.58,.3),(.82,.2),(1,0)))
            P['fL']=P['fL']+V(0,.08*air,.2*air); P['fR']=P['fR']+V(0,-.1*air,.14*air)
        elif v=='attack2' and n in SHOT:
            k=float(K(u,(0,0),(.22,1),(.8,1),(1,0)))
            if P['lift']>.1: P['lift']=P['lift']+.22*k; P['lean']=P['lean']-.12*k
            else:
                P['off']=P['off']+V(0,0,-.17*k); P['fL']=P['fL']+V(-.04,.24*k,0); P['fR']=P['fR']+V(.04,-.26*k,0); P['lean']=P['lean']+.14*k
        return H
    un.hands=hands
def run(n):
    sc,un=all.make(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1
    un.st_=['']; patch(n,un); z=int(round(sc.sc.render.resolution_x*.625)); clip=[]
    kinds=['idle2','death2']+(['attack2'] if n in SPIN|LEAP|SHOT else [])
    for v in kinds:
        k=N[v]; s=Image.new('RGBA',(z*k,z*8)); un.st_[0]=v
        for y,d in enumerate(units.DIRS):
            for f in range(k):
                yaw=units.YAW[d]; p=f'/tmp/v_{n}.png'
                if v=='idle2': un.apply('idle',f/k,yaw)
                elif v=='attack2':
                    u=f/(k-1); spin=2*pi*float(K(u,(0,0),(.25,0),(.68,1),(1,1))) if n in SPIN else 0
                    un.apply('attack',u,yaw+spin)
                else:           # struck, spins round and drops face first
                    u=f/(k-1); old=un.pose
                    def pose(anim,uu,old=old):
                        P=old(anim,uu); P['fall']=-float(K(uu,(0,0),(.25,-.12),(.65,1.45),(.76,1.34),(1,pi/2-.08)))
                        P['lift']=P['lift']+float(K(uu,(0,0),(.22,.28),(.5,0),(1,0))); return P
                    un.pose=pose; un.apply('death',u,yaw+1.4*pi*float(K(u,(0,0),(.45,1),(1,1)))-1.4*pi); un.pose=old
                sc.shot(p); i=Image.open(p).convert('RGBA'); b=i.getchannel('A').point(lambda a:255 if a>40 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip.append(v)
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/{n}_{v}.png')
    print('DONE',n,kinds,{c:clip.count(c) for c in set(clip)},flush=True)
if __name__=='__main__':
    for n in sys.argv[1:]: run(n)
