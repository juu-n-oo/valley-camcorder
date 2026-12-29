"""Pack a small set of CC0 scans into a repeatable Blender to Unity asset.

blender -b --factory-startup -P tools/unity/bake_field_matter.py -- /path/to/sources

Inputs are unaltered Poly Haven 2k jpg Diffuse, Displacement, nor_gl, arm
and the matching public /files/<id> JSON in the same folder. The neutral PNG
substitution path needs only four images per folder, see 'source' below.
"""
from pathlib import Path
from hashlib import sha256
import json
import struct
import sys
import bpy
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
DESTINATION = ROOT / 'unity/Assets/Valley/Resources/FieldMatter.valleyscan'
LAYERS = [('shingle', 'river_small_rocks'), ('leaves', 'leaves_forest_ground'),
          ('needles', 'forrest_ground_03'), ('pine', 'pine_bark'),
          ('oak', 'jolcham_oak_bark_01'), ('granite', 'rock_3')]
N = 1024

def source(folder, role, identity, use):
    replacement = folder / role / (use + '.png')
    if replacement.is_file():
        return replacement
    info = json.loads((folder / (identity + '.json')).read_text(encoding='utf-8-sig'))
    record = info[use]['2k']['jpg']
    original = folder / Path(record['url']).name
    assert original.stat().st_size == record['size'], original
    return original

def channel(filename):
    tex = bpy.data.images.load(str(filename), check_existing=False)
    try:
        # Handle sRGB explicitly below and avoid display or view transforms.
        tex.colorspace_settings.name = 'Non-Color'
        w, h = tex.size[:]
        if min(w, h) < N or max(w,h)>8192:
            raise ValueError(f'Expected full material scan from {N} px to 8192 px: {filename}')
        if w%N or h%N:
            tex.scale(N,N)
            w=h=N
        samples = np.empty(w*h*4, np.float32)
        tex.pixels.foreach_get(samples)
        rgb = samples.reshape(h,w,4)[...,:3]
        if not np.all(np.isfinite(rgb)):
            raise ValueError(filename)
        return rgb
    finally:
        bpy.data.images.remove(tex)

def reduce(a):
    return a.reshape(N,a.shape[0]//N,N,a.shape[1]//N,-1).mean(axis=(1,3))

def rgba(a):
    return (np.clip(a,0,1)*255+.5).astype('uint8').tobytes(order='C')

def compose(root, role, identity):
    channels = {key:source(root,role,identity,key)
                for key in ('Diffuse','nor_gl','Displacement','arm')}
    print(role,[(v.name,sha256(v.read_bytes()).hexdigest()) for v in channels.values()])
    raw=channel(channels['Diffuse'])
    linear=reduce(np.where(raw<=.04045,raw/12.92,((raw+.055)/1.055)**2.4))
    rgb=np.where(linear<=.0031308,linear*12.92,1.055*linear**(1/2.4)-.055)
    height=reduce(channel(channels['Displacement'])[...,0])
    vector=reduce(channel(channels['nor_gl'])*2-1)
    sq=(vector**2).sum(axis=-1,keepdims=True)
    vector=vector/np.maximum(.01,np.sqrt(sq))
    # Unresolved microdetail raises roughness when downsampling.
    pack=reduce(channel(channels['arm']))
    rough=np.sqrt(np.clip(pack[...,1:2]**2+.12*(1-sq),0,1))
    print(role, 'linear',linear.mean(axis=(0,1)), 'height',height.mean(),
          'roughness',rough.mean(),'ao',pack[:,:,0].mean(),flush=True)
    return (rgba(np.concatenate([rgb,height],axis=2)),
            rgba(np.concatenate([.5+.5*vector[:,:,:2],pack[:,:,:1],rough],axis=2)))

def export(root):
    temp=DESTINATION.with_suffix('.valleyscan.tmp')
    with temp.open('wb') as data:
        data.write(struct.pack('<4sII',b'VSC1',N,len(LAYERS)))
        for role, name in LAYERS:
            cover, detail=compose(root,role,name)
            data.write(struct.pack('16s',role.encode('ascii')))
            data.write(cover)
            data.write(detail)
    assert temp.stat().st_size==12+len(LAYERS)*(16+N*N*8)
    temp.replace(DESTINATION)
    print('Field matter',DESTINATION.stat().st_size,sha256(DESTINATION.read_bytes()).hexdigest())

if __name__=='__main__':
    export(Path(sys.argv[sys.argv.index('--')+1]))
