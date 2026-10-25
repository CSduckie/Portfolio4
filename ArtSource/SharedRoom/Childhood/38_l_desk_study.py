"""Enlarge the childhood writing desk and add an L return / exam-study books.

Import inside Blender, then call run().  Does not save or export.  The persistent
baseline makes repeated run() calls return the prior report without multiplying
scales.  New geometry is an independent additive export; changed original roots
are listed in the report so the Unity import can replace just those subtrees.
"""
import json
import math
from pathlib import Path
import bpy
from mathutils import Matrix, Vector

ROOT_NAME = 'Child_StudyExpansion_Root'
BASELINE = 'MOL_StudyExpansion38_Baseline'
REPORT = 'MOL_StudyExpansion38_Report'
SCALE = 1.10
NEW_DESK_POSITION = Vector((3.27, 3.49, .015))
TOP = .895
OLD_ROOTS = ['Desk_Main', 'Child_Study_Root', 'Child_DeskBookStack_Root',
             'Child_Desk_ExtraBook_04'] + ['Child_Desk_NewBook_%02d' % i for i in range(1, 7)] + ['Child_SchoolBackpack_Root']


def _bounds(objects):
    pts = [obj.matrix_world @ v.co for obj in objects if obj.type == 'MESH'
           for v in obj.data.vertices]
    return {'min': [min(p[i] for p in pts) for i in range(3)],
            'max': [max(p[i] for p in pts) for i in range(3)]} if pts else None


def _tree(obj):
    return [obj, *obj.children_recursive]


