"""per-role costume details shared by the three skins (hats, things worn on the body)"""
import math,numpy as np
import kit,outfits
from kit import *
pi=math.pi; S=math.sin; C=math.cos
ROLE={}
for role,names in dict(worker='Worker Slave AngelServant',melee='Swordman Skeleton Skirmisher SkyBlade Warden Assassin Phantom',
        tank='Shielder Bulwark Guardian Giant Gluttony Corpse BaseCorpse',pole='Spearman Harpooner Cavalry Bomber',
        ranged='Archer BaseArcher SkeletonArcher Ballista Luminar Radiant Arbiter Balloon',
        caster='Mage Healer Necromancer Medusa Succubus Seraph Choir Sentinel Gargoyle Ark ArkWing',leader='Trumpeter FlagBearer').items():
    for n in names.split(): ROLE[n]=role
cur=['Worker']
def role(): return ROLE.get(cur[0],'melee')
def ring(r,w,col,n=22): return obj(*lathe([(r+w*C(q),w*S(q)) for q in np.linspace(0,2*pi,9)],n,False),col,line=.022)
def arc(R,w,a0,a1,col,z=0.):
    """a piece of a torus, for striped rings"""
    A=np.linspace(a0,a1,6); Q=np.linspace(0,2*pi,9)[:-1]; vs=[]; fs=[]
    for a in A:
        for q in Q: r=R+w*C(q); vs.append((r*C(a),r*S(a),z+w*S(q)))
    N=len(Q)
    for j in range(len(A)-1):
        for i in range(N): k=(i+1)%N; fs.append((j*N+i,j*N+k,(j+1)*N+k,(j+1)*N+i))
    return obj(vs,fs,col,line=.022)
def star(n,r0,r1): return [((r0 if i%2==0 else r1)*S(pi*i/n),(r0 if i%2==0 else r1)*C(pi*i/n)) for i in range(2*n)]
def body_extras(o,un,make):
    """make(R top, L) -> [objects in torso space]; they follow the torso like the clothes"""
    arms,legs,body,L,R=outfits.limbs(un)
    if body is None: return
    fat=R>.5
    for p in make(R,L*(.66 if fat else 1.),fat): o.p.append((p,body))
