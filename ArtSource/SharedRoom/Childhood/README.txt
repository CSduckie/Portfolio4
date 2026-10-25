儿童阶段房间 / 当前交付更新：2026-10-21（美国东部时间）

最新状态：儿童房与 template 的床已再次加长到3.70m并保存，已同步Unity Level1TestScene，15项检查全部通过。
新增谱架：儿童房琴盒旁的独立深灰金属折叠谱架，向墙倾斜12度，高约1.28m。
按实际蓝色墙裙表面定位，保留8mm净距；脚架与踢脚线无交叠。
谱架与琴盒横向净距约8.6cm，与衣柜约28.5cm，模板不加入此儿童道具。
源脚本52_music_stand.py，独立导出UnityMusicStand，不重复导入整套家具。
建筑围绕完成地板等比例放大 5%，净宽 9.8175m、净深 12.2325m、净高 4.70925m。
完成地板 Z=.015，屋顶底 Z=4.72425；屋顶在 Unity/渲染显示，在 Blender 视口隐藏。
最新床尺寸：宽2.53×长3.700m，含床头总高1.181804m；本次由3.400m再加长30cm，宽高和床头后缘不动。
床前六个小地垫部件再次向床尾方向平移30cm，保留原约19.54cm净距；其余物件位置不变。
床加长源脚本59_bed_length.py；模板同步脚本Templates/59_template_bed_length.py，均保留PreBedLength59修改前备份。
本次床验证记录：Documentation/Verification/ChildhoodBedLength370_20261021。
书柜、床头柜、游戏机柜在上一版基础上整体+12%，书及柜内游戏机随组同步。
L形书桌长宽+12%，桌面离地高.88m保留；背包及书桌用品同步横向比例，椅子/地面书本平移跟随。
植物旁新增桌面地球仪：总高.45m，世界占地约.235×.281m，与植物净距.164m。
地球仪沿用项目已有Synty PolygonTown Globe（272三角形）及原图集材质，无新增玩法/动画。
上一轮家具与地球仪导入两份既有FBX与三个布局manifest；本次床加长仅更新Static FBX和Room_Layout.json，保留GUID与全部15个独立开合绑定。
琴盒、谱架修正位置、积木实体、人物/视点/镜面、2D、Level02、灯光和降噪配置保持不变。
镜面保持 6.72×3.70m，镜框外轮廓 7.14×4.00m，镜面离完成地板 .15m。
Blender 镜面几何中心 (4.66325,-.45,2.015)，Unity 为 (4.66325,2.015,-.45)。
人物身高 1.75m、局部视点 1.65m；实际落地眼高为地板以上 1.73m，遵循 Level02 校准。
PS 手柄左侧十字键旁错误黑色三角面已修复；小提琴及弓的 41 个部件不描边。
15 个开合组件保留独立动画；衣柜和玩具柜各两门一次 E 联动，抽屉独立。
上一轮源脚本54_furniture_enlarge.py、55_tabletop_globe.py、56_export_furniture_delta.py；
模板仅同步原有床和基础书桌：Templates/56_template_furniture_sync.py。
上一轮36项验收及截图：Documentation/Verification/ChildhoodFurnitureGlobe_20261021。
上一轮建筑/人物校准：Documentation/Verification/ChildhoodPhase2_20261021。
Unity 同步保护原模型 .meta GUID、材质、动画、碰撞和交互引用；未改 Level02 或 2D 世界。
下方为历史制作记录和旧预览索引；尺寸与位置以此最新说明及当前 blend 为准。

