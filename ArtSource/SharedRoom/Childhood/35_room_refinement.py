"""Idempotent room refinement; import this file, then call run(apply=True).

Draft/execution defaults are read-only. Operates only on the childhood main file,
never the shared template. Furniture keeps its dimensions and animation channels.
The persistent baseline makes width/depth absolute targets rather than multipliers.
"""
import bpy
import hashlib
import json
import math
import random
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
MAIN = BASE / 'MirrorOfLife_ChildhoodRoom.blend'
BACKUP = BASE / 'MirrorOfLife_ChildhoodRoom_PreRefinement35.blend'
TEMPLATE = BASE.parent / 'Templates/MirrorOfLife_RoomTemplate.blend'
BASELINE_TEXT = 'MOL_RoomRefinement35_Baseline'
WIDTH, DEPTH, HEIGHT = 9.35, 8.25, 3.20


def plan(scene, width=WIDTH, depth=DEPTH):
    assert width >= 8.5 and depth >= 7.5
    hx, hy = width/2, depth/2
    dx, dy = (width-8.5)/2, (depth-7.5)/2
    boxes, moves = {}, {}

    def box(name, location, dimensions):
        assert name in scene.objects, name
        boxes[name] = {'location': list(location), 'dimensions': list(dimensions)}

    def pair(name, ranges, create):
        for index, (a, b) in enumerate(ranges):
            create(name + ('.001' if index else ''), a, b)

    box('Floor_Substrate', (0,0,-.14), (width+.52,depth+.44,.28))
    box('Floor_Fascia', (0,0,-.17), (width+.56,depth+.48,.12))
    box('Wall_North', (-.05,hy+.11,1.6), (width+.54,.22,HEIGHT))
    box('Wall_East', (hx+.11,0,1.6), (.22,depth,HEIGHT))
    pair('Wall_South', [(-hx-.32,-.55),(.55,hx+.22)],
         lambda n,a,b: box(n, ((a+b)/2,-hy-.11,1.6), (b-a,.22,HEIGHT)))
    box('Wall_South_Lintel', (0,-hy-.11,2.725), (1.1,.22,.95))

    # Preserve the 3.60 x 1.95 m window aperture and its distance to the north corner.
    end = hy-.45
    start = end-3.60
    center = (start+end)/2
    pair('Wall_West_Solid', [(-hy,start),(end,hy)],
         lambda n,a,b: box(n, (-hx-.16,(a+b)/2,1.6), (.32,b-a,HEIGHT)))
    box('Wall_West_BelowWindow', (-hx-.16,center,.475), (.32,3.6,.95))
    box('Wall_West_AboveWindow', (-hx-.16,center,3.05), (.32,3.6,.30))
    box('Dado_North', (0,hy-.035,.70), (width,.05,1.40))
    box('Dado_Cap_North', (0,hy-.08,1.415), (width,.14,.06))
    box('Skirting_North', (0,hy-.08,.08), (width,.14,.14))
    box('Dado_East', (hx-.035,0,.70), (.05,depth-.14,1.40))
    box('Dado_Cap_East', (hx-.07,-.025,1.415), (.14,depth-.21,.06))
    box('Skirting_East', (hx-.07,-.025,.08), (.14,depth-.21,.14))
    pair('Dado_West_Solid', [(-hy+.07,start-.075),(end+.075,hy-.14)],
         lambda n,a,b: box(n, (-hx+.035,(a+b)/2,.70), (.05,b-a,1.40)))
    pair('Dado_Cap_West', [(-hy+.07,start-.075),(end+.075,hy-.14)],
         lambda n,a,b: box(n, (-hx+.07,(a+b)/2,1.415), (.14,b-a,.06)))
    box('Dado_UnderWindow', (-hx+.035,center,.455), (.05,3.75,.91))
    box('Skirting_West', (-hx+.07,-.025,.08), (.14,depth-.21,.14))
    for prefix, y, z, thickness, height in [
            ('Dado_South',-hy+.035,.70,.05,1.40),
            ('Dado_Cap_South',-hy+.08,1.415,.14,.06),
            ('Skirting_South',-hy+.08,.08,.14,.14)]:
        pair(prefix, [(-hx,-.68),(.68,hx)],
             lambda n,a,b: box(n, ((a+b)/2,y,z), (b-a,thickness,height)))
    box('Cornice_North', (0,hy-.06,3.03), (width,.12,.10))
    box('Cornice_South', (0,-hy+.06,3.03), (width,.12,.10))
    box('Cornice_West', (-hx+.06,-.03,3.03), (.12,depth-.18,.10))
    box('Cornice_East', (hx-.06,-.03,3.03), (.12,depth-.18,.10))
    box('Room_Roof_Optional', (-.05,0,3.28), (width+.54,depth+.44,.16))

    root = scene.objects['MOL_SharedRoom_Root']
    for obj in root.children:
        n = obj.name
        delta = None
        if n.startswith(('Window_', 'Child_WindowCurtains_', 'Child_Art_',
                         'Child_Rug_', 'Child_BedsideSlipper_')) or n in {
                'Bed_Main','Child_BedsideTable_Root','Child_BedsideAlarm_Root'}:
            delta = (-dx,dy,0)
        elif n.startswith(('Child_Box_', 'Child_Block_')) or n in {
                'Child_Cabinet_Root','Child_BubbleWand'}:
            delta = (-dx,dy,0)
        elif n.startswith(('Child_Desk', 'Child_FloorBook_', 'Child_Floor_NewBook_')) or n in {
                'Desk_Main','Chair_Desk','Child_Study_Root','Child_SchoolBackpack_Root'}:
            delta = (dx,dy,0)
        elif n in {'Child_Bookshelf_Root','Child_GameCabinet_Root','Child_PottedGrass_Root'}:
            delta = (-dx,-dy,0)
        elif n == 'Child_Wardrobe_Root':
            delta = (dx,-dy,0)
        elif n.startswith(('Door_', 'Child_Award_')) or n in {'Child_DoorClock_Root','Anchor_PlayerStart'}:
            delta = (0,-dy,0)
        elif n in {'Mirror_WallMount','Anchor_MirrorReturn'}:
            delta = (dx,0,0)
        if delta is not None:
            assert n not in boxes
            moves[n] = list(delta)
    # Window lighting follows the window; camera transforms are intentionally untouched.
    if 'Window_SoftLight' in scene.objects:
        moves['Window_SoftLight'] = [-dx,dy,0]
    unassigned = sorted(o.name for o in root.children if o.type in {'MESH','EMPTY'}
                        and o.name not in boxes and o.name not in moves
                        and o.name not in {'Floor_OakPlanks','Presentation_Ground'})
    assert not unassigned, 'Explicitly assign these top-level objects: '+str(unassigned)
    return {'originalInterior':[8.5,7.5,HEIGHT], 'targetInterior':[width,depth,HEIGHT],
            'wallOffsets':[dx,dy], 'boxes':boxes, 'moves':moves,
            'roofDefaultVisibleUnity':True, 'roofHiddenBlenderViewport':True}


