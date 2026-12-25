"""area effects as cel-shaded pictures: every sheet fills its frame exactly to the hit range.
one row of equal frames -> LTArt/Area/{name}.png"""
import os,math,random
from PIL import Image,ImageDraw,ImageFilter
OUT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Area'; os.makedirs(OUT,exist_ok=True)
INK=(36,30,44); S,C,pi=math.sin,math.cos,math.pi; K=3
def rgba(c,a=255): return tuple(c)+(max(0,min(255,int(a))),)
class F:
    def __init__(s,w,h): s.w,s.h=w,h; s.im=Image.new('RGBA',(w*K,h*K))
    def layer(s,fn,a=1.):
        l=Image.new('RGBA',s.im.size); fn(ImageDraw.Draw(l))
        if a<1: l.putalpha(l.getchannel('A').point(lambda v:int(v*max(0,a))))
        s.im=Image.alpha_composite(s.im,l)
    def poly(s,pts,fill,line=0,a=1.,ink=INK):
        q=[(x*K,y*K) for x,y in pts]
        def f(d):
            if fill: d.polygon(q,fill=rgba(fill))
            if line: d.line(q+q[:2],fill=rgba(ink),width=int(line*K),joint='curve')
        s.layer(f,a)
    def oval(s,x,y,rx,ry,fill,line=0,a=1.,ink=INK):
        if rx<=.5 or ry<=.5: return
        s.layer(lambda d:d.ellipse([(x-rx)*K,(y-ry)*K,(x+rx)*K,(y+ry)*K],fill=rgba(fill) if fill else None,outline=rgba(ink) if line else None,width=int(line*K)),a)
    def get(s): return s.im.resize((s.w,s.h),Image.LANCZOS)
def sheet(name,frames):
    w,h=frames[0].size; s=Image.new('RGBA',(w*len(frames),h))
    for i,f in enumerate(frames): s.paste(f,(i*w,0))
    s.save(f'{OUT}/{name}.png'); return frames
def blob(cx,cy,r,n,wob,seed,ph=0.):
    g=random.Random(seed); k=[g.uniform(1-wob,1) for _ in range(n)]
    return [(cx+r*k[i]*C(2*pi*i/n+ph),cy+r*k[i]*S(2*pi*i/n+ph)) for i in range(n)]
def burst(cx,cy,r,inner,n,seed,ph=0.):
    g=random.Random(seed); out=[]
    for i in range(2*n):
        a=pi*i/n+ph; q=r*g.uniform(.86,1) if i%2==0 else r*inner*g.uniform(.85,1.1); out.append((cx+q*C(a),cy+q*S(a)))
    return out

def lava():
    W,H=640,128; frames=[]
    def edge(inset,amp,seed):
        g=random.Random(seed); pts=[]
        for x in range(14,W-13,22): pts.append((x,inset+g.uniform(0,amp)))
        for y in range(30,H-29,22): pts.append((W-inset-g.uniform(0,amp),y))
        for x in range(W-14,13,-22): pts.append((x,H-inset-g.uniform(0,amp)))
        for y in range(H-30,29,-22): pts.append((inset+g.uniform(0,amp),y))
        return pts
    g=random.Random(4)
    spots=[(g.uniform(40,W-40),g.uniform(34,H-34),g.uniform(14,30),g.random()) for _ in range(16)]
    bubbles=[(g.uniform(36,W-36),g.uniform(32,H-32),g.uniform(6,12),g.random()) for _ in range(14)]
    crust=[(g.uniform(50,W-50),g.uniform(36,H-36),g.uniform(9,17),g.random()) for _ in range(9)]
    for i in range(8):
        t=i/8; f=F(W,H)
        f.poly(edge(2,7,1),(62,38,40),3.5)              # scorched rock rim, reaching the hit box
        f.poly(edge(13,6,2),(226,74,30),3)
        f.poly(edge(22,8,3),(255,128,34))
        for x,y,r,ph in spots:
            q=S(2*pi*(t+ph)); f.poly(blob(x+7*q,y+3*C(2*pi*(t+ph)),r*(.85+.15*q),10,.35,int(ph*999)),(255,184,44)); f.oval(x+7*q,y+3*C(2*pi*(t+ph)),r*.38,r*.26,(255,230,110))
        for x,y,r,ph in crust: f.poly(blob(x+5*S(2*pi*(t+ph)),y,r,7,.4,int(ph*997)),(104,48,42),2.5)
        for x,y,r,ph in bubbles:
            p=(t+ph)%1
            if p<.7: rr=r*(.3+p); f.oval(x,y,rr,rr*.8,(255,206,70),2.5); f.oval(x-rr*.3,y-rr*.3,rr*.25,rr*.2,(255,250,200))
            else:
                for k in range(6): a=k*pi/3+ph; d=r*(1+(p-.7)*4); f.oval(x+d*C(a),y+d*S(a)*.8,3,3,(255,236,130),0,1-(p-.7)*2.6)
        frames.append(f.get())
    return sheet('lava',frames)

