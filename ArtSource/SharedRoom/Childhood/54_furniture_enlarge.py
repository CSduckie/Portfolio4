"""Incremental furniture enlargement. Preview is read-only; no Unity writes."""
import bpy, json, shutil
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT=Path('E:/Portfolio4/Documentation/Verification/ChildhoodFurnitureGlobe_20261021')
TAG='MOL_Furniture54_Report'

def tree(o): return [o,*o.children_recursive]

def bounds(objects,transforms=None):
    pts=[]
    for o in objects:
        if o.type!='MESH': continue
        m=o.matrix_world.copy()
        if transforms:
            p=o
            while p and p.name not in transforms:p=p.parent
            if p:m=transforms[p.name]@m
        pts.extend(m@v.co for v in o.data.vertices)
    lo=[min(p[i] for p in pts) for i in range(3)]
    hi=[max(p[i] for p in pts) for i in range(3)]
    return dict(min=lo,max=hi,size=[hi[i]-lo[i] for i in range(3)],center=[(hi[i]+lo[i])/2 for i in range(3)])

def affine(scale=(1,1,1),pivot=(0,0,.015),delta=(0,0,0)):
    p,d=Vector(pivot),Vector(delta)
    return Matrix.Translation(p+d)@Matrix.Diagonal((*scale,1))@Matrix.Translation(-p)

def plan():
    s=bpy.context.scene
    assert s.name=='MOL_ChildhoodBedroom' and s.frame_current==1
    b=lambda n:bounds(tree(s.objects[n]))
    transforms={};groups=[]
    def add(label,names,scale=(1,1,1),pivot=(0,0,.015),delta=(0,0,0)):
        assert not set(names)&set(transforms)
        m=affine(scale,pivot,delta)
        for n in names:transforms[n]=m.copy()
        groups.append(dict(label=label,roots=names,scaleXYZ=list(scale),pivotBlender=list(pivot),deltaBlender=list(delta)))
    bed=b('Bed_Main')
    assert abs(bed['size'][0]-2.30)<.001 and abs(bed['size'][1]-2.70)<.001
    add('Bed complete frame and textiles',['Bed_Main'],(1.10,1.15,1.10),(bed['min'][0],bed['max'][1],bed['min'][2]))
    night=b('Child_BedsideTable_Root')
    add('Nightstand and alarm',['Child_BedsideTable_Root','Child_BedsideAlarm_Root'],(1.12,)*3,(night['min'][0],night['max'][1],.015),(.25,0,0))
    add('Slippers follow bed edge',['Child_BedsideSlipper_L','Child_BedsideSlipper_R'],delta=(.23,0,0))
    rugs=[o.name for o in s.objects['MOL_SharedRoom_Root'].children if o.name.startswith('Child_Rug_')]
    assert len(rugs)==6
    add('Small rug follows new bed foot',rugs,delta=(0,-.405,0))
    shelf=b('Child_Bookshelf_Root')
    add('Bookcase with books',['Child_Bookshelf_Root'],(1.12,)*3,(shelf['min'][0],shelf['min'][1],.015))
    cabinet=b('Child_GameCabinet_Root')
    add('Game cabinet and potted grass',['Child_GameCabinet_Root','Child_PottedGrass_Root'],(1.12,)*3,(cabinet['min'][0],cabinet['min'][1],.015),(0,.1782,0))
    desk_names=json.loads((BASE/'LDesk_Study_Report.json').read_text(encoding='utf-8-sig'))['oldRootsToReplaceInUnity']+['Child_StudyExpansion_Root']
    study=bounds([o for n in desk_names for o in tree(s.objects[n])])
    pivot=(4.411250114440918,5.924750328063965,.015)
    add('L desk, study items and backpack; keep desktop height',desk_names,(1.12,1.12,1),pivot)
    chair=s.objects['Chair_Desk']
    old=chair.matrix_world.translation.copy();new=affine((1.12,1.12,1),pivot)@old
    floorbooks=[o.name for o in s.objects['MOL_SharedRoom_Root'].children if o.name.startswith(('Child_FloorBook_','Child_Floor_NewBook_'))]
    add('Chair and floor books follow the desk',['Chair_Desk']+floorbooks,delta=tuple(new-old))
    for n in transforms:
        p=s.objects[n].parent
        while p:
            assert p.name not in transforms,'Double affine '+n
            p=p.parent
    return transforms,groups

