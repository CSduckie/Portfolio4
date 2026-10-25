using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MirrorOfLife
{
    /// <summary>Authored Level02 display strings only. No inventory, input, scene or gameplay state is changed.</summary>
    public static class StudentChineseText
    {
        private static readonly Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "STUDENT / LEVEL 02", "学生篇 / 第二关" }, { "LEVEL 02 / STUDENT", "第二关 / 学生篇" },
            { "STUDENT / LEVEL 2 TEST", "学生篇 / 第二关测试" }, { "M2 / STUDENT FUNCTION TEST", "学生篇 / 功能测试" },
            { "STUDENT YEARS", "学生时代" }, { "LEVEL 02 / STUDENT YEARS", "第二关 / 学生时代" },
            { "STUDENT / SUPPLY TABLE", "学生篇 / 房间道具" }, { "THE MIRROR / LEVEL 02 [ E ]", "镜子 / 第二关 [ E ]" },
            { "SPACE / DOUBLE JUMP", "空格 / 二段跳" }, { "F / GAME CONSOLE", "F / 游戏机" },
            { "BUILD A CLIMBABLE STAIR", "搭建可以攀登的台阶" }, { "GATE F", "门 F" }, { "LINK / F", "联动 / F" },
            { "V / SUITCASE    E / LIFT", "V / 取出行李箱    E / 搬起" },
            { "WASD / MOVE    F / UNFOLD", "WASD / 移动    F / 展开" },
            { "AIM + G / REMOTE BAT STRIKE", "瞄准 + G / 挥动球棒" }, { "THE WAY TO WORK", "通往工作的路" },
            { "START WORK", "开始工作" }, { "E / RETURN GAME CONSOLE", "E / 归还游戏机" },
            { "Face the mirror and press E to begin the student test.", "面对镜子按 E，进入学生篇。" },
            { "Pick up lighter", "拾取打火机" }, { "Pick up suitcase", "拾取行李箱" },
            { "Pick up baseball bat", "拾取棒球棍" }, { "Pick up handheld console", "拾取掌上游戏机" },
            { "Pick up game console", "拾取游戏机" }, { "Pick up weight 1", "拾取书堆 1" },
            { "Pick up weight 2", "拾取书堆 2" }, { "Pick up weight 3", "拾取书堆 3" },
            { "Enter Level 02", "进入第二关" }, { "Lift suitcase", "搬起行李箱" },
            { "Operate switch with bat", "用棒球棍启动开关" }, { "Bat reach", "球棒延伸范围" },
            { "Return weight to inventory", "收回书堆" }, { "Light grass pile", "点燃草堆" },
            { "Start work", "开始工作" }, { "Return game console", "归还游戏机" },
            { "game_console", "游戏机" }, { "lighter", "打火机" }, { "baseball_bat", "棒球棍" },
            { "baseball bat", "棒球棍" }, { "suitcase", "行李箱" }, { "an unconfigured required item", "尚未配置的必需道具" },
            { "E / Pick up    WASD / Explore    Mouse / Look", "E / 拾取    WASD / 探索    鼠标 / 环顾" },
            { "Find the game console on the right table. E picks it up.", "到电脑桌找到游戏机，按 E 拾取。" },
            { "Pick up the handheld console from the room supply table.", "返回房间，到电脑桌拾取掌上游戏机。" },
            { "Pick up the handheld console in the room first.", "请先在房间里拾取掌上游戏机。" },
            { "Console owned. Walk into a marked console-use zone.", "已持有游戏机，请走入标记的游戏机使用区。" },
            { "Land in the console-use zone first.", "请先在游戏机使用区内落地。" },
            { "Use handheld console", "使用掌上游戏机" },
            { "Use the console inside a configured console-use zone.", "请在游戏机使用区内使用游戏机。" },
            { "Land inside the console-use zone before using the console.", "请先在游戏机使用区内落地，再使用游戏机。" },
            { "Console ready. Select a piece, move and rotate it, then start its normal fall.", "游戏机已就绪。选择、移动并旋转方块，然后让它下落。" },
            { "Returning to Jay. Placed blocks and the unfinished piece are kept.", "正在返回角色。已放置的方块和未完成的方块都会保留。" },
            { "Spawn is blocked. Move, rotate or select another piece; R clears this test board.", "生成位置被挡住。请移动、旋转或选择其他方块；按 R 清空棋盘。" },
            { "Console board cleared. The console stays in your inventory.", "棋盘已清空，游戏机仍保留在库存中。" },
            { "Returning to Jay...", "正在返回角色…" }, { "Aligning the console board...", "正在对准棋盘…" },
            { "Exit the handheld console before crossing the mirror.", "请先退出游戏机，再穿过镜子。" },
            { "CONSTRUCTION CONSOLE", "游戏机 / 方块搭建" }, { "M2 / CONSTRUCTION CONSOLE", "学生篇 / 方块搭建" },
            { "SUITCASE / HOLDING", "正在搬运行李箱" }, { "WEIGHT / PLACING", "正在摆放书堆" },
            { "ADULT / NEXT CHAPTER", "中年篇 / 下一章" },
            { "SPACE once to jump; SPACE again in the air. Land to restore both jumps.", "按空格跳跃，空中再次按空格可二段跳；落地恢复跳跃次数。" },
            { "Game console returned. The adult stage has begun.", "游戏机已归还，中年篇开始。" },
            { "Returning to the room...", "正在返回房间…" }, { "Entering the mirror...", "正在进入镜中世界…" },
            { "Grounded", "已落地" }, { "Airborne", "在空中" }, { "High falls  Allowed", "高处跌落  不会死亡" },
            { "Adjusting view", "正在调整视角" }, { "Operating", "操作中" },
            { "Board blocked", "棋盘被挡住" }, { "Piece falling", "方块下落中" }, { "Ready to drop", "可以下落" },
            { "Paused", "已暂停" }, { "Adjusting the view...", "正在调整视角…" },
            { "Board blocked / R to reset", "棋盘被挡住 / 按 R 重置" },
            { "Move and rotate while the piece falls.", "方块下落时仍可移动和旋转。" },
            { "Select a piece, position it, then drop.", "选择方块，调整位置，然后让它下落。" },
            { "Jump twice before landing.", "落地前可以连续跳跃两次。" },
            { "Returning to the room keeps airborne state.", "返回房间会保留镜中角色的空中状态。" },
            { "R resets the current test; BACKSPACE returns to the checkpoint.", "R 重置当前谜题；退格键返回检查点。" },
            { "Inside the mirror. A / D move; Space jumps (twice); Tab returns to the room.", "已进入镜中。A / D 移动，空格跳跃（可二段跳），TAB 返回房间。" },
            { "Inside the mirror. A / D move; Space jumps; Tab returns to the room.", "已进入镜中。A / D 移动，空格跳跃，TAB 返回房间。" },
            { "There is not enough clear space to deploy the suitcase. Move to an open area.", "空间不足，无法取出行李箱。请移到空旷处。" },
            { "Suitcase deployed. Move close and lift it to position or unfold it.", "行李箱已取出。靠近后搬起，即可调整位置或展开。" },
            { "Suitcase recalled. It stays in your inventory and can be deployed again.", "行李箱已收回库存，可以再次取出。" },
            { "Move and rotate the suitcase within reach. Open or close it, then confirm its position.", "在可操作范围内移动、旋转行李箱，展开或合上后确认位置。" },
            { "There is not enough room to unfold or close the suitcase here.", "这里空间不足，无法展开或合上行李箱。" },
            { "Suitcase placed. It remains a solid platform; lift it again to adjust it.", "行李箱已放下，可以作为平台；再次搬起即可调整。" },
            { "No weight available. Pick one up in the room or recover a deployed weight nearby.", "没有可用书堆。请在房间拾取，或收回附近已放置的书堆。" },
            { "There is not enough clear space to take out a weight here.", "这里空间不足，无法取出书堆。" },
            { "Pick up a weight in the room first", "请先在房间里拾取书堆" },
            { "The fallen weight was recovered into your inventory.", "掉落的书堆已收回库存。" },
            { "Updraft active", "上升气流持续中" }, { "Grass pile burned out", "草堆已燃尽" }, { "Grass pile cooling", "草堆冷却中" },
            { "Light grass pile — ride the updraft", "点燃草堆，借助上升气流" },
            { "Light grass pile — bring the lighter", "点燃草堆，需要打火机" },
            { "This grass pile has burned out.", "这堆草已经燃尽。" },
            { "Wait for the grass pile to cool before lighting it again.", "请等草堆冷却后再点燃。" },
            { "Bring the lighter from the room to light this grass pile.", "请从房间带来打火机，再点燃这堆草。" },
            { "This grass pile has no active updraft volume.", "这堆草尚未配置可用的上升气流区域。" },
            { "Bat interaction activated the switch. The linked door stays open.", "棒球棍已启动开关，关联门将保持打开。" },
            { "Student destination is not configured", "学生篇终点尚未配置" },
            { "Game console returned", "游戏机已归还" }, { "Student level complete", "学生篇已完成" },
            { "Game console already returned", "游戏机已经归还" },
            { "Talk — bring the game console", "交谈，需要带上游戏机" },
            { "Talk — activate the remaining switches first", "交谈，请先启动剩余开关" },
            { "The student destination is not configured. Keep the game console for now.", "学生篇终点尚未配置，请暂时保留游戏机。" },
            { "The game console has already been returned. It cannot be handed in again.", "游戏机已经归还，不能重复上交。" },
            { "Bring the game console from the room before finishing this stage.", "结束本关前，请先从房间带来游戏机。" },
            { "Activate all required switches first. Keep the game console to finish the route.", "请先启动所有必需开关，保留游戏机完成剩余路程。" },
            { "The adult destination is not ready. Keep the game console for now.", "中年篇入口尚未就绪，请暂时保留游戏机。" },
            { "The adult scene could not load. Your inventory is unchanged.", "中年篇场景加载失败，库存已保留。" },
            { "Game console returned. The student stage is complete, but adult growth could not start.", "游戏机已归还，学生篇已完成，但暂时无法进入中年篇。" },
            { "Game console returned. Student stage complete; the adult stage begins.", "游戏机已归还，学生篇完成，即将进入中年篇。" },
            { "Game console returned. Student stage complete.", "游戏机已归还，学生篇完成。" },
            { "Suitcase controller is not configured", "行李箱尚未配置" }, { "Weight controller is not configured", "书堆尚未配置" },
            { "LEFT CLICK", "鼠标左键" }, { "RIGHT CLICK", "鼠标右键" }, { "MIDDLE CLICK", "鼠标中键" },
            { "SPACE", "空格" }, { "BACKSPACE", "退格键" }, { "STUDENT", "学生" }, { "Student", "学生" },
            { "ADULT", "中年" }, { "Adult", "中年" }, { "MOUSE", "鼠标" }
        };

        private static readonly KeyValuePair<string, string>[] prefixes =
        {
            Pair("Mode  ", "世界  "), Pair("Jumps used  ", "已用跳跃  "), Pair("Vertical speed  ", "垂直速度  "),
            Pair("Last landing  ", "上次落差  "), Pair("Checkpoint returns  ", "返回检查点次数  "),
            Pair("2D clock  ", "镜中时间  "), Pair("Weights ready  ", "可用书堆  "),
            Pair("Selected  ", "当前方块  "), Pair("Locked cells  ", "已固定格数  "), Pair("SELECTED / ", "当前方块 / ")
        };
        // Exact command fragments emitted by StudentTestHud and the three student item controllers.
        // Keys and numeric values stay in their original positions, including remapped controls.
        private static readonly KeyValuePair<string, string>[] commands =
        {
            Pair("  Interact / Bat extends switch reach", "  互动 / 球棒延伸开关操作距离"),
            Pair("  Interact / Enter mirror", "  互动 / 进入镜中"), Pair("  Pause / Release cursor", "  暂停 / 释放鼠标"),
            Pair("  Jump / Double jump", "  跳跃 / 二段跳"), Pair("  Console (use zone)", "  游戏机（使用区内）"),
            Pair("  Deploy / Recall suitcase", "  取出 / 收回行李箱"), Pair("  Aim bat (optional)", "  瞄准挥棒（可选）"),
            Pair("  Place weight / E  Recover", "  摆放书堆 / E  收回"),
            Pair("  Reset / BACKSPACE Checkpoint", "  重置 / 退格键 返回检查点"),
            Pair("  Return / Cancel placement", "  返回 / 取消摆放"), Pair("  Return / Cancel hold", "  返回 / 取消搬运"),
            Pair("  Move left / right", "  左右移动"), Pair("  Move up / down", "  上下移动"),
            Pair("  Place / Start falling", "  放下 / 开始下落"),
            Pair("  Move piece", "  移动方块"), Pair("  Rotate piece", "  旋转方块"), Pair("  Next piece", "  下一个方块"),
            Pair("  Drop piece", "  方块下落"), Pair("  Exit console", "  退出游戏机"), Pair("  Reset board", "  重置棋盘"),
            Pair("  Return to Jay", "  返回角色"), Pair("  Return to room", "  返回房间"),
            Pair("  Close suitcase", "  合上行李箱"), Pair("  Unfold suitcase", "  展开行李箱"),
            Pair("  Move", "  移动"), Pair("  Rotate", "  旋转"), Pair("  Place", "  放下"),
            Pair("  Recall", "  收回"), Pair("  Cancel", "  取消"), Pair("  Look", "  环顾"),
            Pair("  Jump", "  跳跃"), Pair("  Drop", "  下落"), Pair("  Exit", "  退出"), Pair("  Pause", "  暂停"),
            Pair("  Checkpoint", "  返回检查点"), Pair(" / Move weight", " / 移动书堆"),
            Pair(" / Move suitcase", " / 移动行李箱"), Pair(" / Place and drop", " / 放下并下落"),
            Pair(" / Open or close", " / 展开或合上"), Pair(" / Recover a nearby weight", " / 收回附近书堆"),
            Pair(" / Recall suitcase", " / 收回行李箱"), Pair(" / Deploy suitcase in front of Jay", " / 在角色前方取出行李箱"),
            Pair(" / Rotate", " / 旋转"), Pair(" / Cancel", " / 取消"), Pair(" / Place", " / 放下"), Pair(" / Recall", " / 收回")
        };
        private static KeyValuePair<string, string> Pair(string source, string target)
        { return new KeyValuePair<string, string>(source, target); }

        public static string Translate(string original)
        {
            if (string.IsNullOrEmpty(original)) return original;
            string direct;
            if (labels.TryGetValue(original, out direct)) return direct;
            string[] lines = original.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = Line(lines[i].TrimEnd('\r'));
            return string.Join("\n", lines);
        }
        private static string Line(string source)
        {
            string result;
            if (labels.TryGetValue(source, out result)) return result;
            // Only these authored variable templates are recognized. Unknown custom prose passes through unchanged.
            result = Regex.Replace(source, @"^Move and rotate the falling piece\. (.+) exits; the board is kept\.$", "移动、旋转下落的方块。按 $1 退出，棋盘状态会保留。");
            result = Regex.Replace(result, @"^(.+) selects a piece\. (.+) starts normal falling\. (.+) exits\.$", "$1 选择方块，$2 开始下落，$3 退出。");
            result = Regex.Replace(result, @"^(.+) uses the game console inside its marked use area\.$", "在标记的使用区内按 $1 使用游戏机。");
            result = Regex.Replace(result, @"^(.+) / (close|unfold) suitcase\. Confirm to place; (.+) recalls it\.$", m => m.Groups[1].Value + " / " + (m.Groups[2].Value == "close" ? "合上" : "展开") + "行李箱。确认后放下；" + m.Groups[3].Value + " 收回。");
            result = Regex.Replace(result, @"^(.+) / Take out weight \((\d+) available\)$", "$1 / 取出书堆（可用 $2 摞）");
            result = Regex.Replace(result, @"^Position and rotate the weight, then confirm to let it fall\. (.+) cancels\.$", "移动、旋转书堆，确认后让它下落。$1 取消。");
            result = Regex.Replace(result, @"^Weight released\. It falls onto the surface below; recover it nearby with (.+)\.$", "书堆已放下，将落到下方表面；靠近后按 $1 收回。");
            result = Regex.Replace(result, @"^Weight returned to your inventory\. (.+) takes it out again\.$", "书堆已收回库存。按 $1 可再次取出。");
            result = Regex.Replace(result, @"^Grass lit\. Step into the updraft; it lasts ([\d.,]+) seconds\. The lighter stays with you\.$", "草堆已点燃。进入上升气流，可持续 $1 秒；打火机仍保留。");
            result = Regex.Replace(result, @"^E / Before leaving, collect: (.+)$", m => "E / 离开前请带上：" + ItemList(m.Groups[1].Value));
            result = Regex.Replace(result, @"^Before leaving, collect (.+) from the room\. These items are needed in the adult stage\.$", m => "离开前请从房间带上" + ItemList(m.Groups[1].Value) + "，中年篇会用到这些物品。");
            result = Regex.Replace(result, @"^Growth reached: (.+)\. The same room holds new meanings\.$", m => "已成长为" + Translate(m.Groups[1].Value) + "，这个房间有了新的意义。");
            if (result != source) return result;
            const string ejected = " Placed weights ejected into the room; pick them up with E to use them again.";
            if (source.EndsWith(ejected, StringComparison.Ordinal))
                return Translate(source.Substring(0, source.Length - ejected.Length)) + " 已放置的书堆弹回房间，按 E 拾取后可再次使用。";
            foreach (var prefix in prefixes)
                if (source.StartsWith(prefix.Key, StringComparison.Ordinal))
                    return prefix.Value + StatusValue(Translate(source.Substring(prefix.Key.Length))).Replace(" / Placed  ", " / 已放置  ");
            // Student commands must run before the shared room phrases: e.g. splitting
            // "E  Interact / Enter mirror" early would translate only its second half.
            result = source;
            foreach (var command in commands)
                result = Regex.Replace(result, Regex.Escape(command.Key) + @"(?=$|[ /])", command.Value);
            if (result != source)
            {
                result = Regex.Replace(result, @"\bSPACE\b", "空格");
                result = Regex.Replace(result, @"\bMOUSE\b", "鼠标");
                result = result.Replace("LEFT CLICK", "鼠标左键").Replace("RIGHT CLICK", "鼠标右键").Replace("MIDDLE CLICK", "鼠标中键");
                return result;
            }
            string common = ChildhoodRoomChinese.TranslateLabel(source);
            if (common != source) return Translate(common);
            if (source.IndexOf(" / ", StringComparison.Ordinal) >= 0)
            {
                string[] parts = source.Split(new[] { " / " }, StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++) parts[i] = Translate(parts[i]);
                return string.Join(" / ", parts);
            }
            return source;
        }
        private static string StatusValue(string value)
        {
            value = Regex.Replace(value, @"(?<=\d) m/s$", " 米/秒");
            value = Regex.Replace(value, @"(?<=\d) m$", " 米");
            return Regex.Replace(value, @"(?<=\d) s$", " 秒");
        }
        private static string ItemList(string source)
        {
            string[] items = source.Split(new[] { ", " }, StringSplitOptions.None);
            for (int i = 0; i < items.Length; i++) items[i] = Translate(items[i]);
            return string.Join("、", items);
        }
    }
}
