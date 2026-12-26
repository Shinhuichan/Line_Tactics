"""looping cartoon flame for burning buildings -> LTArt/Area/burn.png (8 frames in a row, feet of the flame near the bottom)"""
import math
from PIL import Image,ImageDraw,ImageFilter,ImageChops
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Area'
S,C,pi=math.sin,math.cos,math.pi; K=4; W,H,N=128,192,8; BASE=162
def tongue(d,x,base,w,h,t,ph,sway,lean=0.):
    L=[];R=[]
    for i in range(33):
        s=i/32; cx=x+lean*s+sway*(s**1.4)*S(2*pi*(t+ph)-s*4.2); y=base-h*s*(1+.07*S(2*pi*(t*2+ph)))
        hw=w*((1-s)**.9)*(1+.35*S(pi*min(1,s*1.7)))
        L.append(((cx-hw)*K,y*K)); R.append(((cx+hw)*K,y*K))
    d.polygon(L+R[::-1],fill=255); d.ellipse(((x-w)*K,(base-w*.75)*K,(x+w)*K,(base+w*.75)*K),fill=255)
def shape(t,k):
    """silhouette of one colour layer; k shrinks it toward the base"""
    m=Image.new('L',(W*K,H*K)); d=ImageDraw.Draw(m)
    tongue(d,64,BASE-(1-k)*4,31*k,150*k,t,0,13*k)
    tongue(d,42,BASE,19*k**1.3,92*k*(1+.18*S(2*pi*t+1)),t,.37,9*k,-16*k)
    tongue(d,88,BASE,18*k**1.3,80*k*(1+.2*S(2*pi*t+3.5)),t,.68,9*k,17*k)
    if k>.6:   # licks that break off and rise
        for x0,ph,sz in((40,.1,7.5),(86,.55,6),(70,.82,5)):
            q=(t+ph)%1; y=BASE-62-92*q; x=x0+9*S(2*pi*(q+ph)); r=sz*(1-q)*k
            if r>1: d.polygon([((x-r)*K,y*K),((x+r*.3*S(q*9))*K,(y-r*2.4)*K),((x+r)*K,y*K),(x*K,(y+r)*K)],fill=255)
    return m.filter(ImageFilter.GaussianBlur(1.6*K)).point(lambda v:255 if v>118 else 0)
sheet=Image.new('RGBA',(W*N,H))
for f in range(N):
    t=f/N; im=Image.new('RGBA',(W*K,H*K))
    outer=shape(t,1.)
    glow=outer.resize((W,H)).filter(ImageFilter.GaussianBlur(7)).resize(im.size,Image.BILINEAR)
    g=Image.new('RGBA',im.size,(255,120,30,0)); g.putalpha(glow.point(lambda v:v*105//255)); im.alpha_composite(g)
    def paint(mask,col): im.paste(Image.new('RGBA',im.size,col+(255,)),(0,0),mask)
    paint(outer.filter(ImageFilter.GaussianBlur(2*K)).point(lambda v:255 if v>16 else 0),(96,28,34))   # ink rim
    paint(outer,(222,58,34)); paint(shape(t+.04,.8),(255,120,30)); paint(shape(t+.09,.58),(255,186,44)); paint(shape(t+.15,.36),(255,240,150))
    sheet.paste(im.resize((W,H),Image.LANCZOS),(f*W,0))
sheet.save(f'{ROOT}/burn.png')
P=Image.new('RGBA',sheet.size,(214,188,135,255)); P.alpha_composite(sheet)
P.convert('RGB').resize((W*N*2,H*2),Image.LANCZOS).save('/home/user/art/burn_prev.png')
