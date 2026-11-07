"""Read frozen v9, apply new decorative layer in memory, audit and render.
Never saves a .blend or writes Unity/Assets/export files.
"""
import bpy, hashlib, json, math, runpy
from pathlib import Path
from mathutils import Vector,Matrix

P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
W=P/'Working';s=bpy.context.scene
assert Path(bpy.data.filepath).resolve()==(P/'MirrorOfLife_Adult_OfficeRevision.blend').resolve()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
watched=[P/'MirrorOfLife_Adult_OfficeRevision.blend',*sorted((P/'UnityExport').rglob('*'))]
watched={str(p):sha(p) for p in watched if p.is_file()}
s.frame_set(1);bpy.context.view_layer.update()

def sig(o):
    d={'world':[list(r) for r in o.matrix_world], 'parent':o.parent.name if o.parent else None,
       'type':o.type,'props':{k:str(v) for k,v in o.items()},
       'hide':(o.hide_render,o.hide_viewport),'dataName':o.data.name if o.data else None,
       'mods':[(m.name,m.type) for m in o.modifiers],
       'action':o.animation_data.action.name if o.animation_data and o.animation_data.action else None}
    if o.type=='MESH':
        me=o.data
        d.update(vertices=[list(v.co) for v in me.vertices],
                 polygons=[(list(p.vertices),p.material_index,p.use_smooth) for p in me.polygons],
                 slots=[m.name if m else None for m in me.materials],
                 uv={uv.name:[list(x.uv) for x in uv.data] for uv in me.uv_layers})
    return hashlib.sha256(json.dumps(d,sort_keys=True).encode()).hexdigest()

def bb(objs):
    dg=bpy.context.evaluated_depsgraph_get();pts=[]
    for o in objs:
        if o.type!='MESH':continue
        e=o.evaluated_get(dg);me=e.to_mesh();pts.extend(e.matrix_world@v.co for v in me.vertices);e.to_mesh_clear()
    return {'min':[min(v[i] for v in pts) for i in range(3)],'max':[max(v[i] for v in pts) for i in range(3)]} if pts else None

def overlap(a,b,tol=.00008):
    return all(min(a['max'][i],b['max'][i])-max(a['min'][i],b['min'][i])>tol for i in range(3))

original={o.name:sig(o) for o in s.objects}
original_bounds={o.name:bb([o]) for o in s.objects if o.type=='MESH' and not o.hide_render}
material_ids={m.name:m.as_pointer() for m in bpy.data.materials}
ns=runpy.run_path(str(W/'07_more_papers.py'));report=ns['apply'](s)
checks=[]
def check(n,ok,detail=None):checks.append({'name':n,'passed':bool(ok),'detail':detail})
new=[s.objects[n] for n in report['addedObjects']]
check('All original object geometry / UV / slots / poses / properties intact',
      all(n in s.objects and sig(s.objects[n])==v for n,v in original.items()),
      [n for n,v in original.items() if n not in s.objects or sig(s.objects[n])!=v])
