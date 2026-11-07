"""Revision 6: canonical room coordinates and one softly draped knitted throw.

Run ONLY on the unchanged revision-5 source in an independent background Blender.
Saves a new source file; never writes the original source, template or Unity Assets.
"""
import bpy, json, math, hashlib, importlib.util
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028')
OLD = BASE.parent
SOURCE = OLD/'MirrorOfLife_ElderRoom.blend'
DEST = BASE/'MirrorOfLife_ElderRoom_Refined.blend'
D = Matrix(((0,1,0,-3.73675),(-1,0,0,-.45),(0,0,1,.015),(0,0,0,1)))
DU = Matrix(((0,0,1,-3.73675),(0,1,0,.015),(-1,0,0,-.45),(0,0,0,1)))

def load_helpers():
    ns={'__name__':'elder_refinement_helpers'}
    p=OLD.parent/'Adult/10_template_rebase.py'
    exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),ns)
    return ns

def action_snapshot():
    ns={'__name__':'curve_helpers'}
    p=OLD.parent/'Childhood/32_export_independent_unity.py'
    exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),ns)
    return [{'name':a.name,'curves':[{'path':f.data_path,'axis':f.array_index,
        'keys':[[float(k.co.x),float(k.co.y),str(k.interpolation)] for k in f.keyframe_points]}
        for f in ns['action_curves'](a)]} for a in bpy.data.actions]

def transformed(p):
    v=DU@Vector((p['x'],p['y'],p['z']))
    return dict(zip(('x','y','z'),map(float,v)))

def make_throw(s):
    """New meshes use the existing rocking-chair LOCAL frame, so migrate once."""
    chair=s.objects['Elder_RockingChair_Root']
    root=bpy.data.objects.new('Elder_KnitThrow_Root',None)
    s.collection.objects.link(root);root.parent=chair;root.matrix_basis=Matrix.Identity(4)
    root['purpose']='quiet low-saturation knitted throw; static decoration'
    root['unity_collider']='none'
    mats=[]
    for name,hx,base in [('Main','#788578','ELDER_SageLight'),('Rib','#929D8E','ELDER_SageLight'),
                         ('Binding','#637361','ELDER_Sage'),('Stripe','#C4C3AE','ELDER_PaperEdge')]:
        m=bpy.data.materials[base].copy();m.name='ELDER20261028_Knit_'+name
        vals=[int(hx[i:i+2],16)/255 for i in (1,3,5)]
        vals=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in vals]
        m.diffuse_color=(*vals,1)
        p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        p.inputs['Base Color'].default_value=(*vals,1);p.inputs['Roughness'].default_value=.96
        m['style']='Independent Elder-only muted knit material; inherited materials untouched.'
        mats.append(m)
    profile=[(.18,.525),(.26,.526),(.30,.565),(.33,.675),(.35,.747),(.40,.750),
             (.45,.750),(.49,.747),(.515,.731),(.535,.690),(.55,.585),(.55,.435),(.545,.305)]
    # Surface normal is computed from the profile; all ribs share the same cloth shape.
    def point(i,t,lift=0):
        x,z=profile[i]; y=-.16+.38*t
        a=profile[max(0,i-1)];b=profile[min(len(profile)-1,i+1)]
        dx,dz=b[0]-a[0],b[1]-a[1];normal=Vector((-dz,0,dx)).normalized()
        wave=.0025*math.sin(t*math.pi*8+i*.2)+.0015*math.sin(t*math.pi*3)
        return Vector((x,y,z))+normal*(wave+lift)
    def create(name,verts,faces,material_ids=None):
        me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(verts,[],faces);me.update()
        ob=bpy.data.objects.new(name,me);s.collection.objects.link(ob);ob.parent=root
        for mat in mats:me.materials.append(mat)
        if material_ids:
            for p,idx in zip(me.polygons,material_ids):p.material_index=idx
        ob['unity_collider']='none';ob['elder_refinement']='20261028_knit_throw'
        return ob
    rows=21;v=[tuple(point(i,j/(rows-1))) for i in range(len(profile)) for j in range(rows)]
    f=[];mi=[]
    for i in range(len(profile)-1):
        for j in range(rows-1):
            # x/profile then +Y winds upward on the seat and outward at the hanging edge.
            f.append((i*rows+j,(i+1)*rows+j,(i+1)*rows+j+1,i*rows+j+1))
            mi.append(3 if j in (1,2,17,18) else 0)
    ob=create('Elder_KnitThrow_Cloth',v,f,mi)
    mod=ob.modifiers.new('Woven cloth thickness','SOLIDIFY');mod.thickness=.003;mod.offset=-1
    # Seventeen narrow raised ribs plus two bound selvages: a low-poly weave, no bitmap dependency.
    rv=[];rf=[];rm=[]
    for j in range(19):
        t=.018+j*.964/18;w=.006 if j in (0,18) else .003
        start=len(rv)
        for i in range(len(profile)):
            rv += [tuple(point(i,t-w,.0017)),tuple(point(i,t+w,.0017))]
        for i in range(len(profile)-1):
            rf.append((start+2*i,start+2*i+2,start+2*i+3,start+2*i+1))
            rm.append(2 if j in (0,18) else 1)
    create('Elder_KnitThrow_Ribs',rv,rf,rm)
    # Short tassels hang from the free end, well above the floor and inside the chair footprint.
    tv=[];tf=[]
    for j in range(13):
        t=.05+j*.9/12;p=point(len(profile)-1,t,.0008);q=p+Vector((.003*math.sin(j),.002*math.cos(j),-.035-(j%3)*.004))
        axis=(q-p).normalized();u=axis.cross(Vector((1,0,0))).normalized()*.0025;w=axis.cross(u)
        start=len(tv)
        for c in (p,q):
            for k in range(6):tv.append(tuple(c+u*math.cos(k*math.tau/6)+w*math.sin(k*math.tau/6)))
        tf += [(start+k,start+(k+1)%6,start+(k+1)%6+6,start+k+6) for k in range(6)]
        tf += [tuple(start+k for k in reversed(range(6))),tuple(start+6+k for k in range(6))]
    create('Elder_KnitThrow_Tassels',tv,tf,[2]*len(tf))
    return root

