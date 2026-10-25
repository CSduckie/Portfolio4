第一关阳光小镇修订 — 2026-10-22

场景：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
美术根：_MirrorWorld/_ChildTown_Level01/_SunnyPass

本轮调整
1. 玩家 SonVisual 仅做场景内脚底视觉校正；实际接地后鞋底约高于碰撞面 0.002m。
2. 房屋灰色裙基埋入庭院基础，建筑、花草与沿街摆件落地。
3. 40 块道路网格为真正水平 XZ 平面，所有顶点 Y 高差为零；保留正交侧视，不倾斜路面求可见。
4. 左侧可行走区从 X180 延伸到 X168（12m），原空气墙移至右边界 X168；相机展示与关卡启动参数均为 minX168。
5. 平台下方增加 63 块砖面到 Y-10，外露庭院底座换成砖材质。无新增美术碰撞；4m/8m真缺口和空中平台下方保持开放。
6. 增加远景房屋、柔和山丘、花草和晴天色调；美术使用自己的材质，房间灯光保持原值。
7. 14 组云挂载 ChildTownCloudDrift，以 0.20–0.35m/s 正向横移，在 X140–325 循环；房间镜中也持续播放。

检查
- Protection_Saved.json：保留原关卡碰撞与玩法，仅授权新增延伸地面、移动左墙，以及两个对应镜头左界字段；房间、相机镜头与全局渲染设置未改变。
- Art_Checks.txt：水平路面、砖面数量、缺口无遮挡、补砖无碰撞。
- Runtime_Checks.txt：记录过程和最终验收；中间 180-tick 返程只走了9m，后以300-tick/15m正确复测通过。发现旧启动边界覆盖后已修正，最终镜头中心X174通过。
- 左端玩家中心 X168.275，继续向左输入无法越墙；往返原 X180 接缝正常。
- 云正常随Update移动，实测时间/位移匹配速度，单圈循环位置正确。
- 本轮未重跑完整关卡解谜流程；原核心结构由保护快照逐项验证。

查看效果
- 02_Homes.png：住宅区正交画面。
- Town_Sunny_Overview.png：六区域拼图。
- 00_Full.png：整段场景全景。
- 07_Runtime_Left_Wall-1.png：修正边界后的运行画面。

回退资料：Before_Sunny.unity.txt 为本轮修改前场景备份；Original_Art_Layout.json 记录原美术变换。不要用旧 ChildTownLevelIntegration.Apply 重建本次扩展；修订入口为 ChildTownSunnyPass.Apply。