模型：MirrorOfLife_ChildhoodRoom.blend
Blender场景：MOL_ChildhoodBedroom
完整总览：Childhood_Overview.png
室内氛围：Childhood_Interior.png
床头柜与双铃闹钟：Childhood_Bedside.png
球形黄铜门把手：Childhood_DoorKnob.png
柜子打开近景：Childhood_Cabinet_Open.png
柜子关闭近景：Childhood_Cabinet_Closed.png
旧版桌面道具近景：Childhood_Props.png（本次改柜前留档）
书桌学习用品：Childhood_Desk.png
前左角书柜：Childhood_Bookshelf.png
红盒中的泡泡棒：Childhood_WandBox.png
加大后的床近景：Childhood_Bed.png
半高游戏机柜近景：Childhood_GameCabinet.png
书架与半高柜整体：Childhood_LibraryStorage.png
门上方挂钟：Childhood_DoorClock.png
书桌旁大书包：Childhood_Backpack.png
门旁衣柜与六张奖状：Childhood_EntryWall.png
衣柜打开与衣物：Childhood_Wardrobe_Open.png
衣柜关闭：Childhood_Wardrobe_Closed.png
六张中国小学风格奖状：Childhood_Awards.png
地面三本散放书籍：Childhood_FloorBooks.png
书桌增补书籍与椅子旁散落书：Childhood_StudyExpanded.png
大窗暖米白窗帘：Childhood_WindowCurtains.png
基础模板：../Templates/MirrorOfLife_RoomTemplate.blend
模板在儿童定制前单独保存，校验确认未被覆盖。

保持已确认的8.5×7.5米房间、四面墙和开放顶部、大窗、靠墙镜子布局。
2026-10-21：床加大为2.10×2.45米（宽约增加17%、长约增加9%），高度保持不变。
床头后缘不动，向室内+X微移0.08米避开窗台；床前地垫向-Y移动0.15米。
检查确认床与场景网格、窗台、玩具柜及柜门1—36帧开合无交叉。基础模板未改动。
积木边长0.20米，5块共同放在后墙高柜第二层的同一个敞口牛皮纸盒里。
纸盒使用独立内底板托住积木，保留折边和外翻纸盖；积木仍可分别选中和导出。
泡泡棒缩小为原版的40%，总长约0.317米，平放在柜内第三层右侧红色盒子中。
红盒为中空纸盒，盒盖单独靠在后方；原来压在红盒上的奶白扁盒移到左侧灰绿盒上。
白色书桌新增摊开的书、蓝绿色台灯、算术作业本、纸张、笔筒和彩铅、铅笔、尺子和橡皮。
前左角新增奶白与浅木色书柜，宽1.35米、深0.38米、高1.95米，五层书架摆放竖书与横放书堆。
书柜底点(-3.90,-2.70,0.015)，朝房间内部+X；门口、窗户、床和镜前区域均留空。
2026-10-21：书架朝窗户一侧新增半高储物柜，宽1.26米、深0.46米、高0.98米。
新柜底点(-3.85,-1.30,0.015)，朝房内+X；上层为开放展示格，下层有两个独立抽屉。
上层放灰色PS风格主机与手柄、紫色横版GBA风格掌机；掌机置于浅木色支架上，屏幕朝柜外。
游戏机为低多边形外形参考，不是官方游戏资产；两组道具保留独立父节点。
书桌左侧地面新增大书包，高约0.641米，暖赭黄包身、蓝绿色前袋，带侧袋、双肩带、提手、拉链和帆布标签。
书包底点(1.50,2.95,0.015)，朝房内略偏转10度；全包落地，未碰到书桌、椅子或玩具柜1—36帧开合范围。
房门正上方新增直径0.44米挂钟，中心高2.70米；指针为静态装饰，显示约10:10。
已验证半高柜、挂钟与原房间网格无穿插；游戏机接触层板，掌机落在支架上。
儿童风格：浅蓝床品、积木与泡泡图案的床前小地垫、床头装饰画。
床与书桌之间为双门高玩具柜，宽1.86米、高2.00米、深约0.69米（含顶板、门和把手），镜前活动空间保持空置。
柜内共4层储物空间：第二层为积木纸盒，其余三层放8个收纳盒，包括打开的红色泡泡棒盒、带盖收纳盒、封口纸箱与叠放扁盒。
全部共9个盒子，使用牛皮纸、蓝绿、灰绿、珊瑚和赭黄配色，并添加纸标签、纸盖及胶带细节。
柜中心为(-0.10,3.34,0.015)，与后墙留出余量；把手中心高约0.915米。