def blast(name,hot,mid,core,smoke,seed):
    N=384; c=N/2; R=N/2-4; frames=[]
    g=random.Random(seed); puffs=[(g.uniform(0,2*pi),g.uniform(.15,.72),g.uniform(.18,.3),g.random()) for _ in range(16)]
    for i in range(10):
        f=F(N,N); grow=[.45,.8,1,1,1,1,1,1,1,1][i]
        if i>=2: f.oval(c,c,R*.62,R*.62,(60,44,40),0,.55*(1-max(0,i-6)/4))          # scorch on the ground
        if i<5:   # the edge of the hit range
            f.oval(c,c,R*grow,R*grow,mid,0,.28*(1-i/6))
            f.oval(c,c,R*grow,R*grow,None,7,1-i/6,hot); f.oval(c,c,R*grow+2,R*grow+2,None,2.5,1-i/6)
        if i<4:
            s=[.55,.82,.92,.74][i]
            f.poly(burst(c,c,R*s,.56,12,seed+i,i*.13),hot,5); f.poly(burst(c,c,R*s*.72,.6,10,seed+9+i,.2+i*.1),mid); f.poly(burst(c,c,R*s*.45,.7,8,seed+20+i),core)
        if i>=3:
            p=(i-3)/6
            for a,d,r,ph in puffs:
                q=R*(d+.2*p); rr=R*r*(1-.55*p)*(.85+.3*ph); x,y=c+q*C(a),c+q*S(a)-R*.06*p
                f.oval(x,y,rr,rr,smoke,3,1-p**1.6)
                f.oval(x-rr*.25,y-rr*.28,rr*.55,rr*.5,tuple(min(255,v+38) for v in smoke),0,1-p**1.6)
                if i<6: f.oval(x+rr*.1,y+rr*.15,rr*.42*(1-p*1.6),rr*.42*(1-p*1.6),hot,0,1)
        if 1<=i<8:
            for k in range(14):
                a=k*2*pi/14+.3; d=R*min(.95,.35+.12*i); rr=R*.045*(1-i/9)
                f.poly([(c+d*C(a)+rr*C(a+q),c+d*S(a)+rr*S(a+q)) for q in(0,2.3,3.9)],core,2.5)
        frames.append(f.get())
    return sheet(name,frames)

def stench():
    N=256; c=N/2; R=N/2-3; frames=[]
    g=random.Random(8); puffs=[(2*pi*k/11+g.uniform(-.2,.2),g.uniform(.55,.7),g.uniform(.24,.31),g.random()) for k in range(11)]+[(g.uniform(0,6.28),g.uniform(0,.35),g.uniform(.25,.34),g.random()) for _ in range(5)]
    for i in range(8):
        f=F(N,N); t=i/7; grow=min(1,.6+t*1.2); fade=1-max(0,t-.55)/.5
        f.oval(c,c,R*grow,R*grow,(120,170,60),0,.3*fade); f.oval(c,c,R*grow,R*grow,None,3,.9*fade,(86,120,40))
        for a,d,r,ph in puffs:
            x,y=c+R*d*grow*C(a+t*.6),c+R*d*grow*S(a+t*.6); rr=R*r*grow*(.9+.2*S(6*t+ph*6))
            f.oval(x,y,rr,rr,(140,190,70),2.5,.62*fade); f.oval(x-rr*.2,y-rr*.25,rr*.5,rr*.45,(188,222,104),0,.7*fade)
        for k in range(6):
            a=k*1.05+t*2; d=R*(.2+.5*((k*.37+t)%1)); f.oval(c+d*C(a),c+d*S(a),5,5,(222,240,140),2,fade)
        frames.append(f.get())
    return sheet('stench',frames)

