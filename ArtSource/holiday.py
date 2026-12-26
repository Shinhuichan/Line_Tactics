"""richer Christmas and New-year costumes: each role gets its own hat and gear. imported by skinbake.py"""
import math,numpy as np
import xmas,detail
from detail import *
from kit import *
pi=math.pi; S=math.sin; C=math.cos

def christmas():
    santa,antlers,wreath=xmas.santa,xmas.antlers,xmas.wreath; Part=xmas.Part
    scarf=xmas.scarf; xmas.scarf=lambda r,col,col2,bell=False: scarf(r,'team','xwhite',bell)
    def elf(r):
        h=Part(); h.add(cone(r*.78,r*.08,r*1.35,'xgreen'),(0,-r*.05,r*.62),Rx(.28)); h.add(ring(r*.76,r*.12,'xred'),(0,0,r*.66))
        tip=Rx(.28)@V(0,0,r*1.35)+V(0,-r*.05,r*.62); h.add(ball(r*.26,'team'),tip)
        for x in(-1,1): h.add(cone(r*.2,0,r*.5,'xred',n=8),(x*r*.82,0,r*.55),Ry(x*1.9))
        return h
    def muffs(r):
        h=santa(r)
        for x in(-1,1): h.add(ball(r*.3,'xwhite',sx=.6),(x*r*1.02,0,0)); h.add(ball(r*.16,'xred',sx=.6),(x*r*1.16,0,0))
        return h
    def starhat(r):
        h=Part(); h.add(cone(r*.72,r*.05,r*1.5,'xred'),(0,0,r*.66)); h.add(ring(r*.72,r*.11,'xwhite'),(0,0,r*.7))
        h.add(prism(star(5,r*.36,r*.15),r*.12,'xgold'),(0,0,r*2.36))
        for i,(a,z) in enumerate(((.4,.95),(-.7,1.2),(.1,1.55))): h.add(ball(r*.09,('xgold','xice','xwhite')[i],line=.012,n=8),(r*S(a)*.55*(2.2-z)/1.3,r*C(a)*.6*(2.2-z)/1.3,r*z))
        return h
    def hats(base,r):
        ro=detail.role()
        if ro in('ranged','leader'): return elf(r)
        if ro=='tank': return muffs(r) if base is santa else base(r)
        if ro=='caster': return starhat(r) if base is santa else base(r)
        return base(r)
    xmas.santa=lambda r:hats(santa,r)
    def antlers2(r):
        h=antlers(r)
        if detail.role() in('worker','ranged','leader'):
            for x,z in((-.95,1.55),(.95,1.55),(-1.3,1.7),(1.3,1.7)): h.add(ball(r*.11,('xgold','xred')[z>1.6],line=.014,n=8),(x*r,0,r*(z-.2)))
        if detail.role()=='tank':
            for x in(-1,1): h.add(ball(r*.22,'xred',sx=.6),(x*r*1.02,0,0))
        return h
    xmas.antlers=antlers2
    def wreath2(r):
        h=wreath(r)
        if detail.role() in('caster','leader','ranged'):
            for i in range(7): a=2*pi*i/7; h.add(prism(star(4,r*.16,r*.05),r*.05,'xice'),(r*1.05*S(a),r*1.05*C(a),r*(.82+.3*(i%2))))
        return h
    xmas.wreath=wreath2
    base=xmas.OUTFIT
    def outfit(un,n,r):
        o=base(un,n,r); ro=detail.ROLE.get(n)
        body_extras(o,un,lambda R,L,fat:[ring(R*(1.12 if not fat else 1.04),max(.05,R*.2) if not fat else .08,'team')] if False else place([(ring(R*(1.13 if not fat else 1.05),max(.05,R*.2) if not fat else .08,'team'),(0,0,L*.34))]))
        def make(R,L,fat):
            if ro=='worker':   # a sack of presents on the back
                return [ball(R*1.05,'xbrown' if r!='angelic' else 'xred',sz=1.1),ring(R*.42,R*.13,'xgold'),box(R*.62,R*.62,R*.62,'xgreen'),box(R*.14,R*.66,R*.66,'xred')] if False else place(
                    [(ball(R*1.0,'xbrown' if r!='angelic' else 'xred',sz=1.05),(0,-R*1.35,L*.55)),(box(R*.7,R*.7,R*.7,'xgreen'),(R*.2,-R*1.45,L*.55+R*1.1)),
                     (box(R*.16,R*.74,R*.74,'xred'),(R*.2,-R*1.45,L*.55+R*1.1)),(capsule(R*.9,R*.13,R*.13,'xwhite'),(-R*.55,-R*1.3,L*.55+R*.6))])
            if ro in('melee','pole','tank'):   # jingle bells across the chest
                return place([(ball(R*.17,'xgold',n=10),(R*(-.6+.4*i),R*(1.06 if not fat else 1.0),L*(.95-.2*i))) for i in range(4)])
            if ro in('ranged','leader'):   # a candy cane on the back
                seg=[]
                for i in range(7): seg.append((ball(R*.2,('xwhite','xred')[i%2],line=.014,n=10),(R*.55,-R*1.25,L*.1+R*.3*i)))
                for i in range(1,4): a=pi*i/3; seg.append((ball(R*.2,('xwhite','xred')[(7+i)%2],line=.014,n=10),(R*.55-R*.36*(1-C(a)),-R*1.25,L*.1+R*1.8+R*.36*S(a))))
                return place(seg)
            return []
        body_extras(o,un,make); return o
    xmas.OUTFIT=outfit

