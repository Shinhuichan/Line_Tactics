"""holiday profile pictures for every unit (base ones already exist): python portraits.py xmas|seol [NAME...]"""
import sys,numpy as np
import kit,units,xmas,icons
from PIL import Image
skin=sys.argv[1]
if skin=='seol': import seol
ROOT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/Icons'
BG=dict(humanic=('#a9cdf2','#3d6db0','#ffffff'),demonic=('#e2a0b4','#5b2a4d','#ffd0c0'),angelic=('#fff3c4','#c79a3a','#ffffff'))
tiles=[]
for n in(sys.argv[2:] or open('/home/user/art/xnames.txt').read().split()):
    k=xmas.Skin(n); sc=k.sc; cam=sc.sc.camera
    # same models, seen from nearer the front
    low=kit.Scene(640,sc.sc.camera.data.ortho_scale,k.un.cz,elev=14) if False else None
    e=np.radians(14); d=cam.data.ortho_scale
    from mathutils import Vector
    aim=Vector((0,0,k.un.cz)); cam.location=aim+Vector((0,-np.cos(e),np.sin(e)))*20; cam.rotation_euler=(np.radians(90)-e,0,0)
    sc.sc.render.resolution_x=sc.sc.render.resolution_y=1100
    k.apply('idle',.1,units.YAW['SE']); k.un.sh.hide_render=True; k.snow.set(sc,kit.V(0,0,0),0,vis=False); sc.shot('/tmp/pt.png')
    im=Image.open('/tmp/pt.png').convert('RGBA'); box=im.getchannel('A').point(lambda v:255 if v>60 else 0).getbbox()
    x0,y0,x1,y1=box; w,h=x1-x0,y1-y0
    side=int(max(w*1.02,h*.93)); cx=(x0+x1)//2; top=y0-int(side*.06) if h>side*.85 else (y0+y1)//2-side//2
    crop=im.crop((cx-side//2,top,cx+side//2,top+side))
    out=f'{ROOT}/Unit_{n}_{skin}.png'; icons.frame_icon(crop,*BG[xmas.race(n)],path=out); tiles.append(Image.open(out).convert('RGBA'))
W=Image.new('RGBA',(7*264,((len(tiles)+6)//7)*264),'#f7eedc')
for i,t in enumerate(tiles): W.alpha_composite(t,((i%7)*264+4,(i//7)*264+4))
W.convert('RGB').save(f'/mnt/project-files/art-samples/ui/portraits-{skin}.png')
