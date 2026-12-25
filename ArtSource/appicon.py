"""mobile app icon: the king on a sunburst. out: Assets/LineTacticsArt/AppIcon/{icon,foreground,background}.png"""
import os,math,sys
import kit,lords,stage
from PIL import Image,ImageDraw,ImageFilter
OUT='/home/user/line_tactics/Assets/LineTacticsArt/AppIcon'; pi=math.pi
def king():
    c=lords.LORDS['King']; c.skin='base'; kit.STYLE='color'; kit.LINE=.036
    sc=kit.Scene(1536,3.6,1.62,elev=12); un=c(sc); un.stage=1.; un.drop=0.; un.apply('idle',0.,pi+.04); sc.shot('/tmp/king_icon.png')
    return Image.open('/tmp/king_icon.png').convert('RGBA')
def backdrop(n=1024):
    k=3; N=n*k; im=Image.new('RGBA',(N,N)); d=ImageDraw.Draw(im); c=N/2
    for i in range(int(N*.75),0,-8):
        t=min(1,i/(N*.7)); col=tuple(int(a+(b-a)*t) for a,b in zip((120,190,255),(36,66,148)))
        d.ellipse([c-i,c-i,c+i,c+i],fill=col+(255,))
    r=Image.new('RGBA',(N,N)); e=ImageDraw.Draw(r)
    for i in range(16):
        a=i*pi/8; e.polygon([(c,c),(c+N*math.cos(a),c+N*math.sin(a)),(c+N*math.cos(a+pi/16),c+N*math.sin(a+pi/16))],fill=(255,255,255,34))
    return Image.alpha_composite(im,r).resize((n,n),Image.LANCZOS)
def fit(fg,n,frac,dy=0):
    """character centred in the middle `frac` of an n-square"""
    b=fg.getbbox(); cut=fg.crop(b); s=n*frac/max(cut.size); cut=cut.resize((int(cut.width*s),int(cut.height*s)),Image.LANCZOS)
    im=Image.new('RGBA',(n,n)); im.alpha_composite(cut,((n-cut.width)//2,(n-cut.height)//2+int(n*dy))); return im
def outline(fg,w):
    """cream sticker rim with an ink edge so the figure reads at 48 px"""
    a=fg.getchannel('A').point(lambda v:255 if v>90 else 0); out=Image.new('RGBA',fg.size)
    for r,col in((w+w//2,(36,34,44,255)),(w,(255,250,236,255))):
        m=a.filter(ImageFilter.GaussianBlur(r*.55)).point(lambda v:255 if v>10 else 0).filter(ImageFilter.GaussianBlur(1.2))
        out.paste(col,(0,0),m)
    out.alpha_composite(fg); return out
os.makedirs(OUT,exist_ok=True)
k=king()
# full icon: close on the king, feet may leave the frame
b=k.getbbox(); cut=k.crop((b[0],b[1],b[2],int(b[1]+(b[3]-b[1])*.86))); s=1024*.90/max(cut.size)
cut=cut.resize((int(cut.width*s),int(cut.height*s)),Image.LANCZOS); fg=Image.new('RGBA',(1024,1024)); fg.alpha_composite(cut,((1024-cut.width)//2,1024-cut.height+4))
icon=backdrop(); icon.alpha_composite(outline(fg,14)); icon.convert('RGB').save(OUT+'/icon.png')
backdrop().convert('RGB').save(OUT+'/background.png')
outline(fit(k,1024,.56),11).save(OUT+'/foreground.png')
r=icon.convert('RGBA'); o=Image.new('L',(4096,4096)); ImageDraw.Draw(o).ellipse([0,0,4095,4095],fill=255); r.putalpha(o.resize((1024,1024),Image.LANCZOS))
small=backdrop(); small.alpha_composite(outline(fit(k,1024,.76),12)); small.putalpha(r.getchannel('A')); small.save(OUT+'/round.png')
# preview: square, round, small
m=Image.new('L',(1024,1024)); ImageDraw.Draw(m).rounded_rectangle([0,0,1023,1023],230,fill=255)
W=Image.new('RGBA',(1400,720),(238,232,218,255))
def put(src,mask,size,x,y):
    t=src.convert('RGBA').resize((size,size),Image.LANCZOS); t.putalpha(mask.resize((size,size),Image.LANCZOS)); W.alpha_composite(t,(x,y))
put(icon,m,640,40,40)
ad=backdrop(); ad.alpha_composite(Image.open(OUT+'/foreground.png')); ad=ad.crop((171,171,853,853)).resize((1024,1024),Image.LANCZOS)
o=Image.new('L',(1024,1024)); ImageDraw.Draw(o).ellipse([0,0,1023,1023],fill=255)
put(ad,o.resize((1024,1024)),320,760,40); put(small,small.getchannel('A'),240,1120,100); put(icon,m,180,760,420); put(icon,m,96,1000,462); put(icon,m,48,1160,486)
W.convert('RGB').save('/mnt/project-files/art-samples/ui/app-icon.png')
