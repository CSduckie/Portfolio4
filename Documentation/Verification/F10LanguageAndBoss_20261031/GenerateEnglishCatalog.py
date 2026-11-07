"""Build the authored runtime display dictionary; never rewrites scene IDs or meshes."""
import json
import pathlib
import re
import uuid

root = pathlib.Path(__file__).resolve().parents[3]
runtime = root / 'Assets/_MirrorOfLife/Scripts/Runtime/Presentation'
pairs = {}
for name in ('ChildhoodRoomChinese', 'StudentChineseText', 'AdultChineseText'):
    text = (runtime / (name + '.cs')).read_text(encoding='utf-8-sig')
    for en, zh in re.findall(r'\{\s*"((?:\\.|[^"\\])*)"\s*,\s*"((?:\\.|[^"\\])*)"\s*\}', text):
        try:
            en, zh = json.loads('"' + en + '"'), json.loads('"' + zh + '"')
        except ValueError:
            continue
        if re.search('[\u3400-\u9fff]', zh):
            pairs.setdefault(zh, en)

extra = {
    '到达检查点': 'Checkpoint reached', '切换语言': 'Language',
    '已暂停\n\nEsc  继续游戏\n\nR  重置当前机关\nBackspace  返回检查点':
        'Paused\n\nEsc  Resume\n\nR  Reset current puzzle\nBackspace  Return to checkpoint',
    '已暂停': 'Paused', '继续游戏': 'Resume', '重置当前机关': 'Reset current puzzle',
    '当前积木': 'Current piece', '移动一格': 'Move one cell', '移动投影': 'Move projection',
    '调整角度': 'Adjust angle', '开关灯光': 'Toggle light', '确认投影': 'Confirm projection',
    '放下并打开公文箱': 'Set down and open case', '确认摆放': 'Confirm placement',
    '进入摆放': 'Start placement', '调整位置': 'Adjust position', '调整距离': 'Adjust distance',
    '放到附近': 'Drop nearby', '进入镜中世界': 'Enter mirror', '返回房间': 'Return to room',
    '移动书堆': 'Move book stack', '移动行李箱': 'Move suitcase', '移动公文箱': 'Move briefcase',
    '退出游戏机': 'Exit console', '使用游戏机': 'Use console', '切换积木': 'Next piece',
    '展开 / 合上': 'Unfold / Close', '暂停吸附': 'Disable snapping', '拖动积木': 'Drag block',
    '戳破泡泡': 'Pop bubble', '跳跃 / 二段跳': 'Jump / Double jump', '使用泡泡棒': 'Blow bubble',
    '取出书堆': 'Take out books', '收回行李箱': 'Recall suitcase', '取出行李箱': 'Take out suitcase',
    '收回公文箱': 'Recall briefcase', '取出公文箱': 'Take out briefcase', '向鼠标方向挥棒': 'Swing toward cursor',
    '显现隐藏通道': 'Reveal hidden passage', '返回检查点': 'Return to checkpoint',
    '按住': 'Hold', '松开': 'Release', '左键': 'Left click', '右键': 'Right click', '中键': 'Middle click',
    '鼠标左键': 'Left click', '鼠标右键': 'Right click', '鼠标中键': 'Middle click', '鼠标滚轮': 'Mouse wheel',
    '鼠标': 'Mouse', '滚轮': 'Wheel', '空格': 'Space', '移动': 'Move', '环顾': 'Look', '旋转': 'Rotate',
    '取消': 'Cancel', '归还': 'Return', '收回': 'Recall', '放下': 'Place', '放置': 'Place',
    '暂停': 'Pause', '拾取': 'Pick up', '查看': 'Inspect ', '互动': 'Interact', '跳跃': 'Jump', '拖动': 'Drag',
    '柜门': 'cabinet door', '关闭': 'Close ', '打开': 'Open ',
    '你现在没做完作业，不可以玩。': 'Finish your homework before playing.',
    '这个部件的开合动画尚未配置。': 'This part has no opening animation configured.',
    '这组柜门的联动尚未配置完整。': 'The paired cabinet doors are not configured.',
    '先打开抽屉，再拾取里面的物品': 'Open the drawer to pick up the item inside',
    '先在房间放下公文箱，并把工作文件装好再使用。': 'Set down the case in your room and pack the work documents first.',
    '公文箱已装好，可在镜中按 V 取出': 'Case packed. Press V to take it out in the mirror',
    '公文箱原位置暂被占用，腾出空间后自动放回': 'The case home is blocked. Clear the space to return it',
    '正在打开公文箱…': 'Opening the case...', 'E / 把工作文件装入公文箱': 'E / Pack the work documents',
    '请先拾取书桌上的工作文件': 'Pick up the work documents from the desk first',
    '正在装入工作文件…': 'Packing the work documents...', '正在合上公文箱…': 'Closing the case...',
    'E / 拿起公文箱': 'E / Pick up the case', '公文箱的房间互动组件未配置': 'The room interaction is not configured',
    '公文箱的交互根碰撞体未配置': 'The case interaction collider is not configured',
    '公文箱的可摆放地面未配置': 'The case placement floor is not configured',
    '公文箱的独立箱盖、箱腔或文件模型未配置': 'The case lid, interior or document model is not configured',
    '公文箱拉杆应为独立于箱盖的可移动视觉分支，并配置有效收缩位移': 'The telescoping handle needs a separate visual branch and retraction offset',
    '工作文件应绑定本关的独立拾取物，且不能父级于未装好的公文箱': 'Work documents need an independent pickup outside the unpacked case',
    '公文箱视觉节点不能包含交互碰撞体，请保留功能根碰撞': 'Keep the interaction collider outside the case visual node',
    '公文箱尚未配置完整': 'The case setup is incomplete',
    '先拾取书桌上的工作文件，再回来装箱。': 'Pick up the work documents from the desk, then pack them here.',
    '前方地面空间不足，请远离家具和墙壁后再放下公文箱。': 'There is not enough floor space. Move away from furniture and walls.',
    '公文箱已安全放回房间地面。': 'The case has been returned to the room floor.',
    '装箱未完成，文件已保留，请重试。': 'Packing interrupted. Your documents are safe; try again.',
    '工作文件已装好，公文箱已放入物品栏。在镜中按 V 取出。': 'Documents packed. The case is in your inventory. Press V in the mirror to use it.',
    '原位置暂被挡住，请清出这片空间，公文箱会自动放回；文件仍然保留。': 'Clear the blocked space to return the case. Your documents are safe.',
    '拾取状态已恢复，工作文件仍然保留。': 'Pickup state restored. Your documents are safe.',
    '拐杖仅在老年阶段使用': 'The walking stick is used in old age',
    '需要先带回前几个阶段保留下来的物品': 'Bring the item inherited from the earlier chapters first',
    'E / 收起拐杖': 'E / Put away walking stick', 'E / 使用拐杖': 'E / Use walking stick',
    '已使用拐杖，可以走上缓坡。请留意平台边缘。': 'Walking stick equipped. You can climb gentle slopes. Watch the ledges.',
    '已收起拐杖，上坡前记得再次使用。': 'Walking stick put away. Equip it before climbing a slope.',
    'GBA 掌机': 'GBA handheld', 'PS 游戏机': 'PlayStation console',
    '床头柜抽屉': 'bedside drawer', '泡泡棒盒前盖': 'bubble wand box front lid', '泡泡棒盒后盖': 'bubble wand box rear lid',
    '游戏柜抽屉一': 'console cabinet top drawer', '游戏柜抽屉二': 'console cabinet bottom drawer',
    '玩具柜双门': 'toy cabinet doors', '玩具柜右门': 'toy cabinet right door', '玩具柜左门': 'toy cabinet left door',
    '积木箱前盖': 'block box front lid', '积木箱右盖': 'block box right lid', '积木箱后盖': 'block box rear lid', '积木箱左盖': 'block box left lid',
    '衣柜双门': 'wardrobe doors', '衣柜右门': 'wardrobe right door', '衣柜左门': 'wardrobe left door', '衣柜抽屉': 'wardrobe drawer',
    '衣柜': 'wardrobe', '抽屉': 'drawer', '床头柜': 'bedside cabinet', '游戏机': 'game console',
    '公文箱': 'briefcase', '工作文件': 'work documents', '文件柜': 'filing cabinet', '书柜': 'bookcase',
    '可用': 'Available', '摞': 'stacks', '已放置': 'Placed', '摆放中': 'Placing',
    '门 ': 'Gate ', ' / 将公文箱放在踏板上': ' / Place the case on the button',
    '投影与 ': 'Projection overlaps ', ' 重叠，请换一个位置。': '. Choose a clear position.',
    '离开前请带上：': 'Before leaving, bring: ', '世界  ': 'Mode  ', '已用跳跃  ': 'Jumps used  ',
    '垂直速度  ': 'Vertical speed  ', '安全落差  ': 'Safe drop  ', '返回检查点次数  ': 'Checkpoint returns  ',
    ' 米/秒': ' m/s', ' 米': ' m', ' 秒': ' s'
}
pairs.update(extra)
pairs.update({
    '借火给主管': 'Lend the boss a light',
    '请在房间放下公文箱，并将工作文件装入后再使用。': 'Set down the case in your room and pack the work documents first.',
    '公文箱原位置暂被占用，腾出空间后会自动放回': 'The case home is blocked. Clear the space to return it',
    '放到前方地面并打开': 'Set down and open case', '放回原处': 'Return to its place',
    'E / 将工作文件装入公文箱': 'E / Pack the work documents',
    '请先拾取书桌上的工作文件，再回来装箱。': 'Pick up the work documents from the desk, then pack them here.',
    '原位置暂被挡住。请腾出附近空间，公文箱会自动放回；文件仍然保留。': 'Clear the blocked space to return the case. Your documents are safe.',
    '已取消当前公文箱操作，文件仍然保留。': 'Case interaction cancelled. Your documents are safe.',
    '公文箱的房间与库存绑定尚未配置': 'The room case and inventory are not connected',
    '公文箱的交互或碰撞绑定尚未配置': 'The case interaction or collider is not configured',
    '公文箱的可摆放地面尚未配置': 'The case placement floor is not configured',
    '公文箱的独立箱盖、内腔或文件模型尚未配置': 'The case lid, interior or document model is not configured',
    '公文箱拉杆须是独立于箱盖的可移动视觉分支，并配置有效的收杆位移': 'The telescoping handle needs a separate visual branch and retraction offset',
    '工作文件须绑定本关的独立拾取物，且不能依赖尚未装好的公文箱': 'Work documents need an independent pickup outside the unpacked case',
    '公文箱视觉节点不能包含额外碰撞体，请保留功能根的碰撞体': 'Keep the interaction collider outside the case visual node',
    '公文箱尚未配置完成': 'The case setup is incomplete',
    '课间咖啡': 'Campus Coffee', '校园书店': 'Campus Bookshop', '校园花园': 'Campus Garden',
    '创作工坊': 'Creative Workshop', '职业发展中心': 'Career Center', '欢迎来到办公楼': 'Welcome to the office',
    '接待大厅': 'Reception', '会议中心': 'Meeting Rooms', '开放办公区': 'Open Office',
    '档案与设备间': 'Archives and Equipment', '主管办公室': 'Manager Office', '内部联系廊': 'Connecting Corridor',
    '在房间内摆放书本\n投影形成上行通道': 'Place the book in your room\nIts projection forms a path up',
    '资料阅览室': 'Reading Room', '采光中庭': 'Atrium', '人事交接': 'Handover', '档案与设备': 'Archives and Equipment',
    '档案柜左门': 'filing cabinet left door', '档案柜右门': 'filing cabinet right door',
    '办公桌下抽屉': 'desk bottom drawer', '办公桌上抽屉': 'desk top drawer',
    '储物柜左侧抽屉': 'storage cabinet left drawer', '电脑柜下层抽屉': 'computer cabinet bottom drawer',
    '电脑柜上层抽屉': 'computer cabinet top drawer', '按 E 打开或关闭': 'Press E to open or close '
})
destination = root / 'Assets/_MirrorOfLife/Resources/Localization/EnglishText.json'
destination.parent.mkdir(parents=True, exist_ok=True)
destination.write_text(json.dumps({'entries': [{'source': k, 'english': v} for k, v in sorted(pairs.items())]}, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
for path in [destination, runtime/'GameLanguage.cs', runtime/'EnglishTextCatalog.cs']:
    meta = path.with_name(path.name + '.meta')
    if not meta.exists(): meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex + '\n', encoding='utf-8')
print('Authored English entries:',len(pairs))