整体美术调整：
参考Viewfinder官方截图中的暖白建筑、青蓝/青绿大色块、赭黄和珊瑚点缀、方向明确的日光。
上墙和家具减少整体黄偏，地板改为更中性的浅木色；墙、纸板与家具保持哑光。
日光从左窗方向进入，适度降低均匀环境补光；预览玻璃不遮挡太阳阴影，窗框仍投影。
这是根据参考制作的配色和灯光方案，没有提取Viewfinder游戏资产。
参考：https://www.playstation.com/en-us/games/viewfinder/
参考：https://store.steampowered.com/app/1382070/Viewfinder/

柜门开合：
Blender时间轴第1帧关闭；第36帧完全打开105度；第36-60帧保持打开；第95帧重新关闭。
文件默认停在第36帧，便于查看柜内积木。播放时间轴即可预览开合。
Child_Cabinet_Door_L/R的原点在各自的外侧铰链轴上，局部Z旋转；把手与柜门一同移动。
柜门动画为Child_Cabinet_OpenClose_L/R，未设置自动运行的Unity交互。
开门1-36帧逐帧检查，门与柜体、顶板、积木以及另一扇门没有网格交叉。
改柜前备份：MirrorOfLife_ChildhoodRoom_PreCabinet.blend。
此前矮柜版备份：MirrorOfLife_ChildhoodRoom_LowCabinet.blend。
本次配色与纸盒调整前备份：MirrorOfLife_ChildhoodRoom_PreStyleBoxes.blend。
书桌、书柜及泡泡棒位置调整前备份：MirrorOfLife_ChildhoodRoom_PreDeskLibrary.blend。
加大床之前备份：MirrorOfLife_ChildhoodRoom_PreLargerBed.blend。
添加游戏机柜及挂钟之前备份：MirrorOfLife_ChildhoodRoom_PreGameCabinet.blend。
添加书包之前备份：MirrorOfLife_ChildhoodRoom_PreBackpack.blend。

关卡依据：
Documentation/Level01_验收说明.txt
Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
Assets/_MirrorOfLife/Scripts/Editor/LevelOneBuilder.cs
Assets/_MirrorOfLife/Prefabs/Items/PF_BuildingBlock_Cube.prefab
Assets/_MirrorOfLife/Prefabs/Items/PF_BuildingBlock_Ramp.prefab
Assets/_MirrorOfLife/Prefabs/Items/PF_BubbleWand.prefab

层级：
10_Childhood_GameplayProps：5个积木独立Mesh对象、泡泡棒独立父节点。
11_Childhood_Decor：地垫、装饰画，仅装饰；旧泡泡棒展示底座已移除。
12_Childhood_OpenableCabinet：独立柜体、木顶板、左右门、两块新增上层板和柜体父节点。
13_Childhood_StorageBoxes：积木敞口纸盒和8个其它收纳盒。盒子为独立装饰，不并入积木投影层级。
14_Childhood_StudyDetails：书桌上的书、台灯、作业与文具，仅装饰。
15_Childhood_ReadingCorner：独立书柜与各层书籍，仅装饰。
16_Childhood_GameCabinet：半高柜、两个独立抽屉、Child_PS_Console、Child_PS_Controller、Child_GBA_Handheld与掌机支架，仅装饰。
17_Childhood_DoorClock：门上挂钟，独立表壳、刻度和指针，仅装饰。
18_Childhood_SchoolBackpack：Child_SchoolBackpack_Root及包体、口袋、提手、肩带与拉链，独立装饰道具。
19_Childhood_Wardrobe：Child_Wardrobe_Root、独立左右柜门、可拉出的下抽屉；左侧长裤、两件上衣、开放层板三件叠衣与抽屉五件叠衣。
20_Childhood_AwardCertificates：门旁三列两行共六张奖状，纸张、中文文字、边框与红章均为网格。
21_Childhood_FloorBooks：书桌椅旁两本合起书籍及一本摊开的书，少量散放、保持门口及镜前通道。
22_Childhood_Curtains：大窗两侧收拢的暖米白窗帘、蓝绿绑带、浅木色杆与墙面支架。
23_Childhood_PottedGrass：半高游戏机柜顶部的细叶盆草。
24_Childhood_DeskBooks：书桌背面三本书堆与右前侧单本书，合计新增四本书。
积木仍在原GameplayProps集合，不与柜体或柜门合并。
床的网格与材质改动只发生在儿童版；基础模板不受影响。

