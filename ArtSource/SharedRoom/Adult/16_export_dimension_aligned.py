"""Export to a new delivery folder, preserving all previously frozen inputs."""
import bpy,json,hashlib,math
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'DimensionAlignedExport'
s=bpy.context.scene;assert s.get('adult_room_version')==5
ns={'__name__':'exporter'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'06_export_room.py','exec'),ns)
ns['OUT']=OUT;ns['run']()
layout=json.loads((OUT/'Room_Layout.json').read_text(encoding='utf-8'))
migration=json.loads(s['adult_world_migration']);D=Matrix(migration['oldToNewUnity'])
def moved(p):
 v=D@Vector((p['x'],p['y'],p['z']));return dict(zip(('x','y','z'),map(float,v)))
layout['coordinateMigration']=migration
layout['coordinateNote']='Template-native Blender world; Unity=(Blender x,z,y), identical room axes/floor baseline to Level01/02. Retain FBX AssetRoot axis conversion and Adult_CanonicalCoordinateRoot; identity outer wrapper. Do not reapply migration to already aligned static FBX.'
layout['bookPolicy']='Keep already accepted NotebookPatch normalized visuals and original Book/ProjectionShape proxies; no patch file changed. Migrate functional roots rigidly, preserving all child local TRS, collider dimensions, scripts and identities.'
layout['notebookPatch']={'manifest':'../NotebookPatch/Notebook_Manifest.json','frozenUnchanged':True,'useExistingNormalizedMeshes':True,'oldPatchWorldBoundsAreHistorical':True,'newPlacementFromRelocations':True}
layout['roomInteriorBoundsUnity']={'xMin':-4.90875,'xMax':4.90875,'zMin':-6.11625,'zMax':6.11625,'floorY':.015,'ceilingY':4.72425}
layout['existingFloorPolicy']='Migrate original floor collision with the common rigid delta, keeping its component identity and top at Y=.015. Imported wood floor/substrate remain visual only; ensure its footprint agrees with canonical room bounds. No duplicate floor collider.'
mi=layout['mirrorIntegration'];mi['previousRootPositionUnity']=mi['rootPositionUnity'];mi['previousSurfaceCenterUnity']=mi['surfaceCenterUnity']
mi['rootPositionUnity']=moved(mi['rootPositionUnity']);mi['surfaceCenterUnity']=moved(mi['surfaceCenterUnity']);mi['rootRotationDeltaUnityDegrees']=90
mi['rotationPolicy']='new world quaternion = yaw(+90deg) * existing world quaternion; preserve root scale, local child geometry, functional surface identity, projection and transition references'
for row in layout['relocations']:
 row['rotationPolicy']='left-multiply original world rotation by Unity yaw(+90deg); preserve root scale and all child local TRS'
 row['worldYawDeltaDegreesUnity']=90
layout['protectedRootPolicy']='All five original root IDs/components/collider dimensions and child local TRS stay unchanged. Apply common rigid migration to position, homePosition and world rotation once. Retain the two original normalized paper notebook visuals, Book local scale and Islands local X=-.222, and renderless Cube projection proxies. No 2D or runtime changes.'
ps=layout['playerStartProposal'];ps['previousProposalPositionUnity']=ps['positionUnity'];ps['positionUnity']=moved(ps['positionUnity']);ps['worldYawDeltaDegreesUnity']=90
ps['reason']='This is a migrated historical proposal only. Use Migration_From_SavedScene.json for the actual saved Explorer_Room pose and verify current live pose before applying.'
layout['slippersIntegration']={'sourceRoot':'Adult_Slippers_Root','includedInStaticModel':True,'existingUnityPath':'_Room3D/_AdultRoom_Model/Slippers','policy':'Replace/retire the older separate Slippers visual when this static model is imported, to avoid a duplicate pair. Design and scale retained.'}
for row in layout['pickups']:
 if 'visualResize' in row:row['visualResize']['colliderPolicy']=row['visualResize']['colliderPolicy'].replace('world Y=0','world Y=.015')
(OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
protected=json.loads(Path('E:/Portfolio4/Documentation/Verification/AdultDimensionAudit_20261024/Source_Alignment.json').read_text(encoding='utf-8'))['protectedFilesSHA256']
assert all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in protected.items())
print(json.dumps({'output':str(OUT),'files':len([p for p in OUT.rglob('*') if p.is_file()]),'staticNodes':len(layout['objects']),'newFloorY':.015,'newMirror':mi['surfaceCenterUnity'],'oldExportsAndNotebookPatchUnchanged':True}))
