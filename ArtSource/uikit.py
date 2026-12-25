"""flat 9-slice UI textures, matching the approved lobby mockup (design/ui-style.md, supersampled)"""
from PIL import Image,ImageDraw
import os
OUT=os.path.join(os.path.dirname(__file__),'../Assets/LineTacticsArt/Resources/LTArt/UI'); os.makedirs(OUT,exist_ok=True)
INK=(36,34,44,255); PAPER=(247,238,220,255); CREAM=(255,252,240,255); GOLD=(246,190,60,255); INSET=(236,224,199,255)
def make(name,size,fill,r,o):
    S=8; n=size*S; im=Image.new('RGBA',(n,n)); d=ImageDraw.Draw(im); w=o*S
    d.rounded_rectangle([0,0,n-1,n-1],r*S,fill=INK)
    d.rounded_rectangle([w,w,n-1-w,n-1-w],(r-o)*S,fill=fill)
    im.resize((size,size),Image.LANCZOS).save(f'{OUT}/{name}.png')
# LTUITheme slices uGUI textures at width/3 and IMGUI textures at 10 px, so corners must fit inside those.
for sfx,size,r,o in(('',56,18,4),('_gui',32,10,3)):
    make('panel'+sfx,size,PAPER,r,o)
    make('inset'+sfx,size,INSET,r-4 if not sfx else r-2,2)
    make('title'+sfx,size,INK,r,o)
    make('button'+sfx,size,CREAM,r,o)
    make('button_down'+sfx,size,GOLD,r,o)
    make('button_plain'+sfx,size,CREAM,r,o)