def object_state(obj):
    data = {'location':list(obj.location), 'rotation':list(obj.rotation_euler),
            'scale':list(obj.scale)}
    if obj.type == 'MESH':
        data['vertices'] = [list(v.co) for v in obj.data.vertices]
    return data


def baseline(scene, recipe, create=False):
    text = bpy.data.texts.get(BASELINE_TEXT)
    if text:
        result = json.loads(text.as_string())
        assert result['sourceObjectNames'] == sorted(o.name for o in scene.objects)
        return result
    names = set(recipe['boxes']) | set(recipe['moves']) | {
        'Child_BedsideTable_Drawer','Child_Wardrobe_DrawerBox',
        'Child_GameCabinet_DrawerFront_00','Child_GameCabinet_DrawerFront_01'}
    result = {'version':1, 'sourceObjectNames':sorted(o.name for o in scene.objects),
              'objects':{n:object_state(scene.objects[n]) for n in sorted(names)}}
    if create:
        text = bpy.data.texts.new(BASELINE_TEXT)
        text.write(json.dumps(result))
    return result


def unique_mesh(obj):
    if obj.data.users > 1:
        obj.data = obj.data.copy()


def set_box(obj, target, original):
    assert obj.type == 'MESH' and max(abs(r) for r in obj.rotation_euler) < 1e-6
    assert max(abs(v-1) for v in obj.scale) < 1e-6
    vertices = original['vertices']
    lo = [min(v[i] for v in vertices) for i in range(3)]
    hi = [max(v[i] for v in vertices) for i in range(3)]
    unique_mesh(obj)
    assert len(obj.data.vertices) == len(vertices)
    for vertex, source in zip(obj.data.vertices, vertices):
        vertex.co = tuple(((source[i]-lo[i])/(hi[i]-lo[i])-.5)*target['dimensions'][i]
                          for i in range(3))
    obj.location = target['location']
    obj.data.update()


