"""Independent canonical Level04 export. Frozen older exports remain untouched."""
import bpy, json, copy, hashlib, shutil, math
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028')
OLD=BASE.parent;OUT=BASE/'UnityExport'
DU=Matrix(((0,0,1,-3.73675),(0,1,0,.015),(-1,0,0,-.45),(0,0,0,1)))

def point(p):
    v=DU@Vector((p['x'],p['y'],p['z']));return dict(zip(('x','y','z'),map(float,v)))

def zone(z):
    p=[DU@Vector((x,0,d)) for x in (z['xMin'],z['xMax']) for d in (z['zMin'],z['zMax'])]
    return {**z,'xMin':min(v.x for v in p),'xMax':max(v.x for v in p),'zMin':min(v.z for v in p),'zMax':max(v.z for v in p)}

def main():
    s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==6
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_ElderRoom_Refined.blend').resolve()
    assert not (OUT/'Models/ElderRoom_Static.fbx').exists(),'Frozen export exists; do not replace.'
    (OUT/'Models').mkdir(parents=True,exist_ok=True);(OUT/'Textures').mkdir(exist_ok=True)
    H={'__name__':'elder_canonical_export_helpers'}
    script=OLD.parent/'Adult/06_export_room.py';exec(compile(script.read_text(encoding='utf-8'),str(script),'exec'),H)
    bounds=H['bounds'];transform=H['transform'];Scratch=H['Scratch'];E=H['H'];E['HELPERS']['enum_check']()
    s.frame_set(1)
    visibility={o:o.hide_get() for o in s.objects}
    for o in s.objects:o.hide_set(False)
    bpy.context.view_layer.update()
    moving=[o.name for o in s.objects if o.get('adult_motion') or o.get('elder_motion')]
    assert not moving,'Existing Elder delivery defines no animated furniture; investigate before freezing motion: '+str(moving)
    functional=[s.objects[n] for n in ('Elder_Functional_BookAnnotations','Elder_Functional_InheritedBat')]
    excluded={o for root in functional for o in [root,*root.children_recursive]}|{o for o in s.objects if o.get('elder_export_exclude')}
    included={o for o in s.objects if o.type in ('EMPTY','MESH') and o not in excluded}
    root=s.objects['MOL_ElderRoom_Root'];cached={o:bounds([o]) for o in included}
    old=json.loads((OLD/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'));layout=copy.deepcopy(old)
    layout.update({'revision':6,'sourceBlend':str(BASE/'MirrorOfLife_ElderRoom_Refined.blend'),
      'coordinateNote':'Canonical template/Level01/02 coordinates. Unity=(Blender x,z,y). FBX retains its AssetRoot axis conversion and Elder_CanonicalCoordinateRoot. Identity outer wrapper. Do not apply the migration matrix again to this FBX.',
      'roomInteriorBoundsUnity':{'xMin':-4.90875,'xMax':4.90875,'zMin':-6.11625,'zMax':6.11625,'floorY':.015,'ceilingY':4.72425},
      'existingFloorPolicy':'Keep original floor collider component identity, align its top to Y=.015 once if needed. Imported floor/substrate/fascia are visual only. Validate saved/live scene before changing an already aligned floor.',
      'protectedPolicy':'Preserve four functional roots, component IDs, scripts, collider dimensions, root scales and child local TRS. All source geometry is one rigid transform. Apply absolute canonical positions and yaw(+90) relative to historical revision5 only where current scene is still historical. Never migrate 2D.',
      'projectionPolicy':'Original .8×.12×.45 Cube Body local mesh/TRS and 5m/6.25m projection parameters preserved. Functional root world yaw follows common rigid room migration; no new proxy or projection tuning.',
      'objects':[],'clearances':[zone(z) for z in old['clearances']],
      'coordinateMigrationManifest':'Coordinate_Migration.json','newInteractions':[],
      'refinement':'One muted knitted throw draped on existing rocking-chair arm; all old meshes/materials retained.'})
    layout['templateInheritance']['report']=str(BASE/'QA/Source_Alignment.json')
    layout['templateInheritance']['revision6']='Original 94 template meshes remain; new rigid coordinate parent cancels historic room rotation/translation. Existing approved large white desk and furniture transforms remain relative to room.'
    mi=layout['mirrorIntegration'];mi['previousRootPositionUnity']=mi['rootPositionUnity'];mi['previousSurfaceCenterUnity']=mi['surfaceCenterUnity']
    mi['rootPositionUnity']=point(mi['rootPositionUnity']);mi['surfaceCenterUnity']=point(mi['surfaceCenterUnity']);mi['worldYawDeltaDegreesUnity']=90
    mi['rotationPolicy']='Use canonical absolute pose; when migrating old revision5 only, pre-multiply world quaternion by Unity yaw +90 degrees. Keep root scale and all functional references.'
    for r in layout['relocations']:
        for key in ('positionUnity','standingRootUnity','standingEyeUnity','aimUnity'):
            r['previous_'+key]=r[key];r[key]=point(r[key])
        r['worldYawDeltaDegreesUnity']=90;r['rotationPolicy']='For historical revision5 root only: newWorldQuaternion = yaw(+90) * oldWorldQuaternion. Root scale and child local TRS unchanged.'
        r['homePositionMigrationPolicy']=('Set Move root homePosition to the new absolute canonical placement.' if r['updateHomePosition'] else 'Preserve original homePosition exactly, including zero-valued Inspect/Cane placeholders. Do not apply D to this field.')
    ps=layout['playerStartProposal'];ps['previousPositionUnity']=ps['positionUnity'];ps['positionUnity']=point(ps['positionUnity']);ps['worldYawDeltaDegreesUnity']=90
    ps['reason']='Migrated prior standing-safe proposal. Verify actual live/saved pose before applying; keep camera local offsets and control parameters.'
    pc=layout['computerCorner']
    for key in ('deskPositionUnity','chairPositionUnity','viewingPointUnity'):pc[key]=point(pc[key])
    pc['wall']='Canonical +depth wall, same historical Adult desk outer corner'
    ac=pc['adultCornerAlignment'];ac['previousBackOuterCornerUnity']=ac['backOuterCornerUnity'];ac['backOuterCornerUnity']=point(ac['backOuterCornerUnity']);ac['frontUnity']='-Z'
    ac['coordinateNote']='Historical Adult source corner was transformed by the same D. Current Adult L-desk additions do not automatically resize this Elder desk.'
    for key in ('rearLegAndFeetOffsetWorldUnity','towerOffsetWorldUnity'):
        if key in ac:
            q=ac[key];v=DU.to_3x3()@Vector((q['x'],q['y'],q['z']));ac[key]=dict(zip(('x','y','z'),map(float,v)))
    layout['supportSurfaces']=[]
    for sid,objects in [('template_desk',[s.objects['WritingDesk_Top']]),('clue_cabinet',[s.objects['Elder_ClueCabinet'],*s.objects['Elder_ClueCabinet'].children_recursive])]:
        b=bounds(objects);lo=b['minimumUnity'];hi=b['maximumUnity'];layout['supportSurfaces'].append({'id':sid,'sourceName':objects[0].name,'topY':hi['y'],'xMin':lo['x'],'xMax':hi['x'],'zMin':lo['z'],'zMax':hi['z']})
    scratch=Scratch(s)
    try:
        asset=scratch.empty('AssetRoot');copies={root:asset}
        for o in sorted(included-{root},key=lambda o:(E['source_depth'](o),o.name)):
            p=o.parent
            while p is not None and p not in copies:p=p.parent
            local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
            c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c
            layout['objects'].append({'sourceName':o.name,'exportName':c.name,'exportPath':E['relative_path'](c,asset),'type':o.type,'collider':o.get('unity_collider','none'),'defaultVisible':True,'boundsUnity':cached[o],**transform(o.matrix_world)})
        scratch.export(OUT/'Models/ElderRoom_Static.fbx',False)
    finally:scratch.close()
    # Exact old local functional meshes are intentionally copied, not transformed/re-generated.
    copy_files=['BookAnnotations_Mesh.json','InheritedBat_WalkingSupport_Mesh.json','Models/BookAnnotations.fbx','Models/InheritedBat_WalkingSupport.fbx','Furniture_Animations.json']
    copied={}
    for rel in copy_files:
        shutil.copy2(OLD/'UnityExport'/rel,OUT/rel)
        a=hashlib.sha256((OLD/'UnityExport'/rel).read_bytes()).hexdigest();b=hashlib.sha256((OUT/rel).read_bytes()).hexdigest();assert a==b;copied[rel]=b
    for r,src in zip(layout['functionalVisuals'],functional):
        assert r['sourceObject']==src.name;r['previousWorldBoundsUnity']=r['worldBoundsUnity'];r['worldBoundsUnity']=bounds([src,*src.children_recursive])
        r['localAssetUnchanged']=True;r['integration']+=' Canonical migration belongs on the existing functional root, never on this normalized mesh.'
    mats={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
    materials={'materials':[H['material_record'](m) for m in sorted(mats,key=lambda m:m.name)]}
    for image in bpy.data.images:
        if image.packed_file:
            ext=Path(image.filepath).suffix or '.png';target=OUT/'Textures'/(bpy.path.clean_name(image.name).removesuffix(ext)+ext)
            target.write_bytes(bytes(image.packed_file.data))
            for record in materials['materials']:
                for im in record.get('images',[]):
                    if im['name']==image.name:im['packageRelativePath']='Textures/'+target.name
    align=json.loads((BASE/'QA/Source_Alignment.json').read_text(encoding='utf-8'))
    migration={k:v for k,v in align.items() if k not in ('originalObjects','sourceActions','previousFilesSHA256')}
    migration['functionalAssetsIdenticalSHA256']=copied
    migration['targetMirror']=mi;migration['targetPlayerProposal']=ps
    layout['revisionChanges']={'previousRevision':5,'previousReport':str(OLD/'HANDOFF.txt'),'coordinateMigration':'Coordinate_Migration.json','preservedAllExistingMeshMaterials':True,'newDecoration':'Elder_KnitThrow_Root'}
    for name,data in [('Room_Layout.json',layout),('Materials.json',materials),('Coordinate_Migration.json',migration)]:
        (OUT/name).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    for o,state in visibility.items():o.hide_set(state)
    assert all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in align['previousFilesSHA256'].items())
    print(json.dumps({'nodes':len(layout['objects']),'meshes':sum(r['type']=='MESH' for r in layout['objects']),'materials':len(mats),'functionalAssetsIdentical':len(copied),'output':str(OUT)}))

if __name__=='__main__':main()
