"""Revision 4: restage original desks into corners; enlarge only suitcase visual.

Run on saved revision 3. The original template and rev3 backup stay unchanged.
"""
import bpy, json, math, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=Path('E:/Portfolio4/Documentation/Verification/AdultCorner_20261023')

def main():
    s=bpy.context.scene
    assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==3
    s.frame_set(1);bpy.context.view_layer.update()
    ns={'__name__':'template_fingerprint_helpers'}
    exec(compile((BASE/'10_template_rebase.py').read_text(encoding='utf8'),'template_helpers','exec'),ns)
    fingerprint,bounds=ns['fingerprint'],ns['bounds']
    old_report=json.loads((OUT.parent/'AdultTemplate_20261023/Template_Rebase_Report.json').read_text(encoding='utf8'))
    assert hashlib.sha256(Path(old_report['templateFile']).read_bytes()).hexdigest()==old_report['templateSHA256']
    snapshot={o.name:{'matrixWorldBlender':[list(r) for r in o.matrix_world], 'boundsBlender':bounds([o,*o.children_recursive])} for o in s.objects if o.type in {'MESH','EMPTY'}}
    changes=[]
    def move(names,delta):
        for name in names:
            o=s.objects[name];o.matrix_world=Matrix.Translation(Vector(delta))@o.matrix_world
            changes.append({'sourceName':name,'worldDeltaBlender':list(delta)})
        bpy.context.view_layer.update()

    move(['Desk_Main','Chair_Desk','Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands'],(-1,0,0))
    # Rotate the articulated lamp toward the room rather than through the dado.
    lamps=[o for o in s.objects if o.name.startswith('Adult_ReadingLamp_')]
    matrices={o:o.matrix_world.copy() for o in lamps}
    lamp_delta=Matrix.Translation((-6.13,-.60,.822))@Matrix.Rotation(math.pi,4,'Z')@Matrix.Translation((5.13,.75,-.822))
    for o in lamps:o.matrix_world=lamp_delta@matrices[o]
    changes.append({'sourceGroup':'Adult_ReadingLamp_*','matrixDeltaBlender':[list(r) for r in lamp_delta]})
    bpy.context.view_layer.update()
    move(['Adult_WorkDesk_Root','Adult_OfficeChair','Adult_Pickup_mouse','Adult_Pickup_work_documents'],(0,2.265,0))
    # Main desk reaches the back corner. The side return is inset 25 cm to
    # clear the existing mirror frame without scaling any furniture geometry.
    work=s.objects['Adult_WorkDesk_Root'];dress=s.objects['Adult_WorkDesk_Dressing']
    side=[o.name for o in work.children if o.name=='Adult_WorkDesk_ReturnTop' or o.name.startswith(('Adult_WorkPedestal_','Adult_WorkDesk_Drawer_'))]
    side += [o.name for o in dress.children if o.name.startswith('Adult_Return_')]
    assert len(side)==20,side
    move(side,(0,-.25,0))
    # Trim the hidden fascia to end just before the repositioned pedestal.
    apron=s.objects['Adult_WorkDesk_FrontApron'];apron.scale.x*=2.58/2.83
    move([apron.name],(0,-.125,0))
    for i,delta in [(0,(-1,0,0)),(1,(0,2.265,0))]:
        names=[o.name for o in s.objects if o.name.startswith('Adult_PendantCable_'+str(i)) or o.name in ['Adult_PendantHousing_'+str(i),'Adult_PendantDiffuser_'+str(i)]]
        move(names,delta)
    move(['Preview_DeskFill'],(0,2.265,0))
    case=s.objects['Adult_Pickup_suitcase']
    root_matrix=case.matrix_world.copy()
    floor_center=Vector((root_matrix.translation.x,root_matrix.translation.y,0))
    resize=Matrix.Translation(floor_center)@Matrix.Diagonal((1.2,1.2,1.2,1))@Matrix.Translation(-floor_center)
    for child in case.children:child.matrix_world=resize@child.matrix_world
    bpy.context.view_layer.update()
    assert max(abs(case.matrix_world[i][j]-root_matrix[i][j]) for i in range(4) for j in range(4))<1e-6
    case_bounds=bounds([case,*case.children_recursive]);assert abs(case_bounds['min'][2])<1e-5

    positions=json.loads(s['adult_functional_positions'])
    for key in ['book_climb','book_islands']:positions[key]['x']-=1
    for key in ['mouse','work_documents']:positions[key]['z']+=2.265
    s['adult_functional_positions']=json.dumps(positions)
    s['adult_room_version']=4;s['adult_layout_revision']='template-desks-in-corners'
    s['adult_previous_revision_folder']='Revision_BeforeCorner'
    s['adult_inheritance_report']='Documentation/Verification/AdultCorner_20261023/Template_Rebase_Report.json'
    # Detail cameras follow furniture. Interior/overview remain shared views.
    move(['Preview_WorkDesk'],(0,2.265,0));move(['Preview_Reading'],(-1,0,0))
    bpy.context.view_layer.update()
    report=old_report.copy();report['revision']=4;report['layoutRevision']=s['adult_layout_revision']
    for item in report['objects']:
        o=s.objects[item['finalName']];h=fingerprint(o)
        assert h==item['before']['hashes'],(o.name,'Template data changed')
        item['after']={'matrixWorld':[list(r) for r in o.matrix_world],'bounds':bounds([o]),'hashes':h}
    (OUT/'Template_Rebase_Report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    touched=set(c['sourceName'] for c in changes if 'sourceName' in c)
    touched.update(o.name for o in lamps);touched.add(case.name)
    detail={'revision':4,'baseline':'Revision_BeforeCorner','changes':changes,
      'suitcaseVisualFactor':1.2,'suitcaseGroundY':0,'suitcaseRootUnchanged':True,
      'suitcaseBoundsBlender':case_bounds,'functionalPositionsUnity':positions,
      'objects':[{'name':name,'before':snapshot[name],'after':{'matrixWorldBlender':[list(r) for r in s.objects[name].matrix_world], 'boundsBlender':bounds([s.objects[name],*s.objects[name].children_recursive])}} for name in sorted(touched) if name in snapshot],
      'templateMeshCount':94,'templateDataUnchanged':True}
    (OUT/'Corner_Adjustment_Report.json').write_text(json.dumps(detail,ensure_ascii=False,indent=2),encoding='utf8')
    s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
    s.camera=s.objects['Preview_Interior'];s.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
    print(json.dumps({'revision':4,'returnRoots':side,'functionalPositionsUnity':positions,'suitcaseBoundsBlender':case_bounds}))

if __name__=='__main__':main()
