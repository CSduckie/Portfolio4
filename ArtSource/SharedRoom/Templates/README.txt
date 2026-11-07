共用房间模板 / 更新于 2026-10-21（美国东部时间）

MirrorOfLife_RoomTemplate.blend
从用户已确认的别墅二楼房间保存，尚未加入任何儿童阶段定制。
后续学生、成年、老年等房间请从此文件另存新版本，再改动。

房间净宽9.8175米、净深12.2325米；完成地坪至屋顶底面净高4.70925米。
四面墙，屋顶底面Blender Z=4.72425米，屋顶厚0.168米。
第二阶段将建筑、门窗围绕完成地板Z=0.015等比例放大1.05倍，完成地板高度不变。
床现与儿童房最终尺寸及摆位一致：宽2.53米、长3.700米、含床头高1.181804米，脚底Z=0.025米。
白色基础书桌横向与儿童主桌一致：宽2.52560米、深0.989912米；保留本模板原高0.80米。
模板书桌仍为原有17个部件的长方形结构，不加入儿童L形扩展或道具。
椅子沿用第二阶段1.15倍尺寸，坐面约距完成地板0.45米；摆位未改。
屋顶在Blender视口中隐藏方便查看，渲染及Unity默认显示。
左后方床、左外墙大窗、右后方白色书桌和椅子、右墙镜子。
奶油白上墙、浅蓝下墙、温暖木地板。
独立镜面及玩家入口、镜前返回参考点保留。
镜面与儿童房及Level02统一为6.72×3.70米；镜框本体外轮廓7.14×4.00米。
左右木框宽0.21米、上下木框高0.15米；保留铜边、墙挂结构和背板内缩，不加灰盒底座。
镜面与镜框中心重合，安装高度为完成地坪上方2.00米。
本模板地板顶面Blender Z=0.015米，因此镜面中心为(4.66325,-0.45,2.015)。
镜子整体向新东墙平移0.23375米，镜面及镜框尺寸、安装高度不变。
镜面下缘Z=0.165米、上缘Z=3.865米；镜框下缘Z=0.015米、上缘Z=4.015米。
镜前返回点仅作参考，游戏平视站位由MirrorTransition根据真实眼高和视野计算。
这是卧室模块，完成地坪为Z=0.015；原结构地面Z=0随建筑仿射移至Z=-0.00075。
整栋别墅与窗外景观未制作。

儿童版独立保存于：../Childhood/MirrorOfLife_ChildhoodRoom.blend
此前基础文件也保留于：../VillaRoom/MirrorOfLife_VillaRoom.blend
预览环境、灯光、相机不作为Unity房间模型导出。

原始模板已完整保留为MirrorOfLife_RoomTemplate_PreRefinement41.blend。
原始模板SHA256：85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B
本次改动只调整共用房间尺寸、镜子、基本家具位置及屋顶，不添加儿童专属道具。
复核记录：../../../Documentation/Verification/ChildhoodRefinement_20261022/Template_After.json
镜框统一前模板备份：MirrorOfLife_RoomTemplate_PreFrame47.blend。
该备份SHA256：74C5EE051930887184132FB4C2DAEFE02E0DCBFF54FD1F17EA47846232B125C8
上一版镜框及完成地坪高度复核：../../../Documentation/Verification/ChildhoodRefinement_20261022/BedPSMirror_Final/Template_Frame47.json
第二阶段前模板完整备份：MirrorOfLife_RoomTemplate_PrePhase2_49.blend。
该备份SHA256：9C0C3E4420CAA1A1642261F81684D8036394307053D26576C35F0139BC6C834D
第二阶段复核记录：../../../Documentation/Verification/ChildhoodPhase2_20261021/Template_Phase2.json
第二阶段重新打开核验：../../../Documentation/Verification/ChildhoodPhase2_20261021/Template_Phase2_Reopen.json

床和基础书桌同步前备份：MirrorOfLife_RoomTemplate_PreFurniture56.blend。
该备份SHA256：39DCEAAE8DA43343A2B2F6084125194CCFCFC241E12CB382353056EC24E7B623
第56次同步仅改变Bed_Main及Desk_Main两组变换，共109对象，原网格、材质、UV未改。
建筑、镜子、相机、灯光、椅子及其余对象逐项哈希核验保持不变。
第56次复核记录：../../../Documentation/Verification/ChildhoodFurnitureGlobe_20261021/Template_Furniture_Report.json
第56次重新打开核验：../../../Documentation/Verification/ChildhoodFurnitureGlobe_20261021/Template_Furniture_Reopen.json

床加长前备份：MirrorOfLife_RoomTemplate_PreBedLength58.blend。
该备份SHA256：18AA64273B3485F9EB37571A6DAF5885C5CA318687A7A242158F1621B679F22C
第58次仅将Bed_Main沿Y加长至3.400米，床头maxY=5.7906618保持不变，床尾minY=2.3906612。
床的宽度、高度、离地高度及原网格、材质、UV保持不变；书桌及其余108个对象状态逐项哈希核验一致。
保存后已重新打开核验，共109对象；壳体、镜面和相机未改。
第58次复核记录：../../../Documentation/Verification/ChildhoodBedLength_20261021/Template_BedLength.json
第58次重新打开核验：../../../Documentation/Verification/ChildhoodBedLength_20261021/Template_BedLength_Reopen.json
第58次预览（床长3.40米）：../../../Documentation/Verification/ChildhoodBedLength_20261021/Template_BedLength_Cutaway.png
第58次俯视（床长3.40米）：../../../Documentation/Verification/ChildhoodBedLength_20261021/Template_BedLength_Top.png

再次加长前备份：MirrorOfLife_RoomTemplate_PreBedLength59.blend。
该备份SHA256：D93BC1A43FB395EFD7ABEE0DCC77101CEE978141D793373C1D4B793BB0453CD0
第59次仅将Bed_Main沿Y再加长30厘米至3.700米，床头后缘保持固定，床尾minY约2.0906615。
宽2.53米、高1.181804米及脚底Z=0.025米保持；其余108对象、原网格、材质、UV均通过哈希核验。
已保存并重新打开验证，不重复渲染。
当前复核记录：../../../Documentation/Verification/ChildhoodBedLength370_20261021/Template_BedLength.json
重新打开核验：../../../Documentation/Verification/ChildhoodBedLength370_20261021/Template_BedLength_Reopen.json

2026-10-29：基础 template 补齐窗帘。
沿用儿童/学生/老年房现有暖白褶皱布帘、浅青绑带和木杆，新增1父节点及5网格；窗中央保持开放。
现有建筑、床、书桌、镜面及材质参数保持不变。以后从此 template 创建的房间默认包含窗帘。
修改前完整副本：../Curtains_20261029/Before/MirrorOfLife_RoomTemplate_BeforeCurtains.blend。
独立完成版副本：../Curtains_20261029/MirrorOfLife_RoomTemplate_Curtains.blend。
检查和保存记录：../Curtains_20261029/Apply_QA.json、Template_Promotion.json。
