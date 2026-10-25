学生房 / 正式第二关 Level02
当前源修订：学生生活道具补充及供给柜左下抽屉（2026-10-23）。
移除布告板“函数与极值”白便签及其标题/三行文字/图钉，保留周计划和黄色提醒。
书架旁两支羽毛球拍、一桶羽毛球；床头柜新增手机；衣柜新增4件挂外套及21件叠衣，含蓝白校服。
现有旅行箱visual扩大20%，根位置/旋转保持、无第二个拾取物；电脑椅24座背mesh复制后换已有炭灰材质，书桌椅仍青绿。
Child_GameCabinet_Drawer_00复用完整盒体，改为独立Drawer_GameCabinet_Left：世界+X .32m、单程.625秒。
原打火机与托盘移入此抽屉；AssetRoot/Motion/PickupAnchor_Lighter供Unity挂唯一GameLighter，打火机本体不烘入抽屉FBX。
SupplyCabinet_Drawer.json为单独清单，原Drawer_Animations.json、两电脑抽屉FBX及原动画资源保持。
源1626对象；静态1509对象/1401mesh/190碰撞。默认frame1关闭。
最终5文件SHA、32新增/14移出静态路径、24椅材质槽、拾取bounds和7张预览：Documentation/Verification/StudentRoomAdditions_20261023/Export_Handoff.json。
只同步该清单列出的5文件，保留Unity当前傍晚灯光、天花板哑光覆盖、MirrorFeed、2D及原交互状态，不运行全房Integrate。
12至17脚本为一次性源修改；03支持model_filter及独立供给柜manifest。Unity接入/功能验收交由“项目功能开发”。

历史交付：
当前源修订：深蓝下半墙与桌面头戴耳机。
下半墙专用材质 STUDENT_MOL_PowderBlue_Wall 改为 sRGB #304E6E，仅7块Dado使用；暖白上墙、压条、踢脚线和其它家具材质保持。
电脑桌鼠标垫外侧新增 StudentV8_ComputerDesk_Headphones，单个多材质低多边形mesh，无新碰撞/交互。
源1599对象，旧1598对象几何/UV/变换及所有动作保持；静态1491对象/1383mesh/196碰撞。
11_navy_wall_headphones.py 为一次性修改，不可重跑；03_export_student_room.py正常导出。
交接/预览：Documentation/Verification/StudentNavyWallHeadphones_20261022/Export_Handoff.json、Blender_Navy_Headphones_Preview.png。
本轮Unity由“项目功能开发”继续负责，仅同步3个导出文件和1个墙材质，保留此前屏幕绑定和其当前调暗灯光。
以下为历史记录。

历史交付：
当前源修订：抽屉内游戏配件及规范 UV 电脑显示面（2026-10-22）。
上下两层各7个装饰mesh：共2个手柄、7张卡带、4组带接头卷线、1个电源适配器。
均直接挂各自 StudentV6_Drawer_Lower/Upper 下，随原独立动作移动，无新增碰撞。
源1598对象；每个抽屉17mesh/原5碰撞面；原10件对象/动画均保持。
移除原9个 StudentV2_Screen_* 几何假画面，保留框/背板/品牌，新增 StudentV7_Monitor_MirrorFeed。
新面 .7975×.435m，UV 0..1，u沿Unity+Z、v沿Unity+Y，法向+X；slot0 StudentV2_Screen仅占位。
Unity实时画面绑定由“项目功能开发”聊天分发完成，复用现有镜面RT并保持镜面内容裁切与比例。
正式Level02已同步保存；32/32真实输入步骤与22/22保护检查通过，14配件随抽屉移动、屏幕实时更新均验证通过。
最终Unity为Edit clean、抽屉默认关闭，0error/0warning/0missing；2D与镜子原有配置保持。
10_drawer_contents_monitor.py 为一次性修改，不可重跑；03_export_student_room.py正常导出。
交接与验收目录：Documentation/Verification/StudentDrawerContentsMonitor_20261022。
本轮最终Unity接入结果以该目录验收为准；以下为历史记录。