class Placed:
    """object with a fixed offset from the torso (outfits.Outfit copies the torso matrix onto it)"""
def place(list_):
    out=[]
    for o,pos in list_:
        me=o.data; me.transform(__import__('mathutils').Matrix.Translation(tuple(float(v) for v in pos))); out.append(o)
    return out

def newyear():
    import seol
    Part=xmas.Part
    gat,dok,jok=xmas.santa,xmas.antlers,xmas.wreath
    scarf=xmas.scarf; xmas.scarf=lambda r,col,col2,bell=False: goreum_team(r)
    def goreum_team(r): return seol.goreum(r,'team','syellow')
    def band_(r,col,col2):
        h=Part(); h.add(ring(r*.86,r*.1,col),(0,0,r*.55)); h.add(ball(r*.15,col2),(0,r*.9,r*.55))
        for x in(-.18,.18): h.add(box(r*.16,r*.06,r*.8,col,(0,0,-r*.4)),(x*r,-r*.92,r*.55),Rx(-.35))
        return h
    def jeonrip(r):   # soldier's hat with a red tassel and a feather
        h=Part(); h.add(obj(*lathe([(r*.55,0),(r*1.05,-r*.05),(r*1.05,r*.05),(r*.55,r*.1)],24,False),'sblack'),(0,0,r*.9))
        h.add(ball(r*.6,'sblack',sz=.75),(0,0,r*1.0)); h.add(ring(r*.6,r*.14,'team'),(0,0,r*1.0)); h.add(ball(r*.24,'team'),(0,0,r*1.52))
        h.add(cone(r*.14,0,r*1.1,'swhite',n=8),(0,-r*.1,r*1.55),Rx(.75)); h.add(cone(r*.09,0,r*.9,'sred',n=8),(r*.12,-r*.1,r*1.55),Rx(1.05))
        return h
    def sangmo(r):   # farmers' band hat: a long white ribbon circling overhead
        h=Part(); h.add(ball(r*.78,'sblack',sz=.62),(0,0,r*.72)); h.add(ring(r*.72,r*.15,'team'),(0,0,r*.8)); h.add(ball(r*.16,'sgold'),(0,0,r*1.24))
        h.spin=Part()
        for i in range(16):
            a=i*.34; rr=r*(.2+.13*i); h.spin.add(ball(r*(.15-.004*i),'swhite',line=.012,n=8),(rr*C(a),rr*S(a),r*(1.45+.34*S(i*.45))))
        return h
    def hats(base,r):
        ro=detail.role()
        if ro=='worker': return band_(r,'team','swhite') if base is gat else base(r)
        if ro=='melee': return band_(r,'team','syellow') if base is gat else base(r)
        if ro in('tank','pole','ranged'): return jeonrip(r) if base is gat else base(r)
        if ro=='leader': return sangmo(r)
        if ro=='caster': return jok(r) if base is gat else base(r)
        return base(r)
    xmas.santa=lambda r:hats(gat,r)
    xmas.antlers=lambda r:hats(dok,r)
    xmas.wreath=lambda r:sangmo(r) if detail.role()=='leader' else (jeonrip(r) if detail.role() in('tank','pole') else jok(r))
    base=xmas.OUTFIT
    def outfit(un,n,r):
        o=base(un,n,r); ro=detail.ROLE.get(n)
        def make(R,L,fat):
            y=R*(1.1 if not fat else 1.02)
            norigae=place([(ball(R*.2,'sgold',n=10),(R*.35,y,L*.42)),(ball(R*.16,'sred',n=10),(R*.35,y,L*.18)),(box(R*.13,R*.07,R*.6,'team'),(R*.28,y,-L*.14)),
                           (box(R*.13,R*.07,R*.6,'team'),(R*.43,y,-L*.14))])
            if ro in('caster','ranged','leader'): return norigae
            if ro=='worker':   # bundle wrapped in a cloth
                return place([(ball(R*.95,'team',sz=.85),(0,-R*1.3,L*.6)),(ball(R*.22,'syellow'),(0,-R*1.3,L*.6+R*.9)),(box(R*.55,R*.16,R*.16,'syellow'),(0,-R*1.3,L*.6+R*.95))])
            return place([(ball(R*.3,'sblue',sz=.8),(-R*.7,y*.6,L*.1)),(ring(R*.3,R*.11,'team',14),(-R*.7,y*.6,L*.1+R*.24))])
        body_extras(o,un,make); return o
    xmas.OUTFIT=outfit
