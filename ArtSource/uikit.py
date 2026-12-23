"""cartoon 9-slice UI textures (supersampled), matching the sprite palette"""
from PIL import Image,ImageDraw
import os
OUT='/home/user/line_tactics/Assets/LineTacticsArt/Resources/LTArt/UI'; os.makedirs(OUT,exist_ok=True)
INK=(36,34,44,255)
def make(name,size,fill,lip=None,shine=None,r=.25,o=3,lh=0):
    S=8; n=size*S; im=Image.new('RGBA',(n,n)); d=ImageDraw.Draw(im); R=int(n*r); w=o*S
    d.rounded_rectangle([0,0,n-1,n-1],R,fill=INK)
    d.rounded_rectangle([w,w,n-1-w,n-1-w],R-w,fill=lip or fill)
    if lip: d.rounded_rectangle([w,w,n-1-w,n-1-w-lh*S],R-w,fill=fill)
    if shine: d.rounded_rectangle([w+2*S,w+2*S,n-1-w-2*S,w+5*S],int(1.5*S),fill=shine)
    im.resize((size,size),Image.LANCZOS).save(f'{OUT}/{name}.png')
for sfx,size,o,lh in(('',48,3,5),('_gui',32,2,3)):
    make('panel'+sfx,size,(242,234,216,255),lip=(214,200,170,255),o=o+1 if not sfx else o,lh=lh)
    make('inset'+sfx,size,(230,218,192,255),r=.2,o=2)
    make('title'+sfx,size,(58,110,190,255),lip=(38,78,146,255),shine=(120,168,230,255),o=o,lh=lh-1)
    make('button'+sfx,size,(247,198,86,255),lip=(204,142,46,255),shine=(255,230,156,255),o=o,lh=lh)
    make('button_down'+sfx,size,(214,162,58,255),o=o)
    make('button_plain'+sfx,size,(250,247,238,255),lip=(196,190,178,255),o=o,lh=lh)
