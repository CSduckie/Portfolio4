儿童庭院 23 米样板 / Unity 导入验收
完成时间：2026-10-21 晚间（目录日期沿用 UTC 命名）。
结果：已导入、替换、保存并重新打开验证。此目录的 Integration_Report.json、Reload_Validation.json、Runtime_*.json 和 Final_Editor_State.json 为最终证据。

交付范围
- Level1TestScene 中 X199–222 的 9 个地形对象、Door_A 和 Switch_A。
- Blender 源：ArtSource/ChildWorld/Sample01/MOL_Child_Courtyard_Sample01.blend。
- Unity FBX、23 个 Unlit 材质和 87 个规范化网格：Assets/_MirrorOfLife/Art/ChildCourtyardSample/。
- 88 个导出网格包含一个激活状态备选菱形；Unity 复用同一开关核心并通过颜色切换，因此实际使用 87 个网格（11 核心 + 76 装饰）。
- 独立装饰根位于 _MirrorWorld/_ChildCourtyard_Sample01；门饰挂在原 Door_A，开关图案挂在原 Switch_A。
- 原关卡其余区段仍为原有外观，没有铺设完整关卡。儿童2D与镜面相机背景色采用样板雾蓝色。

实施方式
- 原地形 GameObject、Transform 和 Collider 保留，仅替换 MeshFilter/Renderer 的可见网格与材质。
- 核心网格按原对象局部坐标归一化，不改变原来的非均匀 Scale 与开关 45 度旋转。
- FBX 实测导入坐标为 (-x,z,-y)，导入工具额外绕 Unity Y 旋转 180 度，再平移到 (199,0,40)，之后验证全部 88 个节点的包围盒。
- Door_A.closedVisuals 绑定 8 个门叶/饰件 Renderer；原门碰撞体及开门逻辑保留。开关、底座和背景拱门不被门叶隐藏。
- LevelSwitch 保留原引用与交互范围；颜色设为珊瑚/暖黄。新增 ChildCourtyardSwitchVisual 只跟随 IsOn 切换短划与勾号，不控制机关或碰撞。
- 已显式记录嵌套 Prefab 实例的修改，保存后重新打开，11 个核心网格、材质和机关引用均保留。
- 不生成新的 Collider/Rigidbody；全部样板 Renderer 使用 URP Unlit，无投影/接收阴影。

验收结果
1. Blender→FBX：88/88 网格回读通过，最大误差 0.00000143 米，源 .blend 哈希保持。
2. Unity 导入前：88/88 节点包围盒校验通过。
3. 场景替换后：11/11 核心网格边界匹配原 Collider；保存重开最大误差约 0.0000165 米。
4. _MirrorWorld 原有 106 个 Collider 的属性与 Transform 前后快照完全相同；没有增加碰撞体。
5. 本次迁移前后 _Room3D 组件快照完全相同，GameSession/MirrorProjection/SideMotor/LabPresentation 序列化引用保持。
6. 新外观组件 EditMode 测试通过：MarksFollowSwitchStateBothWaysWithoutChangingGameplay。测试任务 9a9082ea71a947b4af1647d3acf3283c，1 项完成、无失败。
7. Play 验收：通过真实 EnterSide 转场进入；角色在悬挑下 Grounded=true，开关在原交互范围内。
8. 调用现有开关 TryInteract 成功；门叶隐藏、原 Collider 关闭、开关保留可见、暖黄勾号正确显示。
9. 真实 EnterRoom → EnterSide 往返后，已开启门和开关状态保留，角色仍正常站立。
10. 最终已回到 Edit Mode：dirty=false，runInBackground=false；默认门关闭状态保留。控制台本次收尾读取 0 条错误。
11. Room SMAA High、renderer 2、allowBlockDrop=true 保留；Side renderer 1，正交尺寸5.6，shadow/PP关闭。
12. Level02/03/04 文件哈希保持；最终哈希见 Final_File_Hashes.json。

视觉证据
Unity_01_Overview.png：实际Unity场景正交全景。
Unity_02_Play_Closed.png：Play中角色位于原开关旁，门关闭。
Unity_03_Play_Open.png：触发后门消失、开关激活。
采用与原2D相机一致的正交尺寸和专用renderer，临时全景机位用于展示完整23米样板；未改变游戏跟随镜头或人物尺寸。

原始场景备份
Level1TestScene_Before.unity.txt 保留本轮接手时已保存的3D床3.40米、房间AA与X丢落基线。
Integration_LastAttempt.txt 记录已修复的中途天空颜色读取问题，不能作为最终状态；最终结果以本文件开头列出的成功报告为准。
未宣称完成整关人工通关或所有玩法回归。功能聊天原有低积木推动问题仍由其后续收尾。

协作交接
本轮 Unity 工作已完成并保存。按用户最新床+30厘米要求，先交房间建模聊天同步3.70米床，再由其交还项目功能开发完成低积木推力回归。后续房间同步应以本轮已导入2D美术的场景为基线。
