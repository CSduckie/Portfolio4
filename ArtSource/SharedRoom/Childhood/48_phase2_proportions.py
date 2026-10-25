"""One-time measured room/furniture refinement, preserving calibrated mirror/props.

All changes are world affine transforms of complete assemblies. Meshes, local
hinges, drawer curves and material assignments are preserved. preview() is read
only. run() requires the latest bed/PS/frame passes and creates a source backup.
"""
import bpy
import json
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodPhase2_20261021')
BASELINE = 'MOL_Phase2_48_Baseline'
REPORT = 'MOL_Phase2_48_Report'
FLOOR = .015
ROOM_SCALE = 1.05
DX, DY = 9.35*.05/2, 11.65*.05/2


def tree(root):
    return [root, *root.children_recursive]


def bounds(objects, transforms=None):
    points = []
    for obj in objects:
        if obj.type != 'MESH':
            continue
        matrix = obj.matrix_world
        if transforms:
            ancestor = obj
            while ancestor and ancestor.name not in transforms:
                ancestor = ancestor.parent
            if ancestor:
                matrix = transforms[ancestor.name] @ matrix
        points += [matrix @ v.co for v in obj.data.vertices]
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)],
            'center': [(hi[i]+lo[i])/2 for i in range(3)]}


def affine(scale=1, pivot=(0,0,FLOOR), delta=(0,0,0)):
    p, d = Vector(pivot), Vector(delta)
    return Matrix.Translation(p+d) @ Matrix.Scale(scale,4) @ Matrix.Translation(-p)


def write_text(name, data):
    t = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    t.clear()
    t.write(json.dumps(data,ensure_ascii=False,indent=2))


