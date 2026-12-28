"""icons for the upgrades added in Game/RaceUpgrades.cs: emblem + unit badge (or tier pips)"""
import re,os,math,numpy as np
from PIL import Image,ImageDraw
import kit
from kit import *
from icons import frame_icon,symbol
from icons2 import arrow,star,shield,skull,P,heart,bolt
import uiicons as U
S,C,pi=math.sin,math.cos,math.pi
REPO='/home/user/line_tactics'; RES=U.RES; poly=U.poly
def circle(r,x=0,z=0,n=24): return [(x+r*S(a),z+r*C(a)) for a in np.linspace(0,2*pi,n,endpoint=False)]
def tube(sc,pts,r,c,y=0):
    t=Tube(len(pts),r,c,line=.06); t.set([V(x,y,z) for x,z in pts]); sc.put(t,V(0,0,0))
def heart_(sc): heart(sc,0,.05,1.05,'red')
def shield_(sc): shield(sc,1.1,'gold','cloth')
def halo(sc):
    shield(sc,1.0,'white','aqua'); tube(sc,[(.55*S(a),.98+.16*C(a)) for a in np.linspace(0,2*pi,30)],.09,'gold',-.2)
def clock(sc):
    poly(sc,circle(1.0),'gold',0,.2); poly(sc,circle(.78),'white',-.15,.1); poly(sc,[(-.07,-.05),(.07,-.05),(.05,.62),(-.05,.62)],'eye',-.3,.05,line=0); poly(sc,[(0,-.07),(.48,-.07),(.48,.07),(0,.07)],'eye',-.3,.05,line=0)
def house(sc):
    poly(sc,[(-.72,-.9),(.72,-.9),(.72,.1),(-.72,.1)],'wood'); poly(sc,[(-1.0,0),(0,.95),(1.0,0)],'red',-.2); poly(sc,[(-.22,-.9),(.22,-.9),(.22,-.35),(-.22,-.35)],'eye',-.3,.05)
def fast(sc):
    for x in(-.62,.08,.78): poly(sc,[(x-.45,-.75),(x+.2,0),(x-.45,.75),(x-.15,.75),(x+.5,0),(x-.15,-.75)],'fire2' if x>0 else 'fire',y=-x*.1)
def burst(sc): star(sc,0,0,1.15,'fire',.1,10); star(sc,0,0,.62,'fire2',-.3,8)
def target(sc):
    for i,(r,c) in enumerate(((1.0,'red'),(.72,'white'),(.46,'red'),(.2,'white'))): poly(sc,circle(r),c,-.1*i,.1)
def cloud(sc,c='ivory'):
    for x,z,r,y in((-.6,-.2,.48,0),(.6,-.2,.46,0),(0,.15,.68,.1),(-.1,-.35,.5,-.2),(.35,-.3,.42,-.15)): P(sc,ball(r,c),x,z,y)
def poison(sc):
    cloud(sc,'glow2' if 'glow2' in kit.PAL else 'aqua'); skull(sc,0,-.05,.85,-.8)
def drop(sc,c='red'):
    pts=[(.68*S(t),-.25-.68*C(t)) for t in np.linspace(-2.2,2.2,20)]+[(0,1.0)]
    poly(sc,pts,c,0,.3); poly(sc,[(-.4,-.35),(-.22,-.62),(-.3,-.2),(-.2,.12)],'white',-.35,.05,line=0)
def skull_(sc): skull(sc,0,-.05,1.4,0,False)
def bone(sc):
    for a in(.75,-.75):
        d=V(S(a),0,C(a)); n=V(C(a),0,-S(a))
        tube(sc,[(-d[0]*.8,-d[2]*.8),(0,0),(d[0]*.8,d[2]*.8)],.16,'bone',.2 if a<0 else 0)
        for e in(-1,1):
            for q in(-1,1): P(sc,ball(.2,'bone'),e*d[0]*.85+q*n[0]*.17,e*d[2]*.85+q*n[2]*.17,.2 if a<0 else 0)
def fang(sc):
    for x in(-.45,.45): poly(sc,[(x-.32,.55),(x+.32,.55),(x+.08,-.85),(x-.05,-.3)],'bone',-.1)
    poly(sc,[(-.95,.45),(.95,.45),(.8,.82),(-.8,.82)],'red')
def wings(sc):
    for q in(-1,1):
        for i,(L,z) in enumerate(((.95,.4),(.8,0),(.6,-.4))):
            t=[(q*.05,z-.2),(q*(.1+L),z+.45),(q*(.05+L*.8),z-.12),(q*.1,z-.48)]
            poly(sc,t if q>0 else t[::-1],'white',y=.06*i)
def swap(sc):
    for q,c in((1,'fire2'),(-1,'aqua')):
        pts=[(-.8,.2),(.25,.2),(.25,-.05),(.95,.42),(.25,.9),(.25,.64),(-.8,.64)]
        t=[(q*x,q*z) for x,z in pts]; poly(sc,t,c)
