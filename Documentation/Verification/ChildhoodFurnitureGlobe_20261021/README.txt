儿童房家具加大及地球仪 / 2026-10-21 美国东部时间

任务范围
床加长加大、植物旁添加地球仪；随后用户追加书柜、书桌、床头柜及游戏机柜加大。
基于已完成谱架穿模修复和灯光/SSAO降噪的最终保存状态增量修改。

实际尺寸（米）
床：宽2.5300、长3.1050、含床头总高1.181804；宽/长/高分别+10%/+15%/+10%。
固定靠窗侧和床头，床脚向室内延长；床架、床垫、被褥、枕头作为完整同款资产同步。
床头柜：宽.66528、深.57997、高.71456，整体+12%；闹钟随组，床侧间距.083。
书柜：宽1.66320、深.46816、高2.40240，整体+12%；原书保留。
游戏机柜：宽1.55232、深.56672、高1.20736，整体+12%；PS/GBA及盆栽随组。
主书桌：宽2.52560、深.989912，桌面离完成地板.88不变；L返回段宽.66920、长1.51648。
L桌与全部学习用品/背包X/Y+12%，椅子和地面书本只平移，小床前地垫向床脚方向移.405。
镜框到L桌返回段净距.29875；书柜到游戏机柜净距.12450。

地球仪
沿用项目已有 Assets/Synty/PolygonTown/Models/Props/SM_Prop_Globe_01.fbx。
原UV/图集保留，使用已有PolygonTown_01_A材质，未改Synty共享资产。
272三角形、1网格、1静态精确MeshCollider，无交互/描边/动画。
总高.45、世界X/Z占地.234974×.280864；Unity根位置(-4.44,1.22336,-2.86)。
柜顶支持缝.001，与植物净距.16398；没有遮挡柜内游戏机或抽屉。
新 prefab：Assets/_MirrorOfLife/Art/ChildhoodAdditions/Globe/Prefabs/Globe.prefab。

同步范围
重新导出既有ChildhoodRoom_Static.fbx和StudyDesk.fbx，保留.meta GUID。
仅改StudyDesk prefab的12个根级局部TRS；床头柜/游戏机柜场景wrapper绝对缩放1.232。
两柜归一化几何及独立动作文件不变，没有重建controller或运行旧全场景迁移。
Blender保存1085对象、50动作。备份MirrorOfLife_ChildhoodRoom_PreFurnitureGlobe_54.blend。
模板仅同步现存同款床及基础白色桌：床完整bounds一致，基础桌横向尺寸一致而保留原.80高度。
模板未添加L扩展、儿童柜体或地球仪；109对象，壳体/镜子/相机/灯光/椅子和网格UV均保持。

验证
Unity_FinalVerification.json：36项全部通过，源/Unity真实网格顶点边界一致。
所有既有组件只允许清单内local TRS变化；15个动画绑定/控制器引用保持。
2D全组件、人物/眼高/镜面校准、谱架、现有材质/灯光/渲染组件与268个受保护文件哈希保持。
Level02 SHA256仍67E7C7213FB8CDB04D8795A1CEBEED0531AE33A2A4F9068319ED0C3D0939FEF5。
最终比较先将现场float统一通过JSON序列化再解析，与基线double表示一致；未放宽数值阈值。
ToyDoor_Nightstand_Clearance.json：玩具左门第14–36帧逐帧BVH对床/床头柜/闹钟无交叠。
QA_Drawers_Atomic.json：真实TryInteract + 确定性Animator.Update推进，三个抽屉全开且精确回闭。
早先跨工具实时测试受到用户运行/交互改变的干扰，QA_Drawers_Open不是最终验收依据。
最终源/template重开报告、近景和房间全景均在本目录。

交接
Level1TestScene已保存，Edit Mode，dirty=false，runInBackground=false，控制台无错误/警告。
第一关renderer index2、MirrorTransition继承和现有下午暖光/降噪保持。
下一步交还项目功能开发聊天处理用户另行授权的抗锯齿与积木丢落；本次建模未修改这些功能。
