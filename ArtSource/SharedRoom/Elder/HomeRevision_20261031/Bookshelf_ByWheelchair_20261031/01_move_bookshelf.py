"""Move existing bookshelf+top decor and prepare exact Unity transform-only overlay."""
import bpy,json,math,hashlib,shutil
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031')
OUT=BASE/'Bookshelf_ByWheelchair_20261031'
H={'__name__':'shelf_move_helpers'}
p=BASE.parent/'LifeDetails_20261029/01_model_life_details.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
E={'__name__':'shelf_move_exports'}
p=BASE.parent.parent/'Adult/06_export_room.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),E)
F=Matrix(((1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
PREFIX='_Room3D/_ElderRoom_Model/Model/'
TOP=['Elder_Bookshelf','ELDERLIFE_Storage_FamilyAlbums','ELDERLIFE_Storage_KeepsakeBox']
DECOR=['Elder_Reuse_Child_Library_Books_00_A','Elder_Reuse_Child_Library_Books_01_B','Elder_Reuse_Child_Library_Books_00_B','Elder_Reuse_Child_Library_Books_01_A']
PROXIES=['Elder_Preview_ProjectionBlock_Long','Elder_Preview_ProjectionBlock_Longer']

def xyz(v):return [float(v.x),float(v.z),float(v.y)]
def matrix(m):return [list(row) for row in m]
def uvec(b,key):return Vector([b[key][a] for a in ('x','y','z')])
def geom(o):
 if o.type!='MESH':return None
 d={'v':[list(v.co) for v in o.data.vertices],'p':[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons],'m':[m.name if m else None for m in o.data.materials]}
 return hashlib.sha256(json.dumps(d).encode()).hexdigest()
def move(o,delta):
 o.matrix_world=Matrix.Translation(delta)@o.matrix_world;bpy.context.view_layer.update()

def run():
 s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==8 and s.get('elder_tv_door_simple_patch')
 assert not s.get('elder_bookshelf_by_wheelchair'),'Do not apply twice'
 assert Path(bpy.data.filepath).resolve()==(BASE/'Level04_ElderRoom_Current.blend').resolve()
 shelf=s.objects[TOP[0]];affected=[shelf,*shelf.children_recursive,*[s.objects[n] for n in TOP[1:]]]
 assert len(affected)==14 and sum(o.type=='MESH' for o in affected)==13
 byName={r['sourceName']:r for r in json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))['objects']}
 before={o.name:H['digest'](o) for o in s.objects};geometry={o.name:geom(o) for o in s.objects}
 oldWorld={o.name:o.matrix_world.copy() for o in affected};boundsBefore={o.name:E['bounds']([o]) for o in affected};proxyBefore={n:matrix(s.objects[n].matrix_world) for n in PROXIES}
 backup=OUT/'Backup/Level04_ElderRoom_BeforeBookshelfMove.blend';backup.parent.mkdir(parents=True,exist_ok=True);assert not backup.exists()
 shutil.copy2(bpy.data.filepath,backup)
 (OUT/'Before_ObjectHashes.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
 origin=shelf.matrix_world.translation.copy();dest=Vector((.95,5.10,.015))
 D=Matrix.Translation(dest)@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Translation(-origin)
 DU=F@D@F;dq=DU.to_quaternion()
 moves=[]
 for name in TOP:
  o=s.objects[name];o.matrix_world=D@oldWorld[name];bpy.context.view_layer.update()
  moves.append({'sourceName':name,'targetPath':PREFIX+byName[name]['exportPath'],'beforeWorldPositionUnity':xyz(oldWorld[name].translation),'afterWorldPositionUnity':xyz(o.matrix_world.translation),'deltaRotationUnity':[dq.x,dq.y,dq.z,dq.w]})
 # Keep the two upright book groups at the high-Z side of their original shelf.
 adjustments=[]
 for name in DECOR[:2]:
  o=s.objects[name];bb=E['bounds']([o]);delta=Vector((0,5.53-bb['centerUnity']['z'],0));move(o,delta)
  adjustments.append({'sourceName':name,'targetPath':PREFIX+byName[name]['exportPath'],'worldTranslationAfterCommonMove':xyz(delta),'afterWorldPositionUnity':xyz(o.matrix_world.translation),'purpose':'Same shelf, opposite side from interactive block'})
 # Put only the two displaced short stacks onto existing higher short stacks.
 for name,host in [(DECOR[2],'Elder_Reuse_Child_Library_Books_02_B'),(DECOR[3],'Elder_Reuse_Child_Library_Books_03_A')]:
  o=s.objects[name];b=E['bounds']([o]);hb=E['bounds']([s.objects[host]])
  delta=Vector((hb['centerUnity']['x']-b['centerUnity']['x'],hb['centerUnity']['z']-b['centerUnity']['z'],hb['maximumUnity']['y']+.001-b['minimumUnity']['y']))
  move(o,delta);adjustments.append({'sourceName':name,'targetPath':PREFIX+byName[name]['exportPath'],'worldTranslationAfterCommonMove':xyz(delta),'afterWorldPositionUnity':xyz(o.matrix_world.translation),'purpose':'Stack on existing '+host+' with 1mm clearance'})
 # Determine actual upward-facing wide shelf surfaces in the moved case.
 case=s.objects['Elder_Reuse_Child_Bookshelf_Case'];planes={};nm=case.matrix_world.to_3x3().inverted().transposed()
 for p in case.data.polygons:
  if (nm@p.normal).normalized().z>.999:
   ps=[case.matrix_world@case.data.vertices[i].co for i in p.vertices];z=round(sum(v.z for v in ps)/len(ps),6);planes.setdefault(z,[]).extend(ps)
 surfaces=[]
 for z,ps in sorted(planes.items()):
  lo=Vector([min(p[i] for p in ps) for i in range(3)]);hi=Vector([max(p[i] for p in ps) for i in range(3)])
  if hi.y-lo.y>1:
   surfaces.append({'topY':(lo.z+hi.z)/2,'xMin':lo.x,'xMax':hi.x,'zMin':lo.y,'zMax':hi.y,'depthX':hi.x-lo.x,'widthZ':hi.y-lo.y})
 assert len(surfaces)>=5
 suggestions=[]
 for name,surface in zip(PROXIES,surfaces[:2]):
  o=s.objects[name];pos=Vector((.925,4.75,surface['topY']+.061));mw=o.matrix_world.copy();mw.translation=pos;o.matrix_world=mw;bpy.context.view_layer.update()
  b=E['bounds']([o]);supportedX=max(0,min(b['maximumUnity']['x'],surface['xMax'])-max(b['minimumUnity']['x'],surface['xMin']))
  suggestions.append({'sourcePreviewObject':name,'unityFunctionalRoot':o['elder_functional_root'],'centerUnity':xyz(pos),'rotationEulerUnity':[0,90,0],'preserveExistingRotation':True,'bodyWorldSizeUnity':[.45,.12,.8],'shelfSurface':surface,'bottomGapMetres':b['minimumUnity']['y']-surface['topY'],'supportedDepthFraction':supportedX/.45,'frontOverhangMetres':max(0,surface['xMin']-b['minimumUnity']['x']),'backGapMetres':surface['xMax']-b['maximumUnity']['x'],'setExistingHomePosition':True,'doNotChangeIDsOrProjectionSettings':True})
 # Visual envelope clearances against unchanged adjacent furniture.
 sb=E['bounds'](affected);w=s.objects['Elder_Wheelchair_Root'];wb=E['bounds']([w,*w.children_recursive]);desk=s.objects['Elder_ComputerDesk_Frame'];db=E['bounds']([desk,*desk.children_recursive])
 clearances={'wheelchairX':sb['minimumUnity']['x']-wb['maximumUnity']['x'],'computerDeskX':db['minimumUnity']['x']-sb['maximumUnity']['x'],'northSkirtingGapZ':5.958748817443848-sb['maximumUnity']['z']}
 assert clearances['wheelchairX']>.54 and clearances['computerDeskX']>.70 and clearances['northSkirtingGapZ']>.008
 overlapping=[]
 for o in s.objects:
  if o in affected or o.type!='MESH':continue
  b=E['bounds']([o]);ext=[min(sb['maximumUnity'][k],b['maximumUnity'][k])-max(sb['minimumUnity'][k],b['minimumUnity'][k]) for k in ('x','y','z')]
  if all(e>.00002 for e in ext) and o.name not in PROXIES:overlapping.append(o.name)
 assert not overlapping,overlapping
 # Interaction slot volumes may overlap only the enclosing case envelope.
 proxyIntersections={}
 for name in PROXIES:
  pb=E['bounds']([s.objects[name]]);hits=[]
  for o in affected:
   if o.type!='MESH' or o==case:continue
   b=E['bounds']([o]);ext=[min(pb['maximumUnity'][k],b['maximumUnity'][k])-max(pb['minimumUnity'][k],b['minimumUnity'][k]) for k in ('x','y','z')]
   if all(e>.00002 for e in ext):hits.append(o.name)
  assert not hits,hits;proxyIntersections[name]=hits
 after={o.name:H['digest'](o) for o in s.objects};changed=[n for n in before if after[n]!=before[n]]
 allowed={o.name for o in affected}|set(PROXIES)
 assert set(after)==set(before) and set(changed)==allowed
 assert all(geom(o)==geometry[o.name] for o in s.objects),'No mesh/material changes allowed'
 rows=[{'sourceName':o.name,'targetPath':PREFIX+byName[o.name]['exportPath'],'boundsBeforeUnity':boundsBefore[o.name],'boundsAfterUnity':E['bounds']([o]),'type':o.type} for o in affected]
 manifest={'schemaVersion':1,'sourceBlend':str(BASE/'Level04_ElderRoom_Current.blend'),'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','placement':'Side-on beside wheelchair, front faces Unity -X','bookcaseBaseUnity':xyz(dest),'deltaMatrixUnity':matrix(DU),'topLevelMoves':moves,'decorationAdjustments':adjustments,'affectedObjects':rows,'touchedSourceObjectNames':[o.name for o in affected],'projectionSuggestions':suggestions,'clearancesMetres':clearances,'shelfSurfaces':surfaces,'unityFurniturePatchMustNotMoveProjectionRoots':True,'preserveUnityLightingAndDoorMeshOverlay':True,'doNotReimportWholeRoom':True}
 (OUT/'Move_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
 report={'passed':True,'changedSourceObjects':changed,'unchangedObjects':len(before)-len(changed),'geometryAndMaterialsAllUnchanged':True,'bookcaseAffectedNodes':len(affected),'bookcaseMeshes':13,'actualTransformAssignments':TOP+DECOR,'previewOnlyAssignments':PROXIES,'roomOverlapCandidates':overlapping,'decorativeBookOverlapWithProjectionSlots':proxyIntersections,'clearancesMetres':clearances,'sourceBackup':str(backup),'projectionProxyBeforeWorldMatricesBlender':proxyBefore,'note':'Source proxies only; Unity functional roots remain owned by coordinating chat.'}
 (OUT/'Blender_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
 s['elder_bookshelf_by_wheelchair']='20261031 side-on, three rigid roots plus four necessary book-group translations; projection previews on lowest two shelves'
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
 print(json.dumps({'changed':changed,'unchangedObjects':report['unchangedObjects'],'clearances':clearances,'suggestions':suggestions},ensure_ascii=False))

if __name__=='__main__':run()