def shatter():
    N=256; c=N/2; R=N/2-3; frames=[]
    for i in range(8):
        f=F(N,N); t=i/7; reach=[.35,.7,.95,1,1,1,1,1][i]; fade=1-max(0,t-.45)/.6
        f.oval(c,c,R*reach,R*reach,(120,215,240),0,.3*fade); f.oval(c,c,R*reach,R*reach,None,4,fade,(150,235,255)); 
        if i<3: f.poly(burst(c,c,R*reach*.7,.35,8,3+i),(238,252,255),3.5)
        for k in range(10):
            a=k*2*pi/10+.25; d=R*(.2+.62*min(1,t*1.8)); L=R*.3*(1-t*.55); w=L*.3
            x,y=c+d*C(a),c+d*S(a); u,v=(C(a),S(a)),(-S(a),C(a))
            f.poly([(x+u[0]*L*.6,y+u[1]*L*.6),(x+v[0]*w,y+v[1]*w),(x-u[0]*L*.4,y-u[1]*L*.4),(x-v[0]*w,y-v[1]*w)],(122,214,238),3,fade)
            f.poly([(x+u[0]*L*.55,y+u[1]*L*.55),(x+v[0]*w*.7,y+v[1]*w*.7),(x-u[0]*L*.2,y-u[1]*L*.2)],(230,250,255),0,fade)
        frames.append(f.get())
    return sheet('shatter',frames)

def smash():
    W,H=192,384; frames=[]; g=random.Random(12)
    cracks=[]
    for k in range(5):
        x,y=W/2,H-14; pts=[(x,y)]; tx=W*(.12+.19*k)
        for j in range(1,7):
            x=W/2+(tx-W/2)*(j/6)+g.uniform(-13,13); y=H-14-(H-40)*(j/6)*g.uniform(.92,1.02); pts.append((x,y))
        cracks.append(pts)
    rocks=[(g.uniform(20,W-20),g.uniform(22,H-22),g.uniform(9,19),g.randrange(999)) for _ in range(16)]
    for i in range(8):
        f=F(W,H); t=i/7; fade=1-max(0,t-.5)/.55; reach=min(1,(i+1)/3)
        top=H-4-(H-8)*reach
        f.poly([(8,top),(W-8,top),(W-8,H-4),(8,H-4)],(150,112,74),0,.34*fade)
        f.poly([(5,top),(W-5,top),(W-5,H-3),(5,H-3)],None,4,fade,(214,66,50))   # the struck box
        for pts in cracks:
            q=pts[:max(2,int(len(pts)*reach+.5))]
            for w,col in((13,INK),(6,(255,170,60) if i<4 else (90,64,50))):
                f.layer(lambda d:d.line([(x*K,y*K) for x,y in q],fill=rgba(col),width=int(w*K*(1-.4*t)),joint='curve'),fade)
        for x,y,r,s in rocks:
            if y<top: continue
            lift=26*S(pi*min(1,t*1.5)); rr=r*(1-.35*t)
            f.oval(x,y+4,rr*.8,rr*.4,INK,0,.25*fade); f.poly(blob(x,y-lift,rr,6,.4,s),(172,134,96),3,fade); f.poly(blob(x-rr*.2,y-lift-rr*.25,rr*.45,5,.3,s+1),(214,180,136),0,fade)
        if 1<=i<=5:
            for k in range(9):
                x=14+k*(W-28)/8; y=top+18+(k%2)*14; rr=14+4*i
                f.oval(min(max(x,rr),W-rr),max(rr,y),rr,rr*.8,(232,212,178),2,.75*(1-i/6))
        frames.append(f.get())
    return sheet('smash',frames)