def plan():
    s = bpy.context.scene
    assert s.name == 'MOL_ChildhoodBedroom' and s.frame_current == 1
    assert bpy.data.texts.get('MOL_BedRefinement45_Report')
    assert bpy.data.texts.get('MOL_PSRepair46_Report')
    assert bpy.data.texts.get('MOL_MirrorFrame47_Report')
    root = s.objects['MOL_SharedRoom_Root']
    top = {o.name:o for o in root.children}
    transforms, groups = {}, []

    def register(label, names, scale=1, pivot=(0,0,FLOOR), delta=(0,0,0), matrix=None):
        names = list(names)
        assert names and all(n in s.objects for n in names), label
        assert not set(names).intersection(transforms), label
        m = affine(scale,pivot,delta) if matrix is None else matrix
        for n in names:
            transforms[n] = m.copy()
        groups.append({'label':label,'roots':names,'scale':scale,'pivotBlender':list(pivot),
                       'deltaBlender':list(delta),'affineBlender':[list(r) for r in m]})
        return m

    architectural = [n for n in top if n.startswith(('Floor_', 'Wall_', 'Dado_', 'Skirting_',
                            'Cornice_', 'Window_', 'Door_')) or n in {'Room_Roof_Optional',
                            'Child_WindowCurtains_Root', 'Child_DoorClock_Root'} or
                            n.startswith(('Child_Award_', 'Child_Art_'))]
    register('Architecture, window, curtains, door and wall decorations',architectural,ROOM_SCALE)
    register('Calibrated mirror: translate to the new east wall only',['Mirror_WallMount'],delta=(DX,0,0))
    register('Player reference start',['Anchor_PlayerStart'],delta=(0,-DY,0))
    register('Mirror return reference',['Anchor_MirrorReturn'],delta=(DX,0,0))
    register('Keep enlarged bed and slippers',['Bed_Main','Child_BedsideSlipper_L','Child_BedsideSlipper_R'],delta=(-.20,DY,0))
    # .20 instead of DX leaves 5.4cm at the curtain and separates the inner sill.
    n = s.objects['Child_BedsideTable_Root']
    b = bounds(tree(n))
    register('Bedside table and alarm',['Child_BedsideTable_Root','Child_BedsideAlarm_Root'],1.10,
             (n.matrix_world.translation.x,b['max'][1],FLOOR),(-.20,DY,0))
    n = s.objects['Child_Cabinet_Root']; b = bounds(tree(n))
    toy_names = ['Child_Cabinet_Root']+[name for name in top if name.startswith('Child_Box_')]
    toy = register('Toy cupboard and its boxes',toy_names,1.10,
                   (n.matrix_world.translation.x,b['max'][1],FLOOR),(0,DY,0))
    # Keep physical puzzle props and their gameplay footprints fixed. Move each
    # bottom-centre with its shelf, retaining its original dimensions.
    for name in [n for n in top if n.startswith('Child_Block_')]+['Child_BubbleWand']:
        b = bounds(tree(s.objects[name]))
        contact = Vector((b['center'][0],b['center'][1],b['min'][2]))
        register('Protected puzzle prop: '+name,[name],delta=toy@contact-contact)
    n=s.objects['Child_Bookshelf_Root']; b=bounds(tree(n))
    register('Open bookcase with books',['Child_Bookshelf_Root'],1.10,
             (b['min'][0],n.matrix_world.translation.y,FLOOR),(-DX,-DY-.10,0))
    n=s.objects['Child_GameCabinet_Root']; b=bounds(tree(n))
    register('Game cabinet, consoles and plant',['Child_GameCabinet_Root','Child_PottedGrass_Root'],1.10,
             (b['min'][0],n.matrix_world.translation.y,FLOOR),(-DX,-DY+.06,0))
    n=s.objects['Child_Wardrobe_Root']; b=bounds(tree(n))
    register('Wardrobe with every clothes stack',['Child_Wardrobe_Root','Child_AdditionalClothes_Root'],1.10,
             (b['max'][0],b['min'][1],FLOOR),(DX,-DY,0))
    n=s.objects['Child_AwardsDisplay_Root']; b=bounds(tree(n))
    register('Glass trophy cabinet and wall certificates',['Child_AwardsDisplay_Root'],1.10,
             (n.matrix_world.translation.x,b['min'][1],FLOOR),(-.10,-DY,0))
    register('Keep violin and case size',['Child_ViolinCase_Root'],delta=(0,-DY,0))
    desk_names=json.loads((BASE/'LDesk_Study_Report.json').read_text(encoding='utf-8-sig'))['oldRootsToReplaceInUnity']
    register('Keep 88cm desk height and existing study props',desk_names+['Child_StudyExpansion_Root'],delta=(DX,DY,0))
    n=s.objects['Chair_Desk']; b=bounds(tree(n))
    register('Desk chair to 45cm seat',['Chair_Desk'],1.15,
             (n.matrix_world.translation.x,n.matrix_world.translation.y,b['min'][2]),(DX,DY-.04,0))
    for name in [n for n in top if n.startswith(('Child_FloorBook_', 'Child_Floor_NewBook_'))]:
        register('Floor books follow the chair: '+name,[name],delta=(DX,DY-.04,0))
    rug_names=[n for n in top if n.startswith('Child_Rug_')]
    b=bounds([obj for n in rug_names for obj in tree(s.objects[n])])
    register('Bedside printed rug',rug_names,1.10,(b['center'][0],b['center'][1],FLOOR),(-.20,DY-.08,0))
    register('Central round rug',['Child_RoundRug_Root'],1.10)
    register('Ceiling tube follows architecture',['Child_CeilingTube_Root'],ROOM_SCALE)
    if 'Window_SoftLight' in s.objects:
        register('Blender preview window light',['Window_SoftLight'],ROOM_SCALE)
    untouched={'Child_RoomDecor_Root','Presentation_Ground'}
    assert set(top)-set(transforms)==untouched, set(top)-set(transforms)
    for name in transforms:
        p=s.objects[name].parent
        while p:
            assert p.name not in transforms, 'Double affine: '+name
            p=p.parent
    return transforms,groups


