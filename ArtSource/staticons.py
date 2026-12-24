"""spectator stat icons: army, squad, base, worker (iron and oil already exist)"""
from PIL import Image
from uiicons import *
def army(sc):       # helmet with a red crest
    poly(sc,[(-.78,-.55),(.78,-.55),(.74,.2),(.45,.66),(0,.82),(-.45,.66),(-.74,.2)],'steel',0,.5,line=.09)
    poly(sc,[(-.5,.62),(-.2,1.08),(.42,1.02),(.72,.6),(.3,.8),(0,.82)],'red',.15,.2,line=.08)
    poly(sc,[(-.55,-.02),(.55,-.02),(.55,.18),(-.55,.18)],'eye',-.4,.05,line=0); poly(sc,[(-.09,-.55),(.09,-.55),(.09,.05),(-.09,.05)],'eye',-.4,.05,line=0)
    poly(sc,[(-.95,-.82),(.95,-.82),(.82,-.5),(-.82,-.5)],'gold',-.45,.1,line=.08)
def squad(sc):      # three comrades
    for x,z,y,k,c in((-.66,.12,.25,.8,'cloth'),(.66,.12,.25,.8,'cloth'),(0,-.14,-.3,1.0,'gold')):
        poly(sc,[(-.46*k,-.72*k),(.46*k,-.72*k),(.34*k,.02),(-.34*k,.02)],c,y,.3,x,z,line=.08)
        P(sc,ball(.37*k,'white',line=.08),x,z+.3*k,y-.1)
        for e in(-1,1): P(sc,ball(.05*k,'eye',sy=.5,sz=1.6,line=0,flat=True),x+e*.13*k,z+.32*k,y-.55)
def base(sc):       # keep with battlements and a flag
    poly(sc,[(-.82,-.95),(.82,-.95),(.82,.1),(.52,.1),(.52,.38),(.2,.38),(.2,.1),(-.2,.1),(-.2,.38),(-.52,.38),(-.52,.1),(-.82,.1)],'stone',0,.4,line=.09)
    poly(sc,[(-.26,-.95),(.26,-.95),(.26,-.45),(0,-.25),(-.26,-.45)],'eye',-.3,.05)
    poly(sc,[(-.06,.2),(.06,.2),(.06,1.05),(-.06,1.05)],'wood',.1,.08); poly(sc,[(.06,1.05),(.72,.86),(.06,.62)],'red',.05,.08,line=.07)
def worker(sc):     # pickaxe over a hard hat
    R=Ry(.7); sc.put(box(.16,.16,1.9,'wood',(0,0,0),line=.08),V(.25,.35,.1),R)
    sc.put(prism([(-.9,.72),(-.3,1.03),(.3,1.03),(.9,.72),(.28,.84),(-.28,.84)],.14,'steel',line=.08),V(.25,.3,.1),R)
    poly(sc,[(-.8,-.62),(.8,-.62),(.62,-.02),(.25,.26),(-.25,.26),(-.62,-.02)],'gold',-.2,.4,line=.09)
    poly(sc,[(-1.02,-.82),(1.02,-.82),(.9,-.56),(-.9,-.56)],'gold',-.45,.12,line=.08); P(sc,ball(.17,'glow',line=.06),0,-.2,-.62)
for n,f in dict(army=army,squad=squad,base=base,worker=worker).items(): save(n,f)
W=Image.new('RGBA',(6*150,150),(232,222,196,255))
for i,n in enumerate(('army','squad','iron','oil','base','worker')): W.alpha_composite(Image.open(f'{RES}/Symbols/{n}.png').convert('RGBA'),(i*150+11,11))
W.convert('RGB').save('/mnt/project-files/art-samples/ui/spectator-icons.png')
