"""Read-only source analysis and complete-file backup for Unity-to-Blender sync."""
import bpy, json, hashlib, shutil, math
from pathlib import Path
from mathutils import Matrix, Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031')
OUT=BASE/'UnityReverseSync_20261031'
SNAP=Path('E:/Portfolio4/Documentation/Verification/ElderUnityToBlender_20261031/Unity_LiveSnapshot.json')
F=Matrix(((1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
TOP=['Elder_Bookshelf','ELDERLIFE_Storage_FamilyAlbums','ELDERLIFE_Storage_KeepsakeBox','Elder_Wheelchair_Root']
PROXIES=['Elder_Preview_ProjectionBlock_Long','Elder_Preview_ProjectionBlock_Longer']
PREFIX='_Room3D/_ElderRoom_Model/Model/'
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def mat(m):return [list(r) for r in m]
def err(a,b):return max(abs(a[r][c]-b[r][c]) for r in range(4) for c in range(4))
def hierarchy(o):return hierarchy(o.parent)@o.matrix_parent_inverse@o.matrix_basis if o.parent else o.matrix_basis.copy()
def geometry(o):
 if o.type!='MESH':return None
 d={'v':[list(v.co) for v in o.data.vertices],'p':[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons],'m':[m.name if m else None for m in o.data.materials]}
 return hashlib.sha256(json.dumps(d).encode()).hexdigest()
def state(o):
 return {'world':mat(hierarchy(o)),'basis':mat(o.matrix_basis),'parentInverse':mat(o.matrix_parent_inverse),'parent':o.parent.name if o.parent else None,'scale':list(o.scale),'geometry':geometry(o),'type':o.type,'hideRender':o.hide_render,'hideViewport':o.hide_viewport,'customProperties':o.id_properties_ui if False else str(o.items())}
def bounds(o,m=None):
 if o.type!='MESH':return None
 m=m or hierarchy(o)
 e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=e.to_mesh()
 pts=[F@m@v.co for v in mesh.vertices];e.to_mesh_clear()
 return {'min':[min(p[i] for p in pts) for i in range(3)],'max':[max(p[i] for p in pts) for i in range(3)]}
def run():
 s=bpy.context.scene
 assert s.name=='MOL_ElderBedroom' and len(s.objects)==728 and s.get('elder_room_revision')==8
 assert s.get('elder_tv_door_simple_patch') and s.get('elder_bookshelf_by_wheelchair')
 assert not s.get('elder_unity_reverse_sync_20261031'),'Already applied'
 assert Path(bpy.data.filepath).resolve()==(BASE/'Level04_ElderRoom_Current.blend').resolve() and not bpy.data.is_dirty
 snap=json.loads(SNAP.read_text(encoding='utf-8-sig'));assert snap['mappedCount']==687 and not snap['missing'] and not snap['renamedOrReparented']
 overlay=json.loads((BASE/'Bookshelf_ByWheelchair_20261031/Move_Manifest.json').read_text(encoding='utf-8-sig'))
 overlayNames=set(overlay['touchedSourceObjectNames']);adjustments={r['sourceName']:r for r in overlay['decorationAdjustments']}
 common=Matrix(overlay['deltaMatrixUnity']);byName={r['sourceName']:r for r in snap['objects'] if r.get('sourceName')};byPath={r['path']:r for r in snap['objects']}
 baseline={}
 for n,r in byName.items():
  u=Matrix(r['prefabWorldMatrix'])
  if n in overlayNames:u=common@u
  if n in adjustments:u=Matrix.Translation(Vector(adjustments[n]['worldTranslationAfterCommonMove']))@u
  baseline[n]=u
 # Compare local transforms relative to their mapped parent to isolate actual user edits.
 changed=[];mappedPaths={r['path']:n for n,r in byName.items()}
 for n,r in byName.items():
  pn=mappedPaths.get(r['parent']);old=baseline[n];new=Matrix(r['worldMatrix'])
  if pn:old=baseline[pn].inverted()@old;new=Matrix(byName[pn]['worldMatrix']).inverted()@new
  e=err(old,new)
  if e>0.00005:changed.append({'sourceName':n,'localMatrixError':e})
 assert {r['sourceName'] for r in changed}==set(TOP),changed
 before={o.name:state(o) for o in s.objects};plans=[]
 for n in TOP:
  r=byName[n];old=baseline[n];new=Matrix(r['worldMatrix']);du=new@old.inverted();db=F@du@F
  rigid=err(du.to_3x3().transposed().to_4x4()@du.to_3x3().to_4x4(),Matrix.Identity(4))
  assert rigid<0.00001 and abs(du.to_3x3().determinant()-1)<0.00001
  target=db@hierarchy(s.objects[n])
  plans.append({'sourceName':n,'unityPath':r['path'],'oldUnityWorld':mat(old),'newUnityWorld':mat(new),'deltaBlender':mat(db),'targetBlenderWorld':mat(target),'rigidError':rigid})
 for n in PROXIES:
  o=s.objects[n];path=o['elder_functional_root'];r=byPath[path];body=byPath[path+'/Body']
  assert body['localScale']==[.8,.12,.45] and body['localPosition']==[0,0,0] and body['localRotation']==[0,0,0,1]
  old=Matrix.Rotation(math.pi/2,4,'Y');old.translation=F@hierarchy(o).translation
  new=Matrix(r['worldMatrix']);db=F@(new@old.inverted())@F
  plans.append({'sourceName':n,'unityPath':path,'oldUnityWorld':mat(old),'newUnityWorld':mat(new),'deltaBlender':mat(db),'targetBlenderWorld':mat(db@hierarchy(o)),'previewOnly':True,'unityHomePosition':r['homePosition'],'unityPosition':r['worldPosition']})
 predicted=[]
 for plan in plans:
  root=s.objects[plan['sourceName']];db=Matrix(plan['deltaBlender'])
  for o in [root,*root.children_recursive]:
   if o.type!='MESH':continue
   b=bounds(o,db@hierarchy(o));r=byPath[plan['unityPath']+'/Body'] if plan.get('previewOnly') else byName[o.name]
   e=max(abs(b[k][i]-r['boundsMin' if k=='min' else 'boundsMax'][i]) for k in ['min','max'] for i in range(3))
   predicted.append({'sourceName':o.name,'predictedBoundsUnity':b,'unityBounds':{'min':r['boundsMin'],'max':r['boundsMax']},'errorMetres':e})
 assert max(r['errorMetres'] for r in predicted)<0.0001,predicted
 OUT.mkdir(parents=True,exist_ok=True);backup=OUT/'Backup/Level04_ElderRoom_BeforeUnityReverse.blend';backup.parent.mkdir(exist_ok=True)
 assert not backup.exists();shutil.copy2(bpy.data.filepath,backup);assert sha(backup)==sha(bpy.data.filepath)
 (OUT/'Before_SourceState.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
 report={'sourceBlend':bpy.data.filepath,'sourceSHA256Before':sha(bpy.data.filepath),'backup':str(backup),'unitySnapshot':str(SNAP),'snapshotSHA256':sha(SNAP),'unitySceneSHA256':snap['sceneSavedSHA256'],'mappingCount':len(byName),'changedStaticRoots':changed,'assignments':plans,'predictedBounds':predicted,'maximumPredictedBoundsErrorMetres':max(r['errorMetres'] for r in predicted),'preserveGeometryMaterialsHierarchy':True,'unityHomePositionsUnchangedAndStale':True}
 (OUT/'Reverse_Plan.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
 print(json.dumps({'backup':str(backup),'assignments':[p['sourceName'] for p in plans],'predictedMeshes':len(predicted),'maxErrorMetres':report['maximumPredictedBoundsErrorMetres'],'sourceSHA256':report['sourceSHA256Before']},ensure_ascii=False))
if __name__=='__main__':run()