def inspect(transforms):
    s=bpy.context.scene
    get=lambda name:bounds(tree(s.objects[name]),transforms)
    checks={n:get(n) for n in ['Bed_Main','Desk_Main','Chair_Desk','Child_BedsideTable_Root',
                'Child_Cabinet_Root','Child_Bookshelf_Root','Child_GameCabinet_Root',
                'Child_Wardrobe_Root','Child_AwardsDisplay_Root','Child_ViolinCase_Root',
                'Mirror_WallMount','Mirror_Surface','Room_Roof_Optional','Floor_OakPlanks',
                'Child_WindowCurtains_Root','Child_RoundRug_Root','Child_LDesk_ReturnTop']}
    bed,night,toy=[checks[n] for n in ['Bed_Main','Child_BedsideTable_Root','Child_Cabinet_Root']]
    gaps={'curtainToBedX':bed['min'][0]-checks['Child_WindowCurtains_Root']['max'][0],
          'bedToBedsideX':night['min'][0]-bed['max'][0],
          'bedsideToToyX':toy['min'][0]-night['max'][0],
          'bookshelfToGameCabinetY':checks['Child_GameCabinet_Root']['min'][1]-checks['Child_Bookshelf_Root']['max'][1],
          'mirrorToDeskY':checks['Child_LDesk_ReturnTop']['min'][1]-checks['Mirror_WallMount']['max'][1],
          'wardrobeToMirrorY':checks['Mirror_WallMount']['min'][1]-checks['Child_Wardrobe_Root']['max'][1]}
    assert gaps['curtainToBedX']>.025 and gaps['bedToBedsideX']>.055, gaps
    assert gaps['bedsideToToyX']>.30 and gaps['bookshelfToGameCabinetY']>.12, gaps
    assert gaps['mirrorToDeskY']>.25 and gaps['wardrobeToMirrorY']>.8, gaps
    hx,hy=9.35*ROOM_SCALE/2,11.65*ROOM_SCALE/2
    for name in ['Bed_Main','Desk_Main','Chair_Desk','Child_BedsideTable_Root','Child_Cabinet_Root',
                 'Child_Bookshelf_Root','Child_GameCabinet_Root','Child_Wardrobe_Root',
                 'Child_AwardsDisplay_Root','Child_ViolinCase_Root']:
        b=checks[name]
        assert b['min'][0]>-hx and b['max'][0]<hx and b['min'][1]>-hy and b['max'][1]<hy,(name,b)
        assert b['min'][2]>=FLOOR-.00001,(name,b)
    mirror=checks['Mirror_Surface']
    assert abs(mirror['size'][1]-6.72)<.00001 and abs(mirror['size'][2]-3.70)<.00001
    assert abs(mirror['min'][2]-FLOOR-.15)<.00001
    assert abs(checks['Floor_OakPlanks']['max'][2]-FLOOR)<.00001
    assert abs(checks['Room_Roof_Optional']['min'][2]-(FLOOR+(4.5-FLOOR)*ROOM_SCALE))<.00001
    return {'bounds':checks,'clearancesMeters':gaps,'roomWidthDepth':[hx*2,hy*2],
            'finishedFloorZ':FLOOR,'ceilingZ':FLOOR+(4.5-FLOOR)*ROOM_SCALE,
            'clearHeight':(4.5-FLOOR)*ROOM_SCALE}


def preview():
    transforms,groups=plan()
    return dict(inspect(transforms),groups=groups)


def run(save=True):
    s=bpy.context.scene
    if bpy.data.texts.get(REPORT):
        return dict(json.loads(bpy.data.texts[REPORT].as_string()),alreadyApplied=True)
    assert not bpy.data.texts.get(BASELINE), 'Partial phase2: restore backup before retry.'
    transforms,groups=plan()
    predicted=inspect(transforms)
    backup=BASE/'MirrorOfLife_ChildhoodRoom_PrePhase2_48.blend'
    if not backup.exists(): bpy.ops.wm.save_as_mainfile(filepath=str(backup),copy=True)
    before={name:[list(r) for r in s.objects[name].matrix_world] for name in transforms}
    before_actions=sorted(a.name for a in bpy.data.actions)
    before_meshes={o.name:{'vertices':len(o.data.vertices),'materialIndices':[p.material_index for p in o.data.polygons]}
                   for o in s.objects if o.type=='MESH'}
    baseline={'matrices':before,'groups':groups,'sceneObjects':sorted(o.name for o in s.objects),
              'actionNames':before_actions,'sourceFrame':s.frame_current}
    write_text(BASELINE,baseline)
    for name,matrix in transforms.items():
        s.objects[name].matrix_world=matrix@Matrix(before[name])
    bpy.context.view_layer.update()
    after=inspect(None)
    assert before_actions==sorted(a.name for a in bpy.data.actions)
    assert baseline['sceneObjects']==sorted(o.name for o in s.objects)
    for name,rec in before_meshes.items():
        obj=s.objects[name]
        assert rec['vertices']==len(obj.data.vertices)
        assert rec['materialIndices']==[p.material_index for p in obj.data.polygons]
    changed={name:{'beforeWorldBlender':before[name],
                   'afterWorldBlender':[list(r) for r in s.objects[name].matrix_world],
                   'affineBlender':[list(r) for r in transforms[name]]} for name in transforms}
    report=dict(after,success=True,groups=groups,changedRoots=changed,
                cabinetScale=1.10,chairScale=1.15,architectureScale=ROOM_SCALE,
                bedAndDeskAndPuzzleSizesPreserved=True,actionsUnchanged=before_actions,
                meshTopologyAndMaterialAssignmentsUnchanged=True,backup=str(backup))
    s['phase2_room_scale']=ROOM_SCALE
    s.objects['MOL_SharedRoom_Root']['room_footprint']='9.8175 x 12.2325 m'
    s.objects['MOL_SharedRoom_Root']['room_height']=after['clearHeight']
    write_text(REPORT,report)
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/'Source_Phase2_Report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    if save: bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ChildhoodRoom.blend'))
    return report
