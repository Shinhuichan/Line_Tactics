"""seamless cartoon grass tile and vertical dirt road tile"""
from PIL import Image,ImageDraw
import random,math,os
OUT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Ground'; os.makedirs(OUT,exist_ok=True)
N,S=256,4; M=N*S; rnd=random.Random(7)
def wrap(d,f):
    for ox in(-M,0,M):
        for oy in(-M,0,M): f(ox,oy)
g=Image.new('RGBA',(M,M),(160,184,112,255)); d=ImageDraw.Draw(g)
for _ in range(22):
    x,y,r=rnd.randrange(M),rnd.randrange(M),rnd.randint(30,80)
    c=rnd.choice([(152,177,105,255),(168,191,118,255)])
    wrap(d,lambda a,b:d.ellipse([x+a-r,y+b-r*.45,x+a+r,y+b+r*.45],fill=c))
for _ in range(16):
    x,y=rnd.randrange(M),rnd.randrange(M)
    def tuft(a,b):
        for k in(-1,0,1): d.line([x+a+k*14,y+b,x+a+k*22,y+b-22+abs(k)*7],fill=(128,156,82,255),width=8)
    wrap(d,tuft)
g.resize((N,N),Image.LANCZOS).save(f'{OUT}/grass.png')
r=Image.new('RGBA',(M,M)); d=ImageDraw.Draw(r)
def edge(y,p): return 70+22*math.sin(2*math.pi*y/M*2+p)+10*math.sin(2*math.pi*y/M*5+p*2)
def band(pad,col):
    ys=range(0,M+1,8)
    d.polygon([(edge(y,0)+pad,y) for y in ys]+[(M-edge(y,2.2)-pad,y) for y in reversed(ys)],fill=col)
band(-18,(150,150,88,255)); band(0,(196,166,116,255)); band(22,(207,180,132,255))
for _ in range(46):
    x,y,s=rnd.randint(150,M-150),rnd.randrange(M),rnd.randint(5,12)
    for oy in(-M,0,M): d.ellipse([x-s,y+oy-s*.6,x+s,y+oy+s*.6],fill=(184,154,106,255))
r.resize((N,N),Image.LANCZOS).save(f'{OUT}/road.png')
w=Image.new('RGBA',(N*4,N*3))
for i in range(4):
    for j in range(3): w.paste(Image.open(f'{OUT}/grass.png'),(i*N,j*N))
for j in range(3): w.alpha_composite(Image.open(f'{OUT}/road.png'),(int(N*1.25),j*N))
w.save('ground_check.png')