def rebuild_floor(obj, width, depth):
    # New edge boards are generated instead of stretching the furniture or widening plank seams.
    verts, faces, material_indices = [], [], []
    rng = random.Random(12)
    rows = round(18*depth/7.5)
    spacing = depth/rows
    for row in range(rows):
        y = -depth/2+(row+.5)*spacing
        cuts = sorted(set([-width/2,width/2]+[v for v in
            [-width/2-1.6+(row%2)*.8+i*1.6 for i in range(int(width/1.6)+4)]
            if -width/2<v<width/2]))
        for a,b in zip(cuts[:-1], cuts[1:]):
            x,w,d,offset = (a+b)/2,b-a-.008,spacing-.008,len(verts)
            verts.extend((x+sx*w/2,y+sy*d/2,z) for z in [-.045,.015]
                         for sx,sy in [(-1,-1),(1,-1),(1,1),(-1,1)])
            shade = rng.randrange(5)
            for face in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
                faces.append(tuple(offset+i for i in face))
                material_indices.append(shade)
    unique_mesh(obj)
    obj.data.clear_geometry()
    obj.data.from_pydata(verts,[],faces)
    assert len(obj.data.materials) == 5
    for poly,index in zip(obj.data.polygons,material_indices):
        poly.material_index = index
    obj.data.update()
    return {'rows':rows,'plankCount':len(faces)//6,'seamMetres':.008,
            'finishedBounds':[width-.008,depth-.008,.060]}


def refine_drawers(scene, states):
    # Independent drawer fronts can be fitted without widening the sliding trays.
    report = []
    for i in range(2):
        name = 'Child_GameCabinet_DrawerFront_%02d' % i
        obj = scene.objects[name]
        original = states[name]
        before = [max(v[j] for v in original['vertices'])-min(v[j] for v in original['vertices'])
                  for j in range(3)]
        # Carcass opening: x +/-.545; shelf underside z=.512; lower shelf top=.259.
        # Front bounds: x +/-.269 relative to each +/- .273 centre, z=.262..509 in cabinet.
        target = {'location':[0,-.185,.1205], 'dimensions':[.538,.025,.247]}
        set_box(obj, target, original)
        report.append({'object':name,'beforeDimensions':before,'afterDimensions':target['dimensions'],
                       'centerRevealBefore':.038,'centerRevealAfter':.008,
                       'upperRevealBefore':.019,'upperRevealAfter':.003,
                       'trayAndTravelUnchanged':True})
    report.extend(refine_integrated_fronts(scene, states))
    return report


def integrated_front_recipe(name, vertices):
    """Pure geometry operation on the measured source topology; no Blender state changes."""
    result = [list(v) for v in vertices]
    if name == 'Child_BedsideTable_Drawer':
        assert len(vertices) == 56, 'Unexpected bedside drawer topology'
        # The tray was narrowed and moved 18mm forward/11mm down by pass 28.
        # Keep all tray vertices exactly unchanged; only fit the separate front silhouette.
        panel = set(range(8,16)) | {25,26,27,28,33,34,35,36,42,43,44,45}
        handle = set(range(48,56))
        original_width = vertices[8][0]-vertices[9][0]
        assert abs(original_width-.41358685) < 1e-5
        original_back = vertices[8][1]
        # Front legs end at y=-.20476256. Keep a 3mm depth clearance behind the front.
        offset_y = -.2077625631093979-original_back
        center_x = (vertices[8][0]+vertices[9][0])/2
        for index in panel:
            result[index][0] = (vertices[index][0]-center_x)*.486/original_width
            result[index][1] += offset_y
        for index in handle:
            result[index][1] += offset_y
        changed = panel | handle
        report = {'object':name,'frontWidthBefore':original_width,'frontWidthAfter':.486,
                  'frontProjectionBefore':-.225-vertices[12][1],
                  'frontProjectionAfter':-.225-result[12][1],
                  'frontBackToLegClearance':.003,
                  'upperRevealBefore':.5321120023727417-vertices[14][2],
                  'upperRevealAfter':.5321120023727417-result[14][2]}
    elif name == 'Child_Wardrobe_DrawerBox':
        assert len(vertices) == 32, 'Unexpected wardrobe drawer topology'
        panel = {0,1,2,3,4,5,14,15}
        handle = set(range(6,14))
        assert abs(vertices[1][2]-.499) < 1e-5 and abs(vertices[0][2]-.225) < 1e-5
        # Opening x bounds are +/- .537595: retain 3mm each side.
        width = 2*(.537595-.003)
        offset_y = -.300-vertices[2][1]
        for index in panel:
            result[index][0] = vertices[index][0]*width/1.054
            result[index][1] += offset_y
            result[index][2] = .225+(vertices[index][2]-.225)*(.515-.225)/(.499-.225)
        for index in handle:
            result[index][1] += offset_y
            result[index][2] += .008
        changed = panel | handle
        report = {'object':name,'frontWidthBefore':1.054,'frontWidthAfter':width,
                  'frontHeightBefore':.274,'frontHeightAfter':.290,
                  'upperRevealBefore':.019,'upperRevealAfter':.003,
                  'sideRevealBefore':.010595,'sideRevealAfter':.003,
                  'frontPlaneBefore':vertices[2][1],'frontPlaneAfter':-.300}
    else:
        raise ValueError(name)
    untouched = set(range(len(vertices)))-changed
    assert all(result[i] == vertices[i] for i in untouched)
    report['untouchedTrayVertices'] = len(untouched)
    report['trayAndTravelUnchanged'] = True
    return result, report


