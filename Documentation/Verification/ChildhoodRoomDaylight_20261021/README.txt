儿童房白天光影调整（2026-10-21）

场景：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
已通过 Unity MCP 编辑、保存和检查实际画面。最终停在 Edit Mode，场景无未保存修改。

画面处理
- 暖日光由西侧窗户斜照进房间，使用现有窗框、窗帘、家具产生实时投影，床铺和地板有清晰窗格明暗。
- 使用远处窄角度 Spot 模拟方向稳定的太阳，范围限定在房间附近，保留原全局 Key_Directional 与环境光，不改变镜中角色光照。
- 降低两盏原有补光的强度，调整冷暖关系，保留阴影细节。这两盏无阴影灯用于模拟室内反射，并非新增烘焙 GI。
- 增加窗外明亮底色。外侧面片无碰撞、不投影，不挡日光或玩家交互。
- 只对房间相机开启后处理；房间范围内的 Local Volume 使用 ACES、轻微暖色、对比、Bloom 与暗角，没有景深模糊。

分类与可调入口
灯光预制体：Assets/_MirrorOfLife/Prefabs/Lighting/PF_ChildhoodDaylight.prefab
场景实例：_Room3D/_DaylightLighting
  Sunlight_ThroughWestWindow：Light 的 Intensity / Color、Transform Rotation 调整日光强度、色温倾向与方向。
  WarmBounce_WindowSide / WarmBounce_DoorSide：室内补光强度与颜色。
  Room_DaylightGrade：局部调色 Volume。
  Exterior_DaylightSky：窗外明亮底色。
调色配置：Assets/_MirrorOfLife/Data/Lighting/VP_ChildhoodDaylight.asset
窗外材质：Assets/_MirrorOfLife/Materials/Lighting/M_ExteriorDaylight.mat

当前数值
日光方向 (1,-0.42,-0.5)，位置 (-29.835,12.425,14.375)，范围60，外/内角22/20度，强度3800，颜色(1,0.84,0.66)。
日光强度按距窗约30米的局部光源衰减校准，不能直接与原 Directional 的1.6强度作比较。
实时软阴影，单灯自定义2048分辨率，Depth Bias0.03、Normal Bias0.08、Strength0.94。
补光强度2.4 / 3.2，范围9.5。
White Balance Temperature18 / Tint3，Post Exposure0.3，Contrast10，Saturation2，Bloom0.16，Vignette0.1。

验证
- 修改前/后以及退出 Play Mode 后，_MirrorWorld 的244个物体及全部序列化快照完全一致。
- SideCamera 与其 URP Camera Data 的序列化快照一致；运行时后处理false、阴影false、正交尺寸约5.600004（原配置5.6）。
- 实际调用已有镜面进入/返回流程完成一次往返；返回时 Room 模式正常、Room post=true，眼高约1.304999。
- 原场景检查通过：14个家具动画绑定、2个游戏机、镜面引用有效、0缺失脚本。
- 最终控制台0错误、0警告；无运行时脚本、玩法逻辑、2D地形或全局渲染管线改动。
- 本轮为照明与实际画面/镜面往返检查，没有重新运行此前完整玩法测试集。

截图
Daylight_Before.png：调整前。
Daylight_Final-1.png：最终默认游戏相机画面（无HUD）。
Daylight_GameView.png：Play Mode实际游戏界面。
Daylight_03.png：窗户与床铺侧向观察。
Daylight_SideUnchanged.png：镜中画面。
Daylight_Final.png：运行时近距离柜内检查画面，不是本轮灯光总览。

备份与证据
Level1TestScene.before.unity.txt：调整前场景备份。
MirrorWorld.before.txt / MirrorWorld.after.txt、SideCamera.before.txt / SideCamera.after.txt。
MirrorSmoke.txt、FinalState.txt：实际运行及退出后的状态。
后续重建房间模型时请保留独立的 _DaylightLighting 实例、RoomCamera 后处理开关与上述配置资源。
