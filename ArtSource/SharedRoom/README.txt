镜中人生 / 四阶段共用基础房间
后续建模风格参考（用户于 2026-10-26 指定）：StyleReference/STYLE_DIRECTION.txt。
对应原图：StyleReference/WarmWoodRoom_20261026.jpg。
当前实际维护文件（2026-10-21）：
  Childhood/MirrorOfLife_ChildhoodRoom.blend：儿童房，已同步 Level1TestScene。
  Templates/MirrorOfLife_RoomTemplate.blend：后续关卡共用模板。
两者建筑净尺寸 9.8175×12.2325×4.70925m，镜面 6.72×3.70m、离地 .15m。
下方 MirrorOfLife_SharedRoom.blend 为初始方案历史记录，不是当前模板。

制作日期：2026-10-20

主文件：MirrorOfLife_SharedRoom.blend
场景：MOL_SharedRoom
原始默认 Scene 保留。

房间平面：28 × 26 Unity-scale 单位；墙高 5.5。
Blender 坐标：X 为左右，Y 为前后，Z 为高度。镜子正面朝 -Y。
镜子位于平面中心。镜面开口 6.72 × 3.70，独立对象 Mirror_Surface，含 UV。
镜前 x=[-5,5]、y=[-6,0] 留作操作净空，镜脚例外。

视图层：
  Presentation_Cutaway：展示用，隐藏正面墙、右墙与天花板。
  Complete_Room：完整封闭房间，包含门、四面墙和天花板。
模型不是缺墙；根据需要切换右上方 View Layer。

相机：Camera_Overview、Camera_Interior、Camera_BedDetail。
分组：Architecture、Closure、CentralMirror、SleepArea、WorkAndProps、StorageReading、Decor。
Lighting 中的 Presentation_Ground 仅供展示，后续导入游戏时不要导入。

建筑壳体、窗框/窗帘、地板、中央镜框/底座、操作柜与图案画为本轮制作。
床、部分桌椅、柜架、灯、植物、书等复用本项目已有 Synty Studios PolygonTown FBX。
每个复用对象的 source_asset 自定义属性记录原始路径。
使用 PolygonTown_01_A.png 图集；实际使用的图集已打包入 blend。
沿用用户现有 Synty 授权，素材不可作为独立素材包重新分发。

目前是 Blender 美术基础房间。未替换 Unity 场景，未添加玩法脚本/碰撞体。
镜面为 Blender 反射预览。Unity 接入时需使用项目已有镜中世界材质，并核对镜面局部坐标、缩放及镜头过渡。
四阶段的特定道具和软装替换仍可在相应集合中继续制作。

重建源码：build_shared_room.py、02_architecture.py、03_furnishings.py。
在 Blender Python 中，先 runpy.run_path 第一个文件得到命名空间 D，再依次将后两个文件 exec 到 D。
例：
  import runpy
  D=runpy.run_path('E:/Portfolio4/ArtSource/SharedRoom/build_shared_room.py')
  for file in ['02_architecture.py','03_furnishings.py']:
      exec(compile(open('E:/Portfolio4/ArtSource/SharedRoom/'+file,encoding='utf-8').read(),file,'exec'),D)
仅在新文件/空白场景运行重建，避免与同名对象混合。最终 blend 是经过目视调整和检查的交付文件。
