# Connected suitcase 导出增量草稿

状态：已按后续确定的结构编写本目录 `36_export_connected.py`，仅完成离线语法及配置读取检查，未运行 Blender/Unity，未修改任何冻结包。下列方案的可执行实现以该脚本及最新 `Rig_Config.json` 为准。

已确定：15 nodes / 8 meshes；新增 Slide empty、TelescopicHandle mesh、LidHinge mesh。HandleSlide 在 Assembly 下，默认 identity，轴 raw Z，独立动作均 .25 秒。行程从 config 顶层 `handleExtendedLocalRaw` / `handleRetractedLocalRaw` 读取；已弃用 -.268。当前主线程采用 -.22770，留握把与固定套头约1mm间隙。不得把这段说明当硬编码来源。

## 已核实的实现边界

- 基线：`../SuitcaseSideHinge_20261027/34_export_side_hinge.py`，经 `../06_export_room.py` 复用 Childhood 的 `34_export_full_room_unity.py` 与 `32_export_independent_unity.py`。
- `Scratch.clone()` 清除复制对象动画，再保留原局部矩阵、网格、材质；适合在新副本中独立安装新动画。
- `Scratch.export()` 使用 NLA strips、逐帧采样、零简化，不导出全部 actions；不能仅凭两个对象的 strip 同名就认定它们会合为一个 take。
- 冻结 SideHinge FBX 的每个 take 实际有 **108 条 TRS 曲线，只有 1 条随时间变化**。独立 take 的其余常量曲线也可能重置另一动件，因此原始多个 take 不可无筛选同时混播。
- `unity_transform()` 使用 H=(x,z,y) 共轭，输出统一语义坐标；真实 Unity 导入子节点局部基并不全部等于此 H 基。实际 SideHinge `LidPivot.localPosition` 为约 `(-.28,.006314,-.487364)`，源清单语义坐标为 `(-.28,.487364,.006314)`。新拉杆同样必须保留 raw 数据，并由 Unity 导入方校准实际局部端点。

## 推荐的最小结构与输出

1. 另存新完整源到本目录，新增 exporter，不覆盖 34 脚本或两个旧箱子目录。
2. `Suitcase_HandleSlide` 放在 Assembly/固定 Body 下，与 LidPivot 独立；只能带真正移动的拉杆握把与滑动杆。固定导套、箱壳、ContentsTarget 不得跟随它移动。
3. 保留原 pickup root、PackingPose、旧 wrapper/Assembly 缩放旋转以及 LidPivot 路径。几何拆分时保存默认闭合且拉杆伸出状态的世界顶点，避免把原握把同时保留在 Body 中造成重复。
4. `Models/Pickup_suitcase.fbx` 保留整箱层级，提供四个独立 take：

| take | 唯一允许变化的通道 | 端点 |
| --- | --- | --- |
| `Adult_Suitcase_Open` | LidPivot 局部旋转 | 闭合 → 长边侧开 |
| `Adult_Suitcase_Close` | LidPivot 局部旋转 | 长边侧开 → 闭合 |
| `Adult_Suitcase_Handle_Retract` | HandleSlide 配置轴的局部 location | 伸出 → 收回 |
| `Adult_Suitcase_Handle_Extend` | HandleSlide 配置轴的局部 location | 收回 → 伸出 |

5. Lid 独立 take 继续 24 fps、0..18 帧、0.75 秒。拉杆时长由 config 给出；暂建议 6 帧间隔/0.25 秒，不提前写死。
6. manifest 继续 `Suitcase_Packing.json`，新增独立 patch/variant `ConnectedHandle`、`handleAnimation` 与 `sequences`。保留材质清单引用与原文件收纳 .70 协议。
7. 不再硬断言 12 nodes / 6 meshes。由最终 config 明确预期节点/mesh 数量及名字；拆出拉杆、增加必要连接几何均须在白名单内，不能为了通过检查吞掉未知增删。

## 源 Blender 联动与运行时顺序

源 Open/Close 的预览由两动件各自的 action/NLA 在同一时间窗内评估，不将动画放到整箱根。

- 打开：HandleSlide 先收回；达到收回端点后，LidPivot 才开始打开。整个过程 Body 与 ContentsTarget 固定。
- 关闭：LidPivot 先闭合，HandleSlide 保持收回；箱盖闭合后才伸出拉杆，回到默认 standing/closed/extended。若运行时收箱后应保持拉杆缩回，只停在闭合子阶段，不强制播放 Extend。
- 最终源时间窗：收杆 1..7、箱盖打开 8..26；合盖 34..52、伸杆 53..59。HOLD_FORWARD 在中间保持收回及打开状态。清单分别记录源预览的间隔和独立动作范围；运行时连续顺序为 .25+.75 秒，不把组合写成单个 .75 秒片段。
- 独立 Retract/Extend 预览放到不重叠的后续时间窗。frame 1 必须闭合、拉杆完全伸出，维持默认外观。
- Scratch 中只建立四个独立 take，不能把源预览伴随 strips 直接全部复制进 FBX，否则会多导出重复 take。
- 当前 Unity runtime 自行插值 Transform、`importAnimation=false`，最小接入是依据清单按顺序驱动 HandleSlide 与 LidPivot。打开/闭合阶段需要包含新增的收杆/伸杆时间；保存、取消与回家时恢复相应两动件端点。
- 如果未来必须直接播放 FBX clips，Unity 端应把 Lid 两 take 限制为 LidPivot rotation，把 Handle 两 take 限制为 HandleSlide position，移除其它节点的常量曲线后再组合。不能把未筛选 FBX clips 并行叠加。
- 若额外要求“一个 FBX take 内含先收杆再开盖”，应另做显式组合烘焙输出或经验证的多对象 action/stack 导出；这超出简单添加两个 NLA strips 的可靠范围，不在本轮假装已经支持。

