"""export the skeleton soldier, skeleton archer and Ark light wing (sheets and portraits)"""
import shutil,kit,units,all,icons
from PIL import Image
from units import DIRS,ANIM
kit.STYLE='color'
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
for n,o,cz,cols in(('Skeleton',2.3,1.2,('#e2a0b4','#5b2a4d','#ffd0c0')),('SkeletonArcher',2.3,1.2,('#e2a0b4','#5b2a4d','#ffd0c0')),('ArkWing',1.9,1.05,('#fff3c4','#c79a3a','#ffffff'))):
    icons.frame_icon(icons.portrait(n,'idle',.1,'SE',o,cz),*cols,f'out/color/icons/Unit_{n}.png')
    c=all.grown(n); z=int(round(c.size*.625))
    for a,k in ANIM.items():
        s=Image.new('RGBA',(z*k,z*8))
        for y,d in enumerate(DIRS):
            for f in range(k): s.paste(Image.open(f'out/color/{n}/{a}_{d}_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/Units/{n}_{a}.png')
    shutil.copy(f'out/color/icons/Unit_{n}.png',f'{R}/Icons/Unit_{n}.png')
    print(n,c.ortho,c.cz)