check('Existing material datablocks reused; no new materials',material_ids=={m.name:m.as_pointer() for m in bpy.data.materials})
check('Only ADULT_OvertimePaper names added',all(o.name.startswith(ns['PREFIX']) for o in new))
check('Only five batched meshes',sum(o.type=='MESH' for o in new)==5)
check('Three floor and two desktop groups',report['floorGroups']==3 and report['desktopGroups']==2)
check('No interaction colliders or animation',all(o.get('unity_collider')=='none' and not o.animation_data and not o.rigid_body for o in new))
check('No copied task identity',all(not any(k in o for k in ('itemId','item_id','adult_pickup','adult_motion','pair_id')) for o in new))
triangles=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in new if o.type=='MESH')
check('Low polygon dressing under 14000 triangles',triangles<14000,triangles)
groupbounds={r['name']:r['boundsBlender'] for r in report['groups']}
for g in report['groups']:
    b=g['boundsBlender'];kind=g['kind']
    expected=.015 if kind=='floor' else 1.035 if 'Computer' in g['name'] else .895
    check(g['name']+' seated on support',abs(b['min'][2]-expected)<2e-6,b['min'][2])
    check(g['name']+' stays inside room',b['min'][0]>-4.90875 and b['max'][0]<4.90875 and b['min'][1]>-6.11625 and b['max'][1]<6.11625,b)
    hits=[name for name,ob in original_bounds.items() if overlap(b,ob)]
    check(g['name']+' clears original geometry',not hits,hits)
    if kind=='desktop':
        support=bb([s.objects['Adult_WorkDesk_Top' if 'Computer' in g['name'] else 'Adult_OfficeRev9_FileDesk_ReturnTop']])
        check(g['name']+' full footprint supported',all(b['min'][i]>=support['min'][i]-.00001 and b['max'][i]<=support['max'][i]+.00001 for i in range(2)),support)
reserved={
    'new bin':{'min':[-4.78,-3.20,.015],'max':[-4.29,-2.70,.80]},
    'new mouse + reach clearance':{'min':[2.97,4.745,1.025],'max':[3.35,5.235,1.30]},
    'mirror approach':{'min':[2.65,-4.5,.015],'max':[4.91,2.85,2.1]},
    'wardrobe door swing':{'min':[.70,-5.30,.015],'max':[4.55,-3.95,2.8]},
    'front door lane':{'min':[-1.3,-6.12,.015],'max':[1.3,-3.50,2.0]},
    'central walking lane':{'min':[-1.20,-3.50,.015],'max':[1.20,4.20,2.0]},
    'computer chair working area':{'min':[1.80,2.70,.015],'max':[3.45,4.30,1.80]},
    'white desk chair working area':{'min':[-3.75,-5.0,.015],'max':[-2.20,-3.60,1.80]},
}
for n,b in reserved.items():
    hits=[g for g,gb in groupbounds.items() if overlap(b,gb)]
    check('Reserved '+n+' clear',not hits,hits)
count=len(s.objects);repeat=ns['apply'](s)
check('Second apply is idempotent',len(s.objects)==count and repeat==report)
check('Frozen v9 source and package byte unchanged',watched=={p:sha(Path(p)) for p in watched})
qa={'status':'PASS' if all(c['passed'] for c in checks) else 'FAIL','passed':sum(c['passed'] for c in checks),
    'total':len(checks),'checks':checks,'triangles':triangles,'source':bpy.data.filepath,
    'sourceSHA256':watched[str(P/'MirrorOfLife_Adult_OfficeRevision.blend')],
    'scope':'Offline apply to in-memory frozen v9. No .blend save, exports or Unity changes.'}
(W/'Overtime_Papers_QA.json').write_text(json.dumps(qa,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'status':qa['status'],'passed':qa['passed'],'total':qa['total'],'failed':[c for c in checks if not c['passed']]},ensure_ascii=False))
assert qa['status']=='PASS'
# Rendering changes exist only in this process after the preservation audit.
s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.use_denoising=True
s.render.resolution_x=1100;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG'
c=s.objects['Preview_WorkDesk'];s.camera=c
for name,eye,target,lens in [
    ('Papers_WorkDesk',(-.40,3.60,2.10),(1.40,5.25,.58),28),
    ('Papers_FileDesk',(-1.15,-2.12,2.12),(-3.52,-4.25,.46),27),
    ('Papers_DesktopDetail',(3.20,3.88,1.82),(3.84,4.55,1.08),40),
    ('Papers_FileCorner',(-2.80,-2.4,1.12),(-4.45,-2.13,.11),38)]:
    c.matrix_world=Matrix.Translation(eye)@(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_matrix().to_4x4();c.data.lens=lens
    s.render.filepath=str(W/(name+'.png'));bpy.ops.render.render(write_still=True)
print('PAPERS_QA_AND_PREVIEW_DONE')
