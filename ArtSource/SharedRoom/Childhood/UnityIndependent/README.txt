儿童房：Unity 独立交互动画包
==========================

本包包含 14 个独立活动部件、28 段 Open / Close 动画，以及组装好的家具预制体。
每个抽屉、柜门、盒盖拥有自己的 Animator 和 Controller，分别控制；动画不修改家具的摆放位置。
书柜保持开放式，不配置动画。

导入方式
--------
1. 将整个 UnityIndependent 文件夹（包括所有 .meta 文件）复制到 Unity 项目的 Assets 下。
2. 使用 Generated/Prefabs 内的预制体。初始状态全部关闭。
3. 在需要控制的部件下面找到带 Animator 的 AssetRoot，设置其 IsOpen 参数：
      partAnimator.SetBool("IsOpen", true);   // 打开
      partAnimator.SetBool("IsOpen", false);  // 关闭
   每个 Animator 只控制自己直接子级的 Motion。不要在家具总根节点播放全部动画。
4. 动画末端会保持打开/关闭状态，不循环，不启用 Root Motion。
   动作过程中改变 IsOpen 会在当前动作完成后转向目标状态，避免中途跳变。

预制体与部件
------------
BedsideTable   床头柜：Child_BedsideTable_Drawer（1 个抽屉，含台面闹钟）
GameStorage    游戏机储物柜：Child_GameCabinet_Drawer_00 / 01（2 个抽屉）
Wardrobe       衣柜：Child_Wardrobe_Door_L / R、Child_Wardrobe_Drawer（2 门、1 抽屉）
ToyCabinet     玩具柜：Child_Cabinet_Door_L / R（2 门），内含下列两个盒子预制体
BlockBox       积木纸箱：Child_BlockBox_Flap_Front / Back / Left / Right（4 片盖）
BubbleBox      红色泡泡棒盒：Child_BubbleBox_Flap_Front / Back（2 片盖）

ToyCabinet 已包含 BlockBox 和 BubbleBox；使用完整玩具柜时无需重复放入两个盒子。
单独的盒子预制体可用于拿出盒子或其他房间。

开箱顺序
--------
所有独立动画立即开始运动，各用 35/24 秒，可通过各自 Animator.speed 调整。
放在柜子内时先打开玩具柜门，再打开盒子。
积木纸箱先打开 Front / Back，再打开 Left / Right；关闭时顺序相反。
该顺序由游戏交互逻辑调度，各部件的独立动画不包含其他部件的等待时间。

文件组织
--------
Models/                 6 个静态家具/盒身 FBX，含精确定位的 Socket
Components/             14 个活动部件 FBX，每个仅有自己的 Open、Close 两个 take
Generated/Animations/   28 段开合 .anim，另有 28 个端点姿态 clip 用来保持打开/关闭
Generated/Controllers/  14 个独立 Animator Controller，参数统一命名为 IsOpen
Generated/Prefabs/      6 个组装完成的预制体
Independent_Animations.json  部件、模型、动画和插槽映射表
Editor/                 可重新生成以上 Unity 资产的编辑器工具

如果修改 FBX 后需要重新生成，菜单：
Tools > Mirror Of Life > Build Independent Room Props
工具只更新此包内的 Generated 资产，不修改当前场景。

Blender 源文件
-------------
上一级 MirrorOfLife_ChildhoodRoom.blend 中也保留了每个部件各自的 Open / Close Action。
每段独立 Action 仅有一个对象槽，帧 1—36 即完整开合；Preview Action 保留整屋分步演示。
Unity 导入使用本包提供的 FBX 和预制体，避免整屋 .blend 的所有 Actions 混入同一次导入。
原始通用房间 Template 副本保留。

验证结果
--------
已在 Unity 6000.2.12f1 的独立临时项目中实际导入并验证：
14 个控制器的打开、保持、关闭均通过；其他部件的位置不受影响。
4 个抽屉分别水平向外移动 0.27 / 0.28 / 0.28 / 0.36 米。
6 个预制体的实际网格尺寸与位置均与 Blender 源文件一致。
详细结果见 Generated/Build_Report.json。
