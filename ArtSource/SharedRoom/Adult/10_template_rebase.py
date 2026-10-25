"""Adult revision 3: inherit the original template, preserve all 94 room meshes.

The template is read-only. Reuse the fixed revision-2 office furniture, without
rebuilding its architecture. All final coordinates use the Level03 mirror anchor.
"""
import bpy, json, math, hashlib, sys
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
TEMPLATE=BASE.parent/'Templates/MirrorOfLife_RoomTemplate.blend'
V2=BASE/'Revision_BeforeTemplate/MirrorOfLife_AdultOffice.blend'
OUT=Path('E:/Portfolio4/Documentation/Verification/AdultTemplate_20261023')
M=Matrix.Translation(Vector((-.45,3.73675,-.015)))@Matrix.Rotation(math.pi/2,4,'Z')

def transform(pivot,target,angle=0):
    return Matrix.Translation(Vector(target))@Matrix.Rotation(angle,4,'Z')@Matrix.Translation(-Vector(pivot))

def sha(value):
    return hashlib.sha256(json.dumps(value,sort_keys=True,separators=(',',':')).encode()).hexdigest()

def fingerprint(o):
    if o.type!='MESH':return None
    d=o.data
    mods=[]
    for mod in o.modifiers:
        vals={}
        for p in mod.bl_rna.properties:
            if p.identifier in {'rna_type','name'} or p.type not in {'BOOLEAN','INT','FLOAT','STRING','ENUM'}:continue
            try:
                value=getattr(mod,p.identifier)
                vals[p.identifier]=list(value) if p.is_array else value
            except Exception:pass
        mods.append({'type':mod.type,'values':vals})
    mats=[]
    for mat in d.materials:
        if mat is None:mats.append(None);continue
        nodes=[]
        if mat.node_tree:
            for n in mat.node_tree.nodes:
                sockets=[]
                for v in n.inputs:
                    if hasattr(v,'default_value'):
                        x=v.default_value
                        try:x=list(x)
                        except TypeError:pass
                        if isinstance(x,(int,float,str,list,bool)):sockets.append((v.identifier,x))
                nodes.append((n.bl_idname,n.name,sockets))
        mats.append({'name':mat.name,'diffuse':list(mat.diffuse_color),'nodes':nodes})
    mesh={'vertices':[list(v.co) for v in d.vertices], 'faces':[list(p.vertices) for p in d.polygons],
          'materialIndices':[p.material_index for p in d.polygons], 'smooth':[p.use_smooth for p in d.polygons]}
    uv={l.name:[list(v.uv) for v in l.data] for l in d.uv_layers}
    parts={'meshSHA256':sha(mesh),'uvSHA256':sha(uv),'modifierSHA256':sha(mods),'materialSHA256':sha(mats)}
    return {**parts,'dataSHA256':sha(parts)}

def bounds(objects):
    ps=[];dg=bpy.context.evaluated_depsgraph_get()
    for o in objects:
        if o.type!='MESH':continue
        e=o.evaluated_get(dg);me=e.to_mesh();ps.extend(e.matrix_world@v.co for v in me.vertices);e.to_mesh_clear()
    if not ps:return None
    return {'min':[min(v[i] for v in ps) for i in range(3)],'max':[max(v[i] for v in ps) for i in range(3)]}

