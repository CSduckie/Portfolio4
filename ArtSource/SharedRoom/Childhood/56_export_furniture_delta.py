"""Export the static room and study desk only; keep animation FBXs/controllers."""
import bpy,json
from pathlib import Path
from mathutils import Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')

def run():
    h={'__name__':'furniture_export_helpers'}
    exec(compile((BASE/'39_additions_export.py').read_text(encoding='utf-8'),'furniture_export_helpers','exec'),h)
    h['H']['HELPERS']['enum_check']()
    s=bpy.context.scene;oldnames=set(o.name for o in s.objects);oldactions=set(a.name for a in bpy.data.actions)
    independent_path=BASE/'UnityIndependent/Independent_Animations.json'
    independent=json.loads(independent_path.read_text(encoding='utf-8'))
    helpers=h['H']['HELPERS']
    for group in independent['groups']:
        if group['id'] not in ('BedsideTable','GameStorage'):continue
        spec=next(t for t in helpers['GROUPS'] if t[0]==group['id'])
        current=helpers['source_bounds'](*spec,group.get('attachments',[]))
        for key in ('expectedBoundsCenterUnity','expectedBoundsSizeUnity'):
            assert max(abs(current[key][axis]-group[key][axis]) for axis in 'xyz')<.00002,(group['id'],key)
        group['sourceWorldMatrixBlender']=[list(r) for r in s.objects[group['sourceRoot']].matrix_world]
    independent_path.write_text(json.dumps(independent,ensure_ascii=False,indent=2),encoding='utf-8')
    h['H']['run']()
    path=BASE/'UnityAdditions/Additions_Manifest.json';manifest=json.loads(path.read_text(encoding='utf-8'))
    row=next(m for m in manifest['models'] if m['id']=='StudyDesk')
    roots=[s.objects[n] for n in row['sourceRoots']];objects=h['trees'](roots)
    layer=bpy.context.window.view_layer;scratch=None
    try:
        expected=h['local_bounds'](objects,Matrix.Identity(4))
        scratch=h['Scratch'](s);frame=scratch.empty('AssetRoot');copies={}
        for obj in sorted(objects,key=lambda o:(h['depth'](o),o.name)):
            parent=copies.get(obj.parent,frame)
            copies[obj]=scratch.clone(obj,parent,obj.matrix_local.copy() if obj.parent in copies else obj.matrix_world.copy())
        mappings={o.name:c.name for o,c in copies.items()}
        paths={o.name:h['H']['relative_path'](c,frame) for o,c in copies.items()}
        assert mappings==row['sourceExportMappings'] and paths==row['sourceExportPaths'],'Stable FBX node names changed'
        scratch.export(BASE/'UnityAdditions/Models/StudyDesk.fbx',False)
        row['expectedBounds']=expected
    finally:
        if scratch:scratch.close()
        bpy.context.window.scene=s;bpy.context.window.view_layer=layer;bpy.context.view_layer.update()
    path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    assert oldnames==set(o.name for o in s.objects) and oldactions==set(a.name for a in bpy.data.actions)
    return {'success':True,'models':['UnityFullRoom/Models/ChildhoodRoom_Static.fbx','UnityAdditions/Models/StudyDesk.fbx'],'manifests':['UnityFullRoom/Room_Layout.json','UnityIndependent/Independent_Animations.json','UnityAdditions/Additions_Manifest.json'],'independentGeometryUnchanged':['BedsideTable','GameStorage'],'sourceObjects':len(oldnames),'sourceActions':len(oldactions)}
