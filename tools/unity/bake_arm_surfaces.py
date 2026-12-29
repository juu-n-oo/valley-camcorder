"""Bake the local-player texture atlas from the four supplied scan channels.
Run Blender from the close mesh cache, passing the target export directory
followed by the scan IDs. Normal XY, metal and gloss are linear data.
"""
from pathlib import Path
import sys
import numpy as np
import bpy
args=sys.argv[sys.argv.index('--')+1:]
folder=Path(args[0]).resolve()
def channel(key,suffix,size):
    source=Path(key+suffix+'.jpg').resolve()
    image=bpy.data.images.load(str(source))
    if suffix:image.colorspace_settings.name='Non-Color'
    image.scale(size,size)
    return image

def export(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.render.image_settings.quality=94
    colour=channel(key,'',2048)
    colour.filepath_raw=str(folder/(key+'_albedo.jpg'))
    colour.file_format='JPEG'
    colour.save()
    bpy.data.images.remove(colour)
    size=1024
    atlas=np.zeros((size*size,4),np.float32)
    raw=np.empty_like(atlas)
    for kind,i in (('_normal',0),('_metal',2),('_rough',3)):
        image=channel(key,kind,size)
        image.pixels.foreach_get(raw.ravel())
        if not i:
            atlas[:,:2]=raw[:,:2]
        elif i==2:atlas[:,2]=raw[:,0]
        else:atlas[:,3]=np.clip(1-raw[:,0],.015,1)
        bpy.data.images.remove(image)
    packed=bpy.data.images.new(key,width=size,height=size,alpha=True,is_data=True)
    packed.colorspace_settings.name='Non-Color'
    packed.alpha_mode='CHANNEL_PACKED'
    packed.pixels.foreach_set(atlas.ravel())
    packed.update()
    packed.filepath_raw=str(folder/(key+'_surface.png'))
    packed.file_format='PNG'
    packed.save()
    bpy.data.images.remove(packed)
    check=bpy.data.images.load(str(folder/(key+'_surface.png')))
    check.colorspace_settings.name='Non-Color'
    check.alpha_mode='CHANNEL_PACKED'
    check.pixels.foreach_get(raw.ravel())
    error=np.mean(np.abs(atlas-raw),axis=0)
    print('SURFACE',key,atlas.mean(axis=0),error,flush=True)
    assert np.max(error)<.006
for name in args[1:]:export(name)