def _write_text(name, data):
    t = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    t.clear()
    t.write(json.dumps(data, ensure_ascii=False, indent=2))


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    if scene.objects.get(ROOT_NAME):
        assert bpy.data.texts.get(REPORT), 'Study expansion exists without report; inspect before retry.'
        return json.loads(bpy.data.texts[REPORT].as_string())
    assert not bpy.data.texts.get(BASELINE), 'Incomplete prior operation; restore from recorded baseline first.'
    missing = [name for name in OLD_ROOTS if name not in scene.objects]
    assert not missing, missing
    assert 'FONT' in {e.identifier for e in bpy.data.curves.bl_rna.functions['new'].parameters['type'].enum_items}
    font_path = next((p for p in ['C:/Windows/Fonts/simhei.ttf', 'C:/Windows/Fonts/simkai.ttf'] if Path(p).exists()), None)
    assert font_path, 'A Chinese font is required for the study-book labels.'
    font = bpy.data.fonts.load(font_path, check_existing=True)
    mats = bpy.data.materials
    white = mats['MOL_Desk_PaintedWhite']
    oak = mats['MOL_HoneyOak']
    paper = mats['CHILD_Box_label']
    ink = mats['CHILD_Box_ink']
    covers = [mats[n] for n in ['CHILD_Box_coral', 'CHILD_Block_Blue', 'CHILD_Box_sage',
                               'MOL_Linen', 'CHILD_Box_teal', 'CHILD_Textile_Mustard']]
    old_source = scene.objects['Child_FloorBook_01']
    old_desk = scene.objects['Desk_Main']
    old_origin = old_desk.matrix_world.translation.copy()
    bpy.context.view_layer.update()
    before = {name: {'matrixWorld': [list(row) for row in scene.objects[name].matrix_world],
                     'bounds': _bounds(_tree(scene.objects[name]))} for name in OLD_ROOTS}
    # Capture every study object's world matrix because its shared parent is at
    # the room offset, not the physical table.  Only direct study children move.
    study = scene.objects['Child_Study_Root']
    study_before = {obj.name: [list(row) for row in obj.matrix_world] for obj in study.children}
    _write_text(BASELINE, {'oldRoots': before, 'studyDirectChildren': study_before,
                           'scale': SCALE, 'newDeskPosition': list(NEW_DESK_POSITION)})
    old_desk.matrix_world = (Matrix.Translation(NEW_DESK_POSITION) @
                            Matrix.Scale(SCALE, 4) @ Matrix.Translation(-old_origin) @ old_desk.matrix_world)
    # Preserve prop sizes and vertical relationships (including stacked books).
    def relocate_prop(obj):
        m = obj.matrix_world.copy()
        p = m.translation.copy()
        p.x = NEW_DESK_POSITION.x + (p.x - old_origin.x) * SCALE
        p.y = NEW_DESK_POSITION.y + (p.y - old_origin.y) * SCALE
        p.z += .080
        m.translation = p
        obj.matrix_world = m
    for obj in list(study.children):
        relocate_prop(obj)
    for name in OLD_ROOTS:
        if name.startswith('Child_Desk'):
            relocate_prop(scene.objects[name])
    backpack = scene.objects['Child_SchoolBackpack_Root']
    backpack.location.x -= .220
    bpy.context.view_layer.update()

    col = bpy.data.collections.new('38_Childhood_LDesk_Study')
    scene.collection.children.link(col)
    root = bpy.data.objects.new(ROOT_NAME, None)
    col.objects.link(root)
    root.parent = scene.objects['MOL_SharedRoom_Root']
    root['unity_additive_export'] = True
    root['kind'] = 'L-shaped writing-desk return and intensive exam-study books'
    root['replacement_source_roots_json'] = json.dumps(OLD_ROOTS)
    root['replacement_source_roots'] = json.dumps(OLD_ROOTS)
    made = []
    books = []
    book_support = []

    def mesh(name, verts, faces, mat=None, parent=root, location=(0, 0, 0)):
        data = bpy.data.meshes.new(name + '_Mesh')
        data.from_pydata(verts, [], faces)
        data.update()
        obj = bpy.data.objects.new(name, data)
        col.objects.link(obj)
        obj.parent = parent
        obj.location = location
        obj['decorative_only'] = True
        if mat:
            data.materials.append(mat)
        made.append(obj)
        return obj

    def cube(name, position, size, mat, parent=root):
        x, y, z = [v / 2 for v in size]
        verts = [(a*x, b*y, c*z) for c in (-1, 1) for b in (-1, 1) for a in (-1, 1)]
        faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4),
                 (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
        return mesh(name, verts, faces, mat, parent, position)

    def lettering(name, body, position, size, max_width, mat, parent, rotation=(0, 0, 0)):
        data = bpy.data.curves.new(name + '_Font', type='FONT')
        data.font = font
        data.body = body
        data.size = size
        data.space_line = 1.12
        data.resolution_u = 1
        temp = bpy.data.objects.new(name + '_Temporary', data)
        col.objects.link(temp)
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(temp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        assert len(me.vertices), body
        low = Vector((min(v.co.x for v in me.vertices), min(v.co.y for v in me.vertices), 0))
        high = Vector((max(v.co.x for v in me.vertices), max(v.co.y for v in me.vertices), 0))
        center = (low + high) / 2
        factor = min(1., max_width / max(high.x-low.x, .00001))
        for v in me.vertices:
            v.co = (v.co - center) * factor
        me.materials.append(mat)
        obj = bpy.data.objects.new(name, me)
        col.objects.link(obj)
        obj.parent = parent
        obj.location = position
        obj.rotation_euler = rotation
        made.append(obj)
        bpy.data.objects.remove(temp, do_unlink=True)
        bpy.data.curves.remove(data)
        return obj

    # The return meets the enlarged desktop's front edge with 4 mm overlap,
    # avoiding a visible crack.  Open legs retain the existing floor-book area.
    cube('Child_LDesk_ReturnTop', (4.09875, 2.373, TOP-.0225), (.5975, 1.354, .045), white)
    cube('Child_LDesk_ReturnFrontEdge', (4.09875, 1.697, TOP-.034), (.5975, .012, .022), oak)
    cube('Child_LDesk_ReturnInnerEdge', (3.803, 2.373, TOP-.034), (.012, 1.354, .022), oak)
    for ix, x in enumerate((3.858, 4.340)):
        for iy, y in enumerate((1.785, 2.965)):
            cube('Child_LDesk_Leg_%d%d' % (ix, iy), (x, y, (.015+TOP-.045)/2),
                 (.050, .050, TOP-.045-.015), white)
    cube('Child_LDesk_ReturnOuterApron', (4.360, 2.373, TOP-.105), (.027, 1.254, .120), white)
    cube('Child_LDesk_ReturnEndApron', (4.09875, 1.755, TOP-.105), (.5475, .027, .120), white)

    # Reuse the room's existing Synty-derived closed book geometry.
    lo = Vector([min(v.co[i] for v in old_source.data.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in old_source.data.vertices) for i in range(3)])
    span = hi-lo
    assert min(span) > 0
    normalized = [Vector([(v.co[i]-lo[i])/span[i] for i in range(3)]) for v in old_source.data.vertices]
    titles = ['语文', '数学', '英语', '物理', '化学', '生物', '错题本', '知识清单', '真题汇编',
              '模拟试卷', '作文素材', '公式手册', '英语词汇', '专题训练', '复习讲义', '重点笔记', '考前冲刺', '每日一练']

    def book(index, pos, size, cover, upright=False, angle=0, title=None):
        name = 'Child_ExamBook_%02d' % index
        data = old_source.data.copy()
        data.name = name + '_Mesh'
        for vertex, n in zip(data.vertices, normalized):
            if upright:
                # Map the old flat book thickness to X; the old cover width is Z.
                vertex.co = ((.5-n.z)*size[0], (n.y-.5)*size[1], n.x*size[2])
            else:
                vertex.co = ((n.x-.5)*size[0], (n.y-.5)*size[1], n.z*size[2])
        data.materials[0] = cover
        data.update()
        obj = bpy.data.objects.new(name, data)
        col.objects.link(obj)
        obj.parent = root
        obj.location = pos
        obj.rotation_euler.z = math.radians(angle)
        obj['decorative_only'] = True
        obj['book_title'] = title or titles[(index-1) % len(titles)]
        obj['source_asset'] = 'Reused Child_FloorBook_01 / Synty SM_Prop_Book_01 mesh'
        obj['support_z'] = pos[2]
        made.append(obj)
        books.append(obj)
        book_support.append({'name': name, 'bottom_z': pos[2], 'height': size[2], 'upright': upright})
        if upright:
            cube(name+'_SpineLabel', (0, -size[1]/2-.0004, size[2]*.57),
                 (size[0]*.76, .0012, min(.18, size[2]*.65)), paper, obj)
            lettering(name+'_Title', '\n'.join(obj['book_title']),
                      (0, -size[1]/2-.0012, size[2]*.57), .015,
                      size[0]*.62, ink, obj, (math.pi/2, 0, 0))
            # Thin identity stripes make each spine readable from a distance.
            cube(name+'_Stripe', (0, -size[1]/2-.0008, size[2]*.12),
                 (size[0]*.80, .001, .010), covers[(index+2) % len(covers)], obj)
        else:
            cube(name+'_CoverLabel', (0, 0, size[2]+.0005), (size[0]*.72, size[1]*.52, .001), paper, obj)
            lettering(name+'_Title', obj['book_title'], (0, .018, size[2]+.0012), .026,
                      size[0]*.62, ink, obj)
            lettering(name+'_Subtitle', '复习 · 训练', (0, -.035, size[2]+.0012), .013,
                      size[0]*.56, ink, obj)
        return obj

    # Eighteen vertical textbooks across the back, separated from the lamp,
    # existing left stack, pencil cup and the active writing area at the front.
    thicknesses = [.025, .032, .029, .027, .030, .024, .028, .035, .033,
                   .026, .031, .024, .028, .032, .026, .025, .030, .027]
    left = 3.255
    cursor = left
    for i, thickness in enumerate(thicknesses, 1):
        height = [.287, .312, .299, .281, .322, .294][(i-1) % 6]
        book(i, (cursor+thickness/2, 3.826, TOP+.001), (thickness, .192, height),
             covers[(i-1) % len(covers)], upright=True)
        cursor += thickness+.003
    rack_left, rack_right = left-.025, cursor+.014
    for side, x in [('L', rack_left), ('R', rack_right)]:
        cube('Child_ExamBookend_'+side, (x, 3.826, TOP+.117), (.018, .215, .232), covers[4])
        cube('Child_ExamBookendFoot_'+side, (x+(-.035 if side=='L' else .035), 3.826, TOP+.003),
             (.084, .215, .004), covers[4])
    # Eighteen workbooks in three believable uneven piles on the side return.
    index = 19
    for pile, y in enumerate((2.820, 2.390, 1.970)):
        z = TOP+.001
        for level in range(6):
            thickness = [.017, .022, .019, .026, .016, .023][(level+pile) % 6]
            width = [.294, .282, .306, .288, .297, .277][level]
            depth = [.225, .217, .230, .222, .219, .212][level]
            dx = [-.006, .005, -.004, .008, -.003, .003][level]
            angle = [-3, 1.5, -1, 3, -2, 1][level] + pile
            book(index, (4.12+dx, y, z), (width, depth, thickness),
                 covers[(index+pile) % len(covers)], angle=angle,
                 title=['模拟试卷', '真题汇编', '错题整理', '专题训练', '复习笔记', '考前冲刺'][level])
            z += thickness+.0015
            index += 1
    # A clipped paper packet on the table corner, not on the open homework.
    for i in range(4):
        cube('Child_ExamPaper_%02d' % i, (4.120+(i%2)*.003, 2.610, TOP+.001+i*.0012),
             (.220, .160, .001), paper)
    lettering('Child_ExamPaper_Title', '错题整理', (4.120, 2.646, TOP+.006), .020, .150, ink, root)
    for row in range(5):
        cube('Child_ExamPaper_Line_%02d' % row, (4.120, 2.621-row*.016, TOP+.006),
             (.168 if row%2 else .148, .0011, .0006), ink)
    cube('Child_ExamPaper_Clip', (4.120, 2.687, TOP+.007), (.046, .012, .008), covers[1])

    bpy.context.view_layer.update()
    after = {name: _bounds(_tree(scene.objects[name])) for name in OLD_ROOTS}
    new_bounds = _bounds(_tree(root))
    assert after['Desk_Main']['max'][0] < 4.675
    assert after['Desk_Main']['max'][1] < 4.125
    assert abs(after['Desk_Main']['max'][2]-TOP) < .001, after['Desk_Main']
    assert new_bounds['max'][0] < 4.675 and new_bounds['max'][1] < 4.125
    support_errors = []
    for obj in books:
        actual = _bounds([obj])['min'][2]
        if abs(actual-obj['support_z']) > .0001:
            support_errors.append([obj.name, actual, obj['support_z']])
    assert not support_errors, support_errors
    result = {'success': True, 'newRoot': ROOT_NAME, 'additiveExport': True,
              'oldRootsToReplaceInUnity': OLD_ROOTS, 'deskUniformScale': SCALE,
              'desktopHeightMeters': TOP, 'newBookCount': len(books),
              'uprightBookCount': 18, 'stackedBookCount': 18,
              'newObjectCount': len(made)+1, 'before': before, 'after': after,
              'newBounds': new_bounds, 'supportErrors': support_errors,
              'returnBoundsXY': [[3.80, 4.3975], [1.696, 3.05]],
              'bookSupport': book_support,
              'notes': ['Original props keep their sizes; translated in XY and raised 8 cm.',
                        'Floor books and chair unchanged. Backpack moved 22 cm left.',
                        'Independent Unity replacement import must hide only the listed old root subtrees.',
                        'Do not rerun 35_room_refinement after additions without updating its fixed baseline.']}
    _write_text(REPORT, result)
    return result
