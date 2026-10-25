独立西墙电脑桌模块 — 2026-10-22

文件：ComputerDesk.blend
Append集合：Student_ComputerCorner_20261022
唯一identity根：StudentV3_ComputerDesk_Root；所有对象前缀StudentV3_ComputerDesk_。
使用现有Blender全局坐标，Unity=(Blender X,Z,Y)，不要再平移/旋转根。
材质只读复用Study/StudentStudyRevision.blend内的11个StudentV2_*材质，依赖hash记录在manifest。
追加到已有房间后可按名称/来源将相同材质重映射到现有材质；若Blender自动添加.001后缀，颜色/粗糙度数据仍来自原材料，导出须使用实际名称。

本模块包含：胡桃木细纹桌面、四条金属腿/脚垫、后横撑、线槽、桌下PC机箱、实际键帽和字符的65%键盘、鼠标及线材。
不包含显示器、扬声器、GBA、桌垫、原L桌/椅/灯或任何玩法根。显示器/音箱/原掌机由主代理从现有房间迁移。
本模块不删除旧对象，不修改原文件、live Blender、Unity或Assets。

尺寸（Blender XYZ，米）
桌面中心(-4.40,-.85,.8675)，深X=.72，长Y=1.80，厚=.055，桌面顶=.895。
范围X[-4.76,-4.04]、Y[-1.75,.05]；包含外设的整体最高Z=.938657。
机箱位于桌下后南侧，含装饰bounds X[-4.75,-4.343],Y[-1.4775,-1.2365],Z[.015,.545]，正面朝+X。
后横撑中心Z=.610，下沿.589，与机箱顶.545留44mm；机箱与最近桌腿轴向留150mm。
键盘主体中心XY(-4.23,-.95)，主体深X=.15、长Y=.44；底Z=.899，键盘朝+X，字符朝上并从+X侧读取。
鼠标中心XY(-4.23,-.60)，主体尺寸约.095×.055×.030；底Z=.899。
键鼠组bounds包含线材，不能用整组最低点检查主体支撑。Keyboard_Body和Mouse_Body距预期桌垫顶.8986均.4mm。
预期迁入桌垫：中心(-4.30,-.85,.8968)，X深.44，Y长.82；桌垫不在本模块。
GBA预留位置(-4.22,-.20,.898)，已检查X[-4.30,-4.14],Y[-.39,-.01],Z[.897,1.083]包络无模块网格侵入。

碰撞与验证
仅Top、4个Leg_*及Tower_Case写unity_collider='mesh'，共6个。其余网格为none；没有Collider/行为组件。
188对象、183mesh、11252三角形；只有MESH/EMPTY，法线已重算，无外部贴图或字体依赖。
机箱NOVA标签面朝+X，键盘字符面朝+Z；所有材质已赋予。
ComputerDesk_Manifest.json：紧凑坐标/边界/材料/碰撞/预留区清单。
ComputerDesk_Verification.json：重开验证success=true、支撑/朝向/间距检查；预览未改blend。
ComputerDesk_Overview.png和ComputerDesk_Keyboard.png是临时Workbench预览，背景墙地不保存在模块中，也不代表Unity最终灯光。
生成：build_computer_desk.py；重开核验及预览：verify_computer_desk.py。
最终SHA256：65f16d8f56cd0ae85cfca6521925498fa43e0424e5b320a34fdd199579b28502。
