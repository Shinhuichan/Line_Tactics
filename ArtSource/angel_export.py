import re,shutil,json
from PIL import Image
import all,units,angelic,props
from units import DIRS,ANIM
R='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt'; W='/home/user/art/site2'
meta={}; rows=[]
for n in angelic.UNITS:
    c=all.grown(n); z=int(round(c.size*.625)); meta[n]=dict(cell=z,ortho=round(c.ortho,4),cz=c.cz)
    for a,k in ANIM.items():
        s=Image.new('RGBA',(z*k,z*8))
        for y,d in enumerate(DIRS):
            for f in range(k):
                i=Image.open(f'out/color/{n}/{a}_{d}_{f:02d}.png').convert('RGBA'); assert i.width==c.size,(n,a)
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/Units/{n}_{a}.png'); s.save(f'{W}/{n}_{a}.webp',quality=80,method=2)
    scale={'Seraph':1.1,'Ark':1.1}.get(n,1.0)
    rows.append(f'            {{ "{n}", new UnitSheet("{n}", {meta[n]["ortho"]}f, {c.cz}f, 0.5f, {scale}f) }},')
    shutil.copy(f'out/color/icons/Unit_{n}.png',f'{R}/Icons/Unit_{n}.png'); Image.open(f'{R}/Icons/Unit_{n}.png').save(f'{W}/i_Unit_{n}.webp',quality=88)
for n in('Castle_Angelic','Hut_Angelic'):
    c=props.B[n]; z=int(round(c.size*.75)); s=Image.new('RGBA',(z*8,z))
    for f in range(8): s.paste(Image.open(f'out/color/{n}/idle_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
    s.save(f'{R}/Buildings/{n}_idle.png'); s.save(f'{W}/{n}.webp',quality=82); meta[n]=dict(cell=z,ortho=c.ortho,cz=c.cz)
m=json.load(open(f'{W}/meta.json')); m.update(meta); json.dump(m,open(f'{W}/meta.json','w'))
t='/home/user/line_tactics/Assets/LineTacticsArt/Runtime/LTArtTable.cs'; s=open(t).read(); assert '//ANGELS' in s
open(t,'w').write(s.replace('            //ANGELS','\n'.join(rows)))
