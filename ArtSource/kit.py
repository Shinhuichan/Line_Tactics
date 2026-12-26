"""LINE TACTICS sprite bake kit: ink-outlined toon parts, IK limbs, fixed 3/4 camera. Run with the bpy module (CPU Cycles)."""
import bpy, math, numpy as np
from mathutils import Matrix, Vector
V=lambda *a: np.array(a,float)
OUT='#15131a'
STYLE='color'          # 'color' | 'mono'
RICH=bool(__import__('os').environ.get('RICH'))             # skins: more tones, a rim light and a warm bounce
TEAM='#2f45ff'         # recoloured per team in the game (LTTeam.shader)
def lin(h):
    h=h.lstrip('#'); c=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return [x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c]
# name: (color palette, mono palette)
PAL={
 'team':('#2f45ff','#777777'),
 'white':('#fbf6ea','#fbf8f0'),'limb':('#33303d','#2b2a2e'),'cloth':('#3f78d6','#8d8d90'),'cloth2':('#274f9c','#6b6b6e'),
 'steel':('#c3cedb','#c9c9c9'),'steel2':('#7d8a9c','#8a8a8a'),'gold':('#f0b83c','#a9a9a9'),'leather':('#8f5a34','#77777a'),
 'wood':('#a8713f','#8b8b8b'),'demon':('#6b4a78','#55555a'),'demon2':('#8a5f98','#66666b'),'red':('#d8413a','#d8413a'),
 'horn':('#efe0bd','#d9d6cc'),'bone':('#f0e6cc','#e9e6dc'),'hair':('#2a2430','#2a2a2d'),'eye':('#15131a','#15131a'),
 'glow':('#fff3c4','#ffffff'),'ivory':('#f6f0df','#eeeeee'),'aqua':('#63dcdc','#bbbbbb'),'fur':('#6f4c3b','#6a6866'),'fur2':('#553729','#55534f'),'stone':('#a9b0bb','#b4b4b2'),
 'stone2':('#8790a0','#929290'),'roof':('#35609f','#6f7074'),'dark':('#201a26','#1c1b1e'),'fire':('#ff8a24','#ff8a24'),
 'fire2':('#ffd84a','#ffd84a'),'grass':('#7fa650','#a8a89e'),'dirt':('#b08d63','#b5afa2'),'smoke':('#e7e3da','#e2e0da'),
 'rage':('#ff4b2e','#ff4b2e'),'rope':('#c9a873','#a5a5a0'),'iron':('#5b6473','#606063'),
}
_m={}
def mat(name,flat=False,alpha=1.):
    k=(name,flat,alpha,STYLE,RICH)
    if k in _m: return _m[k]
    m=bpy.data.materials.new(str(k)); m.use_nodes=True; n=m.node_tree.nodes; l=m.node_tree.links; n.clear()
    base=np.array(lin(PAL[name][0 if STYLE=='color' else 1]))
    em=n.new('ShaderNodeEmission'); o=n.new('ShaderNodeOutputMaterial')
    if flat: em.inputs[0].default_value=(*base,1)
    else:
        g=n.new('ShaderNodeNewGeometry'); d=n.new('ShaderNodeVectorMath'); d.operation='DOT_PRODUCT'
        L=V(-.55,-.45,.8); L/=np.linalg.norm(L); d.inputs[1].default_value=L
        r=n.new('ShaderNodeValToRGB'); r.color_ramp.interpolation='CONSTANT'
        e=r.color_ramp.elements; e[0].position=0; e[1].position=.42
        sh=base*V(.42,.40,.55) if STYLE=='color' else base*.5
        e[0].color=(*sh,1); e[1].color=(*base,1)
        h=e.new(.93); h.color=(*(base+(1-base)*(.06 if name in('fur','fur2','roof') else .28)),1)
        if RICH:
            white=V(1,1,1)
            e[1].position=.43; e[0].color=(*(base*V(.34,.30,.48)),1); e[1].color=(*base,1)
            q=e.new(.27); q.color=(*sh,1); q=e.new(.75); q.color=(*(base+(white-base)*.09),1)
            h.position=.92; h.color=(*(base+(white-base)*.34),1)
        mr=n.new('ShaderNodeMapRange'); mr.inputs[1].default_value=-1; l.new(g.outputs['Normal'],d.inputs[0]); l.new(d.outputs['Value'],mr.inputs[0])
        l.new(mr.outputs[0],r.inputs[0]); l.new(r.outputs[0],em.inputs[0])
        if RICH:   # a thin bright rim on the lit side lifts the figure off the ground
            v=n.new('ShaderNodeVectorMath'); v.operation='DOT_PRODUCT'; l.new(g.outputs['Normal'],v.inputs[0]); l.new(g.outputs['Incoming'],v.inputs[1])
            def step(out,op,t):
                q=n.new('ShaderNodeMath'); q.operation=op; q.inputs[1].default_value=t; l.new(out,q.inputs[0]); return q.outputs[0]
            both=n.new('ShaderNodeMath'); both.operation='MULTIPLY'; l.new(step(v.outputs['Value'],'LESS_THAN',.36),both.inputs[0]); l.new(step(d.outputs['Value'],'GREATER_THAN',.25),both.inputs[1])
            mix=n.new('ShaderNodeMix'); mix.data_type='RGBA'; l.new(both.outputs[0],mix.inputs[0]); l.new(r.outputs[0],mix.inputs[6]); mix.inputs[7].default_value=(*(base+(1-base)*.4),1); l.new(mix.outputs[2],em.inputs[0])
    last=em
    if alpha<1:
        t=n.new('ShaderNodeBsdfTransparent'); x=n.new('ShaderNodeMixShader'); x.inputs[0].default_value=alpha
        l.new(t.outputs[0],x.inputs[1]); l.new(em.outputs[0],x.inputs[2]); last=x
    l.new(last.outputs[0],o.inputs[0]); _m[k]=m; return m
