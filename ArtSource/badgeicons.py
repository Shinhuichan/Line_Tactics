"""first-ability upgrade icons (the ones with data assets): symbol + unit badge, same layout as upicons.py.
python badgeicons.py [KEY...]   run after icons.py / icons2.py, which draw them without the badge."""
import sys,numpy as np
from PIL import Image,ImageDraw
import kit,icons,icons2
from icons import frame_icon,symbol
ICONS='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Icons'
UNIT=dict(CrystalShatter='Gargoyle',EnhancedHarpoon='Harpooner',GiantGrowth_2='Giant',Harvest='Succubus',Kamikaze='Bomber',Omnivore='Gluttony',
    RottenStench='Corpse',SkeletonMastery='Necromancer',SlaughterHorn='Trumpeter',ViperVenom='Medusa',Assassination='Assassin',CrashLanding='Balloon',
    ElectricArrow='Ballista',HitAndRun='Cavalry',IronWall='Shielder',LavaHell='Mage',Protection='FlagBearer',Shockwave='Spearman',StatusCure='Healer',
    Fury='Swordman',FireArrow='Archer',Frenzy='Skirmisher',GiantGrowth='Giant')
HU=('#a9cdf2','#3d6db0','#ffffff'); DE=('#e2a0b4','#5b2a4d','#ffd0c0')
OLD=dict(Fury=(lambda:symbol(icons.fury),HU),FireArrow=(lambda:symbol(icons.firearrow),HU),Frenzy=(lambda:symbol(icons.frenzy),DE),GiantGrowth=(icons.grown,DE))
def art(key):
    kit.STYLE='color'
    if key in OLD: f,colors=OLD[key]; return f(),colors
    f,colors=icons2.UP[key]; return symbol(f,2.7),colors
def badge(unit):
    u=Image.open(f'{ICONS}/Unit_{unit}.png').convert('RGBA').crop((24,24,232,232)).resize((470,470),Image.LANCZOS)
    m=Image.new('L',(470,470),0); ImageDraw.Draw(m).ellipse((0,0,469,469),fill=255); o=Image.new('RGBA',(470,470)); o.paste(u,(0,0),m)
    d=ImageDraw.Draw(o); d.ellipse((0,0,469,469),outline=(21,19,26,255),width=30); d.ellipse((22,22,447,447),outline=(255,240,200,255),width=14)
    return o
def make(key,out=None):
    im,c=art(key); im=im.crop(im.getbbox()); s=610/max(im.size); im=im.resize((round(im.width*s),round(im.height*s)),Image.LANCZOS)
    can=Image.new('RGBA',(1024,1024)); can.alpha_composite(im,(425-im.width//2,415-im.height//2)); can.alpha_composite(badge(UNIT[key]),(510,510))
    frame_icon(can,c[0],c[1],c[2],out or f'{ICONS}/Upgrade_{key}.png')
if __name__=='__main__':
    for k in sys.argv[1:] or list(UNIT): make(k); print('OK',k,flush=True)
