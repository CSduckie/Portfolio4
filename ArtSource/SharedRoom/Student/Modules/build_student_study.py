"""Build a standalone student study module from existing project geometry.

Run with background Blender loading the childhood source. The source is read
only; the resulting file contains one identity root and no room or gameplay.
"""
import bpy
import hashlib
import json
import math
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4')
SOURCE = BASE/'ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend'
TEMPLATE = BASE/'ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend'
OUTPUT = BASE/'ArtSource/SharedRoom/Student/Modules/StudentStudy.blend'
EVIDENCE = BASE/'Documentation/Verification/ChildToStudent_20261022/StudentStudy'
ROOT_NAME = 'Student_Study_Root'
TOP = .895


def bounds(objects):
    ps = [o.matrix_world @ v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
    lo = [min(p[i] for p in ps) for i in range(3)]
    hi = [max(p[i] for p in ps) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)]}


def tree(obj):
    return [obj, *obj.children_recursive]


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run():
    assert Path(bpy.data.filepath).resolve() == SOURCE.resolve()
    if OUTPUT.exists():
        previous = json.loads((EVIDENCE/'StudentStudy_Manifest.json').read_text(encoding='utf-8'))
        assert previous['root'] == ROOT_NAME and previous['outputSHA256'] == sha(OUTPUT), 'Existing module changed; inspect before replacing.'
    source_sha, template_sha = sha(SOURCE), sha(TEMPLATE)
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom'
    bpy.context.view_layer.update()
    keep_roots = ['Desk_Main', 'Child_Study_Root', 'Child_StudyExpansion_Root',
                  'Child_DeskBookStack_Root'] + ['Child_Desk_NewBook_%02d'%i for i in range(1,4)]
    keep = {o for n in keep_roots for o in tree(scene.objects[n])}
    # Generic visual rules replace childhood arithmetic and dense title meshes.
    removed_print = [o for o in keep if o.name.startswith(('Child_Homework_Sum_', 'Child_Homework_Title'))
                     or (o.name.startswith('Child_ExamBook_') and o.name.endswith(('_Title', '_Subtitle')))]
    keep.difference_update(removed_print)
    world = {o: o.matrix_world.copy() for o in keep}
    source_names = {o: o.name for o in keep}
    for obj in keep:
        if obj.parent not in keep:
            obj.parent = None
            obj.matrix_world = world[obj]
    for obj in list(bpy.data.objects):
        if obj not in keep:
            bpy.data.objects.remove(obj, do_unlink=True)
    for obj in keep:
        obj.animation_data_clear()
        obj.hide_set(False)
        obj.hide_render = False
        obj.hide_viewport = False
        # Exported objects remain decorative, without inherited gameplay IDs.
        for key in list(obj.keys()):
            del obj[key]
        obj['source_object_name'] = source_names[obj]
        obj['source_asset_file'] = 'SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend'
        obj['decorative_only'] = True
    scene.animation_data_clear()
    scene.frame_set(1)
    old = {n: o for o,n in source_names.items()}
    bpy.context.view_layer.update()

    # Preserve the existing main table, L return, chair clearance and tabletop.
    base_desk_bounds = bounds(tree(old['Desk_Main']))
    return_bounds = bounds([old['Child_LDesk_ReturnTop']])
    assert abs(base_desk_bounds['max'][2]-TOP) < 1e-5
    # Rebuild three six-book piles using the reused meshes. Restrained variation
    # keeps stacks believable while fitting every corner on the return surface.
    support = []
    index = 19
    for pile, y in enumerate((4.740, 4.135, 3.660)):
        z = TOP+.001
        for level in range(6):
            obj = old['Child_ExamBook_%02d'%index]
            _, _, scale = obj.matrix_world.decompose()
            scale.z *= 1.35
            yaw = math.radians((-2, 1, -1, 2, 0, -1.5)[level])
            x = 4.077 + (0, .006, -.005, .008, -.004, .002)[level]
            dy = (0, .004, -.004, .006, -.003, .001)[level]
            min_local = min(v.co.z for v in obj.data.vertices)
            height = (max(v.co.z for v in obj.data.vertices)-min_local)*scale.z
            obj.matrix_world = Matrix.Translation((x,y+dy,z-min_local*scale.z)) @ Matrix.Rotation(yaw,4,'Z') @ Matrix.Diagonal((*scale,1))
            support.append({'sourceName': source_names[obj], 'supportZ': z, 'pile': pile+1})
            z += height+.0018
            index += 1
    # Align the upright textbook row in depth with just two tiny offsets.
    for i in range(1,19):
        obj = old['Child_ExamBook_%02d'%i]
        m = obj.matrix_world.copy()
        m.translation.y = 5.798 + (0 if i%3 else -.008)
        obj.matrix_world = m
    # Reduce the older left stack's large fanning without modifying its meshes.
    for i, name in enumerate(['Child_Desk_ExtraBook_%02d'%j for j in range(1,4)] +
                             ['Child_Desk_NewBook_%02d'%j for j in range(1,4)]):
        obj = old[name]
        pos, rot, scale = obj.matrix_world.decompose()
        pos.x = 2.810 + (0,.005,-.004,.006,-.003,.002)[i]
        pos.y = 5.715 + (0,.003,-.002,.004,-.003,.001)[i]
        obj.matrix_world = Matrix.Translation(pos) @ Matrix.Rotation(math.radians((-2,1,0,-1,2,-1)[i]),4,'Z') @ Matrix.Diagonal((*scale,1))
    bpy.context.view_layer.update()
    # Earlier source transforms displaced this separate sharpened-tip mesh.
    # Reattach its base ring to the existing pencil cylinder's positive end.
    pencil = old['Child_Desk_Pencil']
    tip = old['Child_Desk_Pencil_Point']
    highest = max(v.co.z for v in pencil.data.vertices)
    end_ring = [pencil.matrix_world@v.co for v in pencil.data.vertices if abs(v.co.z-highest)<.000001]
    endpoint = sum(end_ring,Vector())/len(end_ring)
    tip_base = sum((tip.matrix_world@v.co for v in list(tip.data.vertices)[:6]),Vector())/6
    tip.matrix_world = Matrix.Translation(endpoint-tip_base) @ tip.matrix_world
    bpy.context.view_layer.update()

    # Copy only required objects into a single module collection and root.
    col = bpy.data.collections.new('Student_Study_Module')
    scene.collection.children.link(col)
    for obj in keep:
        col.objects.link(obj)
        for old_col in list(obj.users_collection):
            if old_col != col:
                old_col.objects.unlink(obj)
    for coll in list(bpy.data.collections):
        if coll != col:
            bpy.data.collections.remove(coll)
    root = bpy.data.objects.new(ROOT_NAME, None)
    col.objects.link(root)
    root['module'] = 'Student study area: L desk, books, stationery, noticeboard'
    root['placement'] = 'Identity world transform; authored for template northeast corner'
    root['decorative_only'] = True
    root['replace_template_subtree'] = 'Desk_Main'
    for obj in keep:
        if not obj.parent:
            matrix = obj.matrix_world.copy()
            obj.parent = root
            obj.matrix_world = matrix
    special = {'Desk_Main': 'Desk_Main', 'Child_Study_Root': 'Stationery',
               'Child_StudyExpansion_Root': 'LReturnAndBooks',
               'Child_DeskBookStack_Root': 'MainBookStack'}
    for obj in keep:
        source_name = source_names[obj]
        suffix = special.get(source_name, source_name.removeprefix('Child_'))
        obj.name = 'Student_Study_'+suffix
        if obj.type == 'MESH':
            obj.data.name = obj.name+'_Mesh'

    def material(name, hex_color, roughness=.8):
        mat = bpy.data.materials.new('STUDENT_Study_'+name)
        mat.use_nodes = True
        raw = [int(hex_color[i:i+2],16)/255 for i in (0,2,4)]
        rgb = [c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in raw]
        mat.diffuse_color = (*rgb,1)
        shader = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'),None)
        if shader is None:
            shader = mat.node_tree.nodes.new('ShaderNodeBsdfPrincipled')
            out = next((n for n in mat.node_tree.nodes if n.type == 'OUTPUT_MATERIAL'),None)
            if out is None: out = mat.node_tree.nodes.new('ShaderNodeOutputMaterial')
            mat.node_tree.links.new(shader.outputs[0],out.inputs['Surface'])
        shader.inputs['Base Color'].default_value = (*rgb,1)
        shader.inputs['Roughness'].default_value = roughness
        return mat
    palette = {n: material(n,h) for n,h in {
        'WarmWhite':'E4E0D4', 'Paper':'EEE6CF', 'Cream':'D1C5AB', 'Ink':'435151',
        'Teal':'447B7B', 'PowderBlue':'7C9DA7', 'Sage':'879886',
        'Ochre':'C09A54', 'Coral':'AD755E', 'Oak':'AF8C5B'}.items()}
    def role(name):
        n = name.lower()
        if any(x in n for x in ('ink','black','dark')): return 'Ink'
        if any(x in n for x in ('paper','label')): return 'Paper'
        if 'white' in n: return 'WarmWhite'
        if any(x in n for x in ('honey','oak','wood')): return 'Oak'
        if any(x in n for x in ('mustard','ochre','yellow')): return 'Ochre'
        if any(x in n for x in ('coral','red')): return 'Coral'
        if 'teal' in n: return 'Teal'
        if 'sage' in n: return 'Sage'
        if 'blue' in n: return 'PowderBlue'
        return 'Cream'
    material_map = {}
    for obj in keep:
        if obj.type != 'MESH': continue
        for i,mat in enumerate(obj.data.materials):
            chosen = palette[role(mat.name)] if mat else palette['WarmWhite']
            material_map[mat.name if mat else 'null'] = chosen.name
            obj.data.materials[i] = chosen

    made = []
    def cube(name, pos, size, mat, parent=root):
        x,y,z = (v/2 for v in size)
        verts = [(a*x,b*y,c*z) for c in (-1,1) for b in (-1,1) for a in (-1,1)]
        faces = [(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
        mesh = bpy.data.meshes.new('Student_Study_'+name+'_Mesh')
        mesh.from_pydata(verts,[],faces)
        mesh.materials.append(mat)
        mesh.update()
        obj = bpy.data.objects.new('Student_Study_'+name,mesh)
        col.objects.link(obj)
        obj.parent = parent
        obj.location = pos
        obj['decorative_only'] = True
        obj['source_object_name'] = 'New student study detail'
        made.append(obj)
        return obj
    # Generic workbook marks avoid personal notes or invented school details.
    notebook = old['Child_Homework_Notebook']
    cube('Notebook_Header', (0,.115,.0099), (.164,.008,.0005), palette['Teal'], notebook)
    for i, width in enumerate((.11,.145,.10,.14)):
        cube('Notebook_Annotation_%02d'%i, (-.016,.065-i*.042,.0099), (width,.0025,.0005),palette['Ink'],notebook)
    for i in range(19,37):
        book = old['Child_ExamBook_%02d'%i]
        local_top = max(v.co.z for v in book.data.vertices)
        cube('Workbook_Header_%02d'%i, (0,.022,local_top+.0013), (.145,.009,.0005),palette['Teal'],book)
        cube('Workbook_Subline_%02d'%i, (0,-.013,local_top+.0013), (.10,.002,.0005),palette['Ink'],book)

    # North wall pinboard with a timetable-like grid and loose abstract notes.
    board = bpy.data.objects.new('Student_Study_Noticeboard',None)
    col.objects.link(board)
    board.parent = root
    board.location = (3.18,6.072,2.0)
    board['decorative_only'] = True
    cube('Board_Back', (0,0,0), (1.60,.024,.90),palette['Cream'],board)
    for label,pos,size in [('Top',(0,-.014,.45),(1.65,.038,.035)),
                           ('Bottom',(0,-.014,-.45),(1.65,.038,.035)),
                           ('Left',(-.8075,-.014,0),(.035,.038,.90)),
                           ('Right',(.8075,-.014,0),(.035,.038,.90))]:
        cube('Board_Frame_'+label,pos,size,palette['Oak'],board)
    notes = [(-.51,.105,.35,.39,'Paper'),(-.07,.17,.30,.27,'Paper'),
             (.38,.12,.33,.36,'Paper'),(-.16,-.205,.26,.19,'Ochre'),
             (.39,-.24,.35,.16,'Sage')]
    for i,(x,z,w,h,color) in enumerate(notes):
        cube('Board_Note_%02d'%i,(x,-.014,z),(w,.002,h),palette[color],board)
        cube('Board_Pin_%02d'%i,(x,-.018,z+h*.40),(.018,.008,.018),palette['Teal'],board)
        if i == 0:
            for row in range(5):
                cube('Board_Grid_Row_%d'%row,(x,-.0156,z-.12+row*.055),(w*.82,.001,.002),palette['PowderBlue'],board)
            for line in range(5):
                cube('Board_Grid_Column_%d'%line,(x-.14+line*.07,-.0156,z-.01),(.002,.001,.25),palette['PowderBlue'],board)
            for k,(cx,cz) in enumerate(((-.105,.073),(.035,-.038),(.105,.018))):
                cube('Board_Grid_Mark_%d'%k,(x+cx,-.0165,z+cz),(.043,.001,.026),palette['Ochre'],board)
        else:
            for row in range(3):
                cube('Board_Note_%02d_Line_%d'%(i,row),(x,-.0156,z+h*.16-row*h*.19),
                     (w*(.65 if row%2 else .78),.001,.004),palette['Ink'],board)

    scene.name = 'MOL_StudentStudy_Module'
    scene.camera = None
    scene.world = bpy.data.worlds.new('Student_Study_PreviewWorld')
    scene.world.color = (.72,.75,.76)
    for key in list(scene.keys()): del scene[key]
    for text in list(bpy.data.texts): bpy.data.texts.remove(text)
    for action in list(bpy.data.actions): bpy.data.actions.remove(action)
    for image in list(bpy.data.images): bpy.data.images.remove(image)
    # No hidden rooms, unused gameplay actions or child material datablocks.
    bpy.data.orphans_purge(do_local_ids=True,do_linked_ids=True,do_recursive=True)
    bpy.context.view_layer.update()
    errors = []
    for rec in support:
        obj = old[rec['sourceName']]
        b = bounds([obj])
        if abs(b['min'][2]-rec['supportZ']) > 1e-5:
            errors.append([obj.name,'unsupported',b])
        for axis in (0,1):
            if b['min'][axis] < return_bounds['min'][axis]-.001 or b['max'][axis] > return_bounds['max'][axis]+.001:
                errors.append([obj.name,'outside tabletop',b])
        rec['moduleName'] = obj.name
        rec['bounds'] = b
    assert not errors, errors
    assert len([o for o in scene.objects if not o.parent]) == 1
    assert all(o.name.startswith('Student_Study_') for o in scene.objects)
    assert all(o.type in ('MESH','EMPTY') for o in scene.objects)
    assert all(not o.animation_data for o in scene.objects)
    assert all(m and m.name.startswith('STUDENT_Study_') for o in scene.objects if o.type=='MESH' for m in o.data.materials)
    all_bounds = bounds(tree(root))
    mirror_gap = return_bounds['min'][1] - 3.120000124
    assert mirror_gap > .29
    report = {'success':True,'sourceFile':str(SOURCE),'sourceSHA256':source_sha,
              'templateSHA256':template_sha,'outputFile':str(OUTPUT),'root':root.name,
              'rootTransform':'identity; Blender world X,Y,Z; Unity mapping X,Z,Y',
              'objectCount':len(scene.objects),'meshCount':sum(o.type=='MESH' for o in scene.objects),
              'vertices':sum(len(o.data.vertices) for o in scene.objects if o.type=='MESH'),
              'triangles':sum(len(p.vertices)-2 for o in scene.objects if o.type=='MESH' for p in o.data.polygons),
              'bounds':all_bounds,'mainDeskBounds':base_desk_bounds,'returnTopBounds':return_bounds,
              'noticeboardBounds':bounds(tree(board)),'tableTopZ':TOP,'finishedFloorZ':.015,
              'mirrorFrameClearanceY':mirror_gap,'uprightTextbooks':18,'workbookPileCounts':[6,6,6],
              'mainDeskClosedBooks':6,'openBooks':1,'supportChecks':support,'supportErrors':errors,
              'pencilTipRealignedToCylinder':True,
              'materialMap':material_map,'newObjectNames':[o.name for o in made],
              'sourceToModuleName':{n:o.name for o,n in source_names.items()},
              'objects':[{'name':o.name,'type':o.type,'parent':o.parent.name if o.parent else None,
                           'source':o.get('source_object_name',''),'bounds':bounds([o]) if o.type=='MESH' else None}
                         for o in scene.objects],
              'integrationNotes':['Append only Student_Study_Module collection; root identity is intended placement.',
                    'Remove template Desk_Main subtree only; keep template Chair_Desk or move to recommended chair center.',
                    'Suggested chair center (3.06445,4.36963,.025), keeping original chair dimensions.',
                    'No gameplay components, pickup items, animation, projection or room shell included.',
                    'Use box colliders for table solids; book and stationery renderers normally need no colliders.',
                    'Pinboard back Y=6.084 is inside north wall at Y=6.11625 with about .032m clearance.']}
    bpy.data.texts.new('STUDENT_Study_Module_Manifest').write(json.dumps(report,ensure_ascii=False,indent=2))
    OUTPUT.parent.mkdir(parents=True,exist_ok=True)
    EVIDENCE.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUTPUT))
    assert sha(SOURCE) == source_sha and sha(TEMPLATE) == template_sha
    report['outputSHA256'] = sha(OUTPUT)
    (EVIDENCE/'StudentStudy_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print('STUDENT_STUDY_SAVED '+json.dumps({k:report[k] for k in ('objectCount','meshCount','vertices','triangles','bounds','outputSHA256')}))
    return report


if __name__ == '__main__':
    run()