Unity接入记录（本次仅完成Blender美术，未替换Unity场景或绑定玩法）：
1. 按本次用户要求，积木实体网格改为每边0.20米，中心原点，缩放1。楔形保持原6顶点形状与45度坡，坡向+X。
2. 导入后启用Read/Write，投影脚本会读取sharedMesh.vertices。
3. 不要再叠加原预制体0.3375的缩放；碰撞体和交互组件需依新模型绑定。
4. 每块独立：cube_0、cube_1、ramp_4、ramp_5、ramp_6；puzzleId=level1_blocks。
5. 当前Unity投影倍率80/27会将0.20米积木投影为约0.593格，原关卡为1格。
   本次未改Unity；接入时若仍需1格，需重新校准投影倍率或单独补偿投影尺寸，并更新相应测试。
6. 泡泡棒整体归Child_BubbleWand，itemId=bubble_wand，ageMask=1，原点位于手柄中心。
   将其作为Acquire库存拾取物，柄与环一并隐藏；不加CarryableBlock。
7. 旧泡泡棒展示底座已移除；装饰图案不进入投影对象的MeshFilter层级。
8. 灯光、相机、Presentation_Ground仅供预览；镜子的Unity渲染与交互需后续配置。
9. 当前LockedDoor仅隐藏门，不能直接承担柜门开合；后续用Animator或旋转控制驱动独立门节点。

床、椅子和柜体基础使用项目已有Synty资源。柜子来自SM_Prop_Cabinet_01.fbx，已调整为高玩具柜、调整层板与把手高度、重配材质并设置铰链动画。
纸盒基础来自项目已有SM_Prop_CardboardBox_01、04、05.fbx，定制比例、材质、内底板、盒盖、标签和胶带。
积木、泡泡棒与装饰为低多边形定制几何。
书柜、台灯、摊开的书与书堆分别改编自项目已有SM_Prop_Bookshelf_01、SM_Prop_Lamp_03、SM_Prop_BookOpen_01和SM_Prop_Book_Group_01/04/06；纸张来自PolygonGeneric的SM_Gen_Prop_Papers_01。
作业本、文具和红盒中空结构为简单低多边形定制几何；作业文字已转换为网格。
生成脚本01至07供追溯，08_validate_study.py记录学习区几何检查，09_enlarge_bed.py记录床尺寸调整。建模脚本不可在已有儿童场景重复执行。
10_game_cabinet_and_clock.py记录游戏机柜与挂钟建模，11_validate_game_cabinet.py记录落点和间距检查。
12_school_backpack.py记录原创低多边形书包建模与落地、家具及柜门间距检查。
半高柜、PS主机基础壳体、手柄和挂钟壳体分别改编自项目已有SM_Prop_TVCabinet_02、SM_Prop_Game_Console_01、SM_Prop_Game_Controller_01、SM_Prop_Clock_01。
PS圆形碟盖、接口、GBA外形与按钮屏幕、钟面刻度与指针为定制低多边形几何。
外形参考：https://www.playstation.com/en-us/playstation-history/1994-ps-one/
外形参考：https://www.nintendo.co.jp/n08/hardware/gba/index.html