历史交付：
当前最新修订：电脑柜独立抽屉动画、学生阶段 E 开关、柜内 GBA 平躺（2026-10-22）。
源文件 MirrorOfLife_StudentRoom.blend 已保存，两个抽屉默认关闭；正式 Level02 已同步保存。
上下抽屉分别有完整底板、侧板、后板、活动轨和固定轨，世界 +X 滑出 .32m，单程 .625 秒。
Blender 独立 Action：StudentComputer_Drawer_Lower_Open/Close、StudentComputer_Drawer_Upper_Open/Close。
Unity 独立 FBX：Assets/_MirrorOfLife/Art/StudentRoom/Models/Drawer_Lower.fbx 与 Drawer_Upper.fbx。
独立动画：Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Animations/；每个抽屉有 Open/Close、Closed/Opened 姿态各一份。
独立控制器：同目录上级 Controllers/Drawer_Lower.controller 与 Drawer_Upper.controller，参数 IsOpen。
独立预制体：Assets/_MirrorOfLife/Prefabs/Rooms/Student/AnimatedDrawers/；场景容器 _Room3D/_StudentRoom_Model/AnimatedDrawers。
游戏中瞄准目标抽屉按 E 切换完整开关，两个抽屉互不联动；再次按键可关回。
GBA 留在上层开放格，屏幕向上平躺，Unity 位置 (-4.12,.5304078,-.36)，最低点 .500，比层板顶高 2mm。
保留原 GBA 拾取 root、局部碰撞和全部 visual；只更新根位置、旋转与 homePosition。
源共1592对象，静态1498对象/1390mesh/196mesh碰撞；每个独立抽屉10mesh/5mesh碰撞；7原拾取物ID保持。
09_computer_drawers.py 是一次性源修改脚本，当前成品不可重复执行；03_export_student_room.py 已支持独立抽屉导出及 Drawer_Animations.json。
本轮证据：Documentation/Verification/StudentComputerDrawer_20261022。
几何检查32姿态/64抽屉样本通过；Unity静态保护26/26、原家具PlayMode回归7/7通过。
实际按键验收结果及最终文件hash见本轮证据目录 Acceptance.txt；以下为历史记录。

历史交付：
当前最新美术：电脑椅、电脑桌储物柜、GBA移入开放柜格（2026-10-22）。
主源MirrorOfLife_StudentRoom.blend已保存；正式Level02已同步保存。
西墙电脑桌前新增一把同款五爪轮电脑椅，原学习桌椅保持；桌下北侧新增胡桃色储物柜。
柜体上层开放格放原功能GBA，下层两层抽屉造型；本轮没有新增抽屉动画或交互脚本。
GBA原root/碰撞/visual/旋转保持，只更新位置及home：Unity(-4.12,.501,-.36)。
原桌底CableTray缩短至.46m、Blender中心Y=-.90，避免与新柜穿插，间隙50mm。
新增91对象，主源1574对象；静态1502对象/1394mesh/198mesh碰撞；7原拾取物ID保持。
08_computer_chair_cabinet.py为一次性修改脚本，当前成品不可重跑；只需03导出。
证据：Documentation/Verification/StudentComputerCabinet_20261022。
几何QA通过：1461原对象未变、椅子落地、柜体和线槽无穿插、GBA支撑与正面通路通过。
Unity严格29/29保护检查通过；实际移动/E拾取8/8通过。测试清理完成，正式Level02保持Edit clean。
本轮有效最终图为证据目录04_FinalComputerCorner_AfterRestart.png；临时DX12条纹经正常重开编辑器已恢复。
本轮以该目录最终验收报告为准；以下是上一轮历史记录。

历史交付：屏幕加大并降低、移除盆栽、填满垃圾篓（2026-10-22）。
主源仍为本目录MirrorOfLife_StudentRoom.blend，已同步并保存正式Level02。
显示器宽高+25%，边框外尺寸.8625×.5175m；随后按追加要求下移.12m，缩短支架，底座保持。
屏幕底/顶Blender Z=1.012/1.5295，宽高比、画面内容与桌面位置保持。
Child_PottedGrass及其根已删除；垃圾篓内35纸团+2折皱纸填至Z=.3903，纸张没有穿出篓壁。
脚本07_screen_plant_bin.py为本轮一次性修改，包含用户追加的降低屏幕要求；不要在当前成品重复执行。
当前主源1483对象；静态导出1411对象/1305mesh/161mesh碰撞，7个拾取物完全保持。
本轮仅调用现有PrepareModel/BuildRoomPrefab/ValidateSceneGeometry静态helper，不调用全Integrate、不重写材质或拾取视觉。
18项Unity保护检查全通过，全部材质、7拾取物、2D、镜子、人物/相机和生产脚本无意外变化；未重跑无关运行流程。
证据：Documentation/Verification/StudentScreenBin_20261022/Acceptance.txt、Unity_FinalVerification.json、FinalAssetHashes.json。
最终图：01_LargerLowerMonitor.png、02_FullWastebasket.png、03_PlantRemoved.png（均在本轮证据目录）。
以下电脑角记录为上一轮历史，其hash、对象计数和截图不代表本轮最新值。

