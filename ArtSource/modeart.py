"""art for the mode screens: expedition map, victory stamps, ten challenge icons, mode flags (flat cel style, ink outline)"""
import os,math,random
from PIL import Image,ImageDraw,ImageFont,ImageFilter
R='/home/user/line_tactics/Assets/'; OUT=R+'LineTacticsArt/Resources/LTArt/'
FONT=R+'Resource/YogiUDDae/Jalnan2/Jalnan2TTF.ttf'
INK='#24222c'; CREAM='#f7eedc'; GOLD='#f6be3c'; GOLD2='#d8922c'; RED='#d8413a'; BLUE='#3f78d6'; BLUE2='#274f9c'; PURPLE='#8a5f98'
STEEL='#c3cedb'; STONE='#a9b0bb'; WOOD='#a8713f'; GREEN='#7fa650'
S,C,pi=math.sin,math.cos,math.pi
class Pad:
    """draw in final pixel units at k times the size"""
    def __init__(s,w,h,k=4,bg=None):
        s.w,s.h,s.k=w,h,k; s.im=Image.new('RGBA',(w*k,h*k),bg or (0,0,0,0)); s.d=ImageDraw.Draw(s.im)
    def p(s,pts): return [(x*s.k,y*s.k) for x,y in pts]
    def poly(s,pts,fill,line=4,ink=INK):
        q=s.p(pts); s.d.polygon(q,fill=fill)
        if line: s.d.line(q+q[:2],fill=ink,width=int(line*s.k),joint='curve')
    def oval(s,cx,cy,rx,ry,fill,line=4,ink=INK):
        s.d.ellipse([(cx-rx)*s.k,(cy-ry)*s.k,(cx+rx)*s.k,(cy+ry)*s.k],fill=fill,outline=ink if line else None,width=int(line*s.k))
    def line(s,pts,fill,w):
        s.d.line(s.p(pts),fill=fill,width=int(w*s.k),joint='curve')
        for x,y in(pts[0],pts[-1]): s.oval(x,y,w/2,w/2,fill,0)
    def stroke(s,pts,fill,w,edge=4): s.line(pts,INK,w+edge*2); s.line(pts,fill,w)
    def box(s,x,y,w,h,fill,line=4,r=0): s.d.rounded_rectangle([x*s.k,y*s.k,(x+w)*s.k,(y+h)*s.k],r*s.k,fill=fill,outline=INK if line else None,width=int(line*s.k))
    def text(s,x,y,t,size,fill,edge=0,ink=INK):
        s.d.text((x*s.k,y*s.k),t,font=ImageFont.truetype(FONT,int(size*s.k)),fill=fill,anchor='mm',stroke_width=int(edge*s.k),stroke_fill=ink)
    def save(s,path): os.makedirs(os.path.dirname(path),exist_ok=True); s.im.resize((s.w,s.h),Image.LANCZOS).save(path)
def star(cx,cy,r,r2,n=5,a0=-pi/2): return [(cx+(r if i%2==0 else r2)*C(a0+pi*i/n),cy+(r if i%2==0 else r2)*S(a0+pi*i/n)) for i in range(2*n)]
def shield(p,cx,cy,w,h,fill):
    p.poly([(cx-w/2,cy-h/2),(cx+w/2,cy-h/2),(cx+w/2,cy),(cx+w*.28,cy+h*.3),(cx,cy+h/2),(cx-w*.28,cy+h*.3),(cx-w/2,cy)],fill,6)
def flagpole(p,x,y,h,col,w=40,face=1):
    p.stroke([(x,y),(x,y-h)],WOOD,6,3); p.poly([(x,y-h+2),(x+face*w,y-h+10),(x+face*w*.7,y-h+w*.45),(x+face*w,y-h+w*.8),(x,y-h+w*.75)],col,4); p.oval(x,y-h-4,7,7,GOLD,3)

