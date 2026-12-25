"""construction stages: the finished building cut at a rising height, with stakes, scaffolding and material piles.
python construct.py test|bake SKIN(base|xmas|seol) [NAME...]   ->  Buildings[/Xmas|/Seol]/{name}_build.png, 4 frames"""
import sys,os,math,numpy as np,bpy
from mathutils import Vector
import kit,props,angelic,angel_bld,works
from kit import *
from props import disc
from PIL import Image
pi=math.pi; S=math.sin; C=math.cos
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Buildings'
BLD=['Castle_Humanic','Hut_Humanic','Castle_Demonic','Hut_Demonic','Castle_Angelic','Hut_Angelic']
POSTS=['Work_Post','Work_PostBlue','Work_PostRed']
NAMES=BLD+['Work_Turret','Work_Shrine']+POSTS
LEVEL=(.07,.27,.50,.74)
skin=sys.argv[2]
if skin=='xmas': import xmas,xmas_bld,xmas_works
if skin=='seol': import xmas,xmas_bld,seol_bld
def race(n): return 'demonic' if ('Demonic' in n or 'Turret' in n) else 'angelic' if ('Angelic' in n or 'Shrine' in n) else 'humanic'
def build(n):
    """(scene, size of the finished sheet) posed like the first idle frame"""
    c=props.B[n]; kit.STYLE='color'; kit.LINE=.05
    if skin=='base':
        sc=kit.Scene(c.size,c.ortho,c.cz); c(sc).apply(0)
    elif n in BLD:
        a=(xmas_bld if skin=='xmas' else seol_bld.xmas_bld).build(n); sc=a[0]
    else:
        a=(xmas_works.build if skin=='xmas' else seol_bld.build_work)(n); sc=a[0]
    return sc
def height():
    """top of the solid model; small floating bits (snow, petals) do not count"""
    bpy.context.view_layer.update(); top=0
    for o in bpy.context.scene.collection.all_objects:
        if o.type!='MESH' or o.hide_render: continue
        p=np.array([o.matrix_world@Vector(b) for b in o.bound_box]); size=p.max(0)-p.min(0)
        if size.max()>.6 and size[2]>.3: top=max(top,p[:,2].max())
    return top