def main():
    original_hash=hashlib.sha256(TEMPLATE.read_bytes()).hexdigest()
    # Open the template in a preceding MCP call; file load resets UI context.
    assert Path(bpy.data.filepath).resolve()==TEMPLATE.resolve(), 'Open template first, in a separate call.'
    s=bpy.data.scenes['MOL_VillaBedroom'];bpy.context.window.scene=s;s.frame_set(1)
    bpy.context.view_layer.update()
    template_objects=list(s.objects)
    before={o.name:{'matrixWorld':[list(r) for r in o.matrix_world], 'bounds':bounds([o]), 'hashes':fingerprint(o)} for o in template_objects}
    old_matrices={o.name:o.matrix_world.copy() for o in template_objects}
    with bpy.data.libraries.load(str(V2),link=False) as (src,dst):dst.scenes=['MOL_AdultOffice']
    old=dst.scenes[0];bpy.context.window.scene=old;old.frame_set(1);bpy.context.view_layer.update()
    source_world={o.name:o.matrix_world.copy() for o in old.objects}
    assert abs(source_world['Adult_WorkDesk_Root'][0][1])>.9, 'Revision2 world transforms not evaluated'
    bpy.context.window.scene=s;bpy.context.view_layer.update()
    old.name='Revision2_ImportSource';s.name='MOL_AdultOffice'
    root=bpy.data.objects.new('MOL_AdultRoom_Root',None);s.collection.objects.link(root)
    shell=s.objects['MOL_SharedRoom_Root'];shell.name='Adult_TemplateShell';shell.parent=root;shell.matrix_world=M
    # Keep the original shell and every piece of furniture; remove only the
    # presentation ground, cameras and preview lights from the variant.
    for o in template_objects:
        if o.type in {'CAMERA','LIGHT'} or o.name=='Presentation_Ground':bpy.data.objects.remove(o,do_unlink=True)
    bpy.context.view_layer.update()
    template_kept=[o for o in s.objects if o.type=='MESH']
    assert len(template_kept)==94,len(template_kept)
    for o in template_kept:
        o['template_source_object']=o.name
        o['unity_collider']='mesh' if o.name.startswith(('Wall_','Window_','Door_','WritingDesk_')) or o.name in {'Bed_Main','Chair_Desk','Room_Roof_Optional','Mirror_BackPanel'} else 'none'
        if o.name in {'Door_Handle','Window_Rail','WritingDesk_Drawer_Recess'} or o.name.startswith(('WritingDesk_Handle_','Mirror_InnerBrass')):o['unity_collider']='none'
    s.objects['Mirror_Surface']['adult_export_exclude']=True
    for name in ['Anchor_PlayerStart','Anchor_MirrorReturn']:
        s.objects[name]['adult_export_exclude']=True

    # Exact original white desk and chair: placed below the original window.
    desk=s.objects['Desk_Main'];parts=[desk,*desk.children_recursive]
    pts=[Vector(p) for o in parts if o.type=='MESH' for p in (before[o.name]['bounds']['min'],before[o.name]['bounds']['max'])]
    dc=Vector(((min(p.x for p in pts)+max(p.x for p in pts))/2,(min(p.y for p in pts)+max(p.y for p in pts))/2,.015))
    read_t=transform(dc,(-4.18,-.49,0),math.pi)
    for name in ['Desk_Main','Chair_Desk']:
        o=s.objects[name];o.parent=root;o.matrix_world=read_t@old_matrices[name]
    # Preserve the long bed as a living detail, with its head against front wall.
    bed=s.objects['Bed_Main'];bed.parent=root
    bed.matrix_world=transform((-3.27999985,3.94066143,.015),(4.2,.90,0),math.pi)@old_matrices['Bed_Main']

    def take(name):
        o=old.objects[name];world=source_world[name].copy()
        for q in [o,*o.children_recursive]:
            if q.name not in s.objects:s.collection.objects.link(q)
        o.parent=root;o.matrix_world=world
        return o
    work_t=transform((7.475,2.9,0),(-5.64,4.4,0),math.pi)
    for name in ['Adult_WorkDesk_Root','Adult_OfficeChair']:
        o=take(name);o.matrix_world=work_t@source_world[name]
    archive=take('Adult_Archive_Root')
    archive.matrix_world=transform((6.0,9.055999756,0),(5.095,6.4,0),-math.pi/2)@source_world[archive.name]
    low=take('Adult_LowArchive_Root')
    low.matrix_world=transform((-6.16,9.16,0),(-.7,-.73,0),math.pi)@source_world[low.name]
    clock=take('Adult_OfficeClock_Root');clock.location=(5.535,3.73675,3.05)
    bin=take('Adult_WasteBasket');bin.location=(-5.83,1.75,0)
    placements={
        'mouse':(-5.515,3.325,1.04),'work_documents':(-5.515,5.425,1.0),
        'suitcase':(-3.85,7.03,.45),'book_climb':(-4.60,-.29,.842),
        'book_islands':(-3.40,-.29,.842)}
    for key in ['mouse','work_documents','suitcase']:
        o=take('Adult_Pickup_'+key);o.location=placements[key]
        if key=='mouse':
            rz=Matrix.Rotation(math.pi,4,'Z')
            for c in o.children:c.matrix_basis=rz@c.matrix_basis
    for key,name in [('book_climb','Preview_ProjectionBook_Climb'),('book_islands','Preview_ProjectionBook_Islands')]:
        o=take(name);o.location=placements[key]
        if key=='book_islands':o.location.x-=.222
    # Keep the detailed articulated reading lamp, independently of old table.
    old_lamp=source_world['Adult_ReadingLamp_Base'].translation.copy()
    lamp_t=transform(old_lamp,(-5.13,-.75,.822),math.pi/2)
    for name in [o.name for o in old.objects if o.name.startswith('Adult_ReadingLamp_')]:
        o=take(name);o.matrix_world=lamp_t@source_world[name]
    # Retain the adult textile rug and three linear lamps, fitted to this shell.
    rug_t=Matrix.Translation((0,3.6,0))@Matrix.Diagonal((.66,.70,1,1))@Matrix.Translation((0,-2.35,0))
    for name in [o.name for o in old.objects if o.name.startswith('Adult_Rug') or o.name=='Adult_Central_Rug']:
        o=take(name);o.matrix_world=rug_t@source_world[name]
    for i,target in [(0,(-4.18,-.15,0)),(1,(-5.64,4.4,0)),(2,(.3,4.1,0))]:
        names=[o.name for o in old.objects if o.name.startswith('Adult_PendantCable_'+str(i)) or o.name in ['Adult_PendantHousing_'+str(i),'Adult_PendantDiffuser_'+str(i)]]
        source=source_world['Adult_PendantHousing_'+str(i)].translation.copy()
        dt=Vector((target[0]-source.x,target[1]-source.y,.10925))
        for name in names:
            o=take(name);o.matrix_world=Matrix.Translation(dt)@source_world[name]
    # Imported source transforms are now frozen; discard non-selected old data.
    for o in list(old.objects):
        if o.name not in s.objects:bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.scenes.remove(old)
    root.name='MOL_AdultRoom_Root'
    for sc in list(bpy.data.scenes):
        if sc!=s:bpy.data.scenes.remove(sc)
    bpy.context.view_layer.update()

    # Preview-only lights and cameras. Geometry/material appearance is inherited.
    if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
    ns={'__name__':'preview_helpers'};exec(compile((BASE/'05_build_room.py').read_text(encoding='utf-8'),'preview_helpers','exec'),ns)
    ns['light']('Preview_WindowFill',(-4.2,-1.0,2.5),(-1,4,1),900,3.5,(1,.94,.82))
    ns['light']('Preview_CeilingFill',(0,3.2,4.4),(0,3.2,0),1250,6,(1,.97,.90))
    ns['light']('Preview_DeskFill',(-3.2,4.4,3.5),(-5.6,4.4,.8),260,3,(1,.96,.87))
    ld=bpy.data.lights.new('Preview_AfternoonSun','SUN');lo=bpy.data.objects.new(ld.name,ld);s.collection.objects.link(lo)
    lo.rotation_euler=Vector((.5,1,-.6)).to_track_quat('-Z','Y').to_euler();ld.energy=1.5;ld.angle=.12;ld.color=(1,.94,.83);lo['adult_export_exclude']=True
    for o in s.objects:
        if o.type=='LIGHT':o.visible_glossy=False;o.visible_transmission=False
    s.camera=ns['camera']('Preview_Interior',(1.65,-.45,2.15),(-.3,6.0,1.75),19)
    ns['camera']('Preview_Overview',(16,2.6,15),(-.3,3.5,.8),42)
    ns['camera']('Preview_WorkDesk',(-1.8,1.5,2.3),(-5.15,4.8,1.0),32)
    ns['camera']('Preview_Reading',(-1.6,2.6,2.1),(-4.1,-.3,1.05),35)
    ns['camera']('Preview_Archive',(1.2,3.6,2.0),(4.9,6.5,1.25),33)
    ns['camera']('Preview_Bed',(.3,3.1,2.0),(4.1,.9,.8),32)
    if not s.world:s.world=bpy.data.worlds.new('Adult_Template_World')
    s.world.use_nodes=True
    bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.65,.72,.75,1);bg.inputs['Strength'].default_value=.30
    try:s.render.engine='CYCLES'
    except TypeError:pass
    if s.render.engine=='CYCLES':s.cycles.samples=32;s.cycles.use_denoising=True
    s.render.resolution_x=1440;s.render.resolution_y=960;s.render.resolution_percentage=100
    assert 'PNG' in {i.identifier for i in s.render.image_settings.bl_rna.properties['file_format'].enum_items}
    s.render.image_settings.file_format='PNG';s.view_settings.exposure=0
    s.frame_start=1;s.frame_end=48;s.render.fps=24;s.frame_set(1)
    s['adult_room_version']=3;s['adult_layout_revision']='template-inherited-room'
    s['adult_wall_layout']=True;s['adult_template_source']=str(TEMPLATE)
    s['adult_functional_positions']=json.dumps({k:{'x':v[0],'y':v[2],'z':v[1]} for k,v in placements.items()})
    s['adult_dimensions']=json.dumps({'interiorWidth':12.2325,'interiorDepth':9.8175,'wallHeight':4.70925,'floorVisualY':0,'mirrorWidth':6.72,'mirrorHeight':3.70})
    s['adult_roof_name']='Room_Roof_Optional';s['adult_reading_top']='WritingDesk_Top'
    s['unity_live_edit_authority']='Project coordination chat only'
    bpy.context.view_layer.update()
    report={'revision':3,'layoutRevision':'template-inherited-room','templateFile':str(TEMPLATE),'templateSHA256':original_hash,
      'sourceBlend':str(BASE/'MirrorOfLife_AdultOffice.blend'),'templateToBlenderWorld':[list(r) for r in M],
      'templateMeshCount':94,'templateExportedMeshCount':93,'objects':[]}
    for o in template_kept:
        name=o['template_source_object'];after=fingerprint(o)
        assert before[name]['hashes']==after,(name,'Template data changed')
        report['objects'].append({'sourceName':name,'finalName':o.name,'before':before[name],
           'after':{'matrixWorld':[list(r) for r in o.matrix_world],'bounds':bounds([o]),'hashes':after},
           'exported':not bool(o.get('adult_export_exclude'))})
    report['templateUnchanged']=hashlib.sha256(TEMPLATE.read_bytes()).hexdigest()==original_hash
    assert report['templateUnchanged']
    OUT.mkdir(parents=True,exist_ok=True);(OUT/'Template_Rebase_Report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
    for a in bpy.context.screen.areas:
        if a.type=='VIEW_3D':a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.overlay.show_overlays=False
    bpy.data.orphans_purge(do_local_ids=True,do_linked_ids=False,do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
    print(json.dumps({'revision':3,'objects':len(s.objects),'templateMeshesPreserved':len(template_kept),'report':str(OUT/'Template_Rebase_Report.json')}))

if __name__=='__main__':main()