最新美术修订：2026-10-22，西墙独立电脑桌与GBA搬移。
此前Level01→02流程189/189步通过；本轮位置变更的独立回归记录见下列新证据目录。

当前交付
主源：ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend
正式场景：Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity
本轮证据：Documentation/Verification/StudentComputerCorner_20261022/Acceptance_Results.txt
最终截图：同目录S01_ComputerCorner_1.png、S03_Computer_GBA_Close_1.png、S02_StudyDesk_Preserved.png。
上一轮16项路径/截图：StudentRoomRevision_20261022/Artwork_Requirements.txt、Artwork_SourceToUnity.json。
旧版房间与HUD修复历史分别保留在StudentRoom_20261022、ConsoleHudRecovery_20261022。
旧README副本保留在本轮Before/Student_README.txt，不用旧尺寸或旧验收替代本轮结果。

本轮内容
胡桃色木面/金属腿L桌、五爪滚轮人体工学椅、关节台灯；L桌的电脑已搬到西墙独立电脑桌；
新电脑桌、PC塔机、键盘、鼠标，原显示器/音箱/桌垫迁移，原功能GBA移到新桌北端；
旧装饰电视主机/手柄和两双球鞋已移除；原床边拖鞋、球棒及棒球手套保留原位。
桌面27本合拢书+展开书、地面8本厚书/5张散卷、垃圾筐7纸团及地上1纸团；
柜格里的打火机、柜顶三只独立哑铃、四轮大旅行拉杆箱；
新拖鞋、14张原创电影/游戏海报、球棒旁棒球手套、床侧落灰小提琴盒。
床仍宽2.53×长3.70m，房间/镜子/人物尺度不因这次美术调整变化。

源模块及复现顺序
Revision20261022/Study/StudentStudyRevision.blend：集合Student_Study_Revision，根StudentV2_Study_Root。
Revision20261022/Pickups/StudentPickupsRevision.blend：集合Student_PickupRevision，59对象/7根，含所有依赖子mesh。
Revision20261022/Decor/StudentDecorRevision.blend：集合Student_Decor_Revision，根StudentV2_Decor_Root。
三个模块均为identity根/米制，无外部图像字体依赖；文字与插图用网格。
Revision20261022/ComputerCorner/ComputerDesk.blend：集合Student_ComputerCorner_20261022，identity根StudentV3_ComputerDesk_Root。
电脑桌模块188对象/183mesh，复用StudentV2材料；长1.80m、深.72m、桌面Z=.895，朝Blender+X。

01_build_student_room.py、02_assemble_modules.py是历史初建脚本，不应在当前成品源上重跑。
04_revise_student_room.py对初版学生源执行一次新版模块替换；有student_revision_20261022防重复标记。
05_finish_surface_normals.py修屏幕山形及旧档案柜/纸盒朝向，可重复执行，不改变顶点位置。
03_export_student_room.py导出最新源。临时显露Complete_Room所有对象并评估depsgraph，避免隐藏屋顶的矩阵缓存失真；
结束恢复Blender查看用隐藏状态。材质记录包含线性自发光颜色/强度。
06_relocate_computer_corner.py是本轮一次性迁移，有student_computer_corner_20261022防重复标记。
包括移除指定35对象、添加188对象、GBA搬移、桌垫深度改.44m，显示器14部件额外+X前移10mm避开墙裙。
当前源直接编辑后只执行03导出；05旧朝向检查以原显示器朝-Y为前提，不要在已转向的电脑上重跑。
不要重跑初建/迁移脚本覆盖当前成品，不要从模板重新生成。

Unity接入
导出：UnityExport/Models/StudentRoom_Static.fbx + 7份Pickup_<itemId>.fbx；Room_Layout.json、Materials.json。
本轮仅复制静态FBX、Room_Layout.json和Materials.json到Assets对应目录，保留.meta/GUID；七份Pickup FBX沿用旧文件。
GBA局部几何未变，只由layout更新原根位置/旋转、home和真实碰撞，不新建第二个拾取物。
通过Unity MCP刷新，编辑模式仅在正式Level02调用MirrorOfLife.Editor.StudentRoomModelIntegration.Integrate()。
该函数构建专用prefab，替换静态美术与原7根的StudentVisual，保留运行组件/引用；函数自身不保存场景。
随后给新静态/拾取Renderer恢复已有房间灯光接收bit4，校验并保存。参考新证据目录50_Integrate.cs.txt。
原接入器线性/伽马往返会产生约1e-7颜色舍入；本轮已从BeforeUnityAssets恢复全部原.mat，再MCP刷新。
本轮所有材质保持原文件/引用；仅静态FBX、layout、材料清单、静态prefab四份受检查资产有变。
静态prefab：Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab。
拾取prefab：Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentVisuals/PF_StudentVisual_<id>.prefab。
场景美术根：_Room3D/_StudentRoom_Model/StaticRoom/Model/AssetRoot。
既有灯光根_StudentRoomLighting保留；不要重跑全场景生成器。

