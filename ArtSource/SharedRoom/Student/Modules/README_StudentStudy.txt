StudentStudy.blend — 学生学习区独立模块（2026-10-22）

Append 集合 Student_Study_Module。唯一顶级对象 Student_Study_Root，世界矩阵为单位矩阵。
文件采用模板原始 Blender 世界坐标，直接保留原坐标放置到后右角；不要再加房间根偏移。
主房间只移除旧 Desk_Main 子树，椅子与房间其它对象由主代理保留。

空间范围（Blender X / Y / Z，单位米）
整体含墙上笔记板：X 1.885650–4.411250；Y 3.413150–6.084000；Z 0.015–2.467500。
主桌：X 1.885650–4.411250；Y 4.930918–5.920830；Z 0.015–0.895。
L 形返回段桌面：X 3.742050–4.411250；Y 3.418750–4.935230；Z 0.850–0.895。
桌面距完成地板 0.880 米。笔记板背面 Y=6.084，与北墙内面 Y=6.11625 间隔约0.032米。
返回段与镜框后缘 Y=3.120 之间约0.293米，不改变镜面或镜框。
建议椅子中心约(3.06445,4.36963,0.025)，沿用模板椅子大小；也可保留模板原摆位后现场检查。
Unity 轴向解释为 (Blender X, Blender Z, Blender Y)，具体导出由父代理统一处理。

内容
- 白色主桌及原有3个静态抽屉、L形返回段，复用已制作网格。
- 18本直立教材；3组各6本习题本；主桌另一组6本书；1本展开书。
- 台灯、笔筒和铅笔、尺子、橡皮、带拉链笔袋、练习本及纸张。
- 北墙笔记板，含抽象日程网格与笔记线；没有虚构个人信息。
- 使用暖白、蓝绿、灰蓝、赭黄及少量珊瑚色。STUDENT_Study_*材质均独立。

对象命名 Student_Study_*，原始对象名保留在 source_object_name 属性及 manifest 对照表内。
308对象、298个小网格、3950顶点、6072三角形。保留细分以便修改，Unity可对纯装饰静态合批。
碰撞建议：主桌面、返回段桌面及实体支撑使用简单盒碰撞；书本文具和笔记板一般无须逐件碰撞。
文件不包含椅子、房壳、镜子、相机、灯光、积木、泡泡棒、游戏机、投影玩法或交互脚本。
抽屉仅沿用外观，未新增开合动画。无儿童动画Action缓存或贴图依赖。

生成：build_student_study.py，在独立后台 Blender 读取儿童源、另存本模块。
审计：audit_student_study_source.py。
重开核验及临时预览：verify_student_study.py，不改写已保存blend。
证据目录：Documentation/Verification/ChildToStudent_20261022/StudentStudy/。
StudentStudy_Manifest.json 含边界、命名对照、材质映射、支撑检测及源文件SHA。
StudentStudy_Reopen.json 为保存后重新打开核验记录；Overview/Top.png 为模块预览，并非Unity灯光结果。
原儿童房和共用模板经SHA核验未被修改；此任务未操作live Blender、Unity或Assets。