def ink():
    if 'ink' in _m: return _m['ink']
    m=bpy.data.materials.new('ink'); m.use_nodes=True; n=m.node_tree.nodes; l=m.node_tree.links; n.clear()
    g=n.new('ShaderNodeNewGeometry'); e=n.new('ShaderNodeEmission'); e.inputs[0].default_value=(*lin(OUT),1)
    t=n.new('ShaderNodeBsdfTransparent'); x=n.new('ShaderNodeMixShader'); o=n.new('ShaderNodeOutputMaterial')
    l.new(g.outputs['Backfacing'],x.inputs[0]); l.new(e.outputs[0],x.inputs[1]); l.new(t.outputs[0],x.inputs[2]); l.new(x.outputs[0],o.inputs[0])
    _m['ink']=m; return m
LINE=.035
def obj(verts,faces,color,smooth=True,line=None,flat=False,alpha=1.,thick=0):
    me=bpy.data.meshes.new('m'); me.from_pydata([tuple(v) for v in verts],[],faces); me.update()
    if thick==0:
        import bmesh; b=bmesh.new(); b.from_mesh(me); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(me); b.free()
    for p in me.polygons: p.use_smooth=smooth
    o=bpy.data.objects.new('o',me); bpy.context.collection.objects.link(o)
    me.materials.append(mat(color,flat,alpha)); 
    if thick:
        s=o.modifiers.new('t','SOLIDIFY'); s.thickness=thick; s.offset=0
    line=LINE if line is None else line
    if line>0:
        me.materials.append(ink()); s=o.modifiers.new('ink','SOLIDIFY'); s.thickness=line; s.offset=1; s.use_flip_normals=True; s.material_offset=1; s.use_rim=False
    o.rotation_mode='QUATERNION'; return o
