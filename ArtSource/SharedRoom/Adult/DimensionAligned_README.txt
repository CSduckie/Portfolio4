Level03 中年房 / Revision5 / 正式模板世界方位对齐 / 2026-10-24

用户要求：以templet为基底，房间尺寸必须与Level01和Level02相同。
本版统一世界轴、门窗与镜子的墙面关系、地面和天花高度；全部家具保持现有设计与比例。
此为Blender与独立导出交付，未修改Unity Assets/scenes、Runtime/Data或2D世界。

文件
  当前源：MirrorOfLife_AdultOffice.blend
  新版导出：DimensionAlignedExport/，8 FBX + 3 JSON，共11资源。
  旧版UnityExport/和NotebookPatch/完整保留，不覆盖。
  原主文件及其上一次保存、旧导出、补丁、旧预览备份：Revision_BeforeDimensionAudit_20261024/。
  本版预览：Previews/DimensionAligned/。
  实测、迁移表与QA：Documentation/Verification/AdultDimensionAudit_20261024/。

差异与修正
  正式template、Level01、Level02源的内净宽X=9.8175、深Z=12.2325、净高4.70925米。
  旧Adult内净宽X=12.2325、深Z=9.8175，实际是整房旋转90度再平移，并非单独缩放。
  本版取消该坐标差异，净室内X[-4.90875,4.90875]、Z[-6.11625,6.11625]。
  地板顶Y=.015；屋顶底Y=4.72425；门在南墙、窗在西墙、镜子在东墙，与模板/01/02一致。
  木地板可见边界宽9.8091、深12.2241；结构地板外边界宽10.3635、深12.6945米。
  镜面中心(4.66325,2.015,-.45)，宽6.72、高3.70；框外轮廓7.14×4.00。
  新源全部75个建筑/镜子mesh的世界bounds与本次独立加载的正式template一致（浮点误差内）。

旧→新刚体迁移（Unity XYZ，米）
  newX = oldZ - 3.73675
  newY = oldY + .015
  newZ = -oldX - .45
  newWorldQuaternion = Yaw(+90度) * oldWorldQuaternion
  所有对象比例保持；子物体local TRS不变。
  D = [[0,0,1,-3.73675], [0,1,0,.015], [-1,0,0,-.45], [0,0,0,1]]。
  Blender D = [[0,1,0,-3.73675], [-1,0,0,-.45], [0,0,1,.015], [0,0,0,1]]。
  新FBX已包含此变换（Adult_CanonicalCoordinateRoot）；外部wrapper保持identity，不要再次D或交换轴。
  保留FBX AssetRoot的轴转换、内部层级与已有非单位缩放/shear，不能用分解世界TRS扁平重建。

恢复已确认细节
  本次检查发现当前主源丢失纸质笔记本与拖鞋。已先备份主源。
  PreviousSaved副本含两本6140顶点纸质笔记本和5个拖鞋对象；除这两项外，1027个既有对象的世界矩阵、网格和材质与主源完全相同。
  以该等价保存恢复两项，再统一坐标。对比证据：PreviousSaved_Recovery_Comparison.json。
  NotebookPatch全部原文件不变，仍使用Climb_Mesh.json/Islands_Mesh.json作为原Book局部网格。
  不重新生成两本Book、不改变原Collider或投影大小。原Book/ProjectionShape仍是无Renderer/Collider的原Cube，Islands Book localX=-.222保持。
  新static内已包含恢复的Adult_Slippers_Root；导入时退役旧独立_Slippers视觉，避免重复一双。

Unity功能根迁移（原物件组件/ID/脚本/比例与子local TRS保留）
  BookProjector_Climb      (-5.6,.842,-.29) -> (-4.02675,.857,5.15)
  BookProjector_Islands    (-4.4,.842,-.29) -> (-4.02675,.857,3.95)
  AdultSupplies/MousePickup (-5.515,1.04,5.59) -> (1.85325,1.055,5.065)
  AdultSupplies/WorkDocuments (-5.515,1.00,7.69) -> (3.95325,1.015,5.065)
  StudentSupplies/SuitcasePickup (-3.85,.45,7.03) -> (3.29325,.465,3.40)
  上述5根的world rotation左乘yaw+90，homePosition同步新位置，scale不变。已为零的placedPosition默认值保留。
  FloorMirror根(0,0,8.4) -> (4.66325,.015,-.45)，yaw+90，原scale(1.4,1,1)不变。
  实际功能镜面随根移动；其local (0,2,0)、尺寸、Collider、投影与过渡引用保留，homePosition更新到新表面中心。
  Explorer_Room实存(0,.05,1) -> (-2.73675,.065,-.45)，yaw+90。眼高、镜头、控制器参数保持。
  详表Migration_From_SavedScene.json/.txt包含实存组件ID、旧新Quaternion、子相机、灯光、floor与家具字段。先核对保存文件SHA和当前live状态，再由协调聊天操作。
  不移动整个_Room3D、_AdultRoom_Model或共享PF_CinemachineRig；_MirrorWorld、2D镜头/关卡出生点保持。
  原Floor仅碰撞、Renderer继续隐藏；随D提高顶面到.015。其现有大BoxCollider覆盖房间，无需重新启用旧灰盒地面或墙面Renderer。

家具动画
  4个独立FBX、8个Open/Close take保持；24fps、0..15帧、.625秒，源局部动作不变。
  下抽屉closed(4.09325,.320,3.575) -> open(4.09325,.320,3.175)。
  上抽屉closed(4.09325,.690,3.575) -> open(4.09325,.690,3.175)。
  抽屉wrapper yaw约0，世界-Z行程.4米，仍各自E切换。
  档案左右门铰链分别(2.937253,.293,-5.202002)、(.910254,.293,-5.202002)，闭合yaw约180，局部开门旋转±105度不变。
  Adult_ArchivePair仍一次E切换两门。使用新Furniture_Animations.json的closed/open位置与rotation；不得对已经重定位的wrapper再应用D。
  家具prefab旧homePosition/placedPosition存在旧版残留，应依新版closedTransformUnity刷新实例字段，不能将残留值机械D变换。

验证与边界
  新静态942节点、912网格，材质清单62项；旧936节点上增加5个拖鞋节点及1个共同坐标父节点。
  75个建筑/镜子逐件与template同世界边界；1034个恢复后的既有对象仅经历一个共同刚体变换。
  Aligned_Source_QA.json、AlignedExport_QA/、Delivery_Freeze.json记录最终验证及哈希。
  只确认源模型、文件和数学变换；Unity仍需协调聊天验证实际房间边界、碰撞、5功能根、两纸本投影、镜子进出、各抽屉及双门。
  Level02书堆替换和床边小提琴盒移除由协调聊天完成，本任务未更改。

可复现顺序
  14_measure_room_sources.py用于修改前只读实测；不要覆盖其已保存的修改前报告。
  打开备份PreviousSaved恢复源，15_align_template_coordinates.py执行一次。
  16_export_dimension_aligned.py -> 17_aligned_geometry_qa.py -> 18_aligned_previews.py。
  原06_export_room.py对revision>=5的UnityExport写入已加阻止，必须使用16导出到独立目录。
  最终源已经完成，无需再次构建；模板只读。