# ── challenge icons (256) ──
def c0(p):
    for i,x in enumerate((48,104,160)): p.box(x,62,48,40,STONE,6)
    p.box(38,96,180,116,STONE,6)
    for y,o in((126,0),(156,28),(186,0)):
        p.line([(42,y),(214,y)],'#7d8a9c',4)
        for x in range(70+o,210,56): p.line([(x,y-30),(x,y)],'#7d8a9c',4)
    shield(p,128,150,92,108,BLUE); p.poly(star(128,142,28,12),GOLD,4)
def c1(p):
    for pts,col in(([(128,222),(128,156),(66,92)],BLUE),([(128,222),(128,156),(190,92)],RED)): p.stroke(pts,col,30,6)
    p.poly([(34,58),(100,66),(42,124)],BLUE,6); p.poly([(222,58),(156,66),(214,124)],RED,6); p.line([(128,212),(128,160)],CREAM,8)
def c2(p):
    p.oval(128,200,100,30,'#b08d63',6)
    p.poly([(56,194),(78,112),(120,80),(132,132),(112,150),(130,196)],STONE,6); p.poly([(142,196),(132,156),(154,138),(146,96),(186,118),(204,192)],'#8790a0',6)
    p.line([(136,70),(120,108),(142,128),(122,160),(136,204)],RED,7)
    p.stroke([(196,40),(196,88)],RED,18,5); p.poly([(168,80),(224,80),(196,116)],RED,5)
def c3(p):
    p.poly([(80,24),(120,24),(146,110),(108,122)],BLUE,6); p.poly([(176,24),(136,24),(110,110),(148,122)],RED,6)
    p.oval(128,156,76,76,GOLD,7); p.oval(128,156,56,56,'#ffdc70',4); p.poly(star(128,158,50,21),CREAM,5)
def c4(p):
    p.oval(128,186,108,46,CREAM,6); p.oval(128,186,76,32,RED,4); p.oval(128,186,42,18,CREAM,4)
    flagpole(p,116,188,160,GOLD,90); p.poly(star(158,58,18,8),CREAM,3)
def c5(p):
    p.box(58,28,140,24,WOOD,6,8); p.box(58,204,140,24,WOOD,6,8)
    p.poly([(74,52),(182,52),(182,76),(138,122),(138,134),(182,180),(182,204),(74,204),(74,180),(118,134),(118,122),(74,76)],'#d9f2f7',6)
    p.poly([(90,80),(166,80),(128,118)],GOLD,0); p.line([(128,120),(128,176)],GOLD,6); p.poly([(84,202),(128,166),(172,202)],GOLD,0)
def c6(p):
    p.oval(128,132,100,100,BLUE2,7); p.poly([(150,18),(66,146),(118,146),(96,240),(196,104),(140,104),(178,18)],GOLD,8); p.line([(150,38),(100,120)],'#ffe9a0',8)
def c7(p):
    for x,h in((44,118),(84,140),(124,126)):
        p.box(x,226-h,38,h,WOOD,5); p.poly([(x,228-h),(x+19,196-h),(x+38,228-h)],CREAM,5)
    p.line([(46,182),(164,182)],'#c9a873',12)
    p.stroke([(116,206),(196,86)],'#8f5a34',18,6); p.poly([(150,50),(176,30),(236,88),(216,114),(196,96),(184,108),(152,78),(166,66)],STEEL,6)
def c8(p):
    p.oval(128,128,108,108,'#2c2644',7); p.oval(168,78,30,30,'#ffe9a8',0); p.oval(154,68,26,26,'#2c2644',0)
    wing=[(128,128),(84,84),(30,88),(52,116),(36,140),(70,134),(72,166),(96,144),(128,170)]
    p.poly(wing,PURPLE,6); p.poly([(256-x,y) for x,y in wing],PURPLE,6); p.oval(128,146,26,34,'#201a26',6)
    for x in(117,139): p.oval(x,140,6,5,'#ff4b2e',0)
    p.poly([(108,122),(104,92),(122,114)],'#201a26',4); p.poly([(148,122),(152,92),(134,114)],'#201a26',4)
