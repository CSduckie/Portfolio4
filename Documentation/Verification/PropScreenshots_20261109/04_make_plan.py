import json, pathlib
ROOT=pathlib.Path('E:/Portfolio4')
QA=ROOT/'Documentation/Verification/PropScreenshots_20261109'
OUT=ROOT/'Captures/Props_640_20261109';OUT.mkdir(parents=True,exist_ok=True)
labels={
 'BuildingBlock_Cube_01':'方形积木 01','BuildingBlock_Cube_02':'方形积木 02',
 'BuildingBlock_Ramp_01':'三角积木 01','BuildingBlock_Ramp_02':'三角积木 02','BuildingBlock_Ramp_03':'三角积木 03','BubbleWand':'泡泡棒',
 'GameConsole':'游戏掌机','WeightPickup_1':'书堆 01','WeightPickup_2':'书堆 02','WeightPickup_3':'书堆 03','BaseballBat':'棒球棍','SuitcasePickup':'行李箱','GameLighter':'打火机',
 'MousePickup':'鼠标','WorkDocuments':'工作资料','AdultBaseballBatPickup':'棒球棍','AdultLighterPickup':'打火机','BookProjector_Climb':'投影笔记本－攀爬','BookProjector_Islands':'投影笔记本－浮岛',
 'InheritedBat_WalkingSupport':'拐杖','BookAnnotations':'批注书','ProjectionBlock_Long':'投影笔记本－长','ProjectionBlock_Longer':'投影笔记本－加长','Pickup_Mouse':'鼠标','Pickup_Lighter':'打火机'}
plan=[]
for level in range(1,5):
 data=json.loads((QA/f'Level{level}WallProjectionTestScene.Inventory.json').read_text(encoding='utf-8-sig'))
 rows=[]
 for item in data['items']:
  if not item['active'] or not item['path'].startswith('_Room3D/') or not item['renderers']:continue
  if not (set(item['kinds']) & {'Acquire','Move','Cane'} or item['path'].endswith('/BookAnnotations')):continue
  basename=item['path'].split('/')[-1];filename=basename+'.png'
  # Keep the inspected sample as the canonical console image.
  if basename=='GameConsole':filename='game_console.png'
  row={'level':f'Level{level:02d}','scene':data['scene'],'path':item['path'],'name':labels[basename],'id':item['itemIds'][0] if item['itemIds'] else basename,'output':f'Captures/Props_640_20261109/Level{level:02d}/{filename}','kinds':item['kinds']}
  if basename.startswith('BuildingBlock_'):row['padding']=1.28
  if basename=='SuitcasePickup' or (level==4 and basename.startswith('ProjectionBlock_')):row['viewDirection']=[1,.8,1]
  if level==3 and basename=='MousePickup':row['viewDirection']=[1,1.1,1]
  rows.append(row)
 assert len(rows)==[6,7,7,6][level-1],(level,len(rows))
 request={'scene':data['scene'],'receipt':f'Documentation/Verification/PropScreenshots_20261109/Level{level:02d}_Capture_Receipt.json','items':rows}
 (QA/f'Capture_Level{level:02d}.json').write_text(json.dumps(request,ensure_ascii=False,indent=2),encoding='utf-8')
 plan.extend(rows)
assert len(plan)==26
(OUT/'manifest.json').write_text(json.dumps({'resolution':[640,640],'scope':'可拾取、背包和任务道具','source':'Unity project MCP; latest four WallProjection scenes','items':plan},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'count':len(plan),'perLevel':[sum(r['level']==f'Level{x:02d}' for r in plan) for x in range(1,5)]}))
