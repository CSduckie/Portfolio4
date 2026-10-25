第一关小镇场景替换 / 2026-10-22

实际关卡：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
美术根节点：_MirrorWorld/_ChildTown_Level01
素材来源：项目内 PolygonTown + PolygonGeneric。具体原始预制体见 Native_Sources.txt；终点老师由 SM_Chr_ShopKeeper_01 静态摆姿并烘焙。

六个区域：住宅台地 / 咖啡店与积木槽 / 书店街 / 公园开关门 / 悬空断路 / 学校终点。
沿用第一关 X180–284 的关卡结构。33 段地形外观与现有碰撞边界误差为0。
保留原1米积木槽、4米及8米断路、高台下方净空、悬空开关台、双门、检查点和学校交付。

保护验证：106个镜中世界碰撞体未改变；原始对象变换、玩法逻辑绑定、完整Room3D、4个相机及URP设置、RenderSettings和LightingSettings未改变。
新增美术没有Collider。旧庭院美术已隐藏保留；Before_Town.unity.txt为本次替换前完整已保存场景副本，Protection_Before.json为只读基线。
Protection_After.json和Protection_Saved.json均通过。Saved_Art_Validation.txt确认重新打开场景后美术与机关引用仍有效，未出现材质丢失或Shader错误。

运行验证：通过原始交互API拾取泡泡棒，逐点传送到测试位置，验证A/B开关及门体显隐、3个检查点及颜色、3秒/0.9米泡泡、NPC交付完成、房间往返后状态保留。
这是逐点交互验证，不代表从起点连续操作通关；详见 Runtime_Checks.txt。
Play_Actual_GameView.png是包含原HUD的真实Game View；其他区域图由同参数临时正交相机拍摄。00_Full_Route.png仅扩大取景展示全图，没有改变游戏相机。

最终Unity状态：Level1TestScene，Edit Mode，已保存，默认闭门。
复建入口：MirrorOfLife.Editor.ChildTownLevelIntegration.Apply()。须处于该已保存场景的Edit Mode；在原玩法或房间已被后续任务修改后，保护基线会阻止复建，需建立新的迁移基线。
