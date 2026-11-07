# Level03 无阴影办公室细化增量（草稿，未安装）

状态：只读审查了现有两个 Builder、素材目录、73 件增量回执和已保存场景快照；未操作 Unity、未改 Assets、未执行本构建器。可审核入口为 `AdultOfficeRichnessBuilder.cs.txt`，拟安装为独立 Editor 脚本，调用 `MirrorOfLife.Editor.AdultOfficeRichnessBuilder.Build()`。

## 构图

参考图的关键是成组功能区、完整家具组合与前后层次。本轮使用原 Synty 网格和图集组成新背排，全部放在 `13_OfficeRichness`，保留所有已有物体的位置和材质。

| 新组合 | 世界 X | 地面支撑 | 内容 |
|---|---:|---|---|
| 会议茶水角 | 202.55 | Upper_Base_Left | 木饰面、台柜、咖啡壶、满杯托盘、小植株、厨房标牌、海报 |
| 开放办公背排 A | 222.30 | Upper_Base_Left | 蓝色背板、两侧隔断、接缝柱、木桌、电脑、椅子、文件、笔筒、暖色杯、隔断海报 |
| 开放办公背排 B | 232.45 | Upper_Base_Right | 同类组合，椅子和隔断海报有变化 |
| 打印档案后墙 | 239.05 | Upper_Base_Right | 双低柜、资料盘、文件夹、带支架墙架、书本、图表 |
| 主管区行政工位 | 260.20 | Lower_StartGround | 与主管原书架形成背景行政工位，保留主管及原家具 |
| 阅览区后排工位 | 279.95 | Lower_BossPlateau | 与原前排桌形成层次，原上层档案室不动 |
| 交接资料柜 | 327.00 | ArrivalFloor | 双低柜、墙架、文件、图表，处于原交接桌后方 |

另：在现有会议白板正面增加源 Stocks 图表；在现有会议桌和办公桌的空余支撑面上选放杯、文件、笔筒。桌面无空位就跳过该可选物体，不移动旧物体。

预计固定 84 件左右，另有约 10–25 件桌面小物。实际以构建回执为准，未宣称已经达到参考截图的完成度。

## 材质与深度

- 原暖灰墙保留；源蓝隔断、木桌、米灰柜体形成主色，红杯和文件封皮只作小面积暖色点缀。
- 仅生成 `Art/AdultOfficeSynty2D/Richness/Materials` 内的新材质，保留源贴图、UV 与纹理偏移；使用现有 `MirrorOfLife/ChildTownPalette`，Haze 为 0.025。不改源素材或原材质。
- 主体家具约 Z47.25–48.20，隔断 Z49.10，木饰面背墙表面 Z49.34。所有 Renderer Bounds 必须严格处于 44 < Z < 52。
- 无新增阴影、Collider、脚本、Animator、Light、Probe。模型只保留 Transform / MeshFilter / MeshRenderer。

## 已验证可用的源资源

31 个 prefab 的完整路径、源尺寸、材质、组件资料见 `SourceAssets.json`。全部路径已在本地逐一确认存在，主要路径为：

- `Assets/Synty/PolygonOffice/Prefabs/Props/Furniture/SM_Prop_CubicalWall_01.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Furniture/SM_Prop_CubicalWall_01_Half.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Furniture/SM_Prop_CubicalWall_Pillar_01.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Furniture/SM_Prop_Desk_04.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Furniture/SM_Prop_Chair_03.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Desk Props/SM_Prop_Computer_Setup_02.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Desk Props/SM_Prop_Cup_Pens_01.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Desk Props/SM_Prop_Folder_Holder_02.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Desk Props/SM_Prop_Coffee_Tray_01_Full.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Wall Props/SM_Prop_Poster_Stocks_01.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Wall Props/SM_Prop_Shelf_Wall_03.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Kitchen Props/SM_Prop_Kitchen_Counter_01.prefab`
- `Assets/Synty/PolygonOffice/Prefabs/Props/Kitchen Props/SM_Prop_CoffeeMachine_Dripper_01.prefab`

## 构建防护与验收

1. 只允许单独打开正式 Level03、稳定 Edit Mode、场景已保存；11 和 12 两个旧层必须存在。
2. 在独立 PreviewScene 中制作完整组合，先执行深度、组件、材质、门/压板 XY 留空区、既有家具 3D Bounds 相交检查。若失败，正式场景不添加新根；新任务资产可留作诊断。
3. 地面组合使用既有对应 BoxCollider 的实际 top，检查新物体 X 范围完全落在该地段。2D 背景是支撑面的横向延伸，故不使用玩法 collider 的窄 Z 宽度判定背景家具支撑。
4. 桌面物品使用真实 mesh 向上三角面。可选桌面物品还检查四个接触角、已有物品 Bounds 和本轮已摆物体，空位不足则记录跳过。
5. 单次追加新根后，比较所有已有对象/组件快照（仅允许 owner 子列表增加13层），保留原路线、门机制、压板、摄像机、玩家、主管、箱子及 3D 房间。
6. 需根任务通过 MCP 安装编译和执行；建议从 X202.55/222.30/232.45/239.05/260.20/279.95/327.00 分别截图确认，不合适的新组合仅调整 13 层。不要为使脚本通过而放松原物体保护或门/压板留空检查。
7. 场景不会由草稿自动保存。视觉验收后再保存；运行一次遇到已存在 13 根会退出，不重复生成。

## 明确限制

未在 Unity 中编译、执行或渲染，固定位置是依据已保存快照和 Builder 坐标推导的候选布局。尤其 X222.30 的工位与现有矮柜、X260.20 的新工位与原书架，在横版投影里可能重叠较多，需要现场截图决定是否减少新组合。旧 73 件已占用的上层档案、狭窄连廊和中庭跳台这次不继续堆放。

原始参考使用斜俯视和光影；本项目仍是横版无阴影，可以接近摆设密度与色彩层次，但不能把参考的可见桌面面积、阴影效果直接视为同一验收结果。
