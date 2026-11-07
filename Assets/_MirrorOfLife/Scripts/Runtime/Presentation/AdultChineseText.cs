using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MirrorOfLife
{
    /// <summary>Explicit Level03 adult display translation only. Never changes IDs, state, input or geometry.</summary>
    public static class AdultChineseText
    {
        private static readonly Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "ADULT / LEVEL 03", "中年篇 / 第三关" },
            { "ADULT CHAPTER COMPLETE", "中年篇已完成" },
            { "ADULT YEARS", "中年时代" },
            { "ONE JUMP / TOOLS CHANGE THE ROUTE", "一次跳跃 / 借助道具前进" },
            { "THE WAY THROUGH WORK", "工作的日常" },
            { "THE MIRROR / LEVEL 03 [ E ]", "镜子 / 第三关 [ E ]" },
            { "WORK / MOUSE / BOOK", "工作资料 / 鼠标 / 笔记本" },
            { "MOUSE / BOOK / WORK FILES", "鼠标 / 笔记本 / 工作资料" },
            { "SUITCASE ON THE FLOOR / E TO PICK UP", "地上的公文箱 / E 拾取" },
            { "MOUSE / PLACE ANYWHERE CLEAR", "鼠标 / 在空旷位置摆放" },
            { "SHIFT / NO SNAP", "SHIFT / 取消吸附" },
            { "BOSS / BORROW A LIGHT", "主管 / 借个火" },
            { "E / HELP THE BOSS", "E / 帮主管点火" },
            { "BOOK SHADOW / PLACE FROM THE ROOM", "笔记本投影 / 在房间中摆放" },
            { "Q Z / ROLL TO FORM A CLIMB", "Q / Z 翻转笔记本，搭出上坡" },
            { "RIGHT PANEL / PREVIEW THE BRIDGE", "右侧画面 / 预览搭桥结果" },
            { "ADULT CHAPTER / ARRIVAL", "中年篇 / 出口" },
            { "E / COMPLETE", "E / 完成本章" },
            { "V / TAKE OUT OR RECALL AFTER CROSSING", "V / 取出公文箱，过门后收回" },
            { "E / BAT + GLASS", "E / 用棒球棍打碎玻璃" },

            // Exact AdultStageHud control lines. Keys and the current actions are preserved.
            { "A / D  Move", "A / D  移动" },
            { "SPACE  Jump", "空格  跳跃" },
            { "SPACE  Jump / Double jump", "空格  跳跃 / 二段跳" },
            { "E  Interact / Bat breaks glass", "E  互动 / 用棒球棍打碎玻璃" },
            { "MOUSE  Drag outlined blocks", "鼠标  拖动有轮廓的积木" },
            { "SHIFT  Disable block snap", "SHIFT  暂时取消积木吸附" },
            { "V  Take out / Recall suitcase", "V  取出 / 收回公文箱" },
            { "E  Lift placed suitcase", "E  搬起已放下的公文箱" },
            { "WASD  Move (locked while placing)", "WASD  移动（摆放时固定站位）" },
            { "MOUSE  Look / Aim book", "鼠标  环顾 / 调整笔记本位置" },
            { "E  Interact / Pick up book", "E  互动 / 拿起笔记本" },
            { "LEFT CLICK  Place / Confirm", "鼠标左键  摆放 / 确认" },
            { "Book: left / right / up / down", "笔记本：左右 / 上下移动" },
            { "Book depth fixed", "笔记本距镜面的深度固定" },
            { "Q/Z Roll  T/G Pitch  F/H Yaw", "Q/Z 翻转  T/G 俯仰  F/H 转向" },
            { "C  Return held book", "C  将手中的笔记本放回原位" },
            { "ESC  Pause / Release cursor", "ESC  暂停 / 释放鼠标" },
            { "WORK SUITCASE", "公文箱" },
            { "WASD  Move suitcase", "WASD  移动公文箱" },
            { "LEFT CLICK  Place", "鼠标左键  放下" },
            { "V  Recall to inventory", "V  收回库存" },
            { "C  Cancel placement", "C  取消摆放" },
            { "TAB  Return / Cancel", "TAB  返回 / 取消" },
            { "Pick up the suitcase, work files, mouse and book. Face the mirror and press E to enter the route.", "拿好公文箱、工作资料、鼠标和笔记本。面对镜子按 E 进入镜中世界。" },
            { "Adult chapter complete. Your inventory, including the lighter, continues into the next chapter.", "中年篇已完成。包括打火机在内的库存会保留到下一章。" },
            { "Returning to the room keeps movement and inventory state.", "返回房间会保留镜中角色的运动状态和库存。" },
            { "BACKSPACE returns to the checkpoint.", "按退格键返回最近的检查点。" },
            { "ROUTE COMPLETE", "路线已完成" },

            // Display names only. The corresponding itemId / puzzleId fields are never touched.
            { "Pick up the computer mouse", "拾取电脑鼠标" },
            { "Pick up the climbing book", "拿起爬坡笔记本" },
            { "Pick up the island book", "拿起搭桥笔记本" },
            { "Pick up the book", "拿起笔记本" },
            { "Pick up the work suitcase", "拾取公文箱" },
            { "Pack work files into the suitcase", "将工作资料装进公文箱" },
            { "Enter Adult Level 03", "进入中年篇 / 第三关" },
            { "Move work suitcase", "搬动公文箱" },
            { "Give the boss your lighter", "借火给主管" },
            { "Lend the boss a light", "借火给主管" },
            { "Break glass with bat", "用棒球棍打碎玻璃" },
            { "Complete the adult stage", "完成中年篇" },
            { "Collect company key", "领取公司钥匙" },

            { "E / Company entrance — bring the game console", "E / 公司入口，需要带上游戏机" },
            { "E / Student hand-in recorded — collect company key", "E / 已记录学生篇上交游戏机，领取公司钥匙" },
            { "E / Hand in console and collect company key", "E / 上交游戏机并领取公司钥匙" },
            { "Company key received. The entrance stays open; your console hand-in is recorded.", "已领取公司钥匙，入口保持开启；已记录游戏机上交状态。" },
            { "E / Lend the boss a light — open the route", "E / 借火给主管，继续前进" },
            { "E / The boss needs a light", "E / 主管需要借个火" },
            { "The boss borrows a light and clears the route. You keep the lighter.", "主管借了火后让开道路。打火机仍在库存中。" },
            { "E / Break glass with bat", "E / 用棒球棍打碎玻璃" },
            { "E / Glass barrier — bring the baseball bat", "E / 玻璃挡住了路，需要带上棒球棍" },
            { "Glass cleared. The baseball bat stays in your inventory.", "玻璃已打碎，棒球棍仍在库存中。" },
            { "E / Complete adult stage", "E / 完成中年篇" },
            { "E / Finish the route and help the boss first", "E / 请先走完路线并帮主管点火" },
            { "Adult stage complete. You have reached the elder arrival.", "中年篇已完成，已到达老年篇入口。" },
            { "Adult stage complete. The elder chapter is not part of this level yet.", "中年篇已完成，当前关卡尚未接入老年篇。" },

            { "MOUSE / Drag outlined blocks; SHIFT disables snap", "鼠标 / 拖动有轮廓的积木；SHIFT 暂时取消吸附" },
            { "Outside movement area / Move the whole block inside   SHIFT / No snap   C / Cancel", "超出移动区域 / 将整个积木移回区域内   SHIFT / 取消吸附   C / 取消" },
            { "Release mouse / Place here   SHIFT / No snap   C / Cancel", "松开鼠标 / 放在这里   SHIFT / 取消吸附   C / 取消" },
            { "Blocked path / Move clear of obstacles   SHIFT / No snap   C / Cancel", "路径受阻 / 将积木移离障碍   SHIFT / 取消吸附   C / 取消" },
            { "Block placed. It will fall until supported; drag it again to move it.", "积木已放下，将下落至支撑面；可以再次拖动。" },
            { "Outside movement area. Move the whole block inside before releasing.", "超出移动区域。请将整个积木移回区域内，再松开鼠标。" },
            { "Blocked placement. The block stays at its original position.", "摆放位置被挡住，积木保留在原处。" },
            { "Step off the block before dragging it.", "请先离开积木，再拖动它。" },
            { "This block cannot be dragged right now.", "现在无法拖动这块积木。" },

            { "WASD / Move suitcase | LEFT CLICK / Place | V / Recall | C / Cancel. A filled case keeps its button pressed.", "WASD / 移动公文箱 | 鼠标左键 / 放下 | V / 收回 | C / 取消。装好资料的箱子能压住踏板。" },
            { "Pick up the suitcase in the 3D room first.", "请先在 3D 房间拾取公文箱。" },
            { "Collect work documents in the room before deploying the suitcase.", "请先在房间收好工作资料，再取出公文箱。" },
            { "V / Recall suitcase to inventory | E / Lift nearby suitcase", "V / 将公文箱收回库存 | E / 搬起附近的公文箱" },
            { "V / Take the suitcase out of inventory", "V / 从库存取出公文箱" },
            { "Suitcase collected / V deploys it in the mirror world", "已拿到公文箱 / 在镜中世界按 V 取出" },
            { "Bring your suitcase from the student stage first", "请先带上学生篇的行李箱" },
            { "Suitcase collected. Press V in the mirror world to take it out.", "已拿到公文箱。在镜中世界按 V 取出。" },
            { "Suitcase collected. Pack the work documents, then use V in the mirror world.", "已拿到公文箱。装好工作资料后，在镜中世界按 V 取出。" },
            { "Suitcase taken out. Move it over the button and left click to place; C returns it to inventory.", "公文箱已取出。移到踏板上方，按鼠标左键放下；C 收回库存。" },
            { "There is no clear space to take out the suitcase here. Move away from walls or the low ceiling.", "这里空间不足，无法取出公文箱。请离墙壁或低矮天花板远一些。" },
            { "Suitcase recalled to inventory. Its button releases; V takes the same suitcase out again.", "公文箱已收回库存，踏板随之松开；按 V 可再次取出同一个箱子。" },
            { "The fallen suitcase returned to inventory. Use V to take it out again.", "掉落的公文箱已收回库存，按 V 可再次取出。" },
            { "Work suitcase placed. Its weight holds the button; lifting it closes the door.", "公文箱已放下，重量会压住踏板；搬起后门会关闭。" },
            { "The return area is blocked. The suitcase was safely stored.", "原位置被挡住，公文箱已安全收回库存。" },
            { "E / Lift suitcase filled with work documents", "E / 搬起装有工作资料的公文箱" },
            { "Collect work documents in the room to fill this suitcase.", "请在房间收集工作资料，装进这个公文箱。" },
            { "Bring suitcase first / Pack work files into the suitcase", "请先拿到公文箱 / 将工作资料装进公文箱" },
            { "Bring suitcase before collecting Pack work files into the suitcase.", "请先拿到公文箱，再收集工作资料。" },

            { "MOUSE / Move book XY   Player and depth fixed   LEFT CLICK / Store   Q/Z T/G F/H / Rotate   C / Return", "鼠标 / 上下左右移动笔记本   站位和深度固定   鼠标左键 / 收进镜中   Q/Z T/G F/H / 旋转   C / 放回" },
            { "LEFT CLICK / Place block   Q/Z T/G F/H / Rotate   C / Return", "鼠标左键 / 开始摆放   Q/Z T/G F/H / 旋转   C / 放回" },
            { "LEFT CLICK / Confirm floating placement   WHEEL / Distance   Q/Z T/G F/H / Rotate   C / Return", "鼠标左键 / 确认悬空摆放   滚轮 / 调整距离   Q/Z T/G F/H / 旋转   C / 放回" },
            { "Block returned to its home position.", "物体已放回原位。" },
            { "Move Jay onto safe ground before picking up this supporting book.", "请先让角色站到安全地面，再拿起正在支撑角色的笔记本。" },
            { "Book held. Left click to move it left, right, up or down at fixed depth. Preview on the right; Q/Z, T/G, F/H rotate.", "已拿起笔记本。按鼠标左键后可在固定深度内上下左右移动；右侧显示预览，Q/Z、T/G、F/H 旋转。" },
            { "A mirror is needed to place this book.", "需要镜子才能摆放这本笔记本。" },
            { "Stay in place and aim to move the book left, right, up or down. Q/Z, T/G, F/H rotate. Left click stores it; C returns it.", "保持站位，用鼠标上下左右移动笔记本。Q/Z、T/G、F/H 旋转，鼠标左键收进镜中，C 放回原位。" },
            { "Placement overlaps the room, another block or the player. Aim at a clear space.", "摆放位置与房间、其他物体或角色重叠，请换一个空旷位置。" },
            { "Move the book's centre in front of the mirror to create its projection.", "请将笔记本中心移到镜面前方，生成投影。" },
            { "Block stored in the mirror. Place another block, or enter the mirror. Stored blocks eject when you return.", "物体已收进镜中。可以继续摆放或进入镜中世界；返回房间时，物体会从镜中弹出。" },
            { "Block placed. Pick up another block, or enter the mirror.", "物体已放下。可以拿起其他物体，或进入镜中世界。" },
            { "Confirm placement or press C to return the held block before entering.", "进入镜中前，请先确认摆放，或按 C 放回手中的物体。" },
            { "Confirm or cancel the current placement before entering.", "进入镜中前，请先确认或取消当前摆放。" },
            { "Carry the block in front of the mirror, inside its opening.", "请将物体移到镜面前方，并保持在镜框范围内。" },
            { "Face the mirror before entering.", "请先面向镜子，再进入镜中世界。" },
            { "A projection overlaps Jay. Move that block to a clear position.", "投影与角色重叠，请将物体移到空旷位置。" },
            { "Projection geometry is unavailable.", "当前无法生成投影。" },
            { "Projection shape is invalid.", "当前投影形状无效。" },
            { "Projection overlaps Jay.", "投影与角色重叠。" },
            { "Projection overlaps another placed block.", "投影与另一块已放置的物体重叠。" },
            { "Projection collision shape is unavailable.", "当前无法生成投影碰撞。" },
            { "Item acquired. Its inventory state survives switching and puzzle reset.", "已拾取道具。切换世界或重置谜题后，库存状态会保留。" },
            { "This item is already Owned.", "已经持有这个道具。" },
            { "This item is already Delivered.", "这个道具已经上交。" },
            { "This object has no defined use at this age.", "当前年龄无法使用这个物体。" }
        };

        // Reuse common translations only for these exact authored fragments.
        // Arbitrary custom signs do not pass through the other translator's broad prefix rules.
        private static readonly HashSet<string> shared = new HashSet<string>(StringComparer.Ordinal)
        {
            "MIRROR OF LIFE", "MIRROR WORLD", "THE ROOM", "PAUSED", "ESC to resume", "ESC  Pause",
            "TAB  Return to room", "BACKSPACE  Checkpoint", "LIVE MIRROR / AIM > ROTATE > CLICK",
            "E / Pick up    WASD / Explore    Mouse / Look", "Returning to the room...", "Entering the mirror...",
            "Grounded", "Airborne", "High falls  Allowed", "Room", "Side", "Available", "Owned", "Delivered",
            "Pick up lighter", "Pick up baseball bat", "Pick up game console", "Enter mirror", "Enter the mirror",
            "Floor mirror", "Mirror", "ADULT", "Adult", "Inside the mirror. A / D move; Space jumps; Tab returns to the room."
        };
        private static readonly Dictionary<string, string> statuses = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Used", "已使用" }, { "Ready", "可用" }, { "Missing", "未持有" },
            { "Pick up in room", "需在房间拾取" }, { "Placing", "摆放中" },
            { "Placed / V to recall", "已放下 / V 收回" }, { "Carried / V to take out", "已持有 / V 取出" }
        };
        private static readonly Dictionary<string, string> itemNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "baseball bat", "棒球棍" }, { "lighter", "打火机" }, { "mouse", "鼠标" },
            { "suitcase", "公文箱" }, { "work documents", "工作资料" }, { "book", "笔记本" },
            { "game console", "游戏机" }, { "company key", "公司钥匙" }
        };

        public static string Translate(string original)
        {
            if (string.IsNullOrEmpty(original)) return original;
            string direct;
            if (labels.TryGetValue(original, out direct)) return direct;
            // Retain original line endings, empty lines and every unrecognized line byte-for-byte.
            return Regex.Replace(original, @"[^\r\n]+", match => Line(match.Value));
        }

        private static string Line(string source)
        {
            string value;
            if (labels.TryGetValue(source, out value)) return value;
            if (shared.Contains(source)) return StudentChineseText.Translate(source);
            if (source.StartsWith("E / ", StringComparison.Ordinal))
            {
                string name = source.Substring(4);
                if (labels.TryGetValue(name, out value)) return "E / " + value;
                if (shared.Contains(name)) return "E / " + StudentChineseText.Translate(name);
            }
            const string leaving = "Before leaving, bring: ";
            if (source.StartsWith(leaving, StringComparison.Ordinal) && itemNames.TryGetValue(source.Substring(leaving.Length), out value))
                return "离开前请带上：" + value;

            Match match = Regex.Match(source, @"^GATE ([A-E]) / PLACE YOUR SUITCASE ON BUTTON$");
            if (match.Success) return "门 " + match.Groups[1].Value + " / 将公文箱放在踏板上";
            match = Regex.Match(source, @"^Mode  (Room|Side)$");
            if (match.Success) return "世界  " + ChildhoodRoomChinese.TranslateLabel(match.Groups[1].Value);
            match = Regex.Match(source, @"^Jumps used  (\d+ / \d+)$");
            if (match.Success) return "已用跳跃  " + match.Groups[1].Value;
            match = Regex.Match(source, @"^Vertical speed  ([+-]?[0-9.,]+) m/s$");
            if (match.Success) return "垂直速度  " + match.Groups[1].Value + " 米/秒";
            match = Regex.Match(source, @"^High falls  ([0-9.,]+) m$");
            if (match.Success) return "安全落差  " + match.Groups[1].Value + " 米";
            match = Regex.Match(source, @"^Checkpoint returns  (\d+)$");
            if (match.Success) return "返回检查点次数  " + match.Groups[1].Value;
            match = Regex.Match(source, @"^Mouse  (Used|Ready|Missing)  /  Book  (Used|Ready|Missing)$");
            if (match.Success) return "鼠标  " + statuses[match.Groups[1].Value] + "  /  笔记本  " + statuses[match.Groups[2].Value];
            match = Regex.Match(source, @"^(Work documents|Lighter)  (Used|Ready|Missing)$");
            if (match.Success) return (match.Groups[1].Value == "Lighter" ? "打火机  " : "工作资料  ") + statuses[match.Groups[2].Value];
            const string suitcase = "Suitcase  ";
            if (source.StartsWith(suitcase, StringComparison.Ordinal) && statuses.TryGetValue(source.Substring(suitcase.Length), out value))
                return "公文箱  " + value;
            // A production collision message contains a scene object name. Keep that name intact.
            match = Regex.Match(source, @"^Projection overlaps (.+)\.$");
            if (match.Success) return "投影与 " + match.Groups[1].Value + " 重叠，请换一个位置。";
            return source;
        }
    }
}