材质、单位与空间
Blender XY地面/Z向上，对应Unity(X,Z,Y)。保持FBX AssetRoot轴变换，wrapper单位矩阵。
静态导出1383对象、1276mesh、161mesh碰撞；另1隐形窗洞BoxCollider。主源共1455对象。
地板直接引用第一关CHILD_Redwood_00..04/Edge真实资产，世界空间程序木纹shader，禁止改动共享材质。
其他材料位于Art/StudentRoom/Materials；URP导入保留原色/金属度/粗糙度/自发光。
净宽9.8175、净深12.2325；地面Y=.015；屋顶底4.72425、厚.168，游戏显示，Blender可隐藏。
桌面Y=.895。窗口可视玻璃不导出，原隐形窗口阻挡保留。

功能镜子/人物
原有效镜面6.72×3.70m；外框7.14×4m；中心Unity(4.66325,2.015,-.45)，yaw90。
保留原Surface/RenderTexture/投影/转场绑定。Blender预览镜面排除导出，避免重复遮挡。
CC高1.75/半径.30/步高.20/skin.08；局部眼高1.65、FOV65，既有Cinemachine不变。
出生点(0,.095,-5.41625)；镜前安全出口/中心通路保持。
仅原Level02既有pushLowBlocksBeforeStep=true，不改共享RoomMotor或其他关卡。

7个独立库存道具（Unity米）
game_console      GameConsole     (-4.22,.898,-.20)，Unity yaw约270度，朝房内+X
lighter           GameLighter     (-4.28,.695,-3.345)
baseball_bat      BaseballBat     (-4.37,.017,-2.05)
suitcase          SuitcasePickup  (2.60,.017,-5.50)
student_weight_1  WeightPickup_1   (-4.44,1.22436,-3.85)
student_weight_2  WeightPickup_2   (-4.44,1.22436,-3.345)
student_weight_3  WeightPickup_3   (-4.44,1.22436,-2.84)
哑铃3D本地尺寸.52×.22×.22m；长轴X横放，单mesh/单原根BoxCollider。
大箱3D尺寸.56×1.15×.34m（含拉杆），四轮落地，独立完整mesh。
保留原7根itemId/学生ageMask/库存行为/homePosition/碰撞实例；隐藏整组外观与碰撞。
2D秤砣、便携箱/掌机构建预制体和玩法尺寸保持，不从3D尺寸自动推导。

本轮验收与保护
最终主源SHA256：3bb8b9123ce96f9d4df944ac4e267d995724b18934209ab66c27e30f4a786ce5。
交接Level02 SHA256：0ae642e0a7a7977d31041892594b97c4e2b784a1bb683ffdfac07c635c53cf4b。
SourceQA/Unity_FinalVerification.json：35项全过，1042基线文件hash和6292对象/组件记录比对，0意外变化。
SourceQA/Blender_ComputerCornerGeometryQA.json：1226个其他对象网格/拓扑/UV/材料槽/world顶点和矩阵保持；六组外部BVH无穿插，底面支撑通过。
显示器到墙裙压条净距10.124mm；桌子到球棒/手套/柜子净距.2606/.1273/.8187m。
Unity_HandoffGeometry.json：三原物品从x=-3.2站位的真实Physics射线首命中正确，GBA实际碰撞符合mesh。
交接时Edit/dirty=false/compile=false/runInBackground=false，无临时拍摄相机，Console0。
“项目功能开发”已完成本轮33/33步实走/E拾取及E入镜→TAB返回→再E入镜，GBA/lighter/bat各一份、整组视觉/碰撞隐藏，0失败/重生/Console错误。
RootQA/Acceptance.txt及Runtime_Acceptance.json记录真实合成WASD/E；瞄准有yaw/pitch辅助，无传送/授予/直接交互或转场。
RootQA/FinalEditorState.json确认临时脚本/设备已清理，路由恢复，正式Level02干净Edit；13项交接hash全保持。
上一轮全7件拾取、哑铃推动和Level01→02流程历史保留在StudentRoomRevision_20261022、Level01To02Flow_20261022。
