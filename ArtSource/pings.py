"""multiplayer pings (no text): Ping_Help, Ping_Go, Ping_Where, Ping_Hi"""
import os,numpy as np
from PIL import Image
from uiicons import *
os.makedirs(f'{RES}/Pings',exist_ok=True)
def pin(sc,col):
    """speech-pin badge: round disc with a point below, ink outlined"""
    pts=[(1.0*S(a),.22+1.0*C(a)) for a in np.linspace(-2.55,2.55,34)]+[(0,-1.32)]
    poly(sc,pts,col,0,.3,line=.11)
    poly(sc,[(.78*S(a),.22+.78*C(a)) for a in np.linspace(0,2*pi,30)],'white',-.22,.08,line=.05)
def help_(sc):
    pin(sc,'red')
    poly(sc,[(-.16,.86),(.16,.86),(.09,.02),(-.09,.02)],'red',-.45,.12,line=.07)
    P(sc,ball(.15,'red',line=.07),0,-.26,-.45)
    for q in(-1,1): poly(sc,[(q*.34,.6),(q*.55,.78),(q*.6,.68),(q*.42,.52)],'fire',-.45,.06,line=.035)
def go_(sc):
    pin(sc,'cloth')
    for x,c in((-.32,'cloth2'),(.2,'cloth')): poly(sc,[(x-.28,.72),(x+.08,.72),(x+.46,.22),(x+.08,-.28),(x-.28,-.28),(x+.1,.22)],c,-.45,.12,line=.07)
def where_(sc):
    pin(sc,'gold')
    t=Tube(14,.12,'gold',line=.065); t.set([V(.32*S(a),-.45,.48+.3*C(a)) for a in np.linspace(-1.9,2.6,11)]+[V(.06,-.45,.14),V(0,-.45,.06),V(0,-.45,-.02)]); sc.put(t,V(0,0,0))
    P(sc,ball(.15,'gold',line=.07),0,-.3,-.45)
def heart_(sc): pin(sc,'pink')
def draw_heart(p):
    """drawn flat on top: the concave outline does not extrude cleanly"""
    from PIL import ImageDraw
    im=Image.open(p).convert('RGBA'); K=4; big=im.resize((1024,1024),Image.LANCZOS); d=ImageDraw.Draw(big)
    col=np.array(Image.open(p).convert('RGBA')); H,W_=col.shape[:2]
    cx,cy=512,int(1024*.385)
    pts=[(cx+10.6*16*np.sin(t)**3, cy-10.6*(13*np.cos(t)-5*np.cos(2*t)-2*np.cos(3*t)-np.cos(4*t))) for t in np.linspace(0,2*pi,160)]
    d.polygon(pts,fill=(255,95,140,255)); d.line(pts+pts[:2],fill=(21,19,26,255),width=22,joint='curve')
    d.ellipse((cx-118,cy-92,cx-62,cy-52),fill=(255,255,255,255))
    big.resize((256,256),Image.LANCZOS).save(p)
def save_ping(name,f):
    kit.STYLE='color'; kit.PAL['pink']=('#ff6fa5','#ff6fa5'); im=symbol(f,2.9); im=im.crop(im.getbbox()); s=int(max(im.size)*1.05)
    o=Image.new('RGBA',(s,s)); o.paste(im,((s-im.width)//2,(s-im.height)//2)); o.resize((256,256),Image.LANCZOS).save(f'{RES}/Pings/{name}.png')
for n,f in dict(Ping_Help=help_,Ping_Go=go_,Ping_Where=where_,Ping_Hi=heart_).items(): save_ping(n,f)
draw_heart(f'{RES}/Pings/Ping_Hi.png')
W=Image.new('RGBA',(1200,420),(150,170,110,255))
for i,n in enumerate(('Help','Go','Where','Hi')):
    im=Image.open(f'{RES}/Pings/Ping_{n}.png').convert('RGBA'); W.alpha_composite(im,(i*300+22,20)); W.alpha_composite(im.resize((72,72)),(i*300+114,310))
W.convert('RGB').save('/mnt/project-files/art-samples/ui/pings.png')
