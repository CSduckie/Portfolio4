学生房 / 正式第二关 Level02
最新美术修订：2026-10-22 23:00 UTC；后续Level01→02真实流程已通过，189/189步、0重生/Console错误。

当前交付
主源：ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend
正式场景：Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity
本轮证据：Documentation/Verification/StudentRoomRevision_20261022/Acceptance_Results.txt
逐项路径/截图：同目录Artwork_Requirements.txt、Artwork_SourceToUnity.json。
旧版房间与HUD修复历史分别保留在StudentRoom_20261022、ConsoleHudRecovery_20261022。
旧README副本保留在本轮Before/Student_README.txt，不用旧尺寸或旧验收替代本轮结果。

本轮内容
胡桃色木面/金属腿L桌、五爪滚轮人体工学椅、关节台灯、装饰主机/手柄/显示器、原功能掌机；
桌面27本合拢书+展开书、地面8本厚书/5张散卷、垃圾筐7纸团及地上1纸团；
柜格里的打火机、柜顶三只独立哑铃、四轮大旅行拉杆箱；
新拖鞋、14张原创电影/游戏海报、球棒旁两双球鞋+棒球手套、床侧落灰小提琴盒。
床仍宽2.53×长3.70m，房间/镜子/人物尺度不因这次美术调整变化。

源模块及复现顺序
Revision20261022/Study/StudentStudyRevision.blend：集合Student_Study_Revision，根StudentV2_Study_Root。
Revision20261022/Pickups/StudentPickupsRevision.blend：集合Student_PickupRevision，59对象/7根，含所有依赖子mesh。
Revision20261022/Decor/StudentDecorRevision.blend：集合Student_Decor_Revision，根StudentV2_Decor_Root。
三个模块均为identity根/米制，无外部图像字体依赖；文字与插图用网格。

01_build_student_room.py、02_assemble_modules.py是历史初建脚本，不应在当前成品源上重跑。
04_revise_student_room.py对初版学生源执行一次新版模块替换；有student_revision_20261022防重复标记。
05_finish_surface_normals.py修屏幕山形及旧档案柜/纸盒朝向，可重复执行，不改变顶点位置。
03_export_student_room.py导出最新源。临时显露Complete_Room所有对象并评估depsgraph，避免隐藏屋顶的矩阵缓存失真；
结束恢复Blender查看用隐藏状态。材质记录包含线性自发光颜色/强度。
先在当前源直接编辑，再执行05（若需要）与03。不要从模板重新生成来覆盖既有学生源。

Unity接入
导出：UnityExport/Models/StudentRoom_Static.fbx + 7份Pickup_<itemId>.fbx；Room_Layout.json、Materials.json。
复制到Assets/_MirrorOfLife/Art/StudentRoom对应目录，保留已有.meta/GUID。
通过Unity MCP刷新，编辑模式仅在正式Level02调用MirrorOfLife.Editor.StudentRoomModelIntegration.Integrate()。
该函数构建专用prefab，替换静态美术与原7根的StudentVisual，保留运行组件/引用；函数自身不保存场景。
随后给新静态/拾取Renderer恢复已有房间灯光接收bit4，校验并保存。参考本轮50_Integrate.cs.txt。
静态prefab：Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab。
拾取prefab：Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentVisuals/PF_StudentVisual_<id>.prefab。
场景美术根：_Room3D/_StudentRoom_Model/StaticRoom/Model/AssetRoot。
既有灯光根_StudentRoomLighting保留；不要重跑全场景生成器。

材质、单位与空间
Blender XY地面/Z向上，对应Unity(X,Z,Y)。保持FBX AssetRoot轴变换，wrapper单位矩阵。
静态导出1230对象、1122mesh、155mesh碰撞；另1隐形窗洞BoxCollider。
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
game_console      GameConsole     (4.10,.898,5.09)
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
最终主源SHA256：31fda739063ad57e3525315c30c50c6445009a43ee0aade4c93146c598e72724。
交接Level02 SHA256：7766d5726acfcc7e83b209e5bb9bfa5f684adf51c9cf25510a89f27f1ae2a285。
17项静态保护比对全过，12项额外保护hash不变，包含儿童源/template/HUD修复/EditorSettings与共享地板。
25步真实WASD/E实走拾取7件及入镜通过。三个哑铃正常返回重力落地、W推动约.148m、E回收通过。
部署/放置与返回使用既有游戏API，不冒充按键测试；未传送/授予库存/注入力。
最终纯面朝向修正后重新接入、普通Play截图/Console0；未重新执行F掌机构建或便携箱V/F操作。
临时QA文件与设备已清理。交接时Edit/dirty=false/compile=false/missingScripts0/runInBackground=false。
最终图S01—S10在本轮证据目录。Level01→02流程由“项目功能开发”独立验收通过，见Flow_Handoff.txt。
流程结束已回正式Level02干净Edit状态；临时脚本/设备清理，场景与主源hash保持本次交付值。
