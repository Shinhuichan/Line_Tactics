"""resource profile portraits, outpost zone textures and the lobby illustration"""
import os,sys,math,random,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import kit,units,all,props,icons,angelic
from kit import Scene
S,C,pi=math.sin,math.cos,math.pi
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
for d in('World','Zone'): os.makedirs(f'{RES}/{d}',exist_ok=True)
os.makedirs('hero',exist_ok=True)
def prop(name,size,path,elev=38,ortho=None,cz=None):
    if not os.path.exists(path):
        c=props.B[name]; kit.STYLE='color'; kit.LINE=.045; sc=Scene(size,ortho or c.ortho,c.cz if cz is None else cz,elev=elev); c(sc).apply(.12); sc.shot(path)
    return Image.open(path).convert('RGBA')
def unit(name,anim,f,d,size,key):
    path=f'hero/{key}.png'
    if not os.path.exists(path):
        c=all.grown(name); kit.STYLE='color'; kit.LINE=.035*getattr(c,'lw',c.ortho)/3.8*.8
        sc=Scene(size,c.ortho,c.cz); un=c(sc); un.apply(anim,all.frames(units.ANIM[anim],anim,f),units.YAW[d]); sc.shot(path)
    return Image.open(path).convert('RGBA'),all.grown(name)
def resources():
    for n,key,cols in(('Resource_Iron','Resource_Iron',('#d8e2ee','#56688a','#ffffff')),('Resource_Oil','Resource_Oil',('#e3c9ee','#4f3567','#f0ddff'))):
        c=props.B[n]; im=prop(n,768,f'hero/p_{n}.png',elev=28,ortho=c.ortho*.8,cz=c.cz*.75)
        icons.frame_icon(im,cols[0],cols[1],cols[2],f'{RES}/World/{key}.png')
def zone():
    N,K=512,4; M=N*K; rnd=random.Random(3); c=M/2
    g=Image.new('RGBA',(M,M)); d=ImageDraw.Draw(g)
    E=lambda r,col,**k:d.ellipse([c-r,c-r,c+r,c+r],fill=col,**k)
    E(c*.97,(196,170,118,120)); E(c*.90,(205,184,135,205)); E(c*.66,(212,193,147,215))
    for i in range(44):   # paving stones around the rim
        a=2*pi*i/44+rnd.uniform(-.02,.02); r=c*.90; x,y=c+r*C(a),c+r*S(a); s=rnd.uniform(.028,.042)*c
        d.ellipse([x-s,y-s*.85,x+s,y+s*.85],fill=(190,188,176,255),outline=(74,70,72,255),width=K*2)
    for _ in range(90):
        a=rnd.uniform(0,2*pi); r=math.sqrt(rnd.random())*c*.8; x,y=c+r*C(a),c+r*S(a); s=rnd.uniform(3,8)*K/2
        d.ellipse([x-s,y-s*.7,x+s,y+s*.7],fill=(178,152,106,190))
    g.resize((N,N),Image.LANCZOS).save(f'{RES}/Zone/zone.png')
    w=Image.new('RGBA',(M,M)); d=ImageDraw.Draw(w); R=c*.985
    for i in range(36):
        a0=i*10; d.arc([c-R,c-R,c+R,c+R],a0,a0+6.6,fill=(255,255,255,255),width=int(c*.04))
    for a in(45,135,225,315):   # corner markers
        x,y=c+c*.90*C(a*pi/180),c+c*.90*S(a*pi/180); s=c*.07
        d.polygon([(x,y-s),(x+s,y),(x,y+s),(x-s,y)],fill=(255,255,255,255),outline=(60,58,66,255),width=K*3)
    w.resize((N,N),Image.LANCZOS).save(f'{RES}/Zone/ring.png')
