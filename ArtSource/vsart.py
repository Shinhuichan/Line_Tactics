"""match setup screen: VS letters, contact shadow and the two-sided backdrop"""
import os,math,random
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
R='/home/user/line_tactics/Assets/'; OUT=R+'LineTacticsArt/Resources/LTArt/Stage'; os.makedirs(OUT,exist_ok=True)
FONT=R+'Resource/YogiUDDae/Jalnan2/Jalnan2TTF.ttf'; INK=(36,34,44,255)
def vs():
    W,H=640,480; f=ImageFont.truetype(FONT,300)
    def mask(stroke,dy=0):
        m=Image.new('L',(W,H)); ImageDraw.Draw(m).text((W/2,H/2+dy),'VS',font=f,fill=255,anchor='mm',stroke_width=stroke,stroke_fill=255); return m
    im=Image.new('RGBA',(W,H))
    for m,c in((mask(26,14),INK),(mask(26),INK),(mask(12),(255,252,240,255)),(mask(5),INK)): im.paste(c,(0,0),m)
    face=mask(0); im.paste((246,190,60,255),(0,0),face)
    band=Image.new('L',(W,H)); ImageDraw.Draw(band).rectangle((0,0,W,H/2-20),fill=255)
    im.paste((255,220,112,255),(0,0),ImageChops.multiply(face,band))
    low=Image.new('L',(W,H)); ImageDraw.Draw(low).rectangle((0,H/2+66,W,H),fill=255)
    im.paste((222,148,44,255),(0,0),ImageChops.multiply(face,low))
    im=im.rotate(5,Image.BICUBIC); b=im.getbbox(); im.crop((b[0]-6,b[1]-6,b[2]+6,b[3]+6)).save(OUT+'/vs.png')
def shadow():
    m=Image.new('L',(512,128)); ImageDraw.Draw(m).ellipse((16,16,496,112),fill=110); m=m.filter(ImageFilter.GaussianBlur(7))
    im=Image.new('RGBA',(512,128),(20,18,32,0)); im.putalpha(m); im.save(OUT+'/shadow.png')
def backdrop():
    W,H,K=1920,1080,2; mid=740; lean=30; rnd=random.Random(3)
    def side(top,bot,ray,cx):
        g=Image.new('RGBA',(1,H*K))
        for y in range(H*K): g.putpixel((0,y),tuple(int(a+(b-a)*y/(H*K-1)) for a,b in zip(top,bot))+(255,))
        g=g.resize((W*K,H*K))
        r=Image.new('RGBA',g.size,ray+(0,)); d=ImageDraw.Draw(r); c=(cx*K,H*K*.62)
        for i in range(18):
            a=i*math.pi*2/18
            d.polygon([c,(c[0]+2600*K*math.cos(a),c[1]+2600*K*math.sin(a)),(c[0]+2600*K*math.cos(a+.15),c[1]+2600*K*math.sin(a+.15))],fill=ray+(26,))
        g=Image.alpha_composite(g,r); d=ImageDraw.Draw(g)
        d.polygon([(0,H*K),(0,880*K),(W*K,880*K),(W*K,H*K)],fill=tuple(int(v*.72) for v in bot)+(255,))
        d.line([(0,880*K),(W*K,880*K)],fill=INK,width=5*K)
        return g
    left=side((70,108,190),(46,66,128),(190,214,255),360); right=side((188,72,76),(120,40,54),(255,196,176),1120)
    m=Image.new('L',left.size); ImageDraw.Draw(m).polygon([((mid+lean)*K,0),(W*K,0),(W*K,H*K),((mid-lean)*K,H*K)],fill=255)
    im=Image.composite(right,left,m); d=ImageDraw.Draw(im)
    d.line([((mid+lean)*K,-8),((mid-lean)*K,H*K+8)],fill=INK,width=30*K)
    d.line([((mid+lean)*K,-8),((mid-lean)*K,H*K+8)],fill=(247,238,220,255),width=18*K)
    im.resize((W,H),Image.LANCZOS).convert('RGB').save(OUT+'/backdrop.png')
vs(); shadow(); backdrop()