def refine_integrated_fronts(scene, states):
    reports = []
    for name in ['Child_BedsideTable_Drawer','Child_Wardrobe_DrawerBox']:
        coordinates, report = integrated_front_recipe(name, states[name]['vertices'])
        obj = scene.objects[name]
        unique_mesh(obj)
        for vertex, position in zip(obj.data.vertices, coordinates):
            vertex.co = position
        obj.data.update()
        obj['front_fit_revision'] = '35: tighter visible front; internal tray and independent action endpoints retained'
        reports.append(report)
    return reports


def fit_accessible_wand(scene=None, states=None, angle_degrees=20.0):
    """Tilt only the wand from its saved baseline, fitting the actual closed red box.

    Call independently after an earlier run35, or let run35 call it after moving roots.
    Does not move the box, modify meshes, change animation state or save the blend.
    """
    scene = scene or bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom'
    assert scene.frame_current == 1 and abs(scene.frame_subframe) < 1e-7, 'Use the closed box pose at frame 1.'
    if states is None:
        baseline_text = bpy.data.texts.get(BASELINE_TEXT)
        assert baseline_text is not None, 'Apply room35 once so its original wand rotation is recorded.'
        states = json.loads(baseline_text.as_string())['objects']
    wand = scene.objects['Child_BubbleWand']
    assert wand.rotation_mode == 'XYZ'
    original_world = wand.matrix_world.copy()

    def bounds(objects):
        points = []
        depsgraph = bpy.context.evaluated_depsgraph_get()
        for obj in objects:
            if obj.type != 'MESH':
                continue
            evaluated = obj.evaluated_get(depsgraph)
            mesh = evaluated.to_mesh()
            try:
                points.extend(evaluated.matrix_world @ v.co for v in mesh.vertices)
            finally:
                evaluated.to_mesh_clear()
        assert points
        return [[min(p[axis] for p in points),max(p[axis] for p in points)] for axis in range(3)]

    meshes = [o for o in [wand,*wand.children_recursive] if o.type == 'MESH']
    before_bounds = bounds(meshes)
    try:
        # Reset the saved Euler before each tilt, so repeated calls never accumulate rotations.
        wand.rotation_euler = states[wand.name]['rotation']
        bpy.context.view_layer.update()
        baseline_world = wand.matrix_world.copy()
        origin = baseline_world.translation.copy()
        baseline_world.translation = (0,0,0)
        wand.matrix_world = (Matrix.Translation(origin)
                             @ Matrix.Rotation(math.radians(angle_degrees),4,'Y')
                             @ baseline_world)
        bpy.context.view_layer.update()
        left = bounds([scene.objects['Child_Box_04_Coral_SideL']])
        right = bounds([scene.objects['Child_Box_04_Coral_SideR']])
        lining = bounds([scene.objects['Child_Box_04_Coral_Lining']])
        front = bounds([scene.objects['Child_Box_04_Coral_Front']])
        back = bounds([scene.objects['Child_Box_04_Coral_Back']])
        lids = bounds([scene.objects['Child_BubbleBox_FlapPanel_Front'],
                       scene.objects['Child_BubbleBox_FlapPanel_Back']])
        tilted = bounds(meshes)
        placement = wand.matrix_world.copy()
        placement.translation.x += left[0][1]+.002-tilted[0][0]
        placement.translation.z += lining[2][1]+.001-tilted[2][0]
        wand.matrix_world = placement
        bpy.context.view_layer.update()
        after = bounds(meshes)
        clearances = {'left':after[0][0]-left[0][1], 'right':right[0][0]-after[0][1],
                      'bottom':after[2][0]-lining[2][1], 'closedLid':lids[2][0]-after[2][1],
                      'front':after[1][0]-front[1][1], 'back':back[1][0]-after[1][1]}
        assert abs(clearances['left']-.002) < 2e-5
        assert abs(clearances['bottom']-.001) < 2e-5
        assert min(clearances.values()) >= .0009, 'Tilted wand must remain inside the closed red box: '+str(clearances)
        wand['storage_fit'] = '20 degree world-Y tilt from baseline; 2mm inside left wall and 1mm above lining'
        return {'object':wand.name,'tiltDegreesWorldY':angle_degrees,
                'beforeBounds':before_bounds,'afterBounds':after,'clearancesMetres':clearances,
                'geometryHeight':after[2][1]-after[2][0],
                'positionWorld':list(wand.matrix_world.translation),
                'rotationEulerDegrees':[math.degrees(v) for v in wand.rotation_euler]}
    except Exception:
        wand.matrix_world = original_world
        bpy.context.view_layer.update()
        raise


