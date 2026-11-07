"""Adult-only art revision; preserve all existing world transforms and interfaces."""
import bpy, json, hashlib, math
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=BASE/'ViewfinderStyle_20261027'

def linear(hexcode):
    c=[int(hexcode[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)+(1,)

def snapshot(s):
    d={}
    for o in s.objects:
        v={'type':o.type,'parent':o.parent.name if o.parent else None,'world':[list(r) for r in o.matrix_world]}
        if o.type=='MESH':
            raw={'verts':[list(x.co) for x in o.data.vertices],'polygons':[list(p.vertices) for p in o.data.polygons],'uv':[[list(x.uv) for x in l.data] for l in o.data.uv_layers]}
            v['meshHash']=hashlib.sha256(json.dumps(raw,sort_keys=True).encode()).hexdigest()
            v['slots']=[m.name if m else None for m in o.data.materials]
            v['modifiers']=[{'name':m.name,'type':m.type,**({'segments':m.segments,'width':m.width} if m.type=='BEVEL' else {})} for m in o.modifiers]
        d[o.name]=v
    return d

def run():
    s=bpy.context.scene
    assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==7
    (OUT/'QA').mkdir(parents=True,exist_ok=True);(OUT/'Previews').mkdir(exist_ok=True)
    assert not (OUT/'MirrorOfLife_Adult_Viewfinder.blend').exists()
    before=snapshot(s)
    (OUT/'QA/Source_Before.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
    oldfile=Path(bpy.data.filepath)
    baseline={'path':str(oldfile),'sha256':hashlib.sha256(oldfile.read_bytes()).hexdigest()}
    (OUT/'QA/FrozenSource.json').write_text(json.dumps(baseline,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_Adult_Viewfinder.blend'))
    palette={
        'MOL_WarmPlaster':('E8E1D2',.88,0), 'MOL_IvoryTrim':('F2EEE2',.62,0),
        'MOL_PowderBlue_Wall':('7D98A1',.86,0), 'MOL_Desk_PaintedWhite':('EAE8DD',.55,0),
        'MOL_Desk_Recess':('A7B4B0',.8,0), 'MOL_WarmOak':('A77D50',.67,0),
        'MOL_HoneyOak':('C49A66',.65,0), 'MOL_Walnut':('6F5340',.65,0),
        'MOL_SagePaint':('8C9E90',.8,0), 'MOL_BrushedBrass':('B69B61',.38,.63),
        'ADULT_OakLight':('C39B6C',.63,0),'ADULT_Walnut':('70543E',.66,0),
        'ADULT_Sage':('84938D',.79,0), 'ADULT_SageLight':('B0BAB0',.8,0),
        'ADULT_Teal':('4E7478',.72,0),'ADULT_Navy':('405E72',.78,0),
        'ADULT_Carpet':('9DAB9B',.94,0),'ADULT_Fabric':('7F918B',.95,0),
        'ADULT_Paper':('EFE8D6',.86,0),'ADULT_PaperEdge':('D4CCB8',.92,0),
        'ADULT_Mustard':('C2A363',.76,0),'ADULT_Terracotta':('AF795F',.8,0),
        'ADULT_Red':('A56B5E',.8,0),'ADULT_Graphite':('3D4748',.57,.12),
        'ADULT_Dark':('303D41',.74,0),'ADULT_Ink':('343E3D',.9,0),
        'ADULT_Metal':('9BA9A6',.4,.55),'ADULT_Brass':('B99C62',.4,.6),
        'ADULT_Ceiling':('E7E2D7',.85,0),
    }
    for i,c in enumerate(['B78E62','BE976E','AE845A','C39C74','B89068']):palette[f'MOL_FloorOak_{i:02d}']=(c,.72,0)
    changes=[]
    def setmat(name,c,r,metal=0):
        m=bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes=True;p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        old=list(p.inputs['Base Color'].default_value)
        m.diffuse_color=linear(c);p.inputs['Base Color'].default_value=linear(c)
        p.inputs['Roughness'].default_value=r;p.inputs['Metallic'].default_value=metal
        changes.append({'name':name,'previousLinear':old,'hexSRGB':c,'roughness':r,'metallic':metal})
        return m
    for n,(c,r,me) in palette.items():
        assert n in bpy.data.materials,n
        setmat(n,c,r,me)
    bed=s.objects['Bed_Main']
    mats=[setmat('ADULT_VF_QuiltLinen','B89B70',.97),setmat('ADULT_VF_QuiltSage','7E9792',.98),setmat('ADULT_VF_PillowLinen','E2DECB',.97),setmat('ADULT_VF_QuiltBinding','CCB98F',.98)]
    bed.data.materials[1]=mats[0];bed.data.materials[2]=mats[1];bed.data.materials[3]=mats[2];bed.data.materials.append(mats[3])
    adjacency=[set() for _ in bed.data.vertices]
    for edge in bed.data.edges:
        a,b=edge.vertices;adjacency[a].add(b);adjacency[b].add(a)
    seen=set();duvet=None
    for i in range(len(adjacency)):
        if i in seen:continue
        todo=[i];ids=set();seen.add(i)
        while todo:
            a=todo.pop();ids.add(a)
            for b in adjacency[a]:
                if b not in seen:seen.add(b);todo.append(b)
        if len(ids)==112:duvet=ids
    assert duvet is not None
    binding_faces=0
    for p in bed.data.polygons:
        if p.vertices[0] in duvet and p.material_index==0:p.material_index=4;binding_faces+=1
    # Refine only existing static furnishings. Moving meshes and source topology stay untouched.
    branches=[o for o in s.objects if o.get('adult_motion') or o.get('adult_pickup')]
    protected={o for r in branches for o in [r,*r.children_recursive]}
    prefixes=('WritingDesk_','Adult_WorkDesk_','Adult_WorkPedestal_','Adult_LowArchive_','Adult_Archive_','Adult_OfficeBinder_','Adult_InTray_')
    beveled=[]
    for o in s.objects:
        if o in protected or o.type!='MESH' or not o.name.startswith(prefixes):continue
        for m in o.modifiers:
            if m.type=='BEVEL' and m.segments==1 and m.width>=.003:
                m.segments=2;beveled.append(o.name)
    # A shallow desk pad, reused from the existing desktop mesh, sits beneath keyboard/mouse.
    src=s.objects['Adult_WorkDesk_Top'];pad=src.copy();pad.data=src.data.copy();pad.name='Adult_VF_WorkDeskPad'
    s.collection.objects.link(pad);pad.parent=s.objects['Adult_Workstation_Root']
    lo=Vector([min(v.co[i] for v in pad.data.vertices) for i in range(3)]);hi=Vector([max(v.co[i] for v in pad.data.vertices) for i in range(3)])
    dims=Vector((1.75,.66,.003))
    for v in pad.data.vertices:
        for i in range(3):v.co[i]=((v.co[i]-lo[i])/(hi[i]-lo[i])-.5)*dims[i]
    pad.matrix_world=Matrix.Translation((2.40,4.99,.9765));pad.data.materials.clear();pad.data.materials.append(setmat('ADULT_VF_DeskPad','6B8581',.91))
    for m in pad.modifiers:
        if m.type=='BEVEL':m.width=.0014;m.segments=3
    pad['unity_collider']='none';pad['art_revision']=8;pad['purpose']='Noninteractive matte desk pad; reused desktop mesh'
    # Preview light only. These lights never enter the static FBX.
    sun=s.objects['Preview_AfternoonSun'];sun.rotation_euler=Vector((1,-.35,-.65)).to_track_quat('-Z','Y').to_euler();sun.data.energy=1.65;sun.data.color=(1,.93,.81);sun.data.angle=.09
    sun.matrix_world=Matrix.Translation((-5,3,6))@Vector((1,-.35,-.65)).to_track_quat('-Z','Y').to_matrix().to_4x4()
    s['adult_room_version']=8;s['adult_style_revision']='Viewfinder-warm-matte-adult-20261027'
    s['adult_style_baseline']='BedOrientation_20261026 revision 7; Student bed heading preserved'
    s['adult_style_material_scope']='Adult-scene material instances only. Do not recolor shared MOL materials in other stages.'
    bpy.context.view_layer.update()
    report={'revision':8,'baseRevision':7,'palette':changes,'bedFabricSlots':[m.name for m in bed.data.materials],'duvetBindingFaces':binding_faces,'beveledObjects':beveled,'newObjects':[pad.name],'previewChanged':['Preview_AfternoonSun'],'allOriginalObjectTransformsMustRemain':True}
    (OUT/'Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_Adult_Viewfinder.blend'))
    print(json.dumps({'revision':8,'objects':len(s.objects),'materialsEdited':len(changes),'bevelsRefined':len(beveled),'bedBindingFaces':binding_faces,'source':bpy.data.filepath}))

if __name__=='__main__':run()
