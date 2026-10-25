儿童房导入与交互验收 — 2026-10-21

目标场景
Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
已保存，最终留在 Edit Mode。

协作
原第一关聊天「项目功能开发」负责运行时交互、中文显示、绑定器与专项测试。
本任务负责完整房间导出、URP材质、场景替换、原镜子/积木/泡泡棒接线和真实场景验收。

交付
- _Room3D/_ChildhoodRoom_Model：完整静态房间及 BedsideTable、GameStorage、Wardrobe、ToyCabinet 四个家具预制体。
- 66 个 URP 材质，含深红木纹与透明窗玻璃。完整静态房间与20个独立家具/部件FBX均已导入。
- 14 个独立 Animator：床头柜抽屉1、游戏柜抽屉2、衣柜门2/抽屉1、玩具柜门2、积木盒盖4、泡泡棒盒盖2。
- 瞄准后按 E 打开，再按 E 关闭；书架保持静态。
- PS 与 GBA 各有独立交互，底部显示“你现在没做完作业，不可以玩。”，不进入背包。
- 3D 房间 HUD/提示使用中文；字幕位于底部操作提示上方。2D 模式恢复原有文字和字体。
- 屋顶默认关闭，摄影背景不显示，旧灰盒与旧泡泡棒圆环隐藏。
- Blender主文件及原始通用模板未在本次Unity集成中修改。

2D保护
- _MirrorWorld 244个对象、923条对象/组件序列化记录，首次导入与绑定前后逐条比较：0差异。
- 新镜面尺寸3.36×1.85m，为旧镜面宽高的一半；3D投影比例由2.962963校准为5.925926。
- 五个积木缩为旧实际尺寸的一半，约0.16875m，维持原有一格投影足迹。
- 运行时镜中摄像机OrthographicSize实测5.60000372，与原5.6的差异为浮点误差。
- 未编辑2D布局、物体、标牌、路径或关卡玩法。

验证
- ChildhoodChineseTextTests：14/14通过。
- ChildhoodRoomInteractionPlayTests：4/4通过，含真实E输入、独立动画、快速重复按键、库存隔离和输入限制。
- 真实场景14部件：开启动作均有对应位移/旋转，关闭后位置误差0、旋转误差0。
- 真实场景PS/GBA：确切中文字幕、背包不变、字幕位于底部，截图检查无文字重叠。
- 交互射线：开启柜门和盒盖后，22/22目标能从至少3个可站立且连通的位置被命中。
- 镜面进入2D及返回3D成功；返回后玩家位于房间内(约0.20,0.09,-0.45)，RoomInputActive=true。
- 最终运行Console：0条错误。
- 结构检查：14独立Animator、2游戏机、66材质、0缺失脚本、屋顶隐藏、镜面引用完整。

关键记录
Level1TestScene.before-room-import.unity.txt：导入前场景备份。
MirrorWorld.before.txt / MirrorWorld.after.txt：2D序列化基线与第一次导入后的对比。
final-integration-save.json：最终重入集成、绑定和保存结果。
edit-tests-result.json / play-tests-result.json：专项测试结果。
ray-reachability.json：22目标的可站立位置、瞄准点和遮挡信息。
mirror-entry.json / mirror-return-and-close.json：进出镜面与最终关闭姿态。
final-console.json：最终运行错误日志结果。
Assets/Screenshots/ChildhoodRoom_FinalSubtitle.png：最终字幕布局截图。
Assets/Screenshots/ChildhoodRoom_Imported_Overview.png：Unity整体房间预览。

维护入口
MirrorOfLife.Editor.ChildhoodRoomAssetPreparation.Prepare()：准备材质/重建独立动画资源。
MirrorOfLife.Editor.ChildhoodRoomModelIntegration.Integrate()：仅集成已打开的Level1TestScene，不自动保存。
MirrorOfLife.Editor.ChildhoodRoomInteractionBinder.Bind(session, roomRoot, ps, gba)：绑定交互，不自动保存。
MirrorOfLife.Editor.ChildhoodRoomImportVerification.Inspect()：EditMode结构检查。
中文字体目前使用Windows已安装的中文字体；跨平台发布可给ChildhoodRoomChinese.chineseFont指定项目内字体。
