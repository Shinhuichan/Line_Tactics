"""wooden boards that close a worked-out resource box in the worker window: python slotboards.py"""
import random,math
from PIL import Image,ImageDraw,ImageFilter
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/UI'
S=4; W,H=480,210; INK=(36,34,44,255)
def plank(w,h,base,seed):
    """one plank with ragged ends, grain, lit top edge and a nail at each end"""
    r=random.Random(seed); w*=S; h*=S; m=10*S
    im=Image.new('RGBA',(w+2*m,h+2*m)); d=ImageDraw.Draw(im)
    def j(a=5): return r.uniform(-a,a)*S
    pts=[(m+j(),m),(m+w*.5,m+j(2)),(m+w+j(),m),(m+w-9*S+j(3),m+h*.34),(m+w+j(),m+h*.62),(m+w-4*S+j(3),m+h),(m+w*.45,m+h+j(2)),(m+j(),m+h),(m+8*S+j(3),m+h*.6),(m+j(),m+h*.3)]
    mask=Image.new('L',im.size); ImageDraw.Draw(mask).polygon(pts,fill=255)
    c=lambda k:tuple(min(255,int(v*k)) for v in base)+(255,)
    body=Image.new('RGBA',im.size,c(1)); b=ImageDraw.Draw(body)
    b.rectangle((0,m,im.width,m+h*.17),fill=c(1.2)); b.rectangle((0,m+h*.77,im.width,im.height),fill=c(.76))
    for _ in range(7):
        x=m+r.uniform(.04,.7)*w; y=m+r.uniform(.24,.72)*h; L=r.uniform(.12,.3)*w
        b.line([(x+L*t/12,y+math.sin(t/12*math.pi)*j(4)) for t in range(13)],fill=c(.74),width=3*S,joint='curve')
    kx=m+r.uniform(.28,.72)*w; ky=m+h*r.uniform(.36,.62)
    for a,k in((13,.66),(6,.5)): b.ellipse((kx-a*1.7*S,ky-a*.8*S,kx+a*1.7*S,ky+a*.8*S),outline=c(k),width=3*S)
    im.paste(body,(0,0),mask)
    d.line(pts+pts[:2],fill=INK,width=6*S,joint='curve')
    for x in(m+27*S,m+w-27*S):
        y=m+h*.5; R=9*S
        d.ellipse((x-R,y-R+3*S,x+R,y+R+3*S),fill=(70,42,24,150))
        d.ellipse((x-R,y-R,x+R,y+R),fill=(170,176,190,255),outline=INK,width=4*S)
        d.ellipse((x-R*.5,y-R*.55,x,y-R*.05),fill=(240,244,252,255))
    return im
def put(can,p,cx,cy,ang):
    p=p.rotate(ang,Image.BICUBIC,expand=True); x,y=int(cx*S-p.width/2),int(cy*S-p.height/2)
    sh=Image.new('RGBA',p.size,(20,14,10,0)); sh.putalpha(p.getchannel('A').point(lambda v:v*95//255)); sh=sh.filter(ImageFilter.GaussianBlur(3*S))
    can.alpha_composite(sh,(x,y+7*S)); can.alpha_composite(p,(x,y))
can=Image.new('RGBA',(W*S,H*S))
d=ImageDraw.Draw(can); d.rounded_rectangle((0,0,W*S-1,H*S-1),22*S,fill=INK); d.rounded_rectangle((7*S,7*S,(W-7)*S,(H-7)*S),16*S,fill=(74,54,44,255))   # dark shaft behind
put(can,plank(452,60,(176,118,66),3),240,43,1.2)
put(can,plank(458,62,(191,132,74),8),238,106,-1.4)
put(can,plank(448,58,(164,108,60),5),242,168,.8)
put(can,plank(462,46,(208,150,88),11),240,105,17)
can.resize((W,H),Image.LANCZOS).save(f'{ROOT}/slot_boards.png')
# preview: how it sits in the window (two and three boxes per row)
b=Image.open(f'{ROOT}/slot_boards.png'); P=Image.new('RGBA',(640,190),(236,224,196,255))
for i,(x,y,w) in enumerate(((20,20,290),(330,20,290),(20,110,190),(225,110,190),(430,110,190))):
    P.alpha_composite(b.resize((w,126 if False else 70),Image.LANCZOS),(x,y))
P.convert('RGB').save('/mnt/project-files/art-samples/ui/slot-boards.png')
