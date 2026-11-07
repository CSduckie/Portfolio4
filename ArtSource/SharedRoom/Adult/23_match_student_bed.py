import bpy,json,shutil,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'BedOrientation_20261026'
def run():
 s=bpy.context.scene;assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==6
 assert not (OUT/'Changes.json').exists(),'Already applied.'
 backup=OUT/'Before';backup.mkdir(exist_ok=True)
 shutil.copy2(BASE/'MirrorOfLife_AdultOffice.blend',backup/'Adult_Revision6.blend')
 bpy.ops.wm.save_as_mainfile(filepath=str(backup/'Live_BeforeOrientation.blend'),copy=True)
 before={o.name:[list(r) for r in o.matrix_world] for o in s.objects}
 (backup/'Objects.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
 reference=json.loads((OUT/'StudentBedReference.json').read_text(encoding='utf-8'))
 bed=s.objects['Bed_Main'];oldbed=bed.matrix_world.copy();bed.matrix_world=Matrix(reference['matrixBlender'])
 slippers=s.objects['Adult_Slippers_Root'];oldslippers=slippers.matrix_world.copy()
 desired=slippers.matrix_world.copy();desired.translation=Vector((-1.55,2.5,.019));slippers.matrix_world=desired
 s['adult_room_version']=7;s['adult_layout_revision']='bed-heading-matches-student-20261026'
 s['adult_bed_orientation_report']=str(OUT/'Changes.json');s['adult_bed_orientation_reference']=reference['file']
 bpy.context.view_layer.update()
 changes={'request':'我要你参考student room来对其床的方向','revision':7,'baseRevision':6,'source':'MirrorOfLife_AdultOffice.blend','bedReference':reference,'bed':{'beforeMatrix':list(map(list,oldbed)),'afterMatrix':list(map(list,bed.matrix_world)),'deltaMatrixBlender':list(map(list,bed.matrix_world@oldbed.inverted()))},'slippers':{'beforeMatrix':list(map(list,oldslippers)),'afterMatrix':list(map(list,slippers.matrix_world))},'unchanged':'White reading desk, chair, desk props, two functional notebook positions, backward-leaning frame, architecture, mirror, work desk, animations and other pickups remain as revision 6.'}
 (OUT/'Changes.json').write_text(json.dumps(changes,ensure_ascii=False,indent=2),encoding='utf-8')
 s.objects['Room_Roof_Optional'].hide_set(True)
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
 print(json.dumps({'revision':7,'bedMatchesStudentWorldMatrix':True,'slippers':list(slippers.matrix_world.translation),'source':bpy.data.filepath}))
