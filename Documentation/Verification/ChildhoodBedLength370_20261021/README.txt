床再次加长30厘米 / 完成于2026-10-21（美国东部时间）

用户要求：床加长30厘米再。
床由3.400m增至3.700m；宽2.53m、含床头总高1.181804m不变。
床头后缘Blender Y / Unity Z=5.790662m固定；床尾现为2.090662m。
六个床前小地垫部件再向床尾方向平移30cm，保留约0.195412m净距。
儿童房1085对象和50动作保持，其他对象矩阵不变；模板其余108对象状态、网格、材质和UV保持。

儿童源及template均已保存，两个目录各有PreBedLength59.blend备份。
制作脚本：Childhood/59_bed_length.py、Templates/59_template_bed_length.py。
Source_BedLength.json：儿童房变换与尺寸。
Template_BedLength.json、Template_BedLength_Reopen.json：模板保存与重开检查。

Unity基线取自2D庭院聊天完成导入/保存后的最新场景。
只替换ChildhoodRoom_Static.fbx和Room_Layout.json，保留.meta GUID。
Unity_FinalVerification.json：15项全部通过，6243个对象/组件记录仅允许7个床/地垫根TRS变化。
574个受保护文件、全部场景材质、RenderSettings、15个家具开合绑定完全一致。
原MeshCollider与加长床的实际顶点bounds相符，床宽高和床头位置保持。
最新2D庭院、SMAA High、renderer2、X丢落设置、Level02均保留。

Unity_Bed_Length370_Final.png：Unity实际床效果。
Final_Editor_State.json：保存后Edit Mode，dirty=false，runInBackground=false。
Final_File_Hashes.json：交还时哈希。场景通过FBX继承床变换，所以scene SHA与2D交还时一致。
BeforeUnitySync/：保存2D庭院之后的场景和旧3.40m目标资产备份。
Unity_FinalVerification中的sceneSaved=false仅表示验证脚本本身不执行保存；后续manage_scene(save)已成功。

已明确将Unity交还项目功能开发进行其独立推力修复，本轮不再操作Unity或写Assets。
