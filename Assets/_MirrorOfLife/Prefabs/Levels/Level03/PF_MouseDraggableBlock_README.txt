鼠标拖动方块预制体

资源：PF_MouseDraggableBlock.prefab

使用方法
1. 将整个 PF_MouseDraggableBlock 拖入 Level03，放到 2D 地块同一深度。本关为 Z = 40。运行前应让 Block 的实体没有陷在其他地块、门或玩家里。
2. 展开预制体，选择 MovementBounds。修改 BoxCollider 的 Center / Size，或点击 Edit Collider 在 Scene 窗口拖动绿色边框。这就是可拖放范围。
3. Block 与 MovementBounds 是同级对象。游戏只移动 Block，范围框留在原地。移动整个预制体根节点会一起搬动起点和范围，适合布置另一处谜题。
4. 运行后先在 3D 拾取鼠标，进入 2D，按住左键拖动方块，松手放置。C 取消。预制体自动加入当前场景的鼠标系统，无须手动修改 Targets。

范围规则
- 整个方块都必须在范围框内；方块更大时，可用的中心移动范围会相应缩小。不能穿过墙体、门或玩家。
- 范围框可以移动、旋转和缩放。调整后按实际 BoxCollider 的局部 Center / Size 与世界姿态计算。
- 保持 MovementBounds 的 Is Trigger 勾选；它只用于定义区域，不是实体墙。禁用这个 Collider 仍保留几何范围配置。
- 范围只限制鼠标拖放，不作为重力的地面。放下后方块会下落到真实地面；若落到框外，仍可抓起并拖回框内。请把范围下缘设在预计落地高度之下，便于使用。
- 不要把 MovementBounds 放到 Block 子节点内，否则它会跟着方块移动；这种配置会拒绝放置。
- 在 Block 的 Adult Draggable Block 组件里清空 Movement Bounds，可以恢复不限制区域的自由拖放。
- 若使用吸附槽，Shift 仅关闭吸附，不会绕过范围或碰撞检查。

更改方块本身的大小
选择 Block，调整它的 Transform Scale，可让实体、外观与碰撞尺寸一起变化。范围框是兄弟节点，不会跟着变大。也可调整 Block 的 BoxCollider Size / Center，但须同步调整 Visual 子物体以保持外观一致。

本预制体使用现有中年关卡的 GameSession / AdultMouseController，需要场景中已有该系统。

Level03 现有三处机关已使用此预制体的实例，每个实例有独立的 MovementBounds。
Hierarchy 搜索 MouseBlock_01_Prefab、MouseBlock_02_Prefab、MouseBlock_03_Prefab，展开后选择 MovementBounds 即可修改范围。
当前范围为世界坐标；各实例的范围 Transform 在中心位置，BoxCollider Center 为 (0, 0, 0)：
01：中心 (230, 2, 40)，Size (12, 7, 3)。覆盖第一处凹槽与两侧可落地区域。
02：中心 (243.5, 2.25, 40)，Size (10, 7.5, 3)。留出从平台左侧举起、越过平台、填入右侧台阶的空间。
03：中心 (264, 2.75, 40)，Size (14, 8.5, 3)。覆盖下层悬台起点、台阶与右侧凹槽。
三块各自保留原实体大小、初始位置和吸附槽；范围调整属于场景实例覆盖，不会改变另外两块或预制体资源。
