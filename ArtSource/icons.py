import sys,os,math,numpy as np
import kit,units; from kit import *; from units import *; from props import flame,setflame,ball
from PIL import Image,ImageDraw
import random
R4=1024
def frame_icon(img,c0,c1,rays=None,path=None,border='#15131a',rim='#d9b25c'):
    """radial background + ink frame, drawn at 1024 and reduced to 256"""
    N=R4; y,x=np.mgrid[0:N,0:N]/N-.5; d=np.clip(np.hypot(x,y+.05)/.62,0,1)[...,None]; h=lambda c:np.array([int(c[i:i+2],16) for i in(1,3,5)])
    q=np.floor(d*5)/5; a=h(c0)*(1-q)+h(c1)*q
    if rays: m=(np.sin(np.arctan2(y+.02,x)*11)>.25)[...,None]&(d>.12); a=np.where(m,a*.86+h(rays)*.14,a)
    bg=Image.fromarray(a.astype('uint8')).convert('RGBA'); bg.alpha_composite(img.resize((N,N),1))
    m=Image.new('L',(N,N),0); ImageDraw.Draw(m).rounded_rectangle((16,16,N-17,N-17),120,fill=255); o=Image.new('RGBA',(N,N)); o.paste(bg,(0,0),m)
    D=ImageDraw.Draw(o); D.rounded_rectangle((16,16,N-17,N-17),120,outline=border,width=66); D.rounded_rectangle((38,38,N-39,N-39),100,outline=rim,width=26); o.resize((256,256),1).save(path)
def shot(sc): sc.shot('/tmp/ic.png'); return Image.open('/tmp/ic.png').convert('RGBA')
def portrait(name,anim,u,d,ortho,cz,cx=0.,yaw=None):
    c=UN[name]; kit.LINE=.022*ortho/1.6; sc=Scene(512,ortho,cz,elev=14); sc.sc.camera.location.x=cx; un=c(sc); un.apply(anim,u,YAW[d]+(yaw or 0)); un.sh.hide_render=True; return shot(sc)
def symbol(f,ortho=2.6):
    kit.LINE=.045; sc=Scene(512,ortho,0,elev=0); f(sc); return shot(sc)
def tilt(a): return Ry(a)
def fury(sc):
    for i in range(9):
        x=(i-4)*.24; b=flame(r=.24,c='rage' if i%2 else 'fire'); setflame(sc,b,(x,.6,-1.05),1.35-.5*abs(x)+.25*(i%2),i*1.7,.13)
    for i in range(5): b=flame(r=.15,c='fire2'); setflame(sc,b,((i-2)*.3,.4,-1.05),.8-.3*abs(i-2)/2,i*2.1,.1)
    R=I3; W=.17; sc.put(prism([(-W,-.32),(W,-.32),(W*.9,.72),(0,1.02),(-W*.9,.72)],.1,'steel'),V(0,0,0)); sc.put(prism([(-.04,-.3),(.04,-.3),(.02,.7),(-.02,.7)],.2,'steel2',line=0),V(0,0,0)); sc.put(box(.72,.16,.13,'gold',(0,0,-.38)),V(0,0,0)); sc.put(capsule(.36,.055,.055,'leather'),V(0,0,-.80)); sc.put(ball(.10,'gold'),V(0,0,-.88))