## Config 字段

实际源码已沿用主线程写入的顶层字段：`handleSlide` 字符串、`handleMesh`、`handleAxisRaw`、`handleExtendedLocalRaw`、`handleRetractedLocalRaw`、`handleRetractDistanceRaw`、`handleDurationSeconds`、`handleFrames`、`lidHinge`。下面仅保留最初结构化提案作说明；不是当前可执行配置格式。

```json
{
  "sourceBlend": "本目录中的新独立源",
  "handleSlide": {
    "sourceName": "Suitcase_HandleSlide",
    "parentSourceName": "Suitcase_Assembly",
    "axisRaw": "待确定 X/Y/Z",
    "extendedLocalPositionRaw": [0, 0, 0],
    "retractedLocalPositionRaw": [0, 0, 0],
    "durationFrames": 6
  },
  "expectedPickupNodes": "最终整数",
  "expectedPickupMeshes": "最终整数"
}
```

上面的端点是占位说明，不能照值执行。实际 exporter 必须读取完整局部端点，禁止假定默认 location=0；验证仅指定轴变化，另两轴、rotation、scale 不变。用原层级矩阵计算真实米制位移，不把 raw 行程直接当成 Unity 世界行程（Assembly 总缩放约 .83478）。铰链 axis/angle/pivot 仍全部取新 config，不锁死旧 -.28 支点。

manifest 的 `handleAnimation` 至少包含：真实 exportPath/parentPath、两 take 名、帧范围/时长、raw 轴与两个局部位置、原局部旋转/缩放、两个完整矩阵、H 语义端点以及两个 pickup-local 端点。注明这些是源坐标语义；Unity 必须结合真实导入父级矩阵形成实际 localPosition，不照抄 H 的 Y/Z。

## exporter 改动点及必要断言

- 将旧清理函数改为受限的动件动画清理，允许对象仅 `{LidPivot, HandleSlide}`；只允许已知旧箱盖与新拉杆 take 名、rotation/location 指定通道，无 drivers/constraints。其它源动画签名保持完全相同。
- 泛化动作生成器：Lid 操作配置轴的 `rotation_euler`；Handle 操作配置轴的 `location`，端点以实际默认矩阵为基础。加入 source 联动预览生成与 Scratch 独立 take 生成两个入口。
- 新 handle 无多余 scale 动画、无 whole-case 动画；外层 PackingPose 保持 identity。所有动作前后恢复默认伸出+闭合，最后源 world matrices、层级、其它动画应精确恢复。
- 独立拉杆片段的 keyframe 端点与 config 一致；source 联动开盖的第一帧 lid 非零之前，handle 必须已到收回端点；合盖未到零之前不伸杆。
- 保持原 root/Collider 接口与默认外包络约定；新增连接/导套允许内部必要重叠，但不能另增整个箱体缩放。记录 extended/retracted closed bounds、opened bounds 及联动扫掠 bounds，不能沿用旧纯箱盖扫掠数据。
- 确认固定 Body/ContentsTarget 不随两个动件改变，target 总比例为 1、文件最终世界比例 .70；不能给文件再乘 Assembly 比例。
- 真实 FBX 审计应有四个指定 take；每个 take 的“随时间变化曲线”只对应指定动件/通道。常量曲线数量另行记录，不宣称 raw clip 是可直接混播的单通道 clip。
- “两半连接贴合”需要最终 source mesh 的连接面/铰链几何验证，exporter 只保真导出，不能靠改根位置、scale 或 pivot 元数据证明贴合。记录拉链原接触、伸缩导套的设计重叠；不得笼统声称所有 mesh 在全程零接触。
- 延续本轮已发现的 ContentsTarget 导入坐标校准：文件是 XZ 纸面，导入 empty 的原始轴不应直接当文件目标轴。新 Unity 集成保留目标语义校准，不因换 FBX 又丢失；此事与 handle 行程分开记录。
- 新源和新包限定本目录。旧 SideHinge/Packing 包及原素材哈希保持不变；不触发整场静态导出、不修改 Assets。

可执行 exporter 已据最终字段完成，等待主线程完成连接几何并自行执行；此审查没有启动导出。
