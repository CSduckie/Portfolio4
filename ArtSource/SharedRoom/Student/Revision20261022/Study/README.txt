StudentStudyRevision — 独立学生学习区改版
2026-10-22

整合文件
StudentStudyRevision.blend
Append collection：Student_Study_Revision
唯一根对象：StudentV2_Study_Root，世界矩阵为单位矩阵。
沿用当前全局Blender坐标（XY地面、Z向上）；Unity对应(X,Z,Y)。不要再平移整个模块。
应替换旧Student_Study_Root整棵子树及独立Chair_Desk。不得删除七个原拾取根或把它们包含进模块。
本模块没有相机、灯光、房壳、镜面、动作或交互脚本。预览中的地板和墙仅由验证脚本临时创建，没有保存进blend。

内容
- 同占地L桌：暖胡桃木台面、木纹细线、深金属框架、抽屉柜及拉手，台面Z=.895。
- 人体工学椅：五爪底座、五对双滚轮（10轮）、气压杆、调节杆、坐垫、腰靠、网格高靠背、头枕和双扶手。
- 新关节灯：双连杆、可见关节螺栓、弹簧、金属灯罩、漫射片与桌后走线；装饰模型，无实际Light组件。
- 27本桌面合拢书（22本错落书堆、5本竖书）、展开笔记本、重叠练习卷、拉链笔袋、尺子、笔和镂空笔筒。
- 地面8本厚书堆、5张有实际题目和订正标记的散落试卷。
- 桌左侧开放金属条垃圾筐、内部7团纸及地面1团纸。
- 桌左游戏区：小显示器、装饰主机、双摇杆/十字键/四按钮手柄及扬声器。屏幕有山景、人物与暂停菜单；不复制可拾取GBA根。
- 北墙笔记板：中文周计划、函数公式和复习提示。书封/试卷/屏幕共139个印刷内容网格，不使用空白占位色块。

尺寸和空间（米，Blender XYZ）
桌体：X 1.88565–4.41125；Y 3.41875–5.92083；实体台面顶Z=.895。
木纹装饰最高Z=.89530，仅0.3毫米，不改变物品支撑高度。
模块整体含地面纸和墙板：X 1.50400–4.41125；Y 3.32655–6.07800；Z .015–2.45000。
椅子：X 2.64814–3.48076；Y 3.99377–4.79063；脚底Z=.015，坐垫顶Z=.5735，头枕顶Z=1.41414。
地面书堆/试卷区：X 1.89470–2.61365；Y 3.32655–4.30333；最高Z=.45150。
纸张与地面废纸团最低Z≥.016，避开完成地板Z=.015；家具脚底仍与完成地板接触。
各组精确bounds见StudentStudyRevision_Manifest.json。

原掌机拾取位置与通行
game_console保持Blender(4.1,5.09,.898)，Unity(4.1,.898,5.09)。桌面预留包络：
X [3.925,4.275]、Y [5.020,5.160]、Z [.897,1.083]，静态网格包络侵入检查为0。
lighter已由主代理计划移柜，本模块不包含它。
候选玩家脚点Blender(1.25,4.25,.095)与(1.4,3.65,.095)按半径.30m检查，无实体碰撞重叠；
两点距模块最近实体XY边界分别为.63226m和.61817m。实际Unity视线与交互路径仍由主代理在接入后测试。

碰撞约定
每个mesh写入unity_collider='mesh'或'none'，导出器应优先读此字段。
88个mesh指定实体碰撞：桌面/桌腿/抽屉柜、椅子坐垫及靠背、垃圾筐外壳、厚地面书堆的书页/封面/书脊。
纸张、文字、废纸、桌面书文具、关节灯和游戏摆件不增加碰撞；轮子和五爪支架也不逐件加碰撞。
无Collider对象、LabInteractable或任何行为脚本。椅子/抽屉/灯为静态装饰，没有本轮开合动画要求。

文件和核验
build_study_revision.py：以--factory-startup后台创建独立模块；只读源hash，不保存主源。
audit_study_revision.py：只读原学习区与椅子尺寸，输出Source_Audit.json。
verify_study_revision.py：重开验证单一identity根、名称、材质、五对双轮、保留空间、地面间距并生成四张临时预览；不保存blend。
StudentStudyRevision_Manifest.json：对象/父级/碰撞字段、分组边界、桌面与GBA预留、源文件前后hash。
StudentStudyRevision_Verification.json：重开success=true，预览不改变模块，候选站位无重叠。
786对象、726mesh、38697顶点、49840三角形。所有对象名以StudentV2_开头，材质独立，无外部贴图或字体依赖；文本均已转mesh。
所有mesh已重算法线；低多边形造型使用小倒角与平面分段，物体仍分件，方便后续导出与静态合批。
最终模块SHA256：6bfa6565c384b97a3c76d4fa0729e3cc48422a1967bc03bfe80898d27cf9d53e。
预览：StudentStudyRevision_Overview.png、StudentStudyRevision_Desk.png、StudentStudyRevision_Chair.png、StudentStudyRevision_Top.png。
预览为Blender Workbench，不能当作Unity最终打光结果。本任务未操作live Blender、Unity、Assets或主房源文件。

屏幕山形修正：StudentV2_Screen_MountainBack仅翻转两个三角面的顶点绕序，正面朝Blender -Y，适配Unity单面剔除；位置、材质和碰撞均未改变。
