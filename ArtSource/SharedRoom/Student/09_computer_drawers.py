"""Add independently animated desk drawers and lay the existing GBA flat once."""
import bpy,bmesh,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
OUT=Path('E:/Portfolio4/Documentation/Verification/StudentComputerDrawer_20261022')

def curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:yield from bag.fcurves

def bounds(objects):
    pts=[o.matrix_world@v.co for o in objects if o.type=='MESH' for v in o.data.vertices]
    low=[min(p[i] for p in pts) for i in range(3)];high=[max(p[i] for p in pts) for i in range(3)]
    return {'min':low,'max':high,'size':[high[i]-low[i] for i in range(3)]}

def run():
    s=bpy.context.scene;assert s.name=='MOL_StudentBedroom' and not s.get('student_computer_drawers_20261022')
    assert (OUT/'Before/MirrorOfLife_StudentRoom.blend').exists()
    s.frame_set(1);bpy.context.view_layer.update()
    before={o.name:o.matrix_world.copy() for o in s.objects}
    before_actions=set(bpy.data.actions.keys())
    cabinet=bpy.data.objects['StudentV5_ComputerCabinet_Root'];col=cabinet.users_collection[0]
    def box(name,pos,size,material,parent,solid=True):
        x,y,z=[v/2 for v in size]
        vs=[(a*x,b*y,c*z) for c in [-1,1] for b in [-1,1] for a in [-1,1]]
        fs=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
        me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(vs,[],fs);me.update()
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
        me.materials.append(bpy.data.materials['StudentV2_'+material])
        o=bpy.data.objects.new(name,me);col.objects.link(o);o.parent=parent;o.location=pos
        o['unity_collider']='mesh' if solid else 'none';o['decorative_only']=True
        return o
    records=[];changed=set()
    for i,(label,z) in enumerate([('Lower',.184),('Upper',.384)]):
        root=bpy.data.objects.new('StudentV6_Drawer_'+label,None);col.objects.link(root);root.parent=cabinet;root.location=(-4.091,-.36,z)
        root['student_independent_drawer']=True;root['drawer_id']='Drawer_'+label
        root['drawer_travel_m']=.32;root['drawer_duration_frames']=15
        bpy.context.view_layer.update()
        for name in ['DrawerFront_%d'%i,'Pull_%d'%i,'PullMount_%d_0'%i,'PullMount_%d_1'%i]:
            o=bpy.data.objects['StudentV5_ComputerCabinet_'+name];world=o.matrix_world.copy();o.parent=root;o.matrix_parent_inverse=Matrix.Identity(4);o.matrix_world=world;changed.add(o.name)
        # Open wooden box: .484m deep, .444m wide, with 12mm walls.
        bottomz=z-.076
        parts=[('Bottom',(-4.342,-.36,bottomz),(.484,.444,.012),'Walnut'),
               ('Side_South',(-4.342,-.576,z+.003),(.484,.012,.146),'Walnut'),
               ('Side_North',(-4.342,-.144,z+.003),(.484,.012,.146),'Walnut'),
               ('Back',(-4.578,-.36,z+.003),(.012,.420,.146),'Walnut')]
        for name,pos,size,mat in parts:
            box(root.name+'_'+name,Vector(pos)-root.location,size,mat,root)
        for labelSide,y in [('South',-.590),('North',-.130)]:
            box(root.name+'_StaticRail_'+labelSide,(-4.350,y,z-.018),(.486,.010,.014),'SteelHighlight',cabinet,False)
        for labelSide,y in [('South',-.5825),('North',-.1375)]:
            box(root.name+'_MovingRail_'+labelSide,Vector((-4.342,y,z-.018))-root.location,(.470,.001,.018),'SteelHighlight',root,False)
        # Separate actions, each only animates this drawer root; active Open starts closed.
        anim=root.animation_data_create();closed=root.location.copy();actions={};slots={}
        for kind in ['Open','Close']:
            anim.action=None
            for frame in range(1,17):
                t=(frame-1)/15;smooth=t*t*(3-2*t)
                root.location=closed;root.location.x=closed.x+.32*(smooth if kind=='Open' else 1-smooth)
                root.keyframe_insert(data_path='location',index=0,frame=frame)
            a=anim.action;a.name='StudentComputer_Drawer_'+label+'_'+kind;a.use_fake_user=True
            for f in curves(a):
                f.extrapolation='CONSTANT'
                for k in f.keyframe_points:k.interpolation='LINEAR'
            actions[kind]=a.name;slots[kind]=anim.action_slot
        anim.action=bpy.data.actions[actions['Open']];anim.action_slot=slots['Open'];root.location=closed
        root['drawer_actions']=json.dumps(actions)
        records.append({'id':'Drawer_'+label,'sourceRoot':root.name,'positionBlender':list(closed),'actions':actions,'travel':.32,'frames':16,'durationSeconds':15/24})
    s.frame_set(1);bpy.context.view_layer.update()
    gba=bpy.data.objects['Visual_game_console'];old_pose=[list(row) for row in gba.matrix_world]
    rot=Matrix.Rotation(-math.pi/2,4,'Y')@gba.matrix_world.to_quaternion().to_matrix().to_4x4()
    gba.matrix_world=Matrix.Translation((-4.12,-.36,0))@rot
    bpy.context.view_layer.update();gb=bounds([gba,*gba.children_recursive])
    gba.location.z+=.500-gb['min'][2]
    changed.update(o.name for o in [gba,*gba.children_recursive]);bpy.context.view_layer.update()
    gb=bounds([gba,*gba.children_recursive]);assert abs(gb['min'][2]-.500)<1e-6
    assert gb['min'][0]>-4.618 and gb['max'][0]<-4.102
    assert gb['min'][1]>-.598 and gb['max'][1]<-.122
    bad=[name for name,mat in before.items() if name not in changed and max(abs(bpy.data.objects[name].matrix_world[r][c]-mat[r][c]) for r in range(4) for c in range(4))>1e-6]
    assert not bad,bad
    for rec in records:
        root=bpy.data.objects[rec['sourceRoot']];rec['closedBoundsBlender']=bounds([root,*root.children_recursive])
    s.frame_set(16);bpy.context.view_layer.update()
    for rec in records:
        root=bpy.data.objects[rec['sourceRoot']];rec['openBoundsBlender']=bounds([root,*root.children_recursive])
    s.frame_set(1);bpy.context.view_layer.update();s['student_computer_drawers_20261022']=True
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    report={'success':True,'source':bpy.data.filepath,'objectCount':len(s.objects),'newObjectCount':len(s.objects)-len(before),'preservedWorldMatrices':len(before)-len(changed),'unexpectedChanges':bad,'drawers':records,'gbaOldMatrix':old_pose,'gbaNewMatrix':[list(r) for r in gba.matrix_world],'gbaBoundsBlender':gb,'newActions':sorted(set(bpy.data.actions.keys())-before_actions),'sourceSHA256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest()}
    (OUT/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))
