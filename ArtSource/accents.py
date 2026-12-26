"""base art for units with little of their race colour: a small neckerchief and belt in the team colour.
python accents.py test|bake NAME..."""
import sys,os,math,numpy as np,bpy
import kit,all,units,xmas,outfits,variants,rigvar,rigatk,lords,common
from kit import *
from detail import ring
from mathutils import Matrix
from PIL import Image
pi=math.pi
LOW='Arbiter Assassin BaseCorpse Choir Corpse Gargoyle Giant Gluttony Harpooner Healer Medusa Necromancer Phantom Sentinel Seraph SkeletonArcher Skeleton Slave Trumpeter Worker'.split()
R=variants.R
make0=all.make
def make(n):
    sc,un=make0(n); head=xmas.anchor(un); parts=[]
    if head is not None:
        r=xmas.radius(head)
        parts.append((ring(r*.62,r*.21,'team'),head,V(0,0,-r*.86)))
        parts.append((obj([(-r*.3,0,0),(r*.3,0,0),(0,r*.08,-r*.5)],[(0,1,2)],'team',smooth=False,thick=.04),head,V(0,r*.72,-r*.9)))
    arms,legs,body,L,Rr=outfits.limbs(un)
    if body is not None:
        fat=Rr>.5; top=Rr*1.02 if fat else Rr*1.02
        parts.append((ring(top,max(.05,Rr*.22) if not fat else .08,'team'),body,V(0,0,L*(.12 if not fat else .3))))
    apply=un.apply
    def applied(anim,u,yaw):
        apply(anim,u,yaw)
        for o,src,p in parts:
            o.matrix_world=src.matrix_world@Matrix.Translation(tuple(float(v) for v in p)); o.hide_render=src.hide_render
    un.apply=applied; return sc,un
all.make=make
def lord(n):
    kit0=lords.LORDS[n].kit_
    def kit_(s):
        kit0(s); s.on('chest',common.torus(.27,.055,'team'),(0,0,-.3)); s.on('chest',common.torus(.21,.06,'team'),(0,0,.09))
    lords.LORDS[n].kit_=kit_; lords.bake(n,'base')
def bake(n):
    if n in lords.LORDS: return lord(n)
    rig=any(b.__name__=='Rig' for b in units.UN[n].__mro__)
    sc,un=make(n); sc.sc.render.threads_mode='FIXED'; sc.sc.render.threads=1; z=int(round(sc.sc.render.resolution_x*.625)); clip={}
    for a,m in units.ANIM.items():
        s=Image.new('RGBA',(z*m,z*8))
        for y,d in enumerate(units.DIRS):
            for f in range(m):
                p=f'/tmp/a_{n}.png'; un.apply(a,all.frames(m,a,f),units.YAW[d]); sc.shot(p); i=Image.open(p).convert('RGBA')
                b=i.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
                if b and (b[0]<=0 or b[1]<=0 or b[2]>=i.width or b[3]>=i.height): clip[a]=clip.get(a,0)+1
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        old=Image.open(f'{R}/{n}_{a}.png').size; assert old==s.size,(n,a,old,s.size)
        s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{R}/{n}_{a}.png')
    have=[v for v in variants.N if os.path.exists(f'{R}/{n}_{v}.png')]
    if have:
        if rig:
            rigvar.run(n)
            if 'attack2' in have: rigatk.run(n)
        else: variants.run(n)
    print('DONE',n,clip,flush=True)
if __name__=='__main__':
    if sys.argv[1]=='test':
        import zoom2
        W=Image.new('RGBA',(len(sys.argv[2:])*260,520),'#c9d3b0')
        for i,n in enumerate(sys.argv[2:]):
            sc,un=make(n); un.apply('idle',.1,units.YAW['SE']); sc.shot('/tmp/z.png'); im=Image.open('/tmp/z.png').convert('RGBA'); c=im.resize((int(im.width*.625),)*2,Image.LANCZOS)
            sheet=Image.open(f'{R}/{n}_idle.png'); print(n,c.width,sheet.width//8,end='; ')
            race=xmas.race(n); src=[(.008,.03) if race=='demonic' else (.5,.055) if race=='angelic' else (.6,.06),zoom2.MARK]
            blue=c if race=='humanic' else zoom2.swap(c,src,.62)
            W.alpha_composite(blue,(i*260+130-c.width//2,130-c.height//2)); W.alpha_composite(zoom2.swap(c,src),(i*260+130-c.width//2,390-c.height//2))
        W.convert('RGB').save('/mnt/project-files/art-samples/ui/team-base.png')
    else:
        for n in sys.argv[2:]: bake(n)
