"""warehouse expansion research icons (Upgrade_STORE_1..3): python store_icons.py"""
import sys,os,math,numpy as np
import kit; from kit import *
from PIL import Image,ImageDraw
from icons import frame_icon,symbol
pi=math.pi; S=math.sin; C=math.cos
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Icons'
def poly(sc,pts,c,y=0.,d=.16,line=.05): sc.put(prism(pts,d,c,line=line,flat=True),V(0,y,0))
def box_(sc,x,z,w,h,c,y): poly(sc,[(x-w/2,z-h/2),(x+w/2,z-h/2),(x+w/2,z+h/2),(x-w/2,z+h/2)],c,y)
def warehouse(sc):
    box_(sc,0,-.18,1.7,1.15,'wood',.2)
    for x in(-.6,-.3,.3,.6): box_(sc,x,-.18,.035,1.1,'leather',.05)
    poly(sc,[(-1.12,.34),(0,1.14),(1.12,.34)],'red',0)
    box_(sc,0,-.36,.72,.8,'dark',-.05)
    def crate(x,z,s,y):
        box_(sc,x,z,s,s,'gold',y)
        for a in(1,-1): poly(sc,[(x-s*.4,z-a*s*.32),(x-s*.32,z-a*s*.4),(x+s*.4,z+a*s*.32),(x+s*.32,z+a*s*.4)],'leather',y-.12,.05,0)
    crate(-.72,-.68,.55,-.4); crate(.72,-.68,.55,-.4); crate(.7,-.18,.42,-.35)
    sc.put(ball(.2,'steel',sy=.6),V(0,-.4,-.62)); sc.put(ball(.16,'dark',sz=1.2),V(-.22,-.4,-.64))
kit.STYLE='color'
im=symbol(warehouse,2.6); im=im.crop(im.getbbox()); s=max(im.size); e=Image.new('RGBA',(s,s)); e.paste(im,((s-im.width)//2,(s-im.height)//2))
for n in(1,2,3):
    can=Image.new('RGBA',(1024,1024)); can.alpha_composite(e.resize((680,680),Image.LANCZOS),(172,110)); d=ImageDraw.Draw(can)
    for i in range(n):
        x=512+(i-(n-1)/2)*170; z=840
        pts=[(x+(84 if j%2==0 else 38)*S(j*pi/5),z-(84 if j%2==0 else 38)*C(j*pi/5)) for j in range(10)]
        d.line(pts+pts[:2],fill=(30,26,36,255),width=34,joint='curve'); d.polygon(pts,fill=(255,216,74,255))
    frame_icon(can,'#f3dca6','#a9772f','#ffffff',f'{ROOT}/Upgrade_STORE_{n}.png')
W=Image.new('RGBA',(3*264,264),'#f7eedc')
for i in range(3): W.alpha_composite(Image.open(f'{ROOT}/Upgrade_STORE_{i+1}.png').convert('RGBA'),(i*264+4,4))
W.convert('RGB').save('/mnt/project-files/art-samples/ui/store-icons.png')
