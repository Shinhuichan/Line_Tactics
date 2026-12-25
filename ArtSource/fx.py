"""small effect pictures that replace the combat text popups"""
import os,math,numpy as np
from PIL import Image,ImageDraw
import kit
from kit import *
from icons import symbol
from icons2 import star,P
import uiicons as U, upicons as X
S,C,pi=math.sin,math.cos,math.pi; poly=U.poly
OUT=f'{U.RES}/Fx'; os.makedirs(OUT,exist_ok=True)
def spark(sc): star(sc,0,0,1.1,'white',0,6,line=.09); star(sc,0,0,.5,'fire2',-.3,6,line=0)
def stun(sc): star(sc,0,0,1.0,'fire2',0,5,line=.11)
def flame_(sc):
    def tear(k,z,c,y): poly(sc,[(k*.7*S(t),z-k*.7*C(t)) for t in np.linspace(-2.2,2.2,18)]+[(k*.45,z+k*.55),(k*.12,z+k*.45),(k*.02,z+k*1.15),(-k*.3,z+k*.6)],c,y,.2,line=.09)
    tear(1.0,-.2,'fire',0); tear(.55,-.45,'fire2',-.4)
def heal(sc):
    pts=[(-.3,-.95),(.3,-.95),(.3,-.3),(.95,-.3),(.95,.3),(.3,.3),(.3,.95),(-.3,.95),(-.3,.3),(-.95,.3),(-.95,-.3),(-.3,-.3)]
    poly(sc,pts,'green' if 'green' in kit.PAL else 'aqua',line=.11)
def zee(sc):
    for x,z,k in((-.45,-.45,.62),(.45,.4,.42)):
        poly(sc,[(x+a*k,z+b*k) for a,b in((-1,1),(1,1),(1,.65),(-.35,-.6),(1,-.6),(1,-1),(-1,-1),(-1,-.65),(.35,.6),(-1,.6))],'aqua',line=.09)
def slow(sc):
    for z in(.42,-.38): poly(sc,[(-.9,z+.35),(0,z-.3),(.9,z+.35),(.9,z-.05),(0,z-.7),(-.9,z-.05)],'aqua',line=.09)
FX=dict(spark=spark,stun=stun,flame=flame_,heal=heal,zee=zee,slow=slow,up=U.upgrade,shield=X.shield_,burst=X.burst,puff=X.cloud,
 bolt=X.bolt_,rock=X.rock,poison=X.poison,heart=X.heart_,fast=X.fast,hook=X.hook,skull=X.skull_,swords=U.swords)
for n,f in FX.items():
    kit.STYLE='color'; im=symbol(f,2.6); im=im.crop(im.getbbox()); s=int(max(im.size)*1.06); o=Image.new('RGBA',(s,s)); o.paste(im,((s-im.width)//2,(s-im.height)//2)); o.resize((96,96),Image.LANCZOS).save(f'{OUT}/{n}.png')
# ground ring, white so the game can tint it
o=Image.new('RGBA',(384,384)); d=ImageDraw.Draw(o); d.ellipse((8,8,375,375),outline=(30,26,36,255),width=40); d.ellipse((18,18,365,365),outline=(255,255,255,255),width=20); o.resize((96,96),Image.LANCZOS).save(f'{OUT}/ring.png')
names=sorted(f for f in os.listdir(OUT) if f.endswith('.png'))
s=Image.new('RGBA',(10*110,2*110),(120,150,90,255))
for i,f in enumerate(names): s.alpha_composite(Image.open(f'{OUT}/{f}').convert('RGBA'),((i%10)*110+7,(i//10)*110+7))
s.convert('RGB').save('/mnt/project-files/art-samples/ui/effects.png')