def run(apply=False, save=False, width=WIDTH, depth=DEPTH):
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom'
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve(), 'Only the childhood main blend is writable.'
    assert scene.frame_current == 1, 'Evaluate closed pose frame 1 before refinement.'
    root = scene.objects['MOL_SharedRoom_Root']
    assert max(abs(root.matrix_world[i][j]-(1 if i==j else 0)) for i in range(4) for j in range(4)) < 1e-6
    recipe = plan(scene,width,depth)
    state = baseline(scene,recipe)
    drawer_plan = [integrated_front_recipe(n,state['objects'][n]['vertices'])[1]
                   for n in ['Child_BedsideTable_Drawer','Child_Wardrobe_DrawerBox']]
    recipe['integratedDrawerPlan'] = drawer_plan
    if not apply:
        return recipe
    template_hash = hashlib.sha256(TEMPLATE.read_bytes()).hexdigest()
    if not BACKUP.exists():
        bpy.ops.wm.save_as_mainfile(filepath=str(BACKUP),copy=True)
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
    states = baseline(scene,recipe,create=True)['objects']
    for name,delta in recipe['moves'].items():
        scene.objects[name].location = Vector(states[name]['location'])+Vector(delta)
    for name,target in recipe['boxes'].items():
        set_box(scene.objects[name],target,states[name])
    floor = rebuild_floor(scene.objects['Floor_OakPlanks'],width,depth)
    drawers = refine_drawers(scene,states)
    wand_fit = fit_accessible_wand(scene,states)
    roof = scene.objects['Room_Roof_Optional']
    roof.hide_set(True)
    roof.hide_render = False
    roof['default_hidden'] = False
    roof['unity_default_visible'] = True
    roof['visibility_help'] = 'Hidden only in Blender viewport for interior editing; visible in renders and Unity.'
    root['room_footprint'] = '%g x %g Unity-scale units' % (width,depth)
    root['layout_version'] = 'Childhood room refinement 35: enlarged floor, complete roof, tighter drawer fronts'
    scene['room_enclosure'] = 'Four walls, complete 16cm roof, closed door and window glazing.'
    scene['refinement35_applied'] = True
    bpy.context.view_layer.update()
    assert hashlib.sha256(TEMPLATE.read_bytes()).hexdigest() == template_hash
    report = {'success':True,'targetInterior':recipe['targetInterior'],'roofDimensions':list(roof.dimensions),
              'roofDefaultVisibleUnity':True,'movedRoots':recipe['moves'],'floor':floor,'drawers':drawers,
              'wandFit':wand_fit,
              'templateSHA256':template_hash,'backup':str(BACKUP),'saved':save}
    (BASE/'Room_Refinement35_Report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    return report


if __name__ == '__main__':
    print(json.dumps(run(),indent=2))
