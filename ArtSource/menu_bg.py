"""quiet backdrop for setup screens (not the lobby picture): dusk battlefield with both sides' banners"""
import math,random
from PIL import Image,ImageDraw,ImageFilter
OUT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/World/menu_bg.png'
W,H,K=1920,1080,2; S,C,pi=math.sin,math.cos,math.pi; rnd=random.Random(5)
def lerp(a,b,t): return tuple(int(x+(y-x)*t) for x,y in zip(a,b))
im=Image.new('RGBA',(W*K,H*K)); d=ImageDraw.Draw(im)
for y in range(H*K): d.line([(0,y),(W*K,y)],fill=lerp((58,70,104),(150,128,128),min(1,y/(H*K*.55)))+(255,))
def P(pts): return [(x*K,y*K) for x,y in pts]
def hills(base,amp,col,ph):
    d.polygon(P([(0,H)]+[(x,base-amp*(.6*S(x/210+ph)+.4*S(x/83+ph*3))) for x in range(0,W+8,8)]+[(W,H)]),fill=col+(255,))
hills(520,48,(100,104,122),1.1)
for cx,side in((390,(84,96,130)),(1530,(122,86,100))):   # far keeps
    for dx,w,h in((-90,56,120),(-30,70,165),(48,56,105)):
        x=cx+dx; top=520-h
        d.rectangle(P([(x,top),(x+w,540)]),fill=side+(255,))
        d.polygon(P([(x-8,top),(x+w/2,top-52),(x+w+8,top)]),fill=lerp(side,(30,30,48),.3)+(255,))
hills(600,30,(92,108,100),3.9); hills(690,18,(86,104,86),2.0)
d.polygon(P([(905,690),(1015,690),(1330,H),(590,H)]),fill=(132,116,98,255))
for _ in range(520):   # grass tufts
    x,y=rnd.uniform(0,W),rnd.uniform(705,H)
    if 590+(1080-y)*.8-30<x<1330-(1080-y)*.8+30: continue
    k=(y-640)/440; d.line(P([(x-7*k,y-12*k),(x,y),(x+7*k,y-13*k)]),fill=(62,82,66,255),width=max(2,int(4*k*K)))
def flag(x,y,h,col,face,ph):
    ink=(30,28,40,255)
    d.line(P([(x,y),(x,y-h)]),fill=ink,width=int(h*.05*K)); d.line(P([(x,y-4),(x,y-h)]),fill=(112,84,62,255),width=int(h*.026*K))
    top=[(x+face*h*.5*t,y-h*.97+h*.035*S(t*5+ph)) for t in (i/12 for i in range(13))]
    cloth=top+[(x+face*h*.38,y-h*.97+h*.17)]+[(px,py+h*.33) for px,py in reversed(top)]
    d.polygon(P(cloth),fill=col+(255,)); d.line(P(cloth+cloth[:1]),fill=ink,width=int(h*.014*K),joint='curve')
    r=h*.03; d.ellipse(P([(x-r,y-h-r),(x+r,y-h+r)]),fill=(226,184,86,255),outline=ink,width=2*K)
for x,y,h,ph in((300,800,190,.4),(150,920,330,1.7),(470,742,120,2.9)): flag(x,y,h,(70,112,182),1,ph)
for x,y,h,ph in((1620,800,190,2.2),(1770,920,330,.9),(1450,742,120,1.3)): flag(x,y,h,(186,78,78),-1,ph)
im=im.resize((W,H),Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.2))
v=Image.radial_gradient('L').resize((W,H))   # darker toward the corners so panels stand out
shade=Image.new('RGBA',(W,H),(24,24,38,255)); shade.putalpha(v.point(lambda a:int(45+min(255,a)*.42)))
im.alpha_composite(shade); im.convert('RGB').save(OUT)
im.convert('RGB').save('/mnt/project-files/art-samples/ui/menu-bg.png')