def up(sc): arrow(sc,0,-1.0,1.95,.75,'fire2',line=.08)
def link(sc):
    for x,c,y in((-.36,'gold',0),(.36,'steel',-.15)): tube(sc,[(x+.56*S(a),.42*C(a)) for a in np.linspace(0,2*pi,30)],.14,c,y)
def eye(sc):
    poly(sc,[(1.05*S(a),.62*C(a)*abs(C(a))**.3) for a in np.linspace(0,2*pi,30,endpoint=False)],'white',0,.2); poly(sc,circle(.4),'cloth',-.25,.1); poly(sc,circle(.18),'eye',-.38,.05,line=0)
def hook(sc):
    tube(sc,[(.2,1.0),(.2,-.25)]+[(-.3+.5*C(a),-.25-.5*S(a)) for a in np.linspace(0,pi,14)]+[(-.8,.15)],.15,'steel'); tube(sc,[(.2+.18*S(a),1.05+.18*C(a)) for a in np.linspace(0,2*pi,20)],.07,'gold',-.2)
def rock(sc):
    poly(sc,[(-.85,-.5),(-.35,-.95),(.55,-.85),(.98,-.15),(.65,.7),(-.15,.95),(-.8,.45)],'stone',0,.4); poly(sc,[(-.35,.45),(.1,.62),(.35,.3),(-.05,.15)],'white',-.3,.05,line=0)
def horn_(sc):
    tube(sc,[(-.95+1.5*t,-.55+.2*t+.9*t*t) for t in np.linspace(0,1,10)],.14,'horn')
    poly(sc,[(.35,.3),(.55,.95),(1.05,.45),(.75,.25)],'gold',-.2)
def moon(sc):
    R,cx,cz,r=.98,.5,.18,.8; d=math.hypot(cx,cz); base=math.atan2(cz,cx)
    a1=math.acos((R*R+d*d-r*r)/(2*R*d)); a2=math.acos((r*r+d*d-R*R)/(2*r*d))
    outer=[(R*C(q),R*S(q)) for q in np.linspace(base+a1,base+2*pi-a1,28)]
    inner=[(cx+r*C(q),cz+r*S(q)) for q in np.linspace(base+pi+a2,base+pi-a2,18)]
    poly(sc,outer+inner[1:-1],'fire2',0,.2); star(sc,.62,.5,.32,'glow',-.3,5)
def cocoon(sc):
    P(sc,ball(.72,'ivory',sz=1.35),0,0)
    for z in(-.45,0,.45): tube(sc,[(x,z+.12*S(x*3)) for x in np.linspace(-.68,.68,9)],.07,'gold',-.72)
def bolt_(sc): bolt(sc,0,0,1.1,0)
def plus(sc): poly(sc,[(-.3,-.95),(.3,-.95),(.3,-.3),(.95,-.3),(.95,.3),(.3,.3),(.3,.95),(-.3,.95),(-.3,.3),(-.95,.3),(-.95,-.3),(-.3,-.3)],'red')
def clock_up(sc): clock(sc)
def militia(sc): # 방패 앞에 곡괭이와 망치를 엇갈아 든다
    shield(sc,1.05,'gold','cloth')
    for q,y in((-1,-.55),(1,-.75)):
        tube(sc,[(q*.82,-.82),(-q*.45,.62)],.12,'wood',y)
    tube(sc,[(.05+.62*S(a),.28+.62*C(a)) for a in np.linspace(.15,1.45,12)],.12,'steel',-.9)
    poly(sc,[(-.95,.42),(-.55,.98),(-.12,.6),(-.52,.06)],'steel',-.95,.25)
EM=dict(sword=U.swords,shield=shield_,heart=heart_,halo=halo,clock=clock,house=house,fast=fast,burst=burst,target=target,cloud=cloud,poison=poison,drop=drop,skull=skull_,bone=bone,fang=fang,wings=wings,swap=swap,up=up,link=link,eye=eye,hook=hook,rock=rock,horn=horn_,moon=moon,cocoon=cocoon,bolt=bolt_,plus=plus,militia=militia)
MAP=dict(SHIELD_CYCLE='clock',SANCTUARY='house',RETURN_LIGHT='fast',DOCTRINE_BOND='link',DOCTRINE_SOLITUDE='eye',LEAP_SEAL='swap',GUARD_BLINK='halo',FOCUS_LIGHT='bolt',LINGERING_LIGHT='target',DEEP_SHADOW='moon',SHADOW_SWAP='swap',
 GRAND_CHORD='horn',AFTERGLOW='clock',IRON_VOW='shield',CHASING_BLADE='sword',SWORD_FLIGHT='fast',ARK_WINGS='wings',ARK_REPAIR='plus',SERAPH_FLAME='burst',COCOON_WARMTH='cocoon',LIGHT_FOUNDATION='house',LAST_BARRIER='halo',
 LOGISTICS='clock',FIELD_WORKS='house',COMRADES='link',CORPSE_FEAST='fang',BLOOD_PACT='drop',BONE_WALL='bone',DOCTRINE_PHALANX='shield',DOCTRINE_MARCH='fast',DOCTRINE_RAMPAGE='burst',DOCTRINE_UNDYING='skull',
 CLEAVE='sword',STANCE_SHOT='target',SHIELD_WALL='shield',PIERCE='fast',FIRST_AID='plus',SMOKE='cloud',PARATROOPER='wings',CHAIN_KILL='eye',WAR_DRUM='fast',BRACE='shield',SIEGE_BOLT='bolt',
 ANKLE_BITE='fang',ACID='drop',CORPSE_BURST='poison',BONE_SPIT='bone',HOOK='hook',NIGHTMARE='moon',SKELETON_ARCHER='target',STONE_AFTERMATH='rock',DIVE='burst',CHARGE_HORN='horn',ROCK_THROW='rock',WHIP='clock',WIDE_JUDGMENT='burst',DAZZLE='eye',CRYSTAL_SIGHT='target',RAMPART_CRACK='rock')
