"""themed backgrounds for skin portraits: winter night (xmas), festive silk (seol), beach (summer)"""
import math,random
from PIL import Image,ImageDraw
import icons
N=1024
BG=dict(xmas=('#7fb2e6','#1d3766','#ffffff'),seol=('#ffd9a0','#b0333c','#fff0c0'),summer=('#d4f6ff','#2f9fd8','#ffffff'))
RIM=dict(xmas='#e9f2ff',seol='#ffd25a',summer='#ffe27a')
def deco(skin,seed=0):
    r=random.Random(seed); im=Image.new('RGBA',(N,N)); d=ImageDraw.Draw(im)
    if skin=='xmas':
        d.ellipse((-260,800,620,1300),fill=(232,242,255,255)); d.ellipse((380,840,1300,1340),fill=(208,226,250,255))
        def flake(x,y,s,w):
            for i in range(6):
                a=i*math.pi/3; e=(x+s*math.cos(a),y+s*math.sin(a)); d.line((x,y)+e,fill=(255,255,255,255),width=w)
                for t in(-1,1): d.line((x+s*.6*math.cos(a),y+s*.6*math.sin(a),x+s*.6*math.cos(a)+s*.32*math.cos(a+t*.9),y+s*.6*math.sin(a)+s*.32*math.sin(a+t*.9)),fill=(255,255,255,255),width=w)
        for x,y,s in((165,190,70),(870,250,55),(130,560,40),(890,640,66)): flake(x,y,s,16)
        for i in range(34): x,y,s=r.randint(60,964),r.randint(60,860),r.randint(6,15); d.ellipse((x-s,y-s,x+s,y+s),fill=(255,255,255,210))
    elif skin=='seol':
        d.ellipse((620,90,900,370),fill=(255,236,170,255))
        cols=((214,48,64),(40,96,190),(255,196,44),(40,150,96),(255,255,255))
        for i in range(30):
            x,y=r.choice((r.randint(70,250),r.randint(774,954))),r.randint(80,900); a=r.random()*math.pi; L=r.randint(20,34); c=r.choice(cols)
            d.line((x-L*math.cos(a),y-L*math.sin(a),x+L*math.cos(a),y+L*math.sin(a)),fill=c+(255,),width=20)
        for i,c in enumerate(cols[:4]): d.arc((-330+i*34,780+i*34,430-i*34,1540-i*34),180,360,fill=c+(255,),width=34); d.arc((600+i*34,780+i*34,1360-i*34,1540-i*34),180,360,fill=c+(255,),width=34)
    else:
        d.ellipse((90,90,330,330),fill=(255,224,90,255))
        for i in range(10):
            a=i*math.pi/5+.2; d.line((210+150*math.cos(a),210+150*math.sin(a),210+195*math.cos(a),210+195*math.sin(a)),fill=(255,224,90,255),width=22)
        for y,c in((700,(56,170,224,255)),(775,(38,140,206,255))):
            d.polygon([(x,y+26*math.sin(x/62+y)) for x in range(0,N+32,32)]+[(N,N),(0,N)],fill=c)
            d.line([(x,y+26*math.sin(x/62+y)) for x in range(0,N+32,32)],fill=(235,252,255,255),width=14)
        d.polygon([(x,872+18*math.sin(x/130)) for x in range(0,N+32,32)]+[(N,N),(0,N)],fill=(250,222,160,255))
    return im
def frame(skin,char,path,seed=0):
    im=deco(skin,seed); im.alpha_composite(char.resize((N,N),Image.LANCZOS))
    icons.frame_icon(im,*BG[skin][:2],BG[skin][2],path=path,rim=RIM[skin])