def wave():
    W,H=320,160; frames=[]
    for i in range(4):
        f=F(W,H); w=i*pi/2
        def arc(y0,depth,half,th):
            top=[(W/2+half*(2*j/24-1),y0+depth*(2*j/24-1)**2) for j in range(25)]
            bot=[(x,y+th*max(0,1-abs((x-W/2)/half))**.7) for x,y in reversed(top)]
            return top+bot
        for k,(y,a) in enumerate(((66,.35),(46,.6))): f.poly(arc(y+4*S(w+k),62,140-k*4,20),(120,200,250),0,a)
        f.poly(arc(8+3*S(w),84,156,56),(96,184,250),5)
        f.poly(arc(16+3*S(w),74,140,30),(176,230,255)); f.poly(arc(21+3*S(w),62,112,13),(250,254,255))
        for k in range(5):
            x=60+k*50+8*S(w+k); y=104+(k*19+i*11)%44; f.poly([(x,y),(x+4,y+10),(x,y+24),(x-4,y+10)],(214,242,255),0,.9)
        frames.append(f.get())
    return sheet('wave',frames)

def bubble():
    N=256; c=N/2; R=N/2-4; frames=[]
    for i in range(6):
        f=F(N,N); t=i/6
        for k in range(10): f.oval(c,c,R*(1-k*.05),R*(1-k*.05),(255,255,255),0,.055 if k<4 else .012)
        f.oval(c,c,R,R,None,9,.95,(255,255,255)); f.oval(c,c,R-13,R-13,None,3,.45,(255,255,255)); f.oval(c,c,R+2,R+2,None,2,.5)
        f.layer(lambda d:d.arc([(c-R*.76)*K,(c-R*.76)*K,(c+R*.76)*K,(c+R*.76)*K],196,252,fill=(255,255,255,235),width=12*K))
        f.oval(c+R*.42,c-R*.55,7,7,(255,255,255))
        for k in range(3):
            a=2*pi*(t+k/3); x,y=c+(R-7)*C(a),c+(R-7)*S(a); q=13
            f.poly([(x,y-q),(x+q*.28,y-q*.28),(x+q,y),(x+q*.28,y+q*.28),(x,y+q),(x-q*.28,y+q*.28),(x-q,y),(x-q*.28,y-q*.28)],(255,255,255))
        frames.append(f.get())
    return sheet('bubble',frames)

def rings():
    for name,N,th,n in(('range_s',256,5,28),('range_l',1024,6,110)):
        f=F(N,N); c=N/2; R=N/2-th
        f.oval(c,c,R,R,(255,255,255),0,.07 if name=='range_s' else .03)
        def d_(d):
            for i in range(n): d.arc([(c-R-th/2)*K,(c-R-th/2)*K,(c+R+th/2)*K,(c+R+th/2)*K],360*i/n,360*(i+.6)/n,fill=(255,255,255,255),width=th*K)
        f.layer(d_); f.get().save(f'{OUT}/{name}.png')
    f=F(64,16); f.layer(lambda d:d.rounded_rectangle([6*K,1*K,46*K,15*K],7*K,fill=(255,255,255,255))); f.get().save(f'{OUT}/dash.png')

all_=dict(lava=lava(),bomb=blast('bomb',(255,140,40),(255,206,64),(255,250,214),(122,108,112),3),magic=blast('magic',(150,96,232),(110,196,255),(240,250,255),(168,150,214),17),
          stench=stench(),shatter=shatter(),smash=smash(),wave=wave(),bubble=bubble()); rings()
rows=[]
for n,fr in all_.items():
    h=150 if n!='smash' else 300; rows.append([x.resize((int(x.width*h/x.height),h),Image.LANCZOS) for x in fr])
W=Image.new('RGBA',(max(sum(i.width+6 for i in r) for r in rows),sum(r[0].height+10 for r in rows)),(122,154,98,255)); y=0
for r in rows:
    x=0
    for i in r: W.alpha_composite(i,(x,y)); x+=i.width+6
    y+=r[0].height+10
W.convert('RGB').save('/mnt/project-files/art-samples/ui/area-effects.png')
