"""Incremental v10 placement only: mouse right of keyboard; full bin at west wall.

apply(scene) never saves, exports, edits Assets, changes meshes or animations, or
touches any frozen UnityExport file. All descendant local transforms are preserved.
"""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector,Matrix

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
MARK='adult_mouse_bin_followup_20261028'

def bounds(objects):
    ps=[];dg=bpy.context.evaluated_depsgraph_get()
    for o in objects:
        if o.type!='MESH':continue
        e=o.evaluated_get(dg);m=e.to_mesh();ps.extend(e.matrix_world@v.co for v in m.vertices);e.to_mesh_clear()
    return {'min':[min(v[i] for v in ps) for i in range(3)],'max':[max(v[i] for v in ps) for i in range(3)]} if ps else None

def matrix(o):return [list(r) for r in o.matrix_world]
def delta(a,b):return max(abs(a[i][j]-b[i][j]) for i in range(4) for j in range(4))
def unity(v):return {'x':float(v[0]),'y':float(v[2]),'z':float(v[1])}
def fingerprint(o):
    data={'parent':o.parent.name if o.parent else None,'basis':[list(r) for r in o.matrix_basis]}
    if o.type=='MESH':
        data['verts']=[list(v.co) for v in o.data.vertices]
        data['faces']=[list(p.vertices) for p in o.data.polygons]
        data['slots']=[m.name if m else None for m in o.data.materials]
        data['materialIndices']=[p.material_index for p in o.data.polygons]
    return hashlib.sha256(json.dumps(data,sort_keys=True,separators=(',',':')).encode()).hexdigest()

def apply(scene):
    if scene.get(MARK):return json.loads(scene[MARK])
    assert scene.name=='MOL_AdultOffice'
    assert scene.objects.get('Adult_OfficeRev9_DeskAdditions'),'Apply after the current v9 office revision.'
    scene.frame_set(1);bpy.context.view_layer.update()
    mouse=scene.objects['Adult_Pickup_mouse'];basket=scene.objects['Adult_WasteBasket']
    protected={o.name:fingerprint(o) for root in (mouse,basket) for o in root.children_recursive}
    source_count=len(scene.objects)
    paper=[o for o in basket.children_recursive if o.name.startswith('Adult_WastePaper_')]
    receipts=[o for o in basket.children_recursive if o.name.startswith('Adult_WasteReceipt_')]
    assert len(paper)==54 and len(receipts)==2,(len(paper),len(receipts))
    before={'mouse':{'world':matrix(mouse),'bounds':bounds([mouse,*mouse.children_recursive])},'basket':{'world':matrix(basket),'bounds':bounds([basket,*basket.children_recursive])}}
    old_positions=json.loads(scene['adult_functional_positions'])
    old_mouse=mouse.matrix_world.translation.copy();old_basket=basket.matrix_world.translation.copy()
    # Seated computer user faces +Blender Y. The keyboard's +X is their right.
    # This fits fully within the existing desk pad and leaves tea and pickup files clear.
    pad_top=bounds([scene.objects['Adult_VF_WorkDeskPad']])['max'][2]
    mouse_bottom=before['mouse']['bounds']['min'][2]
    mouse_target=Vector((3.16,4.99,old_mouse.z+(pad_top-mouse_bottom)))
    mw=mouse.matrix_world.copy();mw.translation=mouse_target;mouse.matrix_world=mw
    # Floor plinth is wider than the upper wall: give the lower bin a 1.7 cm gap.
    # Placing the centre at -4.60 would intersect the original skirting.
    basket_target=Vector((-4.535,-2.95,old_basket.z))
    bw=basket.matrix_world.copy();bw.translation=basket_target;basket.matrix_world=bw
    bpy.context.view_layer.update()
    for name,old in protected.items():assert fingerprint(scene.objects[name])==old,'Local descendant changed: '+name
    assert len(scene.objects)==source_count
    assert delta(before['mouse']['world'],matrix(mouse))>0
    for root,key in [(mouse,'mouse'),(basket,'basket')]:
        for i in range(3):
            for j in range(3):assert abs(root.matrix_world[i][j]-before[key]['world'][i][j])<1e-6
    positions={k:dict(v) for k,v in old_positions.items()};positions['mouse']=unity(mouse_target)
    scene['adult_functional_positions']=json.dumps(positions)
    after={'mouse':{'world':matrix(mouse),'bounds':bounds([mouse,*mouse.children_recursive])},'basket':{'world':matrix(basket),'bounds':bounds([basket,*basket.children_recursive])}}
    report={'status':'APPLIED','request':'鼠标放键盘右边，垃圾篓靠墙且装满','before':before,'after':after,
        'changedRoots':['Adult_Pickup_mouse','Adult_WasteBasket'],
        'mouseTargetUnity':unity(mouse_target),'basketTargetUnity':unity(basket_target),
        'mouseDeltaUnity':unity(mouse_target-old_mouse),'basketDeltaUnity':unity(basket_target-old_basket),
        'mouseSupport':'Existing desk pad; bottom lifted by its 3 mm thickness to eliminate pad penetration.',
        'rightOfKeyboard':'Seated user faces Blender +Y / Unity +Z; their right is +X.',
        'binPlacement':'West wall, immediately north of the writing desk; bottom clears original skirting.',
        'paperPieces':len(paper),'receipts':len(receipts),'descendantLocalHashesUnchanged':protected,
        'sourceObjectCountUnchanged':source_count,'functionalPositionsBefore':old_positions,'functionalPositionsAfter':positions,
        'unityIntegration':'Move only existing MousePickup root and homePosition to mouseTargetUnity. Keep root rotation/scale, collider/visual identity and all child local TRS. Bin static subtree follows new exported local transforms. Do not reapply v9 height deltas.'}
    scene[MARK]=json.dumps(report,ensure_ascii=False)
    (BASE/'Working').mkdir(exist_ok=True)
    (BASE/'Working/Mouse_Bin_Followup_Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:report[k] for k in ['status','mouseTargetUnity','basketTargetUnity','paperPieces','receipts']},ensure_ascii=False))
    return report