def c9(p):
    for cx,cy,col,mark in((128,74,BLUE,0),(72,170,PURPLE,1),(184,170,GOLD,2)):
        p.oval(cx,cy,56,56,col,7)
        if mark==0: shield(p,cx,cy+2,48,56,CREAM)
        elif mark==1: p.poly([(cx-26,cy-28),(cx-12,cy-6),(cx+12,cy-6),(cx+26,cy-28),(cx+24,cy+8),(cx,cy+30),(cx-24,cy+8)],CREAM,5)
        else: p.oval(cx,cy-22,26,9,CREAM,4); p.poly(star(cx,cy+10,28,9,4),CREAM,5)

def stamp(text,path):
    p=Pad(256,256); n=44
    edge=lambda r: [(128+(r+(3 if i%2 else 0))*C(2*pi*i/n),128+(r+(3 if i%2 else 0))*S(2*pi*i/n)) for i in range(n)]
    p.poly(edge(116),RED,6); p.oval(128,128,96,96,CREAM,4); p.oval(128,128,86,86,None,8,RED)
    if text:
        p.text(128,128,text,108,RED); 
        pass
    p.im=p.im.rotate(10,Image.BICUBIC); p.save(path)

def emblem(p,kind,cx,cy):
    if kind=='Bot': p.stroke([(cx-28,cy+28),(cx+28,cy-28)],STEEL,10,4); p.stroke([(cx+28,cy+28),(cx-28,cy-28)],STEEL,10,4); p.line([(cx-34,cy+10),(cx-10,cy+34)],GOLD,10); p.line([(cx+34,cy+10),(cx+10,cy+34)],GOLD,10)
    elif kind=='Protect': shield(p,cx,cy+4,70,74,GOLD); p.poly([(cx-22,cy+10),(cx-24,cy-14),(cx-10,cy-2),(cx,cy-20),(cx+10,cy-2),(cx+24,cy-14),(cx+22,cy+10)],CREAM,4)
    elif kind=='Expedition': p.oval(cx,cy,36,36,CREAM,5); p.poly([(cx,cy-30),(cx+10,cy),(cx-10,cy)],RED,3); p.poly([(cx,cy+30),(cx+10,cy),(cx-10,cy)],STEEL,3); p.oval(cx,cy,5,5,INK,0)
    elif kind=='Daily': p.poly(star(cx,cy,42,27,10),GOLD,4); p.oval(cx,cy,22,22,'#ffdc70',4)
    elif kind=='Watch': p.poly([(cx-44,cy),(cx-22,cy-22),(cx,cy-28),(cx+22,cy-22),(cx+44,cy),(cx+22,cy+22),(cx,cy+28),(cx-22,cy+22)],CREAM,5); p.oval(cx,cy,17,17,BLUE,4); p.oval(cx,cy,7,7,INK,0)
    elif kind=='Challenge': p.poly(star(cx,cy+2,42,18),GOLD,5)
    elif kind=='Versus': p.text(cx,cy,'VS',48,GOLD,6)
FLAGS=dict(Protect=PURPLE,Expedition=RED,Daily='#f08a2c',Watch='#3a3748',Challenge='#b08d63',Versus=BLUE,Bot=BLUE)
def flag(kind,col):
    p=Pad(192,256)
    p.stroke([(18,26),(174,26)],WOOD,10,4)
    for x in(18,174): p.oval(x,26,10,10,GOLD,4)
    p.poly([(32,30),(160,30),(160,232),(96,194),(32,232)],col,6); p.line([(44,44),(148,44),(148,210)],GOLD,5); p.line([(44,44),(44,210)],GOLD,5)
    p.oval(96,108,54,54,'#00000030' if False else None,5,CREAM); emblem(p,kind,96,108); p.save(OUT+f'Icons/ModeFlag_{kind}.png')

