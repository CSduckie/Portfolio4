新增家具补光、下午光与游玩清晰度（2026-10-21）

场景：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
通过 Unity MCP 编辑、检查并保存；最终为 Edit Mode，场景无未保存修改。

本轮结果
- 窗光由原偏橙色改为浅黄下午光：Sunlight_ThroughWestWindow Color (1,.93,.78)，Intensity 3800，原日照方向和实时窗格阴影保留。
- DoorSide 反射补光改为 (1,.95,.85)，避免房间阴影整体偏橙。
- 房间局部调色：White Balance Temperature 10、Tint 0，Bloom 开启 High Quality Filtering；原曝光 .3、对比 10、Bloom .16 保留。
- 新增奖柜/奖状、琴盒、L形书桌的局部补光，以及顶部灯管向下的实际照明。补光强度较低，继续以窗光为主要方向。
- 琴盒补光带软阴影，从房间内侧前上方照入，打开时能看到琴身、内衬与盖内琴弓。
- 修复 CHADD_TubeDiffuser 材质发光重新加载后被关闭的问题：_EMISSION 和 BakedEmissive 标记保持一致，发光颜色 (2.2,2.09,1.804)。未进行光照烘焙；实际室内照明来自灯管下方的 Light。
- ChildhoodAdditionsImport.cs 的 ConfigureMaterial 同步保留发光材质的 BakedEmissive 标记，避免未来增量导入再次被 URP 材质验证清掉 _EMISSION。本轮没有重跑导入或房间重建。

调整入口
预制体：Assets/_MirrorOfLife/Prefabs/Lighting/PF_ChildhoodDaylight.prefab
场景实例：_Room3D/_DaylightLighting（本轮已应用回预制体）
调色：Assets/_MirrorOfLife/Data/Lighting/VP_ChildhoodDaylight.asset
灯管材质：Assets/_MirrorOfLife/Art/ChildhoodAdditions/Materials/CHADD_TubeDiffuser.mat

新增 Light 参数（世界坐标，均为 Spot / Default层掩码）
Fill_AwardsAndCertificates：位置(-2.30,2.65,-2.25)，朝向(-2.30,1.35,-3.84)，Intensity 2.4，Range 3.6，Outer/Inner 90/55，无阴影。
Fill_ViolinCase：位置(1.65,1.10,-2.95)，朝向(1.95,.13,-3.70)，Intensity 1.2，Range 2.4，Outer/Inner 85/50，Soft Shadows，512分辨率。
Fill_StudyDesk：位置(2.7,2.35,2.55)，朝向(3.5,.9,3.05)，Intensity 1，Range 3.1，Outer/Inner 110/65，无阴影。
CeilingTube_Downlight：位置(0,3.075,0)，朝正下方，Intensity 1.3，Range 5.5，Outer/Inner 145/100，无阴影。
四盏颜色均为 (1,.96,.88)。日光组现有7盏Light；范围限制在房间附近。

清晰度诊断与修正
- 实时确认 PC Render Scale=1、输出1920x1080、动态分辨率关闭、相机AA=None。
- 运行时 Room Volume Stack：DOF Off，MotionBlur Intensity 0，没有引起全屏模糊的景深/运动模糊。
- 修改前 GameView 窗口1025x544，1080p图像按0.484259缩放，仅约930x523显示。小字和模型细节在这一缩小预览中损失。
- 已将 GameView 播放行为改为 PlayMaximized。实测播放窗口2560x1269，保持1920x1080输出、Scale=1，完整1:1显示。
- 退出播放恢复原停靠布局，因此 Edit Mode 小窗口仍可显示缩小预览；下一次 Play 会自动最大化。
- 未通过锐化或修改2D/全局渲染比例处理问题。该修正属于本机编辑器预览设置；未验证独立构建或其他显示器。

验证
- _MirrorWorld 244个物体的全部序列化快照前后完全相同。
- Camera_Side及URP Camera Data序列化快照完全相同。
- _ChildhoodAdditions 与 _ChildhoodRoom_Model 全层级序列化快照相同，家具几何、动画和交互绑定未改变。
- 15个家具动画绑定全部配置有效，缺失脚本0。
- Play Mode通过现有 AnimatedRoomFurniture.TryInteract 路径打开、关闭琴盒，Animator自然推进，拍摄打开受光画面。
- 实际两次 Room→Side→Room 往返通过；Side post=false、shadows=false、orthographicSize约5.600004；返回Room post=true。
- 重编译及再次进入Play后，灯管_EMISSION仍开启，BakedEmissive标记保留。
- 最后控制台错误0、警告0。未重新运行完整玩法测试集。
- 测试期间临时开启runInBackground、移动玩家、隐藏截图用Overlay均已还原；未更改这些项目默认设置。

截图说明
Afternoon_Final_NativeScreen.png：最终原生1080p ScreenCapture，临时隐藏HUD后捕获，推荐作为视觉验收图。
GameView_Return_Verified.png：镜面往返后的实际GameView合成帧，含HUD；家具与房顶显示正常。
Awards_After.png / Violin_Open_After.png / StudyDesk_After.png：局部补光检查。
Side_Unchanged.png：镜中实际画面。
Room_Before.png：本轮调整前默认视角。
Room_Final1080.png、Afternoon_Final_Composited.png：指定相机/独立重渲染路径出现部分物体缺失的诊断截图，不作为验收图。原生ScreenCapture和实际GameView未复现该现象；未因此修改场景材质或玩法。

备份与证据
Level1TestScene.before.unity.txt、Daylight.before.prefab.txt、Grade.before.asset.txt、TubeDiffuser.before.mat.txt。
*.before.txt / *.after.txt：受保护层级和相机快照。
GameView.before.json / GameView.PlayMaximized.json / GameView.after.json：编辑器显示参数。
RuntimeDiagnostics.txt / MirrorSmoke.txt / FinalState.txt：运行与最终状态记录。