def lobby():
    W,H=1920,1080; hz=430
    x=np.linspace(0,1,W)[None,:,None]; y=np.clip(np.linspace(0,H/hz,H),0,1)[:,None,None]
    col=lambda *v:np.array(v,float)
    mix=np.clip((x-.3)/.4,0,1); top=col(92,152,224)*(1-mix)+col(70,36,86)*mix; bot=col(196,228,246)*(1-mix)+col(228,112,104)*mix
    im=Image.fromarray((top*(1-y)+bot*y).astype('uint8')).convert('RGBA'); d=ImageDraw.Draw(im)
    rnd=random.Random(11)
    for cx,cy,k in((230,150,1.0),(620,90,.7),(520,260,.5)):
        for dx,dy,r in((0,0,46),(48,10,34),(-50,14,30),(10,-24,34)): d.ellipse([cx+(dx-r)*k,cy+(dy-r*.62)*k,cx+(dx+r)*k,cy+(dy+r*.62)*k],fill=(250,252,255,235))
    d.ellipse([1500,70,1610,180],fill=(255,206,150,255))
    def hills(base,amp,left,right,ph):
        layer=Image.new('RGBA',(W,H)); l=ImageDraw.Draw(layer)
        for px in range(0,W,4):
            m=min(1,max(0,(px/W-.3)/.4)); c=tuple(int(a*(1-m)+b*m) for a,b in zip(left,right))
            yy=base-amp*(.6*S(px/190+ph)+.4*S(px/77+ph*3))
            l.rectangle([px,yy,px+3,H],fill=c+(255,))
        im.alpha_composite(layer)
    hills(hz-30,42,(134,170,150),(112,66,96),1.3); hills(hz+20,28,(150,184,112),(122,78,82),4.0); hills(hz+80,12,(166,190,116),(150,108,84),2.2)
    d.polygon([(910,hz+60),(1010,hz+60),(1330,H),(590,H)],fill=(206,180,132,255),outline=(152,128,90,255),width=6)
    for _ in range(170):
        px,py=rnd.randrange(W),rnd.randrange(hz+110,H); k=(py-hz)/(H-hz)
        if abs(px-960)<60+330*k: continue
        for q in(-1,0,1): d.line([(px+q*6*k*2,py),(px+q*11*k*2,py-(18-abs(q)*6)*k*1.6)],fill=(118,140,78,255) if px<960 else (112,80,62,255),width=max(2,int(4*k)))
    glow=Image.new('RGBA',(W,H)); g=ImageDraw.Draw(glow); g.ellipse([700,60,1220,540],fill=(255,240,190,150)); g.polygon([(890,200),(1030,200),(1180,hz+80),(740,hz+80)],fill=(255,244,200,90)); im.alpha_composite(glow.filter(ImageFilter.GaussianBlur(45))); d=ImageDraw.Draw(im)
    def put(img,cx,foot,scale,frac):
        s=int(img.width*scale); r=img.resize((s,s),Image.LANCZOS); im.alpha_composite(r,(int(cx-s/2),int(foot-s*frac)))
    put(prop('Castle_Humanic',1000,'hero/castle_h.png'),330,690,.86,.66)
    put(prop('Castle_Demonic',1000,'hero/castle_d.png'),1590,690,.86,.66)
    heroes=[ # name, anim, frame, dir, centre x, ground y, height scale
        ('Cavalry','walk',1,'SE',175,805,.78),('Archer','attack',5,'E',600,790,.72),('Spearman','idle',0,'SE',450,850,.86),('Healer','idle',2,'S',90,945,.95),('Shielder','walk',2,'SE',590,925,.96),('Swordman','attack',3,'SE',350,985,1.12),
        ('Gargoyle','idle',1,'SW',1760,800,.78),('Medusa','attack',4,'W',1330,800,.74),('Gluttony','walk',1,'SW',1760,930,.84),('Harpooner','idle',0,'SW',1480,850,.86),('Skirmisher','walk',2,'SW',1335,925,.96),('Giant','attack',3,'SW',1575,1000,.92)]
    for n,a,f,di,cx,gy,k in sorted(heroes,key=lambda h:h[5]):
        img,c=unit(n,a,f,di,640,'u_'+n); foot=.5+c.cz*C(38*pi/180)/c.ortho
        world=c.ortho*78*k; put(img,cx,gy,world/img.width,foot)
    put(Image.open('hero/sanctum.png').convert('RGBA'),960,446,.45,.81)
    for n,di,cx,gy,k in(('Radiant','SE',1100,890,.98),('Warden','SW',1210,985,1.02),('Bulwark','SE',735,985,1.04),('Seraph','S',955,1055,1.0)):
        c=getattr(angelic,n); path=f'hero/u_{n}_l.png'
        if not os.path.exists(path):
            kit.STYLE='color'; kit.LINE=.035*c.ortho/3.8*.8; sc=Scene(640,c.ortho,c.cz); un=c(sc); un.apply('idle',0,units.YAW[di]); sc.shot(path)
        put(Image.open(path).convert('RGBA'),cx,gy,c.ortho*80*k/640,.5+c.cz*C(38*pi/180)/c.ortho)
    font=lambda s:ImageFont.truetype('/home/user/line_tactics/Assets/Resource/YogiUDDae/Jalnan2/Jalnan2TTF.ttf',s)
    d=ImageDraw.Draw(im); f=font(122)
    d.text((960,110),'LINE TACTICS',font=f,anchor='mm',fill=(36,34,44),stroke_width=18,stroke_fill=(36,34,44))
    d.text((960,102),'LINE TACTICS',font=f,anchor='mm',fill=(255,214,96),stroke_width=9,stroke_fill=(36,34,44))
    im.convert('RGB').save(f'{RES}/World/lobby.png')
if __name__=='__main__':
    for a in sys.argv[1:]: globals()[a]()
