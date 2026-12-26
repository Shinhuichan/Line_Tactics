"""skin profile / info-panel pictures for every unit: python skin_icons.py bake|test SKIN NAME..."""
import sys,numpy as np
mode,skin=sys.argv[1],sys.argv[2]
import skinbake,kit,units,xmas,skin_bg
from PIL import Image
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Icons'
tiles=[]
for n in sys.argv[3:]:
    k=skinbake.Skin(n); sc=k.sc; cam=sc.sc.camera; e=np.radians(14)
    aim=kit.V(0,0,k.un.cz); cam.location=(aim+kit.V(0,-np.cos(e),np.sin(e))*20).tolist() if False else (0,-np.cos(e)*20,k.un.cz+np.sin(e)*20)
    cam.rotation_euler=(np.radians(90)-e,0,0); sc.sc.render.resolution_x=sc.sc.render.resolution_y=1100
    p=f'/tmp/si_{skin}_{n}.png'
    k.apply('idle',.1,units.YAW['SW' if n in('Cavalry','Ballista','Luminar','Ark','Harpooner','Gargoyle','ArkWing') else 'S']); k.un.sh.hide_render=True; k.snow.set(sc,kit.V(0,0,0),0,vis=False); sc.shot(p)
    im=Image.open(p).convert('RGBA'); x0,y0,x1,y1=im.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox(); w,h=x1-x0,y1-y0
    side=int(max(w*1.04,h*.95)); cx=(x0+x1)//2; top=y0-int(side*.07) if h>side*.85 else (y0+y1)//2-side//2
    out=f'{ROOT}/Unit_{n}_{skin}.png' if mode=='bake' else f'/tmp/si_{skin}_{n}_icon.png'
    skin_bg.frame(skin,im.crop((cx-side//2,top,cx+side//2,top+side)),out,sum(map(ord,n))); tiles.append(out)
    print('OK',n,flush=True)
if mode=='test':
    W=Image.new('RGBA',(264*len(tiles),264),'#f7eedc')
    for i,t in enumerate(tiles): W.alpha_composite(Image.open(t).convert('RGBA'),(i*264+4,4))
    W.convert('RGB').save(f'/home/user/art/si_{skin}.png')
