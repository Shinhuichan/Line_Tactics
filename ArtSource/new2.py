import os,shutil,kit,units,angelic,all,icons
from PIL import Image
from units import DIRS,ANIM
kit.STYLE='color'
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'
rows=[]
for n,o,cz in(('Arbiter',2.9,1.55),('Luminar',4.4,1.35)):
    icons.frame_icon(icons.portrait(n,'idle',.1,'SE',o,cz),'#fff3c4','#c79a3a','#ffffff',f'out/color/icons/Unit_{n}.png')
    c=all.grown(n); z=int(round(c.size*.625))
    for a,k in ANIM.items():
        s=Image.new('RGBA',(z*k,z*8))
        for y,d in enumerate(DIRS):
            for f in range(k): s.paste(Image.open(f'out/color/{n}/{a}_{d}_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/Units/{n}_{a}.png')
    shutil.copy(f'out/color/icons/Unit_{n}.png',f'{R}/Icons/Unit_{n}.png')
    rows.append(f'            {{ "{n}", new UnitSheet("{n}", {round(c.ortho,4)}f, {c.cz}f, 0.5f, 1.0f) }},')
t='/home/user/line_tactics/Assets/LineTacticsArt/Runtime/LTArtTable.cs'; b=open(t,'rb').read()
nl=b'\r\n' if b'\r\n' in b else b'\n'; L=b.split(nl)
i=next(i for i,l in enumerate(L) if b'{ "Sentinel"' in l)
L[i+1:i+1]=[r.encode() for r in rows]; open(t,'wb').write(nl.join(L))