def inspect(transforms=None):
    s=bpy.context.scene
    names=['Bed_Main','Child_BedsideTable_Root','Child_BedsideAlarm_Root','Child_Bookshelf_Root','Child_GameCabinet_Root','Child_PottedGrass_Root','Desk_Main','Child_StudyExpansion_Root','Child_LDesk_ReturnTop','Child_SchoolBackpack_Root','Chair_Desk','Child_Cabinet_Root','Child_WindowCurtains_Root','Mirror_WallMount','Child_Rug_Base','Child_RoundRug_Root','Child_MusicStand_Root']
    data={n:bounds(tree(s.objects[n]),transforms) for n in names}
    b,n,t=data['Bed_Main'],data['Child_BedsideTable_Root'],data['Child_Cabinet_Root']
    gap={'curtainToBed':b['min'][0]-data['Child_WindowCurtains_Root']['max'][0],
         'bedToNightstand':n['min'][0]-b['max'][0],
         'nightstandToToyCabinet':t['min'][0]-n['max'][0],
         'bedFootToRug':b['min'][1]-data['Child_Rug_Base']['max'][1],
         'bookcaseToGameCabinet':data['Child_GameCabinet_Root']['min'][1]-data['Child_Bookshelf_Root']['max'][1],
         'deskReturnToMirror':data['Child_LDesk_ReturnTop']['min'][1]-data['Mirror_WallMount']['max'][1]}
    assert gap['curtainToBed']>.05 and gap['bedToNightstand']>.075
    assert gap['nightstandToToyCabinet']>.075 and gap['bedFootToRug']>.19
    assert gap['bookcaseToGameCabinet']>.12 and gap['deskReturnToMirror']>.28
    for name in names:
        q=data[name]
        assert q['min'][0]>-4.9088 and q['max'][0]<4.9088,name
        assert q['min'][1]>-6.1163 and q['max'][1]<6.1163,name
        assert q['min'][2]>=.01499,name
    return {'bounds':data,'clearancesMeters':gap}

def preview():
    transforms,groups=plan()
    return dict(inspect(transforms),groups=groups)

def run():
    s=bpy.context.scene
    assert bpy.data.texts.get(TAG) is None,'Already applied.'
    transforms,groups=plan(); predicted=inspect(transforms)
    OUT.mkdir(parents=True,exist_ok=True)
    path=Path(bpy.data.filepath)
    assert path.resolve()==(BASE/'MirrorOfLife_ChildhoodRoom.blend').resolve()
    backup=BASE/'MirrorOfLife_ChildhoodRoom_PreFurnitureGlobe_54.blend'
    assert not backup.exists()
    bpy.ops.wm.save_as_mainfile(filepath=str(backup),copy=True)
    matrices={o.name:[list(row) for row in o.matrix_world] for o in s.objects}
    actions=sorted(a.name for a in bpy.data.actions)
    protected={n:bounds(tree(s.objects[n])) for n in ['Mirror_WallMount','Child_MusicStand_Root','Room_Roof_Optional','Floor_OakPlanks']}
    for name,m in transforms.items():s.objects[name].matrix_world=m@Matrix(matrices[name])
    bpy.context.view_layer.update()
    result=inspect()
    assert actions==sorted(a.name for a in bpy.data.actions)
    for n,b in protected.items():assert bounds(tree(s.objects[n]))==b,n
    result.update(success=True,groups=groups,changedRoots={n:{'beforeWorldBlender':matrices[n],'afterWorldBlender':[list(r) for r in s.objects[n].matrix_world],'affineBlender':[list(r) for r in transforms[n]]} for n in transforms},protectedBounds=protected,actionsUnchanged=len(actions),sourceObjectsUnchanged=len(s.objects),backup=str(backup),bedScaleXYZ=[1.10,1.15,1.10],cabinetScale=1.12,deskScaleXYZ=[1.12,1.12,1])
    text=bpy.data.texts.new(TAG);text.write(json.dumps(result,ensure_ascii=False,indent=2))
    (OUT/'Source_Furniture_Report.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(path))
    return result