# ── expedition map (1028x390 frame, drawn at twice that) ──
def campaign():
    rnd=random.Random(11); p=Pad(2056,780,2)
    spots=[(95,240),(260,165),(425,250),(590,170),(755,245),(935,180)]
    def P(pts): return [(x*2,y*2) for x,y in pts]
    def poly(pts,fill,line=2): p.poly(P(pts),fill,line*2,'#4a3f36')
    def oval(x,y,rx,ry,fill,line=2): p.oval(x*2,y*2,rx*2,ry*2,fill,line*2,'#4a3f36')
    lands=[(0,'#c6d98a'),(172,'#c6d98a'),(343,'#e6bd72'),(507,'#dca769'),(672,'#e9eef2'),(845,'#57516f'),(1028,'#57516f')]
    wav=lambda x0,y: x0+14*S(y/37+x0)+7*S(y/13)
    for i in range(1,6):
        x0,x1=(-20 if i==1 else lands[i][0]),(1050 if i==5 else lands[i+1][0])
    zones=[(-20,343,'#c6d98a'),(343,672,'#e4b56e'),(672,845,'#e6edf2'),(845,1050,'#55506e')]
    for x0,x1,col in zones:
        left=[(wav(x0,y) if x0>0 else x0,y) for y in range(-10,401,10)]
        p.d.polygon(p.p(P(left+[(x1+30,400),(x1+30,-10)])),fill=col)
        if x0>0: p.line(P(left),'#fbf3da',10)
    def near(x,y): return any(abs(x-sx)<66 and -62<y-sy<140 for sx,sy in spots)
    def tree(x,y,h,col,snow=False):
        p.line(P([(x,y),(x,y-h*.3)]),'#6f4c3b',h*.16)
        for k,(w,b) in enumerate(((.42,.2),(.33,.45),(.23,.68))):
            poly([(x-h*w,y-h*b),(x,y-h*(b+.4)),(x+h*w,y-h*b)],col)
            if snow: poly([(x-h*w*.45,y-h*(b+.22)),(x,y-h*(b+.4)),(x+h*w*.45,y-h*(b+.22))],'#ffffff',0)
    def hill(x,y,w,h,col,cap=None):
        poly([(x-w,y),(x-w*.45,y-h*.72),(x,y-h),(x+w*.4,y-h*.68),(x+w,y)],col)
        if cap: poly([(x-w*.27,y-h*.84),(x,y-h),(x+w*.25,y-h*.8),(x+w*.06,y-h*.74),(x-w*.08,y-h*.82)],cap,0)
    # far hills along the top
    for x,w,h,col,cap in((60,70,50,'#9dbb6a',None),(160,90,66,'#8aae62',None),(300,60,44,'#9dbb6a',None),(400,80,70,'#c98a52',None),(510,100,88,'#b87a48','#f2d9a8'),(640,70,54,'#c98a52',None),(720,80,80,'#b9c6d6','#ffffff'),(806,66,100,'#a8b6ca','#ffffff'),(1000,80,84,'#3d3955',None)):
        hill(x,92,w,h,col,cap)
    # river through the meadow and a bridge-less ford
    river=[(218,-10),(196,70),(222,120),(188,200),(204,268),(170,330),(186,400)]
    p.line(P(river),'#4a3f36',22); p.line(P(river),'#7cc4d8',16); p.line(P(river),'#b4e2ec',4)
    # moon and dark keep at the end
    oval(1000,28,16,16,'#ffe9a8'); oval(993,23,13,13,'#55506e',0)
    for x,w,h in((906,13,52),(936,20,78),(966,13,60)):
        poly([(x-w,118),(x-w,118-h),(x,118-h-22),(x+w,118-h),(x+w,118)],'#2c2644'); oval(x,118-h*.55,3,6,'#ff6a3a',0)
    poly([(890,118),(890,96),(982,96),(982,118)],'#2c2644')
    # scatter scenery away from the nodes and their signs
    spotsize=[]
    for _ in range(1400):
        x,y=rnd.uniform(8,1020),rnd.uniform(108,384)
        if near(x,y) or any(abs(x-a)<20 and abs(y-b)<16 for a,b in spotsize): continue
        if 160<x<240: continue
        spotsize.append((x,y))
        if len(spotsize)>150: break
    for x,y in sorted(spotsize,key=lambda q:q[1]):
        kind=rnd.random()
        if x<343:
            if kind<.3: tree(x,y,rnd.uniform(22,32),'#5f9a4e')
            elif kind<.45: oval(x,y,5,4,'#ffffff' if kind<.38 else '#ffd84a',1)
            else: p.line(P([(x-4,y-6),(x,y),(x+4,y-7)]),'#8aae54',3)
        elif x<672:
            if kind<.25: tree(x,y,rnd.uniform(20,30),'#c9622f' if kind<.13 else '#e08a34')
            elif kind<.36: oval(x,y,rnd.uniform(5,9),rnd.uniform(4,6),'#b89a72')
            else: p.line(P([(x-4,y-5),(x,y),(x+4,y-6)]),'#b98a48',3)
        elif x<845:
            if kind<.4: tree(x,y,rnd.uniform(22,32),'#4f7f78',True)
            else: oval(x,y,3,3,'#ffffff',1)
        else:
            if kind<.25: p.line(P([(x,y),(x,y-20),(x-7,y-28)]),'#2c2644',5); p.line(P([(x,y-15),(x+8,y-25)]),'#2c2644',4)
            elif kind<.4: oval(x,y,7,4,'#3d3955')
            elif kind<.55: oval(x,y,2.5,2.5,'#c49cff',0)
    for x,y in((300,62),(520,30),(110,26),(760,40)):   # clouds
        for dx,dy,r in((-18,4,12),(0,-3,17),(20,5,11)): p.d.ellipse([(x+dx-r)*4,(y+dy-r*.7)*4,(x+dx+r)*4,(y+dy+r*.7)*4],fill='#fffaf0')
    # soft calm pads under each node so the markers read
    over=Image.new('RGBA',p.im.size); d=ImageDraw.Draw(over)
    for x,y in spots: d.ellipse([(x-66)*4,(y+8)*4,(x+66)*4,(y+62)*4],fill=(60,45,30,60))
    p.im=Image.alpha_composite(p.im,over.filter(ImageFilter.GaussianBlur(10))); p.d=ImageDraw.Draw(p.im)
    p.im.resize((2056,780),Image.LANCZOS).convert('RGB').save(OUT+'Expedition/map.png')

