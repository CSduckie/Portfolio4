蓝色半墙 / 全封闭紧凑房间

最新模型：MirrorOfLife_SharedRoom_Blue.blend
房间尺寸：8 × 7，墙高 3.2；蓝色墙面高 1.4。
床与窗：左后方，窗已补实体玻璃。
书桌：右后方，白色桌面和框架，右侧三抽屉，开放腿部空间，配白色椅子。
中央独立镜子：保留，镜面开口 3.36 × 1.85，独立 UV 镜面。

Complete_Room 是默认视图层，包含四面墙、地板、天花板、封闭门扇/门挡与窗玻璃。
默认相机为室内视角。Presentation_Cutaway 仅用于整体布局展示。
Room_Blue_Overview.png 为剖视预览；Room_Blue_Interior.png 为实际封闭室内预览。

对13个围合对象，从三个室内位置进行1512条射线检查，无未命中方向。
这项检查验证 Blender 围合几何；Unity 材质、碰撞体和镜中玩法仍需接入时另行设置。
导出游戏场景时必须包含 02_Closure_Front_Right_Ceiling，排除 Presentation_Ground 和展示灯光/相机。

建筑和书桌定制制作；床和椅子基于项目原有 Synty PolygonTown 资源，贴图已打包。
前两版文件均已保留。本轮未修改 Unity 场景。
