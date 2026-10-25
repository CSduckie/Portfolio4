学生房 / 正式第二关 Level02
整理日期：2026-10-22（美国东部时间）

当前学生房已制作并接入正式 Level02，模型、场景接入及下述限定范围的运行验收完成，见：
Documentation/Verification/StudentRoom_20261022/Acceptance.txt。
建模交付保存状态为2026-10-22 21:22:01Z，编辑器随后交还功能聊天。本文及证据对应这次交付，不覆盖其后续改动。
最终两轮Play未再现此前ConsoleHud缓存错误；共享HUD未在本任务修改，缓存恢复的健壮性已由功能聊天接手，不宣称根因已修复。

源文件与制作起点
ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend 是学生房独立源文件。
从 ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend 另存，再组合学习区、学生道具和可复用家具。
风格延续低多边形、哑光、暖白/浅蓝/蓝绿墙面、赭黄与少量珊瑚色，保留别墅二楼外侧卧室结构。
床、衣柜、床头柜、书柜和西侧供给柜复用已有造型；新增北侧资料柜、学生学习陈设及独立功能道具外观。
部分复用家具仍保留 Child_* sourceName，这是来源追踪，不表示带入儿童玩法。

模块与生成脚本
- Modules/StudentStudy.blend：唯一顶级 Student_Study_Root，集合 Student_Study_Module；L形白书桌、42本合拢书、展开书、台灯、笔袋、文具和北墙笔记板。
  Modules/build_student_study.py 生成；audit_student_study_source.py 审计来源；verify_student_study.py 重开核验及临时预览。
  Modules/README_StudentStudy.txt 记录学习区具体边界与原对象对应关系。
- Modules/StudentPickups.blend：七组独立学生道具外观；清单 Modules/StudentPickups_Manifest.json。
  Modules/build_student_pickups.py 生成；restore_student_weights.py 将秤砣恢复到最终原始尺寸。
- 01_build_student_room.py：模板起点与学生房基础家具。
- 02_assemble_modules.py：合并独立模块。
- 03_export_student_room.py：导出 UnityExport/Models、Room_Layout.json 与 Materials.json。
脚本中的既有备份/身份校验需保留，后续修改应针对学生源文件，不从头迁移或覆盖儿童房/模板。

Unity资源与场景
正式场景：Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity。
Level2Test.unity 是独立功能测试场景，不是本房间的交付目标。
模型：Assets/_MirrorOfLife/Art/StudentRoom/Models/StudentRoom_Static.fbx。
道具模型：同目录 Pickup_<itemId>.fbx，共7个。
材质与记录：Assets/_MirrorOfLife/Art/StudentRoom/Materials/、Materials.json。
布局：Assets/_MirrorOfLife/Art/StudentRoom/Room_Layout.json；源侧副本为 UnityExport/Room_Layout.json。
静态房间prefab：Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab。
拾取外观prefab：Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentVisuals/PF_StudentVisual_<itemId>.prefab。
场景美术根：_Room3D/_StudentRoom_Model/StaticRoom；新外观位于原拾取根下的 StudentVisual。
接入工具：Assets/_MirrorOfLife/Scripts/Editor/StudentRoomModelIntegration.cs。
灯光工具独立：StudentRoomLighting.cs 与 StudentRoomLightingFinishing.cs；房间灯光根 _Room3D/_StudentRoomLighting。
模型接入与灯光分别执行，不能把Blender预览灯光当成Unity已实现结果。

单位、轴向与空间
全部按米制作。Blender水平面为XY、Z向上；Unity对应(Blender X, Blender Z, Blender Y)。
导出FBX的AssetRoot保留轴转换，外层wrapper使用单位矩阵。不要再对导入模型整体旋转90度或二次缩放。
Room_Layout schemaVersion=1；sourceName/exportName/exportPath用于唯一定位，boundsUnity为真实网格边界。
静态导出含644对象、609个mesh；当前清单标注86个mesh碰撞，另有1个无Renderer窗洞BoxCollider。
房间净宽9.8175、净深12.2325；完成地板顶Blender Z/Unity Y=0.015。
屋顶底面Z/Y=4.72425，距完成地板净高4.70925；厚约0.168。
屋顶在Unity游戏默认显示并有碰撞，Blender可隐藏以查看内部。
床宽2.53、长3.70、含床头高1.181804，床脚底Z/Y=0.025。
L桌台面Z/Y=0.895，距完成地板0.88米；桌面书文具与原椅子保持独立。
窗玻璃可视网格未导出，使窗口采光清晰；隐形窗洞碰撞防止角色跳出，天空卡没有碰撞与阴影。

镜子与人物尺度
有效镜面6.72×3.70米，木框外轮廓7.14×4.00米；不复制灰盒底座。
Blender镜面中心(4.66325,-0.45,2.015)，Unity中心(4.66325,2.015,-0.45)。
镜面中心距完成地板2.00米，下沿距地板0.15米；框底与完成地板一致。
Unity功能面沿用原FloorMirror下的同一Transform、材质、RenderTexture及功能引用；yaw=90，scale=(6.72,3.70,0.02)。
静态FBX排除Mirror_Surface预览面，避免第二块板挡住真实镜面。镜框装饰无额外碰撞。
保留CharacterController高1.75、半径0.30、stepOffset0.20、skin0.08；局部眼高1.65。
房间出生点Unity=(0,0.095,-5.41625)，初始眼高距完成地板约1.73米。
MirrorTransition.groundAlignedView=true；镜前往返使用原运行逻辑，Anchor_MirrorReturn不是替代计算。
保持原Cinemachine绑定、FOV/裁剪参数及2D相机配置。

