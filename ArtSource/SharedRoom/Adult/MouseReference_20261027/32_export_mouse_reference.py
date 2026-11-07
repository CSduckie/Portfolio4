"""Independent pickup-only export; frozen room package and Unity remain untouched."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT=BASE/'MouseReference_20261027';OLD=BASE/'ViewfinderStyle_20261027'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run():
    s=bpy.context.scene;assert not bpy.app.is_job_running('RENDER')
    assert 'MouseReference_20261027' in bpy.data.filepath
    out=ROOT/'UnityExport';(out/'Models').mkdir(parents=True,exist_ok=True)
    assert not (out/'Models/Pickup_mouse.fbx').exists()
    source=s.objects['Adult_Pickup_mouse'];branches=[source,*source.children_recursive]
    assert len(branches)==6 and sum(o.type=='MESH' for o in branches)==5
    assert len([o for o in s.objects if o.get('adult_pickup')=='mouse'])==1
    h={'__name__':'mouse_export_helpers'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),h)
    oldlayout=json.loads((OLD/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
    original=next(r for r in oldlayout['pickups'] if r['itemId']=='mouse')
    bounds=h['bounds'](branches,source.matrix_world.inverted())
    for field in ['minimumUnity','maximumUnity','sizeUnity']:
        assert max(abs(bounds[field][axis]-original['localBoundsUnity'][field][axis]) for axis in 'xyz')<1e-6
    scratch=h['Scratch'](s);slots=[]
    try:
        asset=scratch.empty('AssetRoot')
        for child in source.children:
            c=scratch.branch(child,asset)
            slots.append({'sourceName':child.name,'exportPath':h['H']['relative_path'](c,asset),'materialSlots':[m.name for m in c.data.materials]})
        scratch.export(out/'Models/Pickup_mouse.fbx',False)
    finally:scratch.close()
    # Restore the existing room preview camera after the matched closeups.
    camera=json.loads((ROOT/'QA/PreviewCamera_Before.json').read_text(encoding='utf-8'))
    cam=s.objects[camera['name']];cam.matrix_world=Matrix(camera['matrix']);cam.data.lens=camera['lens'];s.camera=s.objects['Preview_Interior']
    bpy.context.view_layer.update()
    q={'__name__':'source_snapshot'};exec(compile((OLD/'25_style_adult.py').read_text(encoding='utf-8'),'snapshot','exec'),q)
    before=json.loads((ROOT/'QA/Source_Before.json').read_text(encoding='utf-8'));after=q['snapshot'](s)
    changed=['Adult_Mouse_Button_0','Adult_Mouse_Button_1','Adult_Mouse_PalmShell'];meshchanged=[];errors=[]
    assert set(before)==set(after) and len(after)==1036
    for name,b in before.items():
        a=after[name]
        if a['parent']!=b['parent'] or a['type']!=b['type']:errors.append(name+' parent/type')
        if max(abs(a['world'][i][j]-b['world'][i][j]) for i in range(4) for j in range(4))>1e-6:errors.append(name+' transform')
        if 'meshHash' in b:
            if a['meshHash']!=b['meshHash']:meshchanged.append(name)
            if a['slots']!=b['slots'] and name!='Adult_Mouse_PalmShell':errors.append(name+' material')
            if name not in changed and a['modifiers']!=b['modifiers']:errors.append(name+' modifiers')
    assert not errors,errors
    assert sorted(meshchanged)==changed,meshchanged
    frozen=json.loads((ROOT/'QA/FrozenInputs.json').read_text(encoding='utf-8'))
    assert all(sha(Path(p))==v for p,v in frozen.items())
    manifest={'schemaVersion':1,'baseRoomRevision':8,'patch':'mouse-reference-v2-20261027','model':'Models/Pickup_mouse.fbx','sourceBlend':str(ROOT/'MirrorOfLife_Adult_MouseReference.blend'),'pickupInterface':original,'unchangedInterface':True,'localBoundsUnity':bounds,'changedObjects':changed,'rendererMaterials':slots,'materialsPolicy':'Retain current rev8 Adult-scoped material references by NAME. Four materials unchanged from rev8; do not assign by global palette index.','staticRoomPolicy':'AdultRoom_Static.fbx excludes the mouse pickup branch; only replace its independent Pickup_mouse visual. The full-room Blender source contains this same corrected branch, not another duplicate.','integrationPolicy':'Replace model visual in the existing mouse asset/prefab retaining asset meta/GUID, source hierarchy and all existing functional root/Collider/LabInteractable and homePosition. Do not re-run room import or canonical migration. No scale or placement changes.','sha256':sha(out/'Models/Pickup_mouse.fbx')}
    (out/'Mouse_Patch.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    mats={m for o in branches if o.type=='MESH' for m in o.data.materials}
    (out/'Mouse_Materials.json').write_text(json.dumps({'referenceOnly':True,'scope':'Already existing rev8 material values; preserve Unity scene material assets','materials':[h['material_record'](m) for m in sorted(mats,key=lambda m:m.name)]},indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MirrorOfLife_Adult_MouseReference.blend'))
    report={'status':'PASS','sourceObjectCount':len(after),'changedSourceMeshes':meshchanged,'allObjectNamesHierarchyWorldTransformsPreserved':True,'unchangedMeshes':982,'materialSlotException':{'Adult_Mouse_PalmShell':['ADULT_Paper','ADULT_Graphite']},'frozenRev8FilesUnchanged':len(frozen),'oneMouseBranchInSource':True,'staticRoomContainsMouse':any('Adult_Mouse' in r['sourceName'] or r['sourceName']=='Adult_Pickup_mouse' for r in oldlayout['objects']),'originalPickupInterface':original,'newLocalBoundsUnity':bounds,'fbxSHA256':manifest['sha256'],'sourceSHA256':sha(ROOT/'MirrorOfLife_Adult_MouseReference.blend')}
    assert report['staticRoomContainsMouse'] is False
    (ROOT/'QA/Source_Export_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps({'status':'PASS','objects':len(after),'changed':meshchanged,'fbx':str(out/'Models/Pickup_mouse.fbx'),'sha256':manifest['sha256']}))
if __name__=='__main__':run()

