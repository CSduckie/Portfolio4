"""Live Blender revision8: furniture replacements and household details."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031')
OLD=BASE.parent/'LifeDetails_20261029';s=bpy.context.scene
H={'__name__':'elder_home_utilities'}
p=OLD/'01_model_life_details.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)

def snap(o):
 return {'digest':H['digest'](o),'matrix':[list(v) for v in o.matrix_world],'type':o.type,'collider':o.get('unity_collider','none')}
def move_branch(root,A):
 root.matrix_world=A@root.matrix_world;bpy.context.view_layer.update()
def trans(v):return Matrix.Translation(Vector(v))
def run():
 assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==7
 assert not any(o.name.startswith('ELDERHOME_') for o in s.objects)
 BASE.mkdir(parents=True,exist_ok=True);(BASE/'QA').mkdir(exist_ok=True)
 before={o.name:snap(o) for o in s.objects}
 (BASE/'QA/Before.json').write_text(json.dumps(before,indent=2))
 # Save the full branch first; revision7 remains untouched.
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
 col=bpy.data.collections.new('Elder_HomeRevision_20261031');s.collection.children.link(col)
 root=bpy.data.objects.new('Elder_HomeRevision_Root',None);col.objects.link(root)
 H.update(P='ELDERHOME_',COL=col,ROOT=root,PARTS=[])
 box,tube,lathe,mesh,finish,book=[H[n] for n in ('box','tube','lathe','mesh','finish','book')]
 M={k:bpy.data.materials['ELDERLIFE_'+k] for k in ('Linen','Sage','SageDark','Rust','Paper','PaperEdge','Ink','Wicker','WickerDark','Leather','Ceramic','Ochre','Blue','Metal')};H['M']=M
 M['Wood']=H['material']('Wood','AB8E69');M['DarkWood']=H['material']('DarkWood','78634D')
 M['TVBlack']=H['material']('TVBlack','303B3D',.52);M['Screen']=H['material']('Screen','728D8A',.36)
 M['Fruit']=H['material']('Fruit','D6A466');M['FruitLeaf']=H['material']('FruitLeaf','637964')
 # Remove only the requested white desk, its chair and the suspended desk lamp.
 removed=[]
 for name in ['Desk_Main','Chair_Desk','Elder_DeskLamp']:
  r=s.objects[name]
  for o in reversed([r,*r.children_recursive]):removed.append(o.name);bpy.data.objects.remove(o,do_unlink=True)
 # Television cabinet, same .815 m support height as the functional projection books.
 box('ConsoleTop',(0,0,.770),(3.04,1.0,.060),M['Wood'],.012)
 box('ConsoleBottom',(0,0,.19),(2.96,.94,.05),M['Wood'],.008)
 for side in (-1,1):
  box('ConsoleSide',(side*1.455,0,.4725),(.050,.94,.515),M['Wood'],.008)
  for y in (-.34,.34):box('ConsoleFoot',(side*1.30,y,.0875),(.10,.10,.175),M['DarkWood'],.009)
 box('ConsoleBack',(0,.435,.4725),(2.86,.04,.515),M['SageDark'],.005)
 for x in (-.50,.50):box('ConsoleDivider',(x,0,.4725),(.035,.90,.515),M['Wood'],.006)
 box('CenterShelf',(0,0,.435),(.97,.91,.035),M['Wood'],.006)
 # Closed shallow side storage; open center shelves show albums and textiles.
 for side in (-1,1):
  box('CabinetDoor',(side*.985,-.462,.4725),(.905,.035,.485),M['Sage'],.009)
  for j in range(10):box('DoorReed',(side*.985-.385+j*.085,-.484,.4725),(.022,.012,.435),M['Wood'],.004)
  box('DoorHandle',(side*.64,-.505,.51),(.024,.028,.105),M['Metal'],.007)
 cabinet=finish('TVConsole_Case',(-4.30,-2.6,.015),math.pi/2);cabinet['unity_collider']='box'
 # Flat screen with splayed feet; stays behind both existing projection objects.
 box('TelevisionBody',(0,.32,1.345),(1.50,.065,.87),M['TVBlack'],.018)
 box('Display',(0,.283,1.354),(1.405,.008,.782),M['Screen'],.004)
 # Simple low-poly nature programme, no external texture dependency.
 mesh('DistantHills',[(-.697,.277,1.24),(-.40,.277,1.54),(-.08,.277,1.31),(.28,.277,1.62),(.697,.277,1.29),(.697,.277,.968),(-.697,.277,.968)],[(6,5,4,3,2,1,0)],M['Blue'])
 mesh('NearHills',[(-.697,.274,1.11),(-.40,.274,1.31),(.02,.274,1.12),(.36,.274,1.37),(.697,.274,1.16),(.697,.274,.968),(-.697,.274,.968)],[(6,5,4,3,2,1,0)],M['SageDark'])
 sun=lathe('ScreenSun',(0,0,0),[(.060,0),(.060,.002)],M['Paper'],16);sun.rotation_euler=(math.pi/2,0,0);sun.location=(-.44,.271,1.63)
 for side in (-1,1):
  tube('TVStand',[(side*.46,.32,.93),(side*.56,.25,.81)],.016,M['TVBlack'],8)
  box('TVFoot',(side*.56,.31,.808),(.18,.18,.016),M['TVBlack'],.005)
 box('PowerIndicator',(.63,.281,.934),(.012,.003,.004),M['Sage'],.001)
 finish('Television',(-4.30,-2.6,.015),math.pi/2)
 # Stored photo albums in the center cabinet shelf.
 for i,c in enumerate((M['Rust'],M['Sage'],M['Blue'])):book('PhotoAlbum',.36,.30,.038,c,z=.212+i*.040,x=-.21,y=-.12,angle=(i-1)*.025)
 finish('TVConsole_Albums',(-4.30,-2.6,.015),math.pi/2)
 box('LinenStorageBox',(.23,-.06,.31),(.35,.42,.19),M['Linen'],.014)
 box('StorageLid',(.23,-.06,.408),(.365,.43,.018),M['Linen'],.007)
 box('StorageLabel',(.23,-.275,.32),(.11,.005,.035),M['Paper'],.003)
 finish('TVConsole_StorageBox',(-4.30,-2.6,.015),math.pi/2)
 box('Receiver',(0,-.05,.493),(.38,.24,.080),M['TVBlack'],.008)
 box('ReceiverFront',(0,-.174,.493),(.34,.009,.055),M['Ink'],.003)
 for i in range(3):box('ReceiverKey',(.07+i*.04,-.180,.493),(.015,.003,.013),M['Metal'],.003)
 finish('TVConsole_Receiver',(-4.30,-2.6,.015),math.pi/2)
 # Tissue box on the free end of the TV cabinet, clear of functional books.
 box('TissueBox',(0,0,.055),(.23,.14,.11),M['Linen'],.014)
 box('TissueOpening',(0,0,.111),(.13,.025,.002),M['Leather'],.006)
 tissuePaper=mesh('Tissue',[(0,-.01,.11),(-.055,-.015,.17),(-.04,.007,.205),(.045,.012,.198),(.055,-.006,.154),(.015,.008,.111)],[(0,1,2,3,4,5)],M['Paper'])
 mod=tissuePaper.modifiers.new('Paper thickness','SOLIDIFY');mod.thickness=.0015;bpy.context.view_layer.objects.active=tissuePaper;bpy.ops.object.modifier_apply(modifier=mod.name)
 tissue=finish('TVConsole_TissueBox',(-4.09,-3.91,.815),math.pi/2)
 # The alarm face used to point into the wall. Turn the whole clock 180 degrees.
 clock=s.objects['Elder_BedsideClock'];c=clock.matrix_world.translation.copy()
 move_branch(clock,trans(c)@Matrix.Rotation(math.pi,4,'Z')@trans(-c))
 # Broader circular tea table. Keep original cups and teapot at natural scale.
 tea=s.objects['Elder_TeaTable_Root'];oldCenter=tea.matrix_world.translation.copy();center=Vector((1.35,-4.70,.015))
 move_branch(tea,trans(center-oldCenter));scale=trans(center)@Matrix.Diagonal((1.10/.76,1.10/.76,1,1))@trans(-center)
 for o in tea.children:
  if o.type=='MESH' and o.name.startswith('Elder_TeaTable_'):o.matrix_world=scale@o.matrix_world
 paper=s.objects['ELDERLIFE_Reading_FoldedPaper'];paper.matrix_world=trans(center-oldCenter)@paper.matrix_world
 bpy.context.view_layer.update()
 # Small fruit plate, two oranges and a TV remote make the seating area lived in.
 lathe('FruitPlate',(0,0,0),[(.115,0),(.135,.012),(.139,.028),(.131,.034),(.118,.019),(.018,.014)],M['Ceramic'],20)
 for i,(x,y) in enumerate(((-.045,-.005),(.046,.018))):
  lathe('Orange',(x,y,.017),[(.018,0),(.045,.015),(.054,.044),(.042,.073),(.015,.085)],M['Fruit'],12)
  tube('OrangeStem',[(x,y,.099),(x+.004,y,.107)],.003,M['DarkWood'])
  mesh('OrangeLeaf',[(x,y,.105),(x+.04,y+.008,.11),(x+.014,y+.017,.107)],[(0,1,2)],M['FruitLeaf'])
 finish('TeaTable_FruitPlate',(1.56,-4.53,.635))
 box('RemoteBody',(0,0,.012),(.055,.165,.024),M['TVBlack'],.012)
 box('RemotePower',(0,.055,.027),(.013,.013,.006),M['Rust'],.003)
 for row in range(4):
  for side in (-1,1):box('RemoteKey',(side*.013,.029-row*.022,.026),(.016,.012,.005),M['Linen'],.002)
 finish('TeaTable_Remote',(1.31,-4.33,.635),-.18)
 # Bigger computer desk, anchored at its existing back-right wall corner.
 anchor=Vector((4.80325,6.015,.015));A=trans(anchor)@Matrix.Diagonal((2.90/2.25,1.00/.80,1,1))@trans(-anchor)
 move_branch(s.objects['Elder_ComputerDesk_Frame'],A)
 move_branch(s.objects['Elder_ComputerDesk_Equipment'],trans((-.325,-.08,0)))
 move_branch(s.objects['Elder_ComputerDesk_Chair'],trans((-.325,-.18,0)))
 move_branch(s.objects['Elder_ComputerDesk_Tower'],trans((-.53,0,0)))
 for n in ('Notebook','FlipCalendar','PencilPot'):
  o=s.objects['ELDERLIFE_ComputerDesk_'+n];o.matrix_world=trans((-.54,0,0))@o.matrix_world
 # Traditional wooden hook-handled cane. Retain original gameplay root and pivot.
 caneRoot=s.objects['Elder_Functional_InheritedBat'];retiredBat=[]
 for o in list(caneRoot.children_recursive):retiredBat.append(o.name);bpy.data.objects.remove(o,do_unlink=True)
 lathe('CaneRubberFoot',(0,0,0),[(.025,0),(.029,.006),(.028,.027),(.019,.039)],M['TVBlack'],12)
 tube('CaneShaft',[(0,0,.027),(0,0,.82)],.014,M['DarkWood'],12)
 for z in (.055,.74):lathe('CaneCollar',(0,0,z),[(.017,0),(.017,.013)],M['Metal'],12)
 pts=[(.065+.065*math.cos(t),0,.82+.065*math.sin(t)) for t in [math.pi-j*math.pi/14 for j in range(15)]]
 tube('CaneHook',pts,.023,M['Wood'],12)
 # Wrist strap hangs down from the curved grip.
 tube('WristLoop',[(.115,.008,.825),(.13,.018,.76),(.10,.020,.71),(.073,.012,.76),(.075,0,.84)],.004,M['Leather'],6)
 cane=finish('WalkingCane');cane.data.transform(trans((-.9867499,-5.3999996,.015))@Matrix.Rotation(-.30,4,'Y'))
 world=cane.matrix_world.copy();cane.parent=caneRoot;cane.matrix_world=world;cane['elder_export_exclude']=True
 caneRoot['visual_model']='curved wooden walking cane';caneRoot['item_id']='baseball_bat'
 # A low upholstered footrest fits between the rocking chair and tea table.
 box('FootstoolSeat',(0,0,.29),(.46,.48,.12),M['Sage'],.044)
 box('FootstoolApron',(0,0,.205),(.40,.42,.07),M['Wood'],.009)
 for x in (-.15,.15):
  for y in (-.16,.16):box('FootstoolLeg',(x,y,.10),(.055,.055,.20),M['Wood'],.009)
 stool=finish('Reading_Footstool',(2.27,-4.80,.015),0);stool['unity_collider']='box'
 # Thermos placed beside the albums on the TV cabinet's upper open shelf.
 lathe('Thermos',(0,0,0),[(.053,0),(.058,.012),(.058,.20),(.040,.22),(.038,.245)],M['Blue'],16)
 lathe('ThermosCap',(0,0,.245),[(.043,0),(.043,.035)],M['Linen'],16)
 tube('ThermosHandle',[(.05,0,.22),(.085,0,.20),(.088,0,.10),(.053,0,.075)],.009,M['TVBlack'],8)
 finish('TVConsole_Thermos',(-4.31,-2.91,.4675))
 # Final source audit and export selection: only requested changes are marked.
 s.frame_set(1);bpy.context.view_layer.update()
 afterNames=set(s.objects.keys());changed=[];unchanged=[]
 for name,record in before.items():
  if name not in afterNames:continue
  (unchanged if H['digest'](s.objects[name])==record['digest'] else changed).append(name)
 added=sorted(afterNames-set(before));removedAll=sorted(set(before)-afterNames)
 report={'revision':8,'oldObjects':len(before),'currentObjects':len(s.objects),'removedObjects':removedAll,'changedObjects':sorted(changed),'unchangedObjects':len(unchanged),'addedObjects':added,'caneRootUnmoved':True,'tvSupportHeight':.815,'teaTableDiameter':1.10,'computerDeskWidth':2.90,'computerDeskDepth':1.00,'computerDeskHeight':.7952,'caneTiltDegrees':math.degrees(.30)}
 (BASE/'QA/Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
 s['elder_room_revision']=8;s['elder_home_revision']='TV console, cane, enlarged tables, facing clock and household details'
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
 print(json.dumps({k:v for k,v in report.items() if k not in ('removedObjects','changedObjects','addedObjects')}))
if __name__=='__main__':run()
