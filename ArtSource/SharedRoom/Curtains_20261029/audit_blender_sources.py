"""Offline read-only audit of the five current room sources. Never saves blends."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'Curtains_20261029'
SOURCES={
 'Childhood':BASE/'Childhood/MirrorOfLife_ChildhoodRoom.blend',
 'Student':BASE/'Student/MirrorOfLife_StudentRoom.blend',
 'Adult':BASE/'Adult/OfficeFollowup_20261028/MirrorOfLife_Adult_OfficeFollowup.blend',
 'Elder':BASE/'Elder/Refinement_20261028/MirrorOfLife_ElderRoom_Refined.blend',
 'Template':BASE/'Templates/MirrorOfLife_RoomTemplate.blend',
}
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
before={k:sha(p) for k,p in SOURCES.items()}
results={}
for room,source in SOURCES.items():
    bpy.ops.wm.open_mainfile(filepath=str(source))
    scene=bpy.context.scene;scene.frame_set(1);bpy.context.view_layer.update()
    dg=bpy.context.evaluated_depsgraph_get()
    def bounds(o):
        if o.type!='MESH':return None
        e=o.evaluated_get(dg);me=e.to_mesh();pts=[e.matrix_world@v.co for v in me.vertices];e.to_mesh_clear()
        return {'min':[min(v[i] for v in pts) for i in range(3)],'max':[max(v[i] for v in pts) for i in range(3)]} if pts else None
    def layers(l,path=''):
        r=[{'name':path+'/'+l.name,'exclude':l.exclude,'hideViewport':l.hide_viewport,
            'collectionHideRender':l.collection.hide_render,'collectionHideViewport':l.collection.hide_viewport}]
        for c in l.children:r.extend(layers(c,path+'/'+l.name))
        return r
    rows=[]
    for o in scene.objects:
        if 'curtain' not in o.name.lower() and not (o.type=='MESH' and o.name.startswith(('Window_','Window.','Elder_Reuse_Window'))):continue
        rows.append({'name':o.name,'type':o.type,'parent':o.parent.name if o.parent else None,
                     'world':[list(r) for r in o.matrix_world],'boundsBlender':bounds(o),
                     'hideRender':o.hide_render,'hideViewport':o.hide_viewport,'hideSet':o.hide_get(),
                     'visibleGet':o.visible_get(),'collections':[c.name for c in o.users_collection],
                     'materials':[m.name if m else None for m in o.data.materials] if o.type=='MESH' else [],
                     'props':{k:str(v) for k,v in o.items()},
                     'vertices':len(o.data.vertices) if o.type=='MESH' else None})
    results[room]={'source':str(source),'sourceSHA256':before[room],'scene':scene.name,
                   'sceneObjectCount':len(scene.objects),'sceneProps':{k:str(v)[:300] for k,v in scene.items()},
                   'curtainRows':[r for r in rows if 'curtain' in r['name'].lower()],
                   'windowRows':[r for r in rows if 'curtain' not in r['name'].lower()],
                   'layerCollections':layers(bpy.context.view_layer.layer_collection)}
    print(room,'curtain objects',len(results[room]['curtainRows']),'window meshes',len(results[room]['windowRows']))
results['allSourceFilesUnchanged']=before=={k:sha(p) for k,p in SOURCES.items()}
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'Source_Audit.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
assert results['allSourceFilesUnchanged']
print('CURTAIN_SOURCE_AUDIT_DONE')