七个独立拾取外观（Unity坐标，米）
itemId               原根名          放置位置
game_console         GameConsole     (4.10,0.898,5.09)
lighter              GameLighter     (4.27,0.898,5.49)
baseball_bat         BaseballBat     (-4.37,0.017,-2.05)
suitcase             SuitcasePickup  (2.60,0.017,-5.50)
student_weight_1     WeightPickup_1  (-4.44,1.22436,-3.85)
student_weight_2     WeightPickup_2  (-4.44,1.22436,-3.345)
student_weight_3     WeightPickup_3  (-4.44,1.22436,-2.84)
三枚秤砣最终均为本地X/Y/Z=0.25×0.28×0.25米，root scale=1；不得沿用试验阶段的0.36×0.4032×0.36。
原7个LabInteractable根、itemId、学生ageMask=2、行为及根BoxCollider实例保留。
清除被替换的旧Mesh引用，防止Refresh重新启用旧Renderer时显示灰盒；新外观完整挂在原根下，无子碰撞。
root BoxCollider按新外观本地边界拟合，homePosition与可见模型摆位一致；拾取后全组隐藏。
房间外观不合并掌机构建、便携箱展开平台或2D秤砣prefab；三个秤砣保留独立库存/弹出/重力/推动/再次拾取路径。

保护范围及获准的窄范围例外
不修改_MirrorWorld/Level02_Student的2D地形、机关、库存规则、StudentLevelGoal及跨关成长/圆形黑幕转场绑定。
不改Level1TestScene、TestScene、Level2Test、Level03，学生材料与prefab独立于共享资产。
仅Level02场景的RoomMotor.pushLowBlocksBeforeStep=true，是功能聊天建议的场景级例外，用于小秤砣推动；
不改变共享RoomMotor代码，不扩大其它关卡适用范围，也不改变人物高度/步高等参数。
模板SHA256保持：52D008545F2F9633FC2A80E4646858C7401CBE47549DF72B1C48E95733363114。
儿童源SHA256保持：CC905AFE1921C7ACB265A02883491CAE0D31288F43081D71A8C28ECC8F3C8D82。
二者于本次文档整理时只读复核，均与接入前基线一致。

交付证据与验收范围
Documentation/Verification/StudentRoom_20261022/Acceptance.txt为本次最终验收记录；Acceptance_Draft.txt保留历史草稿，已被替代。
Unity_Integration.json记录接入成功及三秤砣恢复后的0.25×0.28×0.25碰撞尺寸；该接入步骤的sceneSaved=false由后续Final_Editor_State.json的saved=true补充。
Unity_FinalVerification.json的17项静态比对全部通过，包含原功能/相机/2D保护和仅Level02的lowBlock标志例外；432份受保护文件哈希未变。
Runtime_AutomatedTraversal_20261022_211803.json：25/25步通过，以合成WASD/E输入驱动原RoomMotor，实际完成七拾取并进入镜子；未直接发放库存或传送玩家。
Runtime_FinalWeightsLanded_14681.json：镜子返回后的三秤砣自然重力落地，无超过2厘米穿透。
Runtime_ReturnedWeights_PushAndPickup.json：三秤砣均通过正常移动推动并以E回收，位移约0.3180/0.0815/0.0569米；测试器推动后正常后退一步再瞄准，未传送或注入力。
Runtime_FinalReacquired_29815.json：七物品均为唯一Owned，所有拾取外观与碰撞隐藏。
Final_Editor_State.json：Level02已保存、Edit状态、无Missing Script/临时QA对象、runInBackground=false。
FinalAssetHashes.json记录交付场景、学生源、八个FBX及布局哈希；源侧与Unity侧Room_Layout.json一致。保留交付快照，不用功能聊天接手后的工程状态覆盖它。
最终截图：Unity_DefaultPlayer_Verified.png、Unity_Overview_Verified.png、Unity_StudyPickups_Verified.png、Unity_WeightCabinet_Verified.png、Unity_MirrorArea_Final.png。
主代理最终两轮实际Play错误数均为0；删除临时QA时曾出现的CS2001陈旧引用已在完整刷新后重编译成功，临时QA类型已不存在。
这次不是全关通关验收：未重新执行F掌机构建、便携箱展开/回收或跨关转换/黑幕流程；这些功能仅有保护比对和此前功能聊天验收，不能标注为本轮运行通过。

后续更新（2026-10-22）：功能聊天已修复ConsoleHud缓存恢复，5项回归及连续两次普通Play通过，Console error=0。
后续回归包含真实F进出/选块控制、学校NPC至新版Level02的圆形黑幕转场；学生房场景和EditorSettings未变。
独立证据见Documentation/Verification/ConsoleHudRecovery_20261022/Acceptance.txt；本README上方的模型验收与保护哈希保持原交付时点，不覆盖后续有意的共享HUD修复。