TIER=dict(ATK='sword',DEF='shield',HP='heart',SHIELD='halo')
RACE={'Humanic':U.RACE['Humanic'],'Demonic':U.RACE['Demonic'],'Angelic':U.RACE['Angelic']}
ALIAS={'Swordsman':'Swordman'}
def emblem(n):
    path=f'ui_out/em_{n}.png'
    if not os.path.exists(path):
        kit.STYLE='color'; im=symbol(EM[n],2.6); im=im.crop(im.getbbox()); s=max(im.size); o=Image.new('RGBA',(s,s)); o.paste(im,((s-im.width)//2,(s-im.height)//2)); o.save(path)
    return Image.open(path).convert('RGBA')
def compose(name,unit,tier=None):
    can=Image.new('RGBA',(1024,1024)); e=emblem(name)
    size=610 if unit else 680; e=e.resize((size,size),Image.LANCZOS)
    can.alpha_composite(e,(120,110) if unit else (172,120 if tier else 172))
    d=ImageDraw.Draw(can)
    if tier:
        n=int(tier[2])
        for i in range(n):
            x=512+(i-(n-1)/2)*170; z=830
            pts=[(x+(84 if j%2==0 else 38)*S(j*pi/5),z-(84 if j%2==0 else 38)*C(j*pi/5)) for j in range(10)]
            d.line(pts+pts[:2],fill=(30,26,36,255),width=34,joint='curve'); d.polygon(pts,fill=(255,216,74,255))
    if unit:
        u=Image.open(f'{RES}/Icons/Unit_{ALIAS.get(unit,unit)}.png').convert('RGBA').crop((24,24,232,232)).resize((470,470),Image.LANCZOS)
        m=Image.new('L',(470,470),0); ImageDraw.Draw(m).ellipse((0,0,469,469),fill=255); o=Image.new('RGBA',(470,470)); o.paste(u,(0,0),m)
        D=ImageDraw.Draw(o); D.ellipse((0,0,469,469),outline=(21,19,26,255),width=30); D.ellipse((22,22,447,447),outline=(255,240,200,255),width=14)
        can.alpha_composite(o,(510,510))
    return can
# 민방위: 세 종족 공용 한 장. 종족 색 대신 황토색 테를 쓴다.
def militia_icons():
    frame_icon(compose('militia',None),'#f0dca0','#7a5a2c','#fff6d0',f'{RES}/Icons/Upgrade_MILITIA.png')
def main():
    src=open(f'{REPO}/Assets/2. Scripts/Game/RaceUpgrades.cs',encoding='utf-8-sig').read()
    rows=re.findall(r'Add\(m, "(\w+)", "[^"]*", "[^"]*", UnitRace\.(\w+), \d+, \d+, (?:null|"\w+"), (null|"\w+"),',src)
    made=[]
    for key,race,unit in rows:
        if key=='MILITIA': militia_icons(); continue
        unit=None if unit=='null' else unit.strip('"'); tier=re.match(r'[A-Z]+_(ATK|DEF|HP|SHIELD)_(\d)$',key)
        name=TIER[tier[1]] if tier else MAP[key]
        can=compose(name,unit,tier)
        c=RACE[race]; path=f'{RES}/Icons/Upgrade_{key}.png'; assert key in MAP or tier
        frame_icon(can,c[0],c[1],c[2],path); made.append(path)
    sheet=Image.new('RGB',(12*132,((len(made)+11)//12)*132),(232,222,196))
    for i,p in enumerate(made): sheet.paste(Image.open(p).resize((128,128)),((i%12)*132+2,(i//12)*132+2))
    sheet.save('/mnt/project-files/art-samples/ui/upgrades.png'); print(len(rows),len(made))
if __name__=="__main__": main()
