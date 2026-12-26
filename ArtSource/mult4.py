"""Unity cannot block-compress a texture whose width or height is not a multiple of 4; it stays RGBA32 in memory.
Resizes every such sheet cell by cell up to the next multiple of 4. Sheets are sliced as tex.size / grid and sized
by cell width, so pivot and world size do not change. Run after any bake: python mult4.py"""
import os,glob
from multiprocessing import Pool
from PIL import Image
ROOT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Assets','LineTacticsArt')
if not os.path.isdir(ROOT): ROOT='/home/user/line_tactics/Assets/LineTacticsArt'
FRAMES=dict(idle=8,walk=8,attack=10,special=10,death=10,idle2=12,attack2=10,death2=10,scared=8,flee=8)
def up(v): return (v+3)//4*4
def grid(path,w,h):
    part=os.path.relpath(path,ROOT).replace(os.sep,'/'); kind=os.path.splitext(part)[0].rsplit('_',1)[-1]
    if '/Units/' in '/'+part: return FRAMES[kind],8
    if '/Front/' in '/'+part: return FRAMES[kind],1
    if '/Buildings/' in '/'+part: return round(w/h),1   # square cells; posts have a single frame
    if part.endswith(('UI/slot_boards.png','Stage/vs.png')): return 1,1
    raise SystemExit(f'unknown sheet layout: {part} {w}x{h}')
def fix(path):
    im=Image.open(path); w,h=im.size
    if not(w%4 or h%4): return 0
    cols,rows=grid(path,w,h); cw,ch=w//cols,h//rows
    assert cw*cols==w and ch*rows==h,(path,w,h,cols,rows)
    paletted=im.mode=='P'; src=im.convert('RGBA'); nw,nh=up(cw),up(ch)
    out=Image.new('RGBA',(nw*cols,nh*rows))
    for r in range(rows):
        for c in range(cols): out.paste(src.crop((c*cw,r*ch,(c+1)*cw,(r+1)*ch)).resize((nw,nh),Image.LANCZOS),(c*nw,r*nh))
    if paletted: out=out.quantize(256,method=Image.Quantize.FASTOCTREE)
    out.save(path); return 1
if __name__=='__main__':
    files=glob.glob(ROOT+'/**/*.png',recursive=True)
    with Pool(4) as p: n=sum(p.map(fix,files,chunksize=4))
    left=[f for f in files if any(v%4 for v in Image.open(f).size)]
    print('resized',n,'of',len(files),'left',len(left))