def lathe(prof,n=16,cap=True,sx=1,sy=1):
    """surface of revolution round Z from [(r,z)...]"""
    vs=[];fs=[]
    for r,z in prof:
        for i in range(n):
            a=2*math.pi*i/n; vs.append((r*math.cos(a)*sx,r*math.sin(a)*sy,z))
    for j in range(len(prof)-1):
        for i in range(n):
            k=(i+1)%n; fs.append((j*n+i,j*n+k,j*n+n+k,j*n+n+i))
    if cap: fs.append(tuple(range(n))[::-1]); fs.append(tuple(range(len(vs)-n,len(vs))))
    return vs,fs
def ball(r,color,sx=1,sy=1,sz=1,n=20,**k):
    pr=[(max(1e-4,r*math.sin(math.pi*i/12)),-r*math.cos(math.pi*i/12)*sz) for i in range(13)]
    return obj(*lathe(pr,n,True,sx,sy),color,**k)
def capsule(L,r0,r1,color,**k):
    pr=[(max(1e-4,r0*math.cos(a)),r0*math.sin(a)) for a in np.linspace(-math.pi/2,0,5)]+[(max(1e-4,r1*math.cos(a)),L+r1*math.sin(a)) for a in np.linspace(0,math.pi/2,5)]
    return obj(*lathe(pr,12),color,**k)
def cone(r0,r1,h,color,n=16,smooth=True,**k): return obj(*lathe([(r0,0),(max(r1,1e-3),h)],n),color,smooth=smooth,**k)
def box(x,y,z,color,c=(0,0,0),**k):
    v=[(c[0]+sx*x/2,c[1]+sy*y/2,c[2]+sz*z/2) for sx in(-1,1) for sy in(-1,1) for sz in(-1,1)]
    return obj(v,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],color,smooth=False,**k)
def horn(L,r,bend,color='horn',**k):
    """curved spike from origin up Z, bending toward +X"""
    vs=[];fs=[];N=8;M=7
    for j in range(M):
        t=j/(M-1); a=bend*t; c=V(L*(1-math.cos(a))/max(bend,1e-3) if bend else 0,0,L*math.sin(a)/bend if bend else L*t); rr=max(r*(1-t),.004)
        for i in range(N):
            q=2*math.pi*i/N; vs.append(c+V(rr*math.cos(q)*math.cos(a),rr*math.sin(q),-rr*math.cos(q)*math.sin(a)))
    for j in range(M-1):
        for i in range(N): k2=(i+1)%N; fs.append((j*N+i,j*N+k2,j*N+N+k2,j*N+N+i))
    fs.append(tuple(range(N))); fs.append(tuple(range((M-1)*N,M*N)))
    return obj(vs,fs,color,**k)
def prism(pts,t,color,**k):
    """2D outline in XZ extruded in Y"""
    n=len(pts); v=[(x,-t/2,z) for x,z in pts]+[(x,t/2,z) for x,z in pts]
    return obj(v,[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],color,smooth=False,**k)
class Sheet:
    """deforming cloth grid"""
    def __init__(s,nu,nv,color,thick=.03,**k):
        s.nu,s.nv=nu,nv; s.o=obj([(i/nu,0,j/nv) for j in range(nv+1) for i in range(nu+1)],[(j*(nu+1)+i,j*(nu+1)+i+1,(j+1)*(nu+1)+i+1,(j+1)*(nu+1)+i) for j in range(nv) for i in range(nu)],color,thick=thick,**k)
    def set(s,f):
        co=np.array([f(i/s.nu,j/s.nv) for j in range(s.nv+1) for i in range(s.nu+1)],np.float32).ravel()
        s.o.data.vertices.foreach_set('co',co); s.o.data.update()