def clip(h):
    """everything above h turns see-through"""
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        n=m.node_tree.nodes; l=m.node_tree.links; o=next(x for x in n if x.type=='OUTPUT_MATERIAL'); src=o.inputs[0].links[0].from_socket
        g=n.new('ShaderNodeNewGeometry'); z=n.new('ShaderNodeSeparateXYZ'); gt=n.new('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=h
        t=n.new('ShaderNodeBsdfTransparent'); x=n.new('ShaderNodeMixShader')
        l.new(g.outputs['Position'],z.inputs[0]); l.new(z.outputs['Z'],gt.inputs[0]); l.new(gt.outputs[0],x.inputs[0])
        l.new(src,x.inputs[1]); l.new(t.outputs[0],x.inputs[2]); l.new(x.outputs[0],o.inputs[0])
    kit._m.clear()   # what comes next (scaffolding) gets fresh, uncut materials
def site(sc,n,stage,h,top):
    """stakes and rope, poles and planks, and a pile of what this race builds with"""
    r=race(n); wood,block,tie={'humanic':('wood','stone','rope'),'demonic':('demon','iron','bone'),'angelic':('gold','ivory','aqua')}[r]
    for k in(wood,block,tie,'wood','rope'):
        assert k in kit.PAL
    P=sc.put; kit.LINE=.045
    def rod(a,b,rad,col):
        d=b-a; L=float(np.linalg.norm(d)); P(capsule(L,rad,rad,col,line=.03),a,frame(d/L))
    def log(x,y,z,L,a,rad=.13): rod(V(x-C(a)*L/2,y-S(a)*L/2,z),V(x+C(a)*L/2,y+S(a)*L/2,z),rad,wood)
    if n in POSTS:
        if stage==0:
            P(disc(.3,.24,'dark',.03,k=4),V(0,0,0)); log(-.05,-.42,.16,1.15,.25,.16)
            rod(V(.3,.05,0),V(.3,.05,.55),.05,'wood')
        else:
            for x,y in((-.42,-.32),(.4,-.36)): P(ball(.14,'stone',sz=.7),V(x,y,.08))
        return
    rx={'Castle':3.15,'Hut':2.15,'Work_Turret':1.45,'Work_Shrine':1.85}[next(k for k in('Castle','Hut','Work_Turret','Work_Shrine') if n.startswith(k))]; ry=rx*.82
    pts=[V(rx*C(a),ry*S(a),0) for a in(2*pi*i/8+pi/8 for i in range(8))]
    th=.055+rx*.012
    if stage==0:
        for p in pts: rod(p,p+V(0,0,.55+rx*.08),th,'wood')
        for a,b in zip(pts,pts[1:]+pts[:1]): rod(a+V(0,0,.45+rx*.07),b+V(0,0,.45+rx*.07),.035,'rope')
        P(disc(rx*.72,ry*.72,'dirt',.05,k=7),V(0,0,0))
    else:
        up=min(h+.45,top*.92)
        for p in pts: rod(p,p+V(0,0,up),th,'wood')
        for i,(a,b) in enumerate(zip(pts,pts[1:]+pts[:1])):
            front=(a[1]+b[1])/2<-ry*.6
            z=min(h,up-.15)
            rod(a+V(0,0,z),b+V(0,0,z),th*.8,'wood')
            if not front: rod(a+V(0,0,.1),b+V(0,0,z),th*.55,'rope')
        a=pts[5]; b=pts[6]                       # ladder on the front
        for q in(.3,.55): rod(a+(b-a)*q+V(0,-.3,0),a+(b-a)*q+V(0,0,min(h,up)),.045,'wood')
        for j in range(1,int(min(h,up)/.32)+1):
            f=j*.32/max(h,.1); rod(a+(b-a)*.3+V(0,-.3*(1-f),j*.32),a+(b-a)*.55+V(0,-.3*(1-f),j*.32),.035,'wood')
    # materials shrink as the building grows
    left=(1,.8,.6,.35)[stage]; u=rx/3.15
    bx,by=rx*.78,-ry*.98
    for i in range(max(2,int(9*left))):
        col,row=i%3,i//3
        P(box(.46*u+.1,.34*u+.08,.24*u+.08,block,line=.035),V(bx+(col-1)*(.5*u+.1),by-.1*(row%2),(.13*u+.05)+row*(.27*u+.08)))
    for i in range(max(2,int(6*left))):
        col,row=i%3,i//3
        log(-bx+(col-1)*(.3*u+.08)+row*.15,by,(.13*u+.04)+row*(.24*u+.06),1.3*u+.3,pi/2.2,.12*u+.04)
def stages(n):
    out=[]; sc=build(n); top=height(); size=sc.sc.render.resolution_x
    for stage,q in enumerate(LEVEL):
        if stage: sc=build(n)
        h=max(.12,top*(q if n not in POSTS else (.07,.24,.40,.56)[stage])); clip(h); site(sc,n,stage,h,top)
        sc.shot(f'/tmp/cs_{skin}_{n}.png'); out.append(Image.open(f'/tmp/cs_{skin}_{n}.png').convert('RGBA'))
    return out,size
if __name__=='__main__':
    mode=sys.argv[1]; names=sys.argv[3:] or NAMES
    d=RES+{'base':'','xmas':'/Xmas','seol':'/Seol'}[skin]; rows=[]
    for n in names:
        frames,size=stages(n); z=int(round(size*.75))
        if mode=='test': rows.append(frames)
        else:
            s=Image.new('RGBA',(z*4,z))
            for i,f in enumerate(frames): s.paste(f.resize((z,z),Image.LANCZOS),(i*z,0))
            s.quantize(256,method=Image.Quantize.FASTOCTREE).save(f'{d}/{n}_build.png'); print('DONE',n,flush=True)
    if rows:
        W=Image.new('RGBA',(1600,400*len(rows)),'#7a9a62')
        for y,fr in enumerate(rows):
            for x,f in enumerate(fr): W.alpha_composite(f.resize((400,400),Image.LANCZOS),(x*400,y*400))
        W.convert('RGB').save(f'/home/user/art/construct_{skin}.png')
