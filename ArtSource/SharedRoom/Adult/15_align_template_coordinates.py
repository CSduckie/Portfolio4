"""Restore accepted details, then place the entire Adult room in template coordinates."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
QA=Path('E:/Portfolio4/Documentation/Verification/AdultDimensionAudit_20261024')
BACKUP=BASE/'Revision_BeforeDimensionAudit_20261024'
OUT=BASE/'DimensionAlignedExport';OUT.mkdir(exist_ok=True)
s=bpy.context.scene
assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==4
assert s.get('adult_notebook_patch')=='paper-notebooks-v1' and 'Adult_Slippers_Root' in s.objects
assert Path(bpy.data.filepath).resolve()==(BACKUP/'MirrorOfLife_AdultOffice_PreviousSaved.blend').resolve()
helpers={'__name__':'helpers'};exec(compile((BASE/'10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),helpers)
E={'__name__':'export_helpers'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'export_helpers','exec'),E)
fingerprint=helpers['fingerprint'];bounds=helpers['bounds']
protected=[p for folder in [BASE/'UnityExport',BASE/'NotebookPatch',BASE.parent/'Templates'] for p in folder.rglob('*') if p.is_file()]
hashes={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in protected}
for o in s.objects:o.hide_set(False)
s.frame_set(1);bpy.context.view_layer.update()
objects=list(s.objects);root=s.objects['MOL_AdultRoom_Root']
before={o.name:{'matrix':[list(r) for r in o.matrix_world],'fingerprint':fingerprint(o),'type':o.type,'parent':o.parent.name if o.parent else None} for o in objects}
assert max(abs(root.matrix_world[i][j]-(i==j)) for i in range(4) for j in range(4))<1e-7
D=Matrix(((0,1,0,-3.73675),(-1,0,0,-.45),(0,0,1,.015),(0,0,0,1)))
DU=Matrix(((0,0,1,-3.73675),(0,1,0,.015),(-1,0,0,-.45),(0,0,0,1)))
motion=[o for o in objects if o.get('adult_motion')]
samples={}
for frame in [1,8,16,33,40,48]:
 s.frame_set(frame);bpy.context.view_layer.update()
 samples[str(frame)]={o.name:[list(r) for r in o.matrix_world] for o in motion}
s.frame_set(1);bpy.context.view_layer.update()
action_rows=[]
for action in bpy.data.actions:
 action_rows.append({'name':action.name,'curves':[{'path':c.data_path,'index':c.array_index,'keys':[[float(k.co.x),float(k.co.y),str(k.interpolation)] for k in c.keyframe_points]} for c in E['H']['HELPERS']['action_curves'](action)]})
coord=bpy.data.objects.new('Adult_CanonicalCoordinateRoot',None);s.collection.objects.link(coord);coord.parent=root
coord.matrix_world=Matrix.Identity(4)
# Keep every existing basis and animation track; add one common rigid parent.
tops=[o for o in objects if o!=root and (o.parent==root or o.parent is None)]
for o in tops:
 old=o.matrix_world.copy();o.parent=coord;o.matrix_world=old
coord.matrix_world=D;bpy.context.view_layer.update()
for o in objects:
 assert fingerprint(o)==before[o.name]['fingerprint'],o.name+' geometry changed'
 if o==root:continue
 expected=D@Matrix(before[o.name]['matrix'])
 assert max(abs(o.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4))<3e-5,o.name+' non-rigid change'
animation_errors=[]
for frame in [1,8,16,33,40,48]:
 s.frame_set(frame);bpy.context.view_layer.update()
 for o in motion:
  expected=D@Matrix(samples[str(frame)][o.name])
  error=max(abs(o.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4))
  if error>3e-5:animation_errors.append([frame,o.name,error])
assert not animation_errors,animation_errors
s.frame_set(1);bpy.context.view_layer.update()
old_positions=json.loads(s['adult_functional_positions']);positions={}
for key,pos in old_positions.items():
 p=DU@Vector((pos['x'],pos['y'],pos['z']));positions[key]={'x':float(p.x),'y':float(p.y),'z':float(p.z)}
s['adult_functional_positions']=json.dumps(positions)
s['adult_room_version']=5;s['adult_layout_revision']='template-world-axes-and-floor'
s['adult_previous_revision_folder']='Revision_BeforeDimensionAudit_20261024'
s['adult_dimensions']=json.dumps({'interiorWidth':9.8175,'interiorDepth':12.2325,'wallHeight':4.70925,'floorVisualY':.015,'mirrorWidth':6.72,'mirrorHeight':3.70})
s['adult_coordinate_revision']='template-native-20261024'
s['adult_world_migration']=json.dumps({'oldToNewBlender':[list(r) for r in D],'oldToNewUnity':[list(r) for r in DU],'yawDeltaUnityDegrees':90,'preserveScaleAndChildLocalTRS':True})
s['adult_inheritance_report']='Documentation/Verification/AdultDimensionAudit_20261024/Source_Alignment.json'
report={'revision':5,'sourceRecovery':'PreviousSaved_Recovery_Comparison.json: only accepted notebook visuals and five slipper objects differ from the current saved main source.',
 'oldToNewBlender':[list(r) for r in D],'oldToNewUnity':[list(r) for r in DU],'newCoordinateRoot':coord.name,
 'newRootScale':[1,1,1],'originalObjectCount':len(objects),'originalGeometryAndMaterialsUnchanged':True,
 'oldFunctionalPositionsUnity':old_positions,'functionalPositionsUnity':positions,
 'animationFramesVerified':[1,8,16,33,40,48],'motionPartCount':len(motion),'animationErrors':animation_errors,
 'sourceActions':action_rows,'protectedFilesSHA256':hashes,'objects':[]}
for o in objects:
 report['objects'].append({'name':o.name,'before':before[o.name],'after':{'matrix':[list(r) for r in o.matrix_world],'fingerprint':fingerprint(o),'boundsBlender':bounds([o]),'parent':o.parent.name if o.parent else None}})
assert all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in hashes.items())
(QA/'Source_Alignment.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
print(json.dumps({'revision':5,'objects':len(s.objects),'functional':positions,'animationSampleErrors':animation_errors,'protectedFilesUnchanged':len(hashes)}))