os.makedirs(OUT+'Expedition',exist_ok=True)
campaign()
for i,f in enumerate((c0,c1,c2,c3,c4,c5,c6,c7,c8,c9)):
    p=Pad(256,256); f(p); p.save(OUT+f'Icons/Challenge_{i}.png')
stamp('승',OUT+'Icons/Stamp_Win.png'); stamp('',OUT+'Icons/Stamp_Ring.png')
for k,c in FLAGS.items(): flag(k,c)
sheet=Image.new('RGBA',(2056,780+256*2+256),'#c9b98f')
sheet.alpha_composite(Image.open(OUT+'Expedition/map.png').convert('RGBA'),(0,0))
for i in range(10): sheet.alpha_composite(Image.open(OUT+f'Icons/Challenge_{i}.png').convert('RGBA'),(i%8*256,780+i//8*256))
for j,n in enumerate(('Stamp_Win','Stamp_Ring')): sheet.alpha_composite(Image.open(OUT+f'Icons/{n}.png').convert('RGBA'),((2+j)*256,780+256))
for i,k in enumerate(FLAGS): sheet.alpha_composite(Image.open(OUT+f'Icons/ModeFlag_{k}.png').convert('RGBA'),(i*200,780+512))
sheet.convert('RGB').save('/mnt/project-files/art-samples/ui/mode-art.png')
