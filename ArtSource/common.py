import numpy as np, math
import kit
from kit import *
from units import *
pi=math.pi; S=math.sin; C=math.cos; I3=np.eye(3)
def K(u,*k): return float(kf(u,*k))
class G:
    """rigid group: parts (obj, local pos, local R)"""
    def __init__(g): g.p=[]
    def add(g,o,p=(0,0,0),R=None): g.p.append((o,V(*p),I3 if R is None else R)); return o
    def put(g,sc,pos,R=I3,vis=True,scale=1.):
        for o,p,r in g.p: sc.put(o,pos+R@p*scale,R@r,scale=scale,vis=vis)
def flamet(c='fire',r=.16,n=8): return Tube(n,lambda t:r*(S(pi*min(1,.14+t*.86))**.8)*(1-.4*t)+.004,c,line=0,flat=True)
def fset(sc,t,base,h,ph,vis=True,amp=.08):
    if vis: t.set([base+V(amp*S(j*5-ph)*j,0,h*j) for j in np.linspace(0,1,t.n)])
    sc.put(t,V(0,0,0),vis=vis)
def torus(R0,r,c,n=28,**k):
    return obj(*lathe([(R0+r*C(a),r*S(a)) for a in np.linspace(0,2*pi,9)],n,False),c,**k)
def ring(c='glow',a=.9,w=.2,z=0.):
    return obj([(r*C(q),r*S(q),z) for r in(1-w,1.) for q in np.linspace(0,2*pi,36,endpoint=False)],[(i,(i+1)%36,36+(i+1)%36,36+i) for i in range(36)],c,flat=True,alpha=a,line=0)
class Burst:
    """n small balls flying out from a point"""
    def __init__(b,n=10,r=.09,c='smoke',flat=False,line=.02): b.o=[ball(r,c,line=0 if flat else line,flat=flat) for _ in range(n)]
    def set(b,sc,c,f,rad=1.,up=.8,vis=True):
        for i,o in enumerate(b.o):
            a=i*2.39996; q=.35+.65*((i*7)%10)/10
            sc.put(o,c+V(C(a)*rad*q*f,S(a)*rad*q*f,max(-c[2]+.05,up*(q*f*2-f*f*1.6))),scale=max(.05,1-.8*f),vis=vis and 0<=f<1)
def cape(c='cloth',nu=8): return Sheet(nu,8,c)
def robe(c,r0=.36,r1=.16,h=.62): return cone(r0,r1,h,c,n=16)
def belt(c='leather',r=.17): return obj(*lathe([(r,-.05),(r*1.07,0),(r,.05)],14),c)
def hood(c): return obj(*lathe([(.30,-.36),(.44,-.22),(.475,0),(.43,.24),(.25,.42),(.05,.56)],20),c)
def spiky(r,c,k=0,line=.04):
    """jagged cartoon explosion shell"""
    n=28; pr=[]; vs=[]; fs=[]; M=15
    for j in range(M):
        th=pi*j/(M-1)
        for i in range(n):
            a=2*pi*i/n; q=r*(1+(.34 if (i+2*j+k)%4==0 else 0)+.08*S(i*3+j*5+k)); vs.append((q*max(S(th),.02)*C(a),q*max(S(th),.02)*S(a),-q*C(th)))
    for j in range(M-1):
        for i in range(n): fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    return obj(vs,fs,c,flat=True,line=line,smooth=False)
class Blast:
    def __init__(b,R=.85): b.l=[spiky(R,'rage',0,.05),spiky(R*.68,'fire',1,0),spiky(R*.40,'fire2',2,0)]
    def set(b,sc,c,k,yaw,vis=True):
        cam=Rz(-yaw)@V(0,-.79,.62)
        for i,o in enumerate(b.l): sc.put(o,c+cam*(.0,.75,1.15)[i]*k,Rz(k*.6+i),scale=max(.05,k),vis=vis)
class H(Unit):
    """humanoid with attachable gear; subclasses give gearup() and arms_()"""
    ortho=4.0; cz=1.1
    def extra(s):
        s.att=[]; s.gearup()
    def on(s,anchor,group_or_obj,p=(0,0,0),R=None):
        s.att.append((anchor,group_or_obj,V(*p),I3 if R is None else R)); return group_or_obj
    def dress(s,anim,u,P): pass
    def place(s):
        fr={'head':(s.Hd,s.Rh),'chest':(s.ch,s.Rt),'pelvis':(s.pel,s.Rt)}
        for a,o,p,R in s.att:
            b,M=fr[a]
            if isinstance(o,G): o.put(s.sc,b+M@p,M@R)
            else: s.sc.put(o,b+M@p,M@R)
    def gear(s,anim,u,P):
        s.place(); s.weapons(anim,u,P)
    def weapons(s,anim,u,P): pass
    def hands(s,anim,u,P):
        """relaxed default, subclasses override pieces of it"""
        w=2*pi*u; sw=.18*C(w) if anim=='walk' else 0; L=V(-.36,.10-sw,.70+.02*S(w)); R=V(.36,.10+sw,.70+.02*S(w))
        if anim=='death': k=K(u,(0,0),(.5,1)); L=L+V(-.25,0,.35)*k; R=R+V(.25,0,.3)*k
        L,R=s.arms_(anim,u,P,L,R); return dict(hL=L,hR=R,abs=True)
    def arms_(s,anim,u,P,L,R): return L,R
    def stance(s,P,k=1.,fwd=.24): P['fL']=V(-.18,.04+fwd*k,0); P['fR']=V(.18,-.1-.6*fwd*k,0); P['off']=V(0,.06*k,-.07*k)
