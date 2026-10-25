儿童房增补模型与 Unity 同步（2026-10-21）

已保存 Blender：ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend
已保存 Unity：Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
完成后为 Edit Mode，场景无未保存修改。原模板 SHA256 未变。

新增与修改
- 门与书架之间：白色/浅木色玻璃展示柜，9 个奖杯（双耳杯、星形奖杯、切面奖座），后方墙面新增 6 张中文奖状。
- 门另一侧、衣柜旁：深蓝琴盒、酒红内衬、完整低多边形小提琴、盒盖内琴弓。E 键独立开合，沿长边铰链打开 100 度。
- 书桌主体等比例扩大 10%，桌面高 .895m；右侧增加 L 形侧桌，新增 36 本教材/练习册和试卷，中文标签。已有台灯、作业和文具保留，书包向左移 .22m；椅子、地上书籍未改。
- 房间中央新增直径 2.74m 圆地毯；地毯视觉层高 .0166m，地板面 .015m，未改变地板碰撞或校准眼高。
- 顶部增加 1.29m 灯管灯外壳和单根灯管，自发光材质；没有添加实际 Light，交给后续灯光任务调整。
- 衣柜增加 10 件叠放衣服，分布在上层和下层；原左侧裤子、挂衣及抽屉动画保留。
- 屋顶仍为 Unity 中显示，Blender 视口隐藏便于编辑。

场景结构与资源
_Room3D/_ChildhoodAdditions
  AwardsDisplay：Unity位置(-2.30,.015,-3.84)
  ViolinCase：Unity位置(1.95,.015,-3.67)
  StudyDesk：世界坐标模型，wrapper位于原点
  Decorations：圆毯、灯管、叠衣，世界坐标模型
原 _ChildhoodRoom_Model 中11个旧书桌相关根节点禁用，保留以便恢复。原14个动画部件未重建。
新增资源位于 Assets/_MirrorOfLife/Art/ChildhoodAdditions/，含4个FBX、4个Prefab、19个独立材质、1个AnimatorController及4个独立动画片段（Open/Close/ClosedPose/OpenPose）。27个旧材质复用。
小提琴盒使用已有 LabInteractable + AnimatedRoomFurniture + ChildhoodRoomHighlight，白色描边1.25px，未改运行时代码。

验证
- 四组模型的实际导入顶点边界与 Blender 清单匹配，误差阈值3mm，全部通过。
- 真实 InputSystem E action + RoomInteractor.Update 路径验证：闭合时射线命中LidRoof，E触发打开；打开后射线命中BaseFloor，再次E触发关闭。
- Animator自然运行后到OpenIdle，再回Closed，最终盖子局部角度0。Unity轴转换下打开局部EulerX显示280，与导出开100度一致。
- 小提琴盒新Animator1个；全场家具动画交互15个（原14+新1）。缺失脚本0，Console错误0。
- _MirrorWorld244个对象的全部序列化快照前后完全相同。
- _DaylightLighting6个对象的全部序列化快照前后完全相同。
- 原模板SHA256：85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B。
- 开发背景窗口Play初始未推进，临时Application.runInBackground=true后进行真实动画验证；退出前恢复false。未修改项目设置。

制作与再次导入
36_awards_and_decor.py、37_violin_case.py、38_l_desk_study.py为建模源脚本，已有物体时会阻止重复创建。
39_additions_export.py导出独立增量包。Unity执行 MirrorOfLife.Editor.ChildhoodAdditionsImport.Run()；默认不保存场景，检查后保存。
34_export_full_room_unity.py已跳过标记unity_additive_export的增量根节点，避免后续整房导出重复模型或将琴盒动画烘成静态。
35_room_refinement.py的原660对象严格基线不能直接重跑。
备份：ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom_PreAdditions36.blend。
不要重新运行旧Prepare/Integration/Binder来导入本包，也不要覆盖独立日光rig。

截图
Awards_Imported.png：玻璃展示柜/奖杯/奖状。
Study_Imported.png：L形书桌。
Violin_Open_Verified.png：运行时E触发后打开的琴盒。
Rug_Runtime.png：运行时圆地毯和扩大后的书桌。
Violin_Open_Runtime.png为最初背景暂停时的闭合画面，不作为开合验证结果。

用户授权的下一步交接：发送给“项目功能开发”聊天，针对以上新增模型补充打光，排查并修复游玩画面模糊，阳光改为稍带黄色的下午感觉，保持2D世界不变。

交接已发送给项目功能开发（01a0fa20-cda9-7653-a67a-35c826cf92de），包含新增模型补光、模糊排查修复、微黄下午阳光。发送后本建模聊天停止操作Unity以避免并发冲突。
