"""building portraits, resource / command / race symbols, rally flag and order chevron"""
import os,math,numpy as np
from PIL import Image,ImageDraw
import kit,props,icons,angelic,angel_bld
from kit import *
from icons import frame_icon,symbol
from icons2 import arrow,star,shield,skull,P
S,C,pi=math.sin,math.cos,math.pi; I3=np.eye(3)
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
os.makedirs(f'{RES}/Symbols',exist_ok=True); os.makedirs('ui_out',exist_ok=True)
RACE={'Humanic':('#a9cdf2','#3d6db0','#ffffff'),'Demonic':('#e2a0b4','#5b2a4d','#ffd0c0'),'Angelic':('#fff3c4','#5aa6b8','#ffffff')}
def buildings():
    for kind in('Castle','Hut'):
        for race,c in RACE.items():
            n=f'{kind}_{race}'; b=props.B[n]; kit.STYLE='color'; kit.LINE=.045*b.ortho/8
            path=f'ui_out/{n}.png'; A=race=='Angelic'; sc=Scene(768,b.ortho*(1.04 if A else .86),b.cz*(1.0 if A else .85),elev=22); b(sc).apply(.12); sc.shot(path)
            frame_icon(Image.open(path).convert('RGBA'),c[0],c[1],c[2],f'{RES}/Icons/Building_{n}.png')
