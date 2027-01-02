"""Bind the summit photo scans to Blender materials and pack the runtime maps.

Blender 5.3 in background mode. Pass the source folder followed by an
output folder. Each source keeps its original Poly Haven filename. See
docs/GYEJOKSANSEONG_209.md for authors, URLs and input resolutions.
"""
from pathlib import Path
import sys
import shutil
import bpy
import numpy as np

# Short grass, worn path, pebble-and-leaf litter, and exposed stone.
LIBRARY=(
    ('Sward','leafy_grass',2),
    ('Trail','grass_path_2',2),
    ('Duff','stony_dirt_path',1),
    ('Stone','rock_05',2),
)

def pixels(image):
    assert tuple(image.size)==(1024,1024)
    values=np.empty(1024*1024*4,dtype='f')
    image.pixels.foreach_get(values)
    return values.reshape(-1,4)

def export(base,out):
    out.mkdir(exist_ok=True,parents=True)
    for key,source,resolution in LIBRARY:
        mat=bpy.data.materials.new('Gyejoksanseong · '+key)
        mat.use_nodes=True
        mat.use_fake_user=True
        nodes,links=mat.node_tree.nodes,mat.node_tree.links
        shader=nodes.get("Principled BSDF")
        def tex(role,n,slot):
            raw=base/f"{source}_{role}_{n}k.jpg"
            node=nodes.new('ShaderNodeTexImage')
            node.image=bpy.data.images.load(str(raw))
            assert tuple(node.image.size)==(1024*n,1024*n)
            node.location=(-850,slot)
            if role!='diff':
                node.image.colorspace_settings.name='Non-Color'
            return node
        colour=tex('diff',resolution,530)
        normal=tex('nor_gl',1,170)
        channels=tex('arm',1,-180)
        basis=nodes.new("ShaderNodeNormalMap")
        basis.location=(-354,110)
        mask=nodes.new("ShaderNodeSeparateColor")
        mask.location=(-354,-203)
        links.new(colour.outputs['Color'],shader.inputs['Base Color'])
        links.new(normal.outputs['Color'],basis.inputs['Color'])
        links.new(basis.outputs['Normal'],shader.inputs['Normal'])
        links.new(channels.outputs['Color'],mask.inputs[0])
        links.new(mask.outputs[1],shader.inputs['Roughness'])
        shutil.copyfile(colour.image.filepath,out/(key+'.jpg'))
        # XY tangent normal, ambient occlusion, roughness. Unity reads
        # this texture as linear data, with independent alpha. Avoid
        # compositing the normal channels by the roughness on PNG export.
        buf=pixels(normal.image)
        buf[:,2:4]=pixels(channels.image)[:,:2]
        surface=bpy.data.images.new(key+'Surface',width=1024,height=1024,
                                    alpha=True,float_buffer=False,is_data=True)
        surface.alpha_mode='CHANNEL_PACKED'
        surface.pixels.foreach_set(buf.ravel())
        surface.update()
        surface.filepath_raw=str(out/(key+'Surface.png'))
        surface.file_format='PNG'
        surface.save()
        verify=bpy.data.images.load(surface.filepath_raw,check_existing=False)
        verify.colorspace_settings.name='Non-Color'
        verify.alpha_mode='CHANNEL_PACKED'
        read=pixels(verify)
        error=np.abs(read-buf).max()
        assert error<1.1/255,(key,error)
        print('PACKED',key,read.mean(axis=0).round(4),float(error),flush=True)
        bpy.data.images.remove(verify)
        bpy.data.images.remove(surface)

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    export(Path(args[0]).resolve(),Path(args[1]).resolve())