def main():
    assert Path(bpy.data.filepath).resolve()==SOURCE.resolve(),'Open revision5 source, not a refined file.'
    assert not DEST.exists(),'New source already exists; do not overwrite without review.'
    s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==5
    bpy.context.window.view_layer=s.view_layers['Complete_Room']
    assert 'Elder_CanonicalCoordinateRoot' not in s.objects
    (BASE/'QA').mkdir(parents=True,exist_ok=True);(BASE/'Previews').mkdir(exist_ok=True)
    H=load_helpers();fp=H['fingerprint'];objects=list(s.objects)
    frozen=[SOURCE,OLD.parent/'Templates/MirrorOfLife_RoomTemplate.blend']+[p for p in (OLD/'UnityExport').rglob('*') if p.is_file()]
    hashes={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in frozen}
    visibility={o.name:o.hide_get() for o in objects}
    for o in objects:o.hide_set(False);o.update_tag(refresh={'OBJECT'})
    s.frame_set(2);s.frame_set(1);bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get();deps.update()
    # The saved presentation layer leaves 26 excluded-object world caches at identity.
    # Their authoritative parent inverse/local basis still encodes the complete room.
    assert not any(o.constraints for o in objects),'Review constraints before using a pure hierarchy migration.'
    def hierarchy_world(o):
        return hierarchy_world(o.parent)@o.matrix_parent_inverse@o.matrix_basis if o.parent else o.matrix_basis.copy()
    before={o.name:{'matrix':[list(r) for r in hierarchy_world(o)],'basis':[list(r) for r in o.matrix_basis],
        'parent':o.parent.name if o.parent else None,'fingerprint':fp(o),'type':o.type} for o in objects}
    actions_before=action_snapshot()
    animated=[o for o in objects if o.animation_data and (o.animation_data.action or o.animation_data.nla_tracks)]
    sampled={}
    for fr in [1,8,16,33,48,60]:
        s.frame_set(fr);bpy.context.view_layer.update();sampled[fr]={o.name:o.matrix_world.copy() for o in animated}
    s.frame_set(1);bpy.context.view_layer.update()
    root=s.objects['MOL_ElderRoom_Root'];assert all(abs(root.matrix_world[i][j]-(i==j))<1e-6 for i in range(4) for j in range(4))
    coord=bpy.data.objects.new('Elder_CanonicalCoordinateRoot',None);s.collection.objects.link(coord);coord.parent=root
    tops=[o for o in objects if o!=root and (o.parent==root or o.parent is None)]
    for o in tops:
        world=o.matrix_world.copy();o.parent=coord;o.matrix_world=world
    coord.matrix_world=D;bpy.context.view_layer.update()
    errors=[]
    for o in objects:
        assert fp(o)==before[o.name]['fingerprint'],o.name+' geometry/material change'
        if o==root:continue
        target=D@Matrix(before[o.name]['matrix'])
        err=max(abs(o.matrix_world[i][j]-target[i][j]) for i in range(4) for j in range(4))
        if err>4e-5:errors.append((o.name,err))
    if errors:
        print('DIAGNOSTIC',json.dumps({'before':before[errors[0][0]],'after':[list(r) for r in s.objects[errors[0][0]].matrix_world]}))
    assert not errors,errors
    for fr in sampled:
        s.frame_set(fr);bpy.context.view_layer.update()
        for o in animated:
            target=D@sampled[fr][o.name]
            assert max(abs(o.matrix_world[i][j]-target[i][j]) for i in range(4) for j in range(4))<4e-5,(o.name,fr)
    s.frame_set(1);bpy.context.view_layer.update();assert action_snapshot()==actions_before
    throw=make_throw(s);bpy.context.view_layer.update()
    layout=json.loads((OLD/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
    functional={}
    for row in layout['relocations']:
        functional[row['rootPath'].split('/')[-1]]={'positionUnity':transformed(row['positionUnity']),
            'standingRootUnity':transformed(row['standingRootUnity']),'updateHomePosition':row['updateHomePosition'],
            'worldYawDeltaUnity':90,'preserveChildLocalTRS':True}
    migration={'schema':'ElderCanonicalMigration1','sourceRevision':5,'revision':6,
        'oldToNewBlender':[list(r) for r in D],'oldToNewUnity':[list(r) for r in DU],
        'newCoordinateRoot':coord.name,'worldYawDeltaDegreesUnity':90,'noScaleChange':True,
        'functionalTargets':functional,'sourceActions':actions_before,'animatedObjectCount':len(animated),
        'animationFramesVerified':list(sampled),'previousFilesSHA256':hashes,
        'integrationPolicy':'New FBX is already canonical. Do not apply D again to imported visual. Read current Unity scene; set target absolute root poses only if needed, preserving root/component identity and child local TRS. Never transform the 2D world.',
        'originalObjects':[{ 'name':o.name,'before':before[o.name], 'afterMatrix':[list(r) for r in o.matrix_world]} for o in objects],
        'newObjects':[o.name for o in [coord,throw,*throw.children_recursive]],
        'allOriginalMeshUvModifierMaterialDataUnchanged':True}
    s['elder_room_revision']=6;s['elder_coordinate_revision']='template-native-20261028'
    s['elder_canonical_migration']=json.dumps({k:v for k,v in migration.items() if k not in ('originalObjects','sourceActions','previousFilesSHA256')})
    s['elder_functional_layout']=json.dumps(functional)
    s['elder_inheritance_report']=str(BASE/'QA/Source_Alignment.json')
    (BASE/'QA/Source_Alignment.json').write_text(json.dumps(migration,ensure_ascii=False,indent=2),encoding='utf-8')
    assert all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in hashes.items())
    for name,state in visibility.items():s.objects[name].hide_set(state)
    s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
    s.camera=s.objects['Elder_Preview_Interior'];s.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=str(DEST))
    print(json.dumps({'source':str(DEST),'objects':len(s.objects),'preservedObjects':len(objects),'animatedObjectCount':len(animated),'newObjects':migration['newObjects']}))

if __name__=='__main__':main()
