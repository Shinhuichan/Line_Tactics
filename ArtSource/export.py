"""baked frames -> Unity sheets (0.625x) + webp preview sheets + the C# table with final ortho values"""
import os,shutil,re,json
from PIL import Image
import all,units
from props import B
from units import DIRS,ANIM
S=0.625
R='/home/user/art/unity/LineTacticsArt/Resources/LTArt'; W='/home/user/art/site2'
for d in(f'{R}/Units',f'{R}/Buildings',f'{R}/Icons',W): os.makedirs(d,exist_ok=True)
meta={}
for n in units.UN:
    c=all.grown(n); z=int(round(c.size*S)); meta[n]=dict(cell=z,ortho=round(c.ortho,4),cz=c.cz)
    for a,k in ANIM.items():
        s=Image.new('RGBA',(z*k,z*8))
        for y,d in enumerate(DIRS):
            for f in range(k):
                i=Image.open(f'out/color/{n}/{a}_{d}_{f:02d}.png').convert('RGBA'); assert i.width==c.size,(n,a,i.width,c.size)
                s.paste(i.resize((z,z),Image.LANCZOS),(f*z,y*z))
        s.save(f'{R}/Units/{n}_{a}.png'); s.save(f'{W}/{n}_{a}.webp',quality=80,method=2)
for n,c in B.items():
    z=int(round(c.size*.75)); s=Image.new('RGBA',(z*8,z))
    for f in range(8): s.paste(Image.open(f'out/color/{n}/idle_{f:02d}.png').convert('RGBA').resize((z,z),Image.LANCZOS),(f*z,0))
    s.save(f'{R}/Buildings/{n}_idle.png'); s.save(f'{W}/{n}.webp',quality=82,method=3); meta[n]=dict(cell=z,ortho=c.ortho,cz=c.cz)
for f in os.listdir('out/color/icons'):
    shutil.copy(f'out/color/icons/{f}',f'{R}/Icons/{f}'); Image.open(f'out/color/icons/{f}').save(f'{W}/i_{f[:-4]}.webp',quality=88)
json.dump(meta,open(f'{W}/meta.json','w'))
t='/home/user/art/unity/LineTacticsArt/Runtime/LTArtTable.cs'; s=open(t).read()
s=re.sub(r'new UnitSheet\("(\w+)", [\d.]+f, ([\d.]+)f',lambda m:f'new UnitSheet("{m[1]}", {meta[m[1]]["ortho"]}f, {meta[m[1]]["cz"]}f',s); open(t,'w').write(s)
print(len(units.UN),'units')