2026-10-21：衣柜、奖状与地面书籍。
根据最终位置要求，衣柜置于镜子靠门的一侧、南墙角落，底点(3.30,-3.30,0.015)，柜门朝向室内+Y。
柜身宽1.18米、深0.60米、高2.26米；奶白色柜门搭配浅木顶板、把手和内部层板。
左右门以外侧铰链为原点，第1帧关闭、第36帧打开97度、第60帧保持、第95帧关闭。
下方单抽屉可拉出0.36米，与柜门同步预览；三件挂衣留在柜内，两摞共五件叠衣随抽屉移动。
柜门动画Child_Wardrobe_OpenClose_L/R，抽屉动画Child_Wardrobe_DrawerOpenClose；尚未绑定Unity交互。
进门右手、紧邻门的南墙上贴六张奖状，三列两行，每张0.42×0.30米；保持门框和衣柜边缘间隙。
称号：三好学生、学习标兵、优秀少先队员、阅读之星、进步之星、劳动小能手。
奖状为自绘几何纸面、红金边、红色印章和胶带；中文楷体/宋体转换为网格，没有使用网络模板贴图。
造型参考：https://www.canva.cn/learn/award-design-template/
造型参考：https://lzw.me/x/certificate/
书桌椅旁少量散放三本书，其中一本摊开，不占用进门和镜前通道。
衣柜基础与合起书籍改编自项目已有SM_Prop_Wardrobe_02、SM_Prop_Wardrobe_01_Drawer_03、SM_Prop_Book_01。
衣服、衣架和奖状为原创低多边形几何；摊开书复用已建书桌上的书籍模型。
备份：MirrorOfLife_ChildhoodRoom_PreWardrobeAwards.blend。基础模板SHA256保持不变。
13_wardrobe_floor_books.py、14_award_certificates.py记录构建；15_verify_wardrobe_awards.py及Wardrobe_Awards_Checks.json记录位置与1—36帧开合检查。

2026-10-21：根据后续要求补充窗帘、盆草、衣物与书籍。
原三本地面书移至书桌椅旁，底点为(2.02,1.92,.016)、(2.14,1.48,.016)、(2.78,1.53,.016)。
书桌新增四本合起书：后侧三本错位堆叠，右前侧一本，保留台灯、作业和文具位置。
窗帘从z1.04到3.01米，底端高于窗台约5.5厘米，保持床边净空；开口两侧各约0.56米宽。
窗帘改编自项目已有SM_Bld_House_Window_Curtains_01，保留低多边形褶皱，改为奶白布、蓝绿绑带和浅木杆。
游戏机柜顶盆草底点(-3.83,-1.28,.995)，总高0.50米，改编自项目已有SM_Prop_PotPlant_04，陶土色盆配细长绿叶。
衣柜左侧长开衫替换为蓝灰色裤子，保留原衣架，增加裤夹、腰头、口袋缝线和裤脚。
挂衣下方的开放层板新增一摞三件叠衣（黄、珊瑚色、奶白），与抽屉中原有的五件叠衣分开。
新增书籍、窗帘、盆草及衣物已检查落点、净空和柜门开合；裤夹与衣架的夹持接触为有意保留。
基础模板SHA256保持不变；本次修改前备份为MirrorOfLife_ChildhoodRoom_PreCurtainsStudy.blend。
构建脚本16_curtains_plant_study.py、17_refine_wardrobe_clothes.py；检查18_verify_refinements.py与Curtains_Study_Checks.json。

