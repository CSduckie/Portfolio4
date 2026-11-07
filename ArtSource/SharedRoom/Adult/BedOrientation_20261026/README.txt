中年房 revision 7 / 床朝向与 Student Room 一致 / 2026-10-26

用户要求：“我要你参考student room来对其床的方向”。
从 Student/MirrorOfLife_StudentRoom.blend 实际读取 Bed_Main 的世界姿态，
将中年房的床匹配为同朝向、同尺寸、同西北窗边摆位：床头朝北墙，床尾朝房间内。
Unity 床根(-3.28,.025,3.940661)，yaw0；床宽2.53、长3.70米，比例保持。
床距北墙约.3256m，床脚与低柜间距约.2407m。
拖鞋根移至Unity(-1.55,.019,2.50)，原朝向保持，距床侧约.1782m。

当前源：../MirrorOfLife_AdultOffice.blend；Student源只读未改。
Previews/Adult_StudentBedHeading.png：最终Blender视口效果。
Before/：修改前revision6源备份与对象矩阵。
StudentBedReference.json：学生房床的直接读取记录。
Changes.json、Source_QA.json、Export_QA.json：变更、源与导出检查。
1035个对象全部保留，仅床及5个拖鞋节点姿态变化，其余1029对象世界矩阵完全相同。

UnityExport/：完整11文件新包，床与拖鞋新姿态已在static中。
相对BedReadingSwap_20261026/UnityExport只有static与Room_Layout改变，其他9文件字节一致。
revision6的白桌摆位、两功能笔记本最终位置、相框后仰12度和其他全部改动保留。
接入沿用 ../BedReadingSwap_20261026/Integration_Notes.txt 的基准识别与坐标迁移规则。
若已接入revision6，只更新本次静态/布局，功能根全部不动；若仍revision4/5，
需完成原revision6对应的canonical迁移/两书摆位，不对已canonical的房间重复迁移。
旧交付包完整保留。本轮未操作Unity，交给“项目功能开发”聊天统一接入。
