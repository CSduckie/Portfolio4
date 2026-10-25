"""Sync the already accepted Level03 slippers into the Blender source only."""
import bpy,json,math,shutil,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=BASE/'SlippersPatch'
ns={'__name__':'audit_helpers'}
exec(compile((BASE/'10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),ns)
s=bpy.context.scene
assert s.name=='MOL_AdultOffice'
assert not s.objects.get('Adult_Slippers_Root')
backup=BASE/'Revision_BeforeSlippers';backup.mkdir(exist_ok=True)
disk=backup/'MirrorOfLife_AdultOffice_Saved.blend'
if not disk.exists():shutil.copy2(BASE/'MirrorOfLife_AdultOffice.blend',disk)
bpy.ops.wm.save_as_mainfile(filepath=str(backup/'MirrorOfLife_AdultOffice_Live.blend'),copy=True)
frozen=[p for folder in [BASE/'UnityExport',BASE/'NotebookPatch'] for p in folder.rglob('*') if p.is_file()]
hashes={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in frozen}
original={o.name:{'matrix':[list(r) for r in o.matrix_world],'data':ns['fingerprint'](o)} for o in s.objects}
source='E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend'
with bpy.data.libraries.load(source,link=False) as (a,b):b.objects=[n for n in a.objects if 'StudentV2_AdultSlipper_' in n]
loaded=[o for o in b.objects if o]
pair=bpy.data.objects.new('Adult_Slippers_Root',None);s.collection.objects.link(pair)
pair.parent=s.objects['MOL_AdultRoom_Root'];pair.location=(2.58,1.6,.004);pair.rotation_euler.z=-math.pi/2
materials={}
for i,side in enumerate(['L','R']):
 r=next(o for o in loaded if o.name=='StudentV2_AdultSlipper_'+side)
 for o in [r,*r.children_recursive]:
  if o.name not in s.objects:s.collection.objects.link(o)
  o.animation_data_clear();o.hide_set(False);o.hide_render=False;o['unity_collider']='none'
  o.name=o.name.replace('StudentV2_AdultSlipper_','Adult_Slipper_')
  if o.type=='MESH':
   o.data=o.data.copy();o.data.name=o.name+'_Mesh'
   for j,m in enumerate(o.data.materials):
    if m not in materials:
     c=m.copy();c.name='ADULT_Slipper_'+m.name;materials[m]=c
    o.data.materials[j]=materials[m]
 r.parent=pair;r.location=(-.19 if i==0 else .19,.02 if i==0 else -.02,0)
 bpy.context.view_layer.update()
 bnd=ns['bounds']([r,*r.children_recursive]);r.location.z+=.004-bnd['min'][2]
bpy.context.view_layer.update()
bnd=ns['bounds']([pair,*pair.children_recursive])
assert abs(bnd['min'][2]-.004)<1e-5 and bnd['max'][0]<2.935,bnd
for name,d in original.items():
 o=s.objects[name]
 assert d['data']==ns['fingerprint'](o),name
 assert d['matrix']==[list(r) for r in o.matrix_world],name
assert all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in hashes.items())
OUT.mkdir(exist_ok=True)
report={'source':str(BASE/'MirrorOfLife_AdultOffice.blend'),'unityAlreadyIntegrated':True,'unityInstance':'_Room3D/_AdultRoom_Model/Slippers','rootPositionUnity':[2.58,.004,1.6],'rootYawUnity':90,'boundsBlender':bnd,'originalObjectsUnchanged':len(original),'frozenExportsUnchanged':True,'frozenHashes':hashes,'materials':len(materials),'meshes':sum(o.type=='MESH' for o in pair.children_recursive),'note':'Source-only synchronization. Existing Unity slippers accepted independently; no Unity or frozen full room exports modified.'}
(OUT/'Source_Sync.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s['adult_slippers_revision']='source-sync-20261024'
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
print(json.dumps({k:v for k,v in report.items() if k!='frozenHashes'}))
