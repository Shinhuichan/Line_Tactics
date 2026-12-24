"""neutral watchtower between the lanes: stone foot, timber braces, lookout deck with a brass spyglass; flag shows the owner"""
import numpy as np
from PIL import Image
import kit,props
from kit import *
from props import *
from works import cyl
S,C,pi=math.sin,math.cos,math.pi
RES='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
def Tower(flag,trim,glow):
    class T:
        size=384; ortho=7.8; cz=2.75; frames=8
        def __init__(s,sc):
            s.sc=sc; P=sc.put; g=rng(11)
            P(disc(1.7,1.4,'dark',0,k=2,alpha=.3),V(0,0,0)); P(disc(1.5,1.24,'dirt',.01,k=6),V(0,0,0))
            for i in range(10):      # foot stones
                a=2*pi*i/10+.2; P(ball(g.uniform(.2,.3),'stone',sz=.7),V(1.12*C(a),.92*S(a),.1))
            P(obj(*lathe([(1.02,0),(.9,.5),(.82,1.15),(.92,1.2),(.92,1.34),(.8,1.36)],8),'stone',smooth=False),V(0,0,0))
            P(box(.4,.14,.66,'dark',line=.04),V(0,-.86,.38)); P(box(.56,.12,.12,'wood',line=.035),V(0,-.9,.76))
            legs=[(-.55,-.55),(.55,-.55),(.55,.55),(-.55,.55)]
            for x,y in legs: P(capsule(float(np.linalg.norm(V(-x*.28,-y*.28,1.75))),.1,.09,'wood'),V(x,y,1.3),frame(V(-x*.28,-y*.28,1.75)/np.linalg.norm(V(-x*.28,-y*.28,1.75))))
            for i in range(4):       # cross braces
                (x0,y0),(x1,y1)=legs[i],legs[(i+1)%4]
                for a,b in((V(x0,y0,1.35),V(x1*.76,y1*.76,2.7)),(V(x1,y1,1.35),V(x0*.76,y0*.76,2.7))):
                    d=b-a; P(capsule(float(np.linalg.norm(d)),.04,.04,'leather',line=.02),a,frame(d/np.linalg.norm(d)))
            P(obj(*lathe([(.1,3.0),(1.12,3.02),(1.12,3.22),(1.0,3.24)],8),'wood',smooth=False),V(0,0,0))
            P(torus_(1.1,.07,trim),V(0,0,3.12))
            for i in range(8):       # railing
                a=2*pi*i/8+pi/8; P(capsule(.5,.055,.055,'wood'),V(1.0*C(a),1.0*S(a),3.22))
            P(torus_(1.0,.055,'leather'),V(0,0,3.72))
            for x,y in((-.6,.5),(.6,.5),(-.6,-.5),(.6,-.5)): P(capsule(1.6,.05,.05,'wood'),V(x,y,3.22))
            P(obj(*lathe([(.86,4.78),(.56,5.14),(.24,5.52),(.02,5.8)],8),flag,smooth=False),V(0,0,0)); P(torus_(.82,.06,trim),V(0,0,4.8))
            P(ball(.13,'gold'),V(0,0,5.84)); P(capsule(.85,.035,.035,'wood'),V(0,0,5.84))
            s.scope=[obj(*lathe([(.13,0),(.17,.36),(.22,.38),(.22,.82),(.26,.84),(.26,.95)],10),'gold',smooth=False),ball(.2,glow,sy=1.,flat=True)]
            s.lamp=ball(.19,glow,flat=True); s.flag=Sheet(8,4,flag)
        def apply(s,u):
            w=2*pi*u; P=s.sc.put
            yaw=1.0+.6*S(w); d=V(S(yaw),-C(yaw),.04); d/=np.linalg.norm(d); o=V(0,0,4.0)
            P(s.scope[0],o-d*.1,frame(d)); P(s.scope[1],o+d*.86)
            P(s.lamp,V(0,0,4.62),scale=1+.12*S(w*2))
            def f(i,j):
                ln=1.15*i; h=.55*(1-.45*i)
                return V(.04+ln,.12*S(w-i*5)*i,6.66-(j*h)-.12*i)
            s.flag.set(f); P(s.flag,V(0,0,0))
    return T
NAMES={'Tower_Neutral':('white','stone','glow'),'Tower_Blue':('cloth','gold','glow'),'Tower_Red':('red','gold','fire')}
for n,a in NAMES.items(): props.B[n]=Tower(*a)

def pack():
    """one strip per owner, cropped to a square around the whole tower (the game draws it 4 world units wide)"""
    names={'Tower_Neutral':'Watchtower','Tower_Blue':'WatchtowerBlue','Tower_Red':'WatchtowerRed'}
    frames={n:[Image.open(f'out/color/{n}/idle_{f:02d}.png').convert('RGBA') for f in range(8)] for n in names}
    boxes=[i.getchannel('A').point(lambda a:255 if a>30 else 0).getbbox() for v in frames.values() for i in v]
    x0,y0,x1,y1=min(b[0] for b in boxes),min(b[1] for b in boxes),max(b[2] for b in boxes),max(b[3] for b in boxes)
    side=max(x1-x0,y1-y0)+8; cx,cy=(x0+x1)//2,(y0+y1)//2; crop=(cx-side//2,cy-side//2,cx-side//2+side,cy-side//2+side)
    for n,out in names.items():
        s=Image.new('RGBA',(256*8,256))
        for f,i in enumerate(frames[n]): s.paste(i.crop(crop).resize((256,256),Image.LANCZOS),(f*256,0))
        s.save(f'{RES}/Buildings/{out}_idle.png'); print(out,crop)

if __name__=="__main__":
    import sys
    for n in sys.argv[1:]: props.bake(n,"color")
    pack()
