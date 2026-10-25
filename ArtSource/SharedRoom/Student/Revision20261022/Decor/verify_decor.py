import bpy,json,hashlib,math
from pathlib import Path
from mathutils import Vector,Matrix
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Decor')
report=json.loads((OUT/'Decor_Manifest.json').read_text(encoding='utf-8'))
scene=bpy.context.scene;bpy.context.view_layer.update()
col=bpy.data.collections['Student_Decor_Revision'];root=bpy.data.objects['StudentV2_Decor_Root']
identity=max(abs(root.matrix_world[i][j]-(1 if i==j else 0)) for i in range(4) for j in range(4))<1e-7
checks={'rootIdentity':identity,'onlyExpectedCollection':len(scene.collection.children)==1 and scene.collection.children[0]==col,
 'allObjectsPrefixed':all(o.name.startswith('StudentV2_') for o in scene.objects),'noExternalLinkedObjects':all(o.library is None for o in scene.objects),
 'meshOrEmptyOnly':all(o.type in {'MESH','EMPTY'} for o in scene.objects),'noAnimationBindings':all(o.animation_data is None for o in scene.objects),
 'noImageTexturesNeeded':not any(n.type=='TEX_IMAGE' for m in bpy.data.materials if m.use_nodes for n in m.node_tree.nodes)}
rows=[]
for rec in report['posters']:
 r=bpy.data.objects[rec['name']];inward=(r.matrix_world.to_3x3()@Vector((0,-1,0))).normalized();toward_room=Vector((-r.location.x,-r.location.y,0)).normalized()
 faces=[]
 for o in r.children_recursive:
  if o.type!='MESH':continue
  normalmat=o.matrix_world.to_3x3().inverted().transposed()
  for p in o.data.polygons:
   vs=[o.matrix_world@o.data.vertices[i].co for i in p.vertices];center=sum(vs,Vector())/len(vs)
   area=sum((vs[i]-vs[0]).cross(vs[i+1]-vs[0]).length*.5 for i in range(1,len(vs)-1))
   if area>.8 and (center-r.matrix_world.translation).dot(inward)>.003:
    normal=(normalmat@p.normal).normalized();faces.append({'worldArea':area,'inwardNormalDot':normal.dot(inward),'frontOffset':(center-r.matrix_world.translation).dot(inward)})
 ok=any(f['inwardNormalDot']>.999 for f in faces) and inward.dot(toward_room)>.65
 rows.append({'root':r.name,'title':rec['title'],'inwardDirectionBlender':list(inward),'towardRoomDot':inward.dot(toward_room),'frontPrintFaces':faces,'frontFacesRoom':ok})
checks['all14PrintedFrontsFaceRoom']=len(rows)==14 and all(r['frontFacesRoom'] for r in rows)
floor_by_name={r['name']:r for r in report['floorProps']}
case=floor_by_name['StudentV2_Aged_ViolinCase_Root']['bounds'];case_bed_gap=case['minimumBlender'][0]-(-2.0149998664855957)
checks['caseClearOfBed']=case_bed_gap>.20
slipper_gaps=[case['minimumBlender'][1]-floor_by_name[n]['bounds']['maximumBlender'][1] for n in ['StudentV2_AdultSlipper_L','StudentV2_AdultSlipper_R']]
checks['caseClearOfNewSlippers']=min(slipper_gaps)>.40
checks['caseLargerShellColliderTags']=sum(o.get('unity_collider')=='mesh' for o in col.objects)==4
checks['exactlyFourSneakers']=report['sneakerCount']==4
checks['exactlyTwoLargerReplacementSlippers']=report['slipperCount']==2
out={'success':all(checks.values()),'checks':checks,'posters':rows,'caseToBedGapMeters':case_bed_gap,'caseToSlipperGapsMeters':slipper_gaps,
 'root':root.name,'objectCount':len(scene.objects),'moduleSha256':hashlib.sha256((OUT/'StudentDecorRevision.blend').read_bytes()).hexdigest(),
 'oldSlipperRootsToRemove':['Child_BedsideSlipper_L','Child_BedsideSlipper_R'],'sourceMutation':False}
(OUT/'Decor_Verification.json').write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'success':out['success'],'checks':checks,'caseBedGap':case_bed_gap,'caseSlipperGaps':slipper_gaps},ensure_ascii=False))
