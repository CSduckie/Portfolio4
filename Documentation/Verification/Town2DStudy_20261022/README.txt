小镇 2D 场景样板 — 2026-10-22

场景：Assets/_MirrorOfLife/Scenes/ArtStudies/Town2DStudy.unity
构建工具：Assets/_MirrorOfLife/Scripts/Editor/Town2DStudyBuilder.cs
Unity 菜单：Mirror of Life > Art Studies > Build Town 2D Study
注意：重新构建会按脚本重建该样板，应先保留手工调整的场景副本。

使用项目已有的 Synty PolygonTown 建筑、道路、树木、山丘、云和道具。
共215个Prefab实例，245个Renderer。精确来源及用量见Scene_Validation.json。
额外制作仅两块店名招牌、文字、连续行走碰撞条以及镜头和灯光配置。
主镜头为正交侧视，俯角10°，使用3D素材呈现2D/2.5D画面；Town_04_Pure_Side.png提供严格0°侧视参考。

本版为独立美术效果样板，包含住宅街、咖啡馆/杂货店、喷泉广场及远景地标。
没有接入角色控制、原关卡机关或完整游戏流程；原Level1TestScene本轮没有改变。
原场景SHA256（开始与结束一致）：
2E9BBC811A326A419B9CD2EEEAA1C7915CF36372577DADFD13AAB31C9836B170

验证：场景保存后重新打开，材质配色及Prefab覆盖保持；缺失Mesh=0，缺失/不支持材质=0。
背景素材碰撞关闭，仅Continuous_2D_Walking_Strip启用。
广场铺面高于草地，已修正共面破面；树根土堆补齐；纯侧视两店完整入镜。
图片为Unity实际渲染；Town_Review_Sheet.png只拼版和加文字标注。
此轮为视觉搭建，不涉及运行时代码改变，未运行玩法测试。

可后续按分区修改：01住宅街，02商店，03广场；可调整色彩、建筑密度、相机俯角及背景远近。
