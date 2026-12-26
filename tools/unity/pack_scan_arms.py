"""Build segmented Unity models using the cached Blender FBX mesh samples.
Run from the bake cache with the destination directory as the only argument.
Coordinates are authored in the source side elevation; x runs muzzle to butt,
h runs downward from the highest point, both relative to object length.
"""
import bpy,sys,os,zipfile
import numpy as np
from pathlib import Path
out=Path(sys.argv[-1]).resolve()
out.mkdir(exist_ok=True,parents=True)
# muzzle distance, bore height, trigger station, bore drop, rear overhang
profiles={
'deagle':(.199,.065,.57,.098,.080),'glock18':(.151,.064,.515,.116,.072),
'm9':(.171,.064,.546,.106,.073),'revolver':(.225,.069,.64,.086,.091),
'mac10':(.178,.055,.354,.138,.273),'uzi':(.251,.055,.53,.145,.166),
'm1897':(.686,.068,.638,.045,.31),'m1887':(.571,.068,.807,.037,.126),
'm30drill':(.765,.06,.693,.03,.308),'spas12':(.722,.068,.847,.084,.12),
'benellim4':(.722,.068,.60,.042,.313),
'mp5':(.356,.068,.67,.111,.177),
'akm':(.66,.068,.614,.068,.299),'ak74u':(.415,.068,.548,.084,.266),
'm16':(.71,.068,.65,.073,.302),'acr':(.63,.068,.636,.085,.291),
'auga3':(.32,.068,.358,.107,.307),'kar98k':(.83,.068,.65,.066,.319),
'awm':(.92,.068,.674,.098,.302),'cheytac':(1.02,.068,.728,.086,.313),
'barrett':(1.04,.068,.69,.10,.323),
}
def export(k):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 tip,bore,trig,drop,rear=profiles[k]
 data=np.load(k+'.npz');v,f,u=data['v'],data['f'],data['uv']
 x=v[:,1]+.5;h=v[:,2].max()-v[:,2]
 length=(tip-.03)/trig
 # Preserve the front sight line and align the stock end to the original shoulder socket.
 pos=np.stack((v[:,0]*length,np.interp(x,[0,trig,1],[-tip,-.03,rear]),bore+(drop-h)*length),axis=1).astype('f')
 a=x[f].mean(1);b=h[f].mean(1);side=pos[f,0].mean(1)
 regions=np.full(len(a),'Shell',dtype='<U15')
 def mark(name,test):regions[test]=name
 if k in ('deagle','glock18','m9'):
  mark('Moving', (b<drop+.048)&(a>(.48 if k=='deagle' else .02)))
  if k=='deagle':mark('Moving',(b<drop+.031)&(a>.08))
  mark('Clip',b>(.50 if k=='deagle' else .52))
 if k=='revolver':mark('Rotor',(a>.455)&(a<.642)&(b>.04)&(b<.237))
 if k=='m30drill':mark('Moving',pos[f,1].mean(1)<-.136)
 if k=='m1897':mark('PumpGrip',(a>.216)&(a<.395)&(b>.061))
 if k=='m1887':mark('Linkage',(a>.745)&(b>.162))
 if k in ('mac10','uzi'):
  mark('Clip',(b>.435)&(a<.82))
  mark('Top',(b<drop-.08)&(a>.255)&(a<.60))
 if k=='cheytac':mark('Omit',(a<.39)&(b>.11))
 if k=='glock18':pos[:,2]=np.where(pos[:,2]<-.074,-.074+(pos[:,2]+.074)*.26,pos[:,2])
 if k in ('akm','ak74u','mp5','m16','auga3','acr','awm','cheytac','barrett'):
  low,high,top={'akm':(.38,.574,.099),'ak74u':(.27,.49,.117),
    'mp5':(.28,.537,.195),'m16':(.543,.625,.108),'auga3':(.592,.693,.203),
    'acr':(.442,.581,.172),'awm':(.547,.638,.143),'cheytac':(.60,.713,.103),
    'barrett':(.55,.668,.155)}[k]
  mark('Clip',(a>low)&(a<high)&(b>top))
 if k in ('akm','ak74u','mp5','m16','acr','kar98k','barrett','awm','cheytac','spas12','m30drill','benellim4','m1897'):
  mark('Rear',(a>trig+.086)&(regions=='Shell'))
 if k in ('spas12','m1897','m1887','benellim4','mac10','uzi','akm','ak74u','mp5','m16','auga3','acr','kar98k','awm','cheytac','barrett'):
  mark('BoltFace',(a>trig-.125)&(a<trig-.012)&(abs(b-drop)<.018)&(side<-.009)&(regions=='Shell'))
 if k in ('awm','barrett','cheytac','kar98k'):
  mark('Glass',(b<drop-.033)&(a>.29))
 if k=='barrett':mark('Tube',(a<.35))
 # Keep parts attached to the original animated transforms, including the trigger.
 if k in ('glock18','deagle','m9','revolver'):
  mark('Shoe',(abs(a-trig)<.032)&(b>drop+.102)&(b<drop+.19))
 mark('Safety',(a*length<.016)&(abs(b-drop)*length<.029))
 for name in np.unique(regions):
  if name=='Omit':continue
  ids,tris=np.unique(f[regions==name],return_inverse=True)
  faces=tris.reshape(-1,3)
  mesh=bpy.data.meshes.new(name)
  mesh.from_pydata(pos[ids].tolist(),[],faces.tolist())
  mesh.uv_layers.new().data.foreach_set('uv',np.ascontiguousarray(u[ids][faces],dtype='f').ravel())
  mesh.polygons.foreach_set("use_smooth",np.ones(len(faces),bool))
  mesh.update()
  obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
 bpy.ops.export_scene.fbx(filepath=str(out/(k+'.fbx')),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
 image=bpy.data.images.load(str(Path(k+'.jpg').resolve()))
 image.scale(1024,1024)
 image.filepath_raw=str(out/(k+'_albedo.jpg'));image.file_format='JPEG';image.save()
 print('EXPORTED',k,len(f),np.unique(regions),flush=True)
for k in profiles:export(k)