class Tube:
    def __init__(s,n,r,color,**k):
        s.n,s.r=n,r; N=6; s.o=obj([(math.cos(i),math.sin(i),j) for j in range(n) for i in range(N)],[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(n-1) for i in range(N)]+[tuple(range(N))[::-1],tuple(range((n-1)*N,n*N))],color,**k)
    def set(s,pts):
        pts=np.array(pts,float); co=[]
        for j in range(s.n):
            d=pts[min(j+1,s.n-1)]-pts[max(j-1,0)]; d=d/(np.linalg.norm(d)+1e-9); a=np.cross(d,V(.31,.2,.93)); a/=np.linalg.norm(a)+1e-9; b=np.cross(d,a)
            r=s.r(j/(s.n-1)) if callable(s.r) else s.r
            co+=[pts[j]+r*(math.cos(q)*a+math.sin(q)*b) for q in np.arange(6)*math.pi/3]
        s.o.data.vertices.foreach_set('co',np.array(co,np.float32).ravel()); s.o.data.update()
def Rx(a): return np.array(Matrix.Rotation(a,3,'X'))
def Ry(a): return np.array(Matrix.Rotation(a,3,'Y'))
def Rz(a): return np.array(Matrix.Rotation(a,3,'Z'))
def frame(d,up=(0,0,1)):
    """rotation with local Z along d; local Y as near `up` as possible"""
    z=np.array(d,float); z/=np.linalg.norm(z)+1e-9; x=np.cross(np.array(up,float),z)
    if np.linalg.norm(x)<1e-3: x=np.cross(V(0,1,.01),z)
    x/=np.linalg.norm(x); return np.column_stack([x,np.cross(z,x),z])
def ik(a,b,l1,l2,pole):
    d=b-a; D=np.linalg.norm(d)+1e-9; u=d/D
    D=min(D,(l1+l2)*.999); D=max(D,abs(l1-l2)+.01); b=a+u*D
    x=(l1*l1-l2*l2+D*D)/(2*D); h=math.sqrt(max(l1*l1-x*x,0)); p=np.array(pole,float); p=p-u*p.dot(u); p/=np.linalg.norm(p)+1e-9
    return a+u*x+p*h,b
def kf(u,*ks):
    """smooth keyframes: (time,value)..."""
    if u<=ks[0][0]: return np.array(ks[0][1],float)
    for (t0,a),(t1,b) in zip(ks,ks[1:]):
        if u<=t1: s=(u-t0)/(t1-t0); s=s*s*(3-2*s); return np.array(a,float)*(1-s)+np.array(b,float)*s
    return np.array(ks[-1][1],float)
class Scene:
    def __init__(s,size,ortho,center_z,elev=38,samples=12):
        bpy.ops.wm.read_factory_settings(use_empty=True); _m.clear(); sc=s.sc=bpy.context.scene
        sc.render.engine='CYCLES'; sc.cycles.samples=samples; sc.cycles.use_denoising=False; sc.cycles.max_bounces=0; sc.cycles.transparent_max_bounces=40; sc.cycles.use_adaptive_sampling=False
        sc.render.resolution_x=sc.render.resolution_y=size; sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.image_settings.compression=15
        sc.render.use_persistent_data=True
        c=bpy.data.cameras.new('c'); c.type='ORTHO'; c.ortho_scale=ortho; o=bpy.data.objects.new('c',c); sc.collection.objects.link(o); sc.camera=o
        e=math.radians(elev); d=V(0,-math.cos(e),math.sin(e)); o.location=V(0,0,center_z)+d*30; o.rotation_euler=(math.pi/2-e,0,0)
        s.G=np.eye(3); s.T=V(0,0,0); s.S=1.
    def put(s,o,p,R=None,scale=1.,vis=True):
        """place in root space; root = yaw/fall/scale"""
        if isinstance(o,(Sheet,Tube)): o=o.o
        o.hide_render=not vis
        M=np.eye(4); M[:3,:3]=(s.G@(np.eye(3) if R is None else R))*s.S*scale; M[:3,3]=s.G@np.array(p,float)*s.S+s.T; o.matrix_world=Matrix(M.tolist())
    def seg(s,o,a,b,vis=True): s.put(o,a,frame(b-a),vis=vis)
    def shot(s,path): s.sc.render.filepath=path; bpy.ops.render.render(write_still=True)
