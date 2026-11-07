中年房 revision 6 / 床与白色书桌换位 / 2026-10-26

已完成 Blender 源文件：../MirrorOfLife_AdultOffice.blend。
床移到原白桌所在的窗边，白桌移到原床位，家具比例和朝向保持。
椅子、6个台灯部件、两本纸质笔记本预览及装满纸张的垃圾篓随桌移动。
拖鞋移到新床位面向房间的一侧。低柜相框由向前倾7度改为后仰12度，
底边距柜面约1mm，原支架重新贴合柜面。

Previews/Adult_BedDeskSwap.png：实际 Blender 视口总览。
Previews/Adult_PictureLean.png：实际 Blender 视口相框近景。
Before/Disk_Revision5.blend 与 Live_BeforeSwap.blend：修改前磁盘和实时状态备份。

UnityExport/ 为完整11文件新包。仅静态FBX和Room_Layout重新生成；
其他9文件与冻结DimensionAlignedExport字节相同。两个旧导出目录和NotebookPatch不变。
镜子、建筑尺寸、电脑桌、其他柜子、动画、其他拾取物及2D世界不随本次换位调整。

Unity接入请先读 Integration_Notes.txt，严格区分当前工程是旧revision4还是canonical revision5。
新白桌上的两本交互笔记本不在静态FBX中，需移动原BookProjector根和homePosition，
Climb最终(-4.02675,.857,-4.23)，Islands最终(-4.02675,.857,-5.43)，
yaw90度、原scale、子Book/ProjectionShape姿态与身份引用保持。
已canonical的场景不再重复yaw90/整房平移。

Source_QA.json：1035对象保留，933个无关对象worldMatrix完全不变；
对调后的家具均在房间内，主要家具和通道旁物件无包围盒相交。
Export_QA.json：942静态节点/912mesh，9文件字节不变；完整旧包保持。
Changes.json：各组原/新矩阵与功能根位置；源编辑脚本20、导出21、预览与检查22。
本目录记录Blender与独立导出交付；Unity实际接入和游戏验证由“项目功能开发”聊天负责。
