"""holiday clothes that follow a unit's torso, arms and legs: Santa suits and hanbok"""
import math,numpy as np
from kit import *
import mounts
pi=math.pi; S=math.sin; C=math.cos
def tube(r0,r1,z0,z1,col,n=18): return obj(*lathe([(r0,z0),(r1,z1)],n),col)
def band(r,w,z,col,n=20): return obj(*lathe([(r+w*C(q),z+w*S(q)) for q in np.linspace(0,2*pi,9)],n,False),col,line=.022)
def limbs(un):
    """(arms, arm radius, lengths), (legs, leg radius, lengths), torso object, torso length, waist radius"""
    m=getattr(un,'man',None)
    if m is not None: return (m.a,.055,(.24,.24)),(m.l,.065,(.28,.28)),m.t,.36,.2
    if isinstance(un,mounts.Rig):
        t=getattr(un,'torso',None)
        if hasattr(t,'matrix_world'): return None,None,t,.48,.34 if type(un).__name__=='Gargoyle' else .2
        return None,None,None,0,0
    fat=type(un).__name__=='Gluttony'
    return (un.arms,un.ar,un.la),(un.legs,un.lr,un.ll),un.body,un.torso,(.73 if fat else .26)
class Outfit:
    def __init__(o,un,kind,race,skirt):
        o.p=[]; arms,legs,body,L,R=limbs(un)
        if body is None: return
        fat=R>.5; top=R*.98 if fat else R*.72
        if fat: L*=.66
        def on(src,*parts):
            for p in parts: o.p.append((p,src))
        if kind=='santa':
            on(body,tube(R*1.05,top*.95,-.13,L+.02,'xred'),band(R*1.06,.05,-.13,'xwhite'),band(top*.96,.045,L+.01,'xwhite'),
               band((R+top)*.52,.035,L*.32,'xcoal'),box(.11,.05,.09,'xgold',(0,(R+top)*.52+.03,L*.32)),
               box(.06,.04,L*.62,'xwhite',(0,R*.86 if not fat else R*.98,L*.68)))
            sleeve=pant='xred'; cuff=['xwhite']; boot='xcoal'
        else:
            a,b=dict(humanic=('sblue','sred'),demonic=('sgreen','sred'),angelic=('spink','sblue'))[race]
            if skirt: on(body,tube(R*1.6 if not fat else R*1.12,top*1.02,-.3,L*.55,b),band(R*1.58 if not fat else R*1.1,.028,-.28,'syellow'))
            else: on(body,tube(R*1.18,top,-.17,L*.55,b),band(top*1.05,.035,L*.4,'syellow'))
            on(body,tube(top*1.1,top*.92,L*.5,L+.03,a),band(top*.93,.032,L+.02,'swhite'))
            y=top*1.04
            for x in(-1,1): on(body,obj([(x*top*.62,y*.78,L+.03),(x*top*.42,y*.86,L+.04),(-x*.02,y+.03,L*.62),(-x*.1,y+.02,L*.66)],[(0,1,2,3)],'swhite',line=0))
            sleeve=a; cuff=['sred','syellow','sgreen']; boot='sblack'; pant='swhite'
        if arms:
            limbset,r,ln=arms
            for up,low,hand in limbset:
                wide=kind=='hanbok'
                on(up,capsule(ln[0],r*1.6,r*1.65,sleeve))
                on(low,capsule(ln[1]*.86,r*1.65,r*(2.3 if wide else 1.6),sleeve))
                for i,c in enumerate(cuff): on(low,band(r*(2.25 if wide else 1.6),r*.38,ln[1]*(.86-.2*i),c,14))
        if legs:
            limbset,r,ln=legs
            for up,low,foot in limbset:
                on(up,capsule(ln[0],r*1.55,r*1.45,pant)); on(low,capsule(ln[1]*.9,r*1.45,r*(1.75 if kind=='hanbok' else 1.35),pant))
                on(low,band(r*(1.45 if kind=='santa' else 1.3),r*.42,ln[1]*.84,'xwhite' if kind=='santa' else 'sred',14))
                on(foot,ball(r*1.75,boot,sy=1.55,sz=.8))
    def set(o):
        for p,src in o.p:
            p.matrix_world=src.matrix_world.copy(); p.hide_render=src.hide_render