def save(name,f,ortho=2.6):
    kit.STYLE='color'; im=symbol(f,ortho); box_=im.getbbox(); im=im.crop(box_); s=int(max(im.size)*1.06)
    o=Image.new('RGBA',(s,s)); o.paste(im,((s-im.width)//2,(s-im.height)//2)); o.resize((128,128),Image.LANCZOS).save(f'{RES}/Symbols/{name}.png')
def poly(sc,pts,c,y=0,d=.12,x=0,z=0,a=0,line=.07): P(sc,prism(pts,d,c,line=line),x,z,y,a)
def swords(sc):
    for a,y in((.75,0),(-.75,-.25)):
        R=Ry(a)
        sc.put(prism([(-.14,-.45),(.14,-.45),(.13,.8),(0,1.12),(-.13,.8)],.1,'steel',line=.07),V(0,y,0),R)
        sc.put(box(.66,.17,.16,'gold',(0,0,-.52),line=.07),V(0,y,0),R)
        sc.put(box(.16,.16,.42,'leather',(0,0,-.8),line=.07),V(0,y,0),R)
        sc.put(ball(.13,'gold',line=.07),V(0,y,0)+R@V(0,0,-1.05))
def advance(sc):
    for z,c in((-.5,'fire'),(.28,'fire2')): poly(sc,[(-.95,z-.35),(0,z+.35),(.95,z-.35),(.95,z+.08),(0,z+.78),(-.95,z+.08)],c)
def retreat(sc):
    for z,c in((.5,'fire'),(-.28,'fire2')): poly(sc,[(-.95,z+.35),(0,z-.35),(.95,z+.35),(.95,z-.08),(0,z-.78),(-.95,z-.08)],c)
def lane(sc):
    poly(sc,[(-.18,-1.0),(.18,-1.0),(.18,-.1),(-.18,-.1)],'fire2')
    for q in(-1,1):
        t=[(0,-.35),(q*.5,.2),(q*.32,.38),(q*.95,.85),(q*.9,.05),(q*.74,.0),(q*.0,-.82)]
        poly(sc,t if q>0 else t[::-1],'fire2',y=-.05*q)
def upgrade(sc):
    arrow(sc,0,-1.0,1.85,.72,'fire2',line=.08); star(sc,.68,-.62,.42,'glow',-.4,5,line=.06)
def iron(sc):
    for x,z,y in((-.55,-.45,0),(.55,-.45,0),(0,.2,-.2)):
        poly(sc,[(-.55,-.28),(.55,-.28),(.34,.28),(-.34,.28)],'steel',y,.5,x,z); poly(sc,[(-.3,.08),(.3,.08),(.24,.2),(-.24,.2)],'white',y-.4,.05,x,z,line=0)
def oil(sc):
    pts=[(.68*S(t),-.25-.68*C(t)) for t in np.linspace(-2.2,2.2,20)]+[(0,1.0)]
    poly(sc,pts,'eye',0,.3,line=.1); poly(sc,[(-.4,-.35),(-.22,-.62),(-.3,-.2),(-.2,.12)],'glow',-.35,.05,line=0)
def emb_h(sc):
    shield(sc,1.05,'gold','red' if False else 'cloth'); arrow(sc,0,-.45,.95,.34,'gold',y=-.3,line=.04)
def emb_d(sc): skull(sc,0,-.05,1.35,0,True)
def emb_a(sc):
    for q in(-1,1):
        for i,(L,z) in enumerate(((1.0,.35),(.82,.02),(.62,-.3))):
            t=[(q*.1,z-.18),(q*(.1+L),z+.34),(q*(.05+L*.8),z-.12),(q*.15,z-.42)]
            poly(sc,t if q>0 else t[::-1],'white',y=.05*i)
    ring_=[(.46*S(a),.13*C(a)) for a in np.linspace(0,2*pi,30)]
    t=Tube(31,.09,'gold',line=.05); t.set([V(x,-.1,z+.78) for x,z in ring_+ring_[:1]]); sc.put(t,V(0,0,0))
    P(sc,ball(.3,'gold',line=.06),0,-.1,-.2)
def emb_r(sc):
    poly(sc,[(-.85,-.85),(.85,-.85),(.85,.85),(-.85,.85)],'white',0,.3)
    for x,z in((-.45,.45),(.45,-.45),(0,0),(.45,.45),(-.45,-.45)): P(sc,ball(.15,'eye',sy=.3,line=0,flat=True),x,z,-.35)
def marks():
    """white cel shapes: the game tints them"""
    N=128; ink=(34,30,40,255); K=4
    def draw(polys,name):
        im=Image.new('RGBA',(N*K,N*K)); d=ImageDraw.Draw(im)
        for pts,fill in polys:
            q=[(x*K,y*K) for x,y in pts]; d.line(q+q[:2],fill=ink,width=13*K,joint='curve'); d.polygon(q,fill=ink)
        for pts,fill in polys: d.polygon([(x*K,y*K) for x,y in pts],fill=fill)
        im.resize((N,N),Image.LANCZOS).save(f'{RES}/Symbols/{name}.png')
    w,g=(255,255,255,255),(205,205,212,255)
    draw([([(24,14),(34,14),(34,121),(24,121)],g),([(34,18),(70,14),(88,28),(118,24),(112,44),(118,66),(86,70),(68,56),(34,62)],w),([(34,48),(68,42),(86,56),(116,52),(118,66),(86,70),(68,56),(34,62)],g)],'flag')
    draw([([(12,82),(64,30),(116,82),(116,108),(64,58),(12,108)],w)],'chevron')
if __name__=='__main__':
    import sys
    buildings()
    for n,f in dict(swords=swords,advance=advance,retreat=retreat,lane=lane,upgrade=upgrade,iron=iron,oil=oil,emb_h=emb_h,emb_d=emb_d,emb_a=emb_a,emb_r=emb_r).items(): save(n,f)
    marks()
    names=[f'{RES}/Icons/Building_{k}_{r}.png' for k in('Castle','Hut') for r in RACE]+sorted(f'{RES}/Symbols/{f}' for f in os.listdir(f'{RES}/Symbols') if f.endswith('.png'))
    sheet=Image.new('RGBA',(6*260,((len(names)+5)//6)*260),(232,222,196,255))
    for i,p in enumerate(names):
        im=Image.open(p).convert('RGBA'); im=im.resize((250,250) if 'Building' in p else (200,200)); sheet.alpha_composite(im,((i%6)*260+5,(i//6)*260+5))
    sheet.save('ui_sheet.png')
