"""Monarch portraits (info panel), one per look: python lord_icons.py"""
import numpy as np
import sys
import kit,units,lords,icons,skin_bg
from PIL import Image
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Icons'
BG=dict(King=('#a9cdf2','#3d6db0','#ffffff'),DemonKing=('#e2a0b4','#5b2a4d','#ffd0c0'),SkyGod=('#fff3c4','#c79a3a','#ffffff'))
VIEW=dict(King=(2.5,1.52,.02),DemonKing=(2.9,1.62,.08),SkyGod=(2.9,1.72,.0))   # ortho, centre height, centre x
tiles=[]
for skin in sys.argv[1:] or('base','xmas','seol'):
    if skin=='summer': import summer_lords
    for n,c in lords.LORDS.items():
        ortho,cz,cx=VIEW[n]; c.skin=skin
        if skin!='base': import lordbake; lordbake.setup(n,skin)
        if skin=='summer': summer_lords.pal(**summer_lords.PALETTE[n]); c=summer_lords.LORDS[n]; c.skin='base'
        kit.STYLE='color'; kit.LINE=.022*ortho/1.6
        sc=kit.Scene(512,ortho,cz,elev=14); sc.sc.camera.location.x=cx; un=c(sc); un.apply('idle',.1,units.YAW['S' if n=='DemonKing' else 'SE']); un.sh.hide_render=True
        # keep the face clear: the scythe leans out to the side, the sky god's orbs are lowered
        if n=='DemonKing':
            R_=kit.frame(kit.V(.42,-.15,1.0)); x=R_[:,0]; y=R_[:,1]
            if x[0]<0: R_=R_@kit.Rz(np.pi)
            un.scythe.put(sc,kit.V(1.0,-.55,.75),R_)
            for i,t in enumerate(un.fl): sc.put(t,kit.V(0,0,0),vis=False)
        if n=='SkyGod':
            for o in un.orb: o.hide_render=True
            un.orb[0].hide_render=False; un.orb[0].location.z-=.45
        out=f"{ROOT}/Lord_{n}{'' if skin=='base' else '_'+skin}.png"
        if skin=='base': icons.frame_icon(icons.shot(sc),*BG[n],path=out)
        else: skin_bg.frame(skin,icons.shot(sc),out,sum(map(ord,n)))
        tiles.append(Image.open(out).convert('RGBA'))
W=Image.new('RGBA',(3*264,(len(tiles)+2)//3*264),'#f7eedc')
for i,t in enumerate(tiles): W.alpha_composite(t,((i%3)*264+4,(i//3)*264+4))
W.convert('RGB').save(f"/mnt/project-files/art-samples/ui/lord-portraits{'-'+sys.argv[1] if sys.argv[1:] else ''}.png")
