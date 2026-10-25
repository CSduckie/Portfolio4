第一关边界、住宅等高与学校放大 — 2026-10-22

场景：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity

完成
- 复用并确认最左端LeftBoundary空气墙。其右侧碰撞面X168，尺寸0.3×20×6；玩家中心被挡在X168.275，持续向左输入不穿越。
- 当前场景的CM_Side新增ChildTownCameraBounds扩展；仅Play Mode在Cinemachine Finalize阶段限制最终可见范围X168..284，按镜头真实半高和输出宽高比计算半宽。不改共享PF_CinemachineRig、其他关卡、镜头尺寸或旋转。
- 修正原先仅把跟随目标限制到minX+6的不足；16:9、ortho5.6下最左中心X177.9556，画面左缘X168。
- 同地面住宅Start_House、Left_New_House、Campus_Cottage屋顶统一到Y3.9（误差小于0.00001m），采用等比例缩放与重新接地。高低平台的其它建筑仍按所在台面布置，学校单独作为地标放大。
- 全Assets搜索未发现专用学校建筑模型。保留现有HousePreset09改装校舍，主体等比例放大1.4倍，屋顶从Y6.735升至Y8.229，扩大校牌并增加校园旗帜。楼梯、老师、终点触发器与玩法碰撞不变。

验证
- 左侧连续400 ticks行走后继续120 ticks压墙，玩家接地且未穿墙。
- 4:3、16:9、21:9、32:9均验证实际输出相机：左界168、右界284。
- 最终受限相机驱动的背景视差误差为0，返回房间后镜中姿态一致。
- Current/Saved保护通过，房间和原玩法参数保留；扩展组件单独验证当前和保存状态。
- 本轮未重新执行完整解谜流程。

查看
- 03_Equal_Houses.png：住宅等高。
- 04_Enlarged_School.png：学校放大。
- 01_Left_Bound_Runtime.png、02_School_Runtime.png：运行画面。
- Before_Bounds.unity.txt：修改前场景备份。

重建入口仍为ChildTownSunnyPass.Apply，边界组件和房屋调整已写入该流程。