I3=np.eye(3)
def firearrow(sc):
    d=V(.72,0,.69); d/=np.linalg.norm(d); R=frame(d,V(0,1,0)); o=-d*1.05
    sc.put(capsule(1.75,.045,.045,'wood'),o,R); 
    for q in(-1,1): sc.put(prism([(0,0),(.20,-.14),(.20,.22),(0,.40)],.05,'white'),o+d*.02,R@np.diag([q,1.,1.]))
    tip=o+d*1.72
    n=V(-d[2],0,d[0])
    for i,(r,L,c,w) in enumerate([(.17,1.15,'rage',.42),(.20,1.35,'rage',.16),(.17,1.05,'rage',-.30),(.15,1.0,'fire',.24),(.17,1.1,'fire',-.04),(.10,.65,'fire2',.06)]):
        t=flame(r=r,c=c); t.set([tip+d*(.16-L*j)+n*(w*j**.8*1.25+.07*S(j*7+i*2)*j)+V(0,-.1-.08*(i//3)-.1*(i==5),.10*j) for j in np.linspace(0,1,9)]); sc.put(t,V(0,0,0))
    sc.put(cone(.17,0,.42,'steel',n=4,smooth=False),tip+V(0,-.7,0),R)
def frenzy(sc):
    for i in range(3):
        x=(i-1)*.42; a=np.linspace(0,1,20)
        def sl(k,w,c,y,al=1.):
            top=[(x+.42-.95*t+.18*S(t*pi)+w*S(pi*min(1,t*.96+.02)),.86-1.72*t) for t in a]; bot=[(x+.42-.95*t+.18*S(t*pi)-w*S(pi*min(1,t*.96+.02)),.86-1.72*t) for t in a[::-1]]
            sc.put(prism(top+bot,.05,c,flat=True,line=.06 if k==0 else 0),V(0,y,0))
        sl(0,.13,'rage',.0); sl(1,.055,'glow',-.1)
    for i in range(3): sc.put(horn(.55,.13,.8,'horn'),V(-.56+(i-1)*.42,-.3,-.62),Ry(pi+.55))
def growth(sc):
    c=Giant; 
    for k,(x,z,s,y) in enumerate([(-.62,-.55,.42,0),(.0,-.38,.62,.3),(.0,.0,0,0)][:2]): pass
    for x,h,m in((-.72,.95,.55),(.0,1.5,.8),(.72,.95,.55)):
        w=.34*m/.55*.8; p=[(-w*.5,0),(w*.5,0),(w*.5,h*.55),(w,h*.55),(0,h),(-w,h*.55),(-w*.5,h*.55)]; sc.put(prism(p,.12,'red' if x else 'fire2'),V(x,.2 if x else 0,-.85 if x else -.62))
    for q in(-1,1): sc.put(horn(.62,.14,1.0),V(q*.26,-.3,-.78),(I3 if q>0 else Rz(pi))@Ry(.95)@np.diag([-1.,1,1]))
def grown():
    a=portrait('Giant','special',1.,'S',4.6,2.0,.35); kit.LINE=.045; sc=Scene(512,2.6,0,elev=0)
    for z in(-.55,.0,.55): h=.50; w=.30; sc.put(prism([(-w,0),(0,h*.62),(w,0),(w,h*.5),(0,h*1.15),(-w,h*.5)],.1,'fire2',line=.05),V(.80,0,z-.28))
    b=shot(sc); a.alpha_composite(b); return a
if __name__=='__main__':
    for st in ['color','mono']:
        kit.STYLE=st; o=f'out/{st}/icons'; os.makedirs(o,exist_ok=True); c=st=='color'
        hu=('#a9cdf2','#3d6db0','#ffffff') if c else ('#ffffff','#cfcbc0',None); de=('#e2a0b4','#5b2a4d','#ffd0c0') if c else ('#f4f1e8','#a39f98',None); rim='#d9b25c' if c else '#f4f1e8'
        J=[('Unit_Swordman',lambda:portrait('Swordman','idle',.2,'SE',2.05,1.32,-.02),hu),('Unit_Archer',lambda:portrait('Archer','attack',.5,'SE',2.15,1.30,.12),hu),('Unit_Skirmisher',lambda:portrait('Skirmisher','idle',.1,'SE',1.85,1.05,.10),de),('Unit_Giant',lambda:portrait('Giant','idle',.0,'SE',3.0,1.95,0.),de),
           ('Upgrade_Fury',lambda:symbol(fury),hu),('Upgrade_FireArrow',lambda:symbol(firearrow),hu),('Upgrade_Frenzy',lambda:symbol(frenzy),de),('Upgrade_GiantGrowth',lambda:grown(),de)]
        for n,f,(a,b,r) in J: frame_icon(f(),a,b,r,f'{o}/{n}.png',rim=rim)