2026-10-21：床头柜、闹钟、拖鞋、球形门把与深红木地板。
床右侧新增奶白床头柜，浅木顶板和独立抽屉，柜身0.54×0.45×0.58米；根节点(-1.41,3.10,.015)。
床头柜改编自项目已有Synty SM_Prop_BedsideTable_01与对应Drawer_01，保留原资产低多边形结构。
台面放蓝绿色双铃闹钟，钟面复用既有挂钟网格，新增双铃、锤头、支脚与背面上弦钮；静态指针10:10。
玩具柜宽度缩为原来的84%，顶板宽1.5624米，整体向+X移动0.20米；柜门铰链和网格已烘焙尺寸以保留刚性开合动画。
纸盒重新排列适配窄柜；积木盒仅将外伸纸盖尖端收拢，盒内宽度不变。5块积木仍为0.20米、独立网格及原玩法标识。
床右侧近床脚新增一双蓝绿色居家拖鞋，奶白软底、浅麦色足床和中空鞋带；分别独立根节点。
入户门把手改为直径0.064米的球形黄铜把手，包含圆底座与短连接杆。
地板改为深红棕色原木观感，5种细微板色变化，沿木板长边添加低对比木纹和轻微凹凸；地板边缘同步改为深棕红。
使用独立CHILD_Redwood材质，不影响家具木色。木纹为Blender程序材质，后续导入Unity时需烘焙或重建对应材质。
25_Childhood_Bedside：床头柜、独立抽屉、双铃闹钟；26_Childhood_Slippers：左右拖鞋及各自三个封闭网格。
已检查柜门1—36帧逐帧开合、盒子侧边净空、积木与纸盒、钟脚支撑、拖鞋落地与模板SHA256，检查通过。
本次修改前副本：MirrorOfLife_ChildhoodRoom_PreBedsideRedwood.blend；基础模板保持不变。
本次最新预览：Childhood_Overview.png、Childhood_Interior.png、Childhood_Bedside.png、Childhood_DoorKnob.png、Childhood_Cabinet_Open.png、Childhood_Cabinet_Closed.png。
其他局部预览保留自先前版本；完整模型以当前blend为准。
构建19_bedside_table_alarm.py、20_redwood_and_round_knob.py、21_bedside_slippers.py；检查22_verify_bedside_redwood.py与Bedside_Redwood_Checks.json。

2026-10-21：纸盒扩容、可交互动作、更多书籍、镜面校准及隐藏屋顶。
积木纸箱重新做为1.33×0.40×0.25米的中空纸板箱，内尺寸1.306×0.376×0.229米，可完整容纳原有5块20厘米积木。
纸箱四片独立折盖；前盖向外175度、后盖85度、左右内盖80度。红盒补齐前壁，采用前后两片翻盖。
开盖顺序确保层板净空：高柜门先开，外盖随后打开，内盖最后打开；关闭时反向进行。游戏机柜保留原有开放展示层，两个下抽屉可拉出。
六组交互：床头柜抽屉、游戏机储物柜双抽屉、高玩具柜双门、衣柜双门和抽屉、积木纸箱、泡泡棒红盒。
共14个活动组件，每个有Open、Close、Preview三份动作。Open/Close均为1—36帧，统一Preview时间线为1—95帧。
时间线第1帧全部关闭，第36—60帧保持打开，第95帧重新关闭；24fps。动画清单见Interaction_Animations.json，使用说明见Interaction_Animations_README.txt及Blender内文本MOL_Interaction_Animation_Guide。
为实际滑动修正床头柜抽屉与柜腿/台面净空，并缩短游戏机柜抽屉的后端。积木和泡泡棒保持独立玩法网格与原标识。
按用户后续确认，开放式书柜不增加任何动画或柜门。
桌面再加6本书，集中在两处书堆；椅子旁再加4本，地面总计7本，保留中央和镜前通道。
镜子保持竖直、平行东墙；统一子物体单位缩放，将枢轴整理至镜框中心，并沿墙向中央微移0.20米。
新增Room_Roof_Optional，位于29_Optional_Roof_Hidden集合，厚0.16米、底面z3.20米；视口与渲染默认隐藏。需要显示时开启物体的眼睛与渲染相机图标。
独立Open/Close动作以及全部Preview端点已检查；1—95帧运动逐帧检查通过，纸盒容纳、屋顶隐藏、镜面轴向和模板文件校验通过。
当前仅在Blender配置动作，未修改Unity场景。将来整组导出需要共同烘焙左右门/多个盖，详见动画使用说明。
修改前备份：MirrorOfLife_ChildhoodRoom_PreAnimationsBooks.blend。基础模板保持不变。
最新预览：Childhood_Interior.png、Childhood_Cabinet_Open.png、Childhood_BlockBox_Open.png、Childhood_BlockBox_Closed.png、Childhood_Bedside_Animated.png、Childhood_GameCabinet_Animated.png。
23至30脚本记录构建及动作配置；31_verify_final_interactions.py和Final_Interactions_Checks.json记录最终检查。
