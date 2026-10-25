$ErrorActionPreference = 'Stop'
$pending = Split-Path -Parent $PSCommandPath
$common = Get-Content -LiteralPath (Join-Path $pending 'ChildhoodRoomChinese.cs.txt') -Raw
$dictionaryStart = $common.IndexOf('        private static readonly Dictionary<string, string> labels')
if ($dictionaryStart -lt 0) { throw 'Existing pure text section missing.' }
# Extract only the existing pure string functions. No Unity assembly or live Editor is loaded.
$commonPure = "namespace MirrorOfLife { public static class ChildhoodRoomChinese {`n" + $common.Substring($dictionaryStart)
$student = Get-Content -LiteralPath (Join-Path $pending 'StudentChineseText.cs.txt') -Raw
$student = [regex]::Replace($student, '(?m)^using [^;]+;\r?\n', '')
Add-Type -TypeDefinition ("using System; using System.Collections.Generic; using System.Text.RegularExpressions;`n" + $commonPure + "`n" + $student)
$cases = @(
    @('STUDENT / LEVEL 02', '学生篇 / 第二关'),
    @('E / Pick up lighter', 'E / 拾取打火机'),
    @('E / Pick up lighter / Owned', 'E / 拾取打火机 / 已持有'),
    @('E / Pick up weight 3', 'E / 拾取哑铃 3'),
    @('E / 打开衣柜', 'E / 打开衣柜'),
    @('E / 关闭储物柜左侧抽屉', 'E / 关闭储物柜左侧抽屉'),
    @('E / Operate switch with bat / Bat reach', 'E / 用棒球棍启动开关 / 球棒延伸范围'),
    @('PLACING', '摆放中'), @('PLACED', '已放置'),
    @("PLACED 2/3`nPLACING 1", "已放置 2/3`n摆放中 1"),
    @('×3', '×3'), @('3.7s', '3.7 秒'),
    @('SELECTED / T', '当前方块 / T'),
    @('GATE F', '门 F'), @('LINK / F', '联动 / F'),
    @('Game console returned / Student level complete', '游戏机已归还 / 学生篇已完成'),
    @('Updraft active / 7.5s', '上升气流持续中 / 7.5 秒'),
    @('Grass pile cooling / 1.4s', '草堆冷却中 / 1.4 秒'),
    @('Grass lit. Step into the updraft; it lasts 8.0 seconds. The lighter stays with you.', '草堆已点燃。进入上升气流，可持续 8.0 秒；打火机仍保留。'),
    @('J / Take out weight (2 available)', 'J / 取出哑铃（可用 2 个）'),
    @('Position and rotate the weight, then confirm to let it fall. J cancels.', '移动、旋转哑铃，确认后让它下落。J 取消。'),
    @('Weight released. It falls onto the surface below; recover it nearby with K.', '哑铃已放下，将落到下方表面；靠近后按 K 收回。'),
    @('Weight returned to your inventory. J takes it out again.', '哑铃已收回库存。按 J 可再次取出。'),
    @('H / unfold suitcase. Confirm to place; J recalls it.', 'H / 展开行李箱。确认后放下；J 收回。'),
    @('H / close suitcase. Confirm to place; J recalls it.', 'H / 合上行李箱。确认后放下；J 收回。'),
    @('Move and rotate the falling piece. K exits; the board is kept.', '移动、旋转下落的方块。按 K 退出，棋盘状态会保留。'),
    @('J selects a piece. K starts normal falling. L exits.', 'J 选择方块，K 开始下落，L 退出。'),
    @('H uses the game console inside its marked use area.', '在标记的使用区内按 H 使用游戏机。'),
    @('E / Before leaving, collect: baseball bat, lighter, suitcase', 'E / 离开前请带上：棒球棍、打火机、行李箱'),
    @('Before leaving, collect lighter, suitcase from the room. These items are needed in the adult stage.', '离开前请从房间带上打火机、行李箱，中年篇会用到这些物品。'),
    @('Mode  Room', '世界  房间'), @('Mode  Side', '世界  镜中世界'),
    @('Jumps used  1 / 2', '已用跳跃  1 / 2'),
    @('Weights ready  2 / Placed  1', '可用哑铃  2 / 已放置  1'),
    @('Vertical speed  -2.4 m/s', '垂直速度  -2.4 米/秒'),
    @('Last landing  1.0 m', '上次落差  1.0 米'),
    @('2D clock  8.5 s', '镜中时间  8.5 秒'),
    @("THE ROOM`nWASD  Move`nMOUSE  Look`nE  Interact / Enter mirror`nESC  Pause / Release cursor", "房间`nWASD  移动`n鼠标  环顾`nE  互动 / 进入镜中`nESC  暂停 / 释放鼠标"),
    @("MIRROR WORLD`nA / D  Move`nSPACE  Jump / Double jump`nF  Console (use zone)`nE  Interact / Bat extends switch reach`nV  Deploy / Recall suitcase`nB  Place weight / E  Recover`nG  Aim bat (optional)`nTAB  Return to room`nR  Reset / BACKSPACE Checkpoint`nESC  Pause", "镜中世界`nA / D  移动`n空格  跳跃 / 二段跳`nF  游戏机（使用区内）`nE  互动 / 球棒延伸开关操作距离`nV  取出 / 收回行李箱`nB  摆放哑铃 / E  收回`nG  瞄准挥棒（可选）`nTAB  返回房间`nR  重置 / 退格键 返回检查点`nESC  暂停"),
    @('A / D  Move piece', 'A / D  移动方块'),
    @('H  Rotate piece', 'H  旋转方块'),
    @('SPACE  Jump / Double jump', '空格  跳跃 / 二段跳'),
    @('B  Place weight / E  Recover', 'B  摆放哑铃 / E  收回'),
    @('LEFT CLICK / Space  Place / Start falling', '鼠标左键 / Space  放下 / 开始下落'),
    @('A/D/W/S / Move weight   Q/E / Rotate   LEFT CLICK / Place and drop   B / Cancel', 'A/D/W/S / 移动哑铃   Q/E / 旋转   鼠标左键 / 放下并下落   B / 取消'),
    @('Returned to the checkpoint.', '已返回最近的检查点。'),
    @('Inside the mirror. A / D move; Space jumps (twice); Tab returns to the room.', '已进入镜中。A / D 移动，空格跳跃（可二段跳），TAB 返回房间。'),
    @('2D paused. Position, remaining jumps and inventory are kept. Face the mirror and press E to return. Placed weights ejected into the room; pick them up with E to use them again.', '镜中世界已暂停，角色位置、跳跃次数和库存已保留。面对镜子按 E 返回。 已放置的哑铃弹回房间，按 E 拾取后可再次使用。'),
    @('A custom sign / written by the designer', 'A custom sign / written by the designer'),
    @('student_level_02_complete', 'student_level_02_complete'),
    @('OpenIdle', 'OpenIdle'), @('IsOpen', 'IsOpen'), @('Level03', 'Level03')
)
$results = @()
foreach ($case in $cases) {
    $actual = [MirrorOfLife.StudentChineseText]::Translate($case[0])
    $repeat = [MirrorOfLife.StudentChineseText]::Translate($actual)
    $results += [pscustomobject]@{ source = $case[0]; expected = $case[1]; actual = $actual; passed = ($actual -ceq $case[1]); idempotent = ($repeat -ceq $actual) }
}
$report = [ordered]@{ timestamp = (Get-Date).ToString('o'); pureTextOnly = $true; liveUnityUsed = $false; cases = $results.Count; passed = @($results | Where-Object { $_.passed -and $_.idempotent }).Count; results = $results }
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $pending 'OfflineCompile/TextResults.json') -Encoding utf8
$results | Where-Object { -not $_.passed -or -not $_.idempotent } | ConvertTo-Json -Depth 5
if ($report.passed -ne $report.cases) { throw "Text cases failed: $($report.passed)/$($report.cases)" }
"PASS $($report.passed)/$($report.cases), including repeated-render idempotence; no Unity execution."
