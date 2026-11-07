using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Opt-in Chinese display. Existing child scenes keep their room-only scope; student scenes may explicitly include their HUD and signs.</summary>
    [DefaultExecutionOrder(20000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/UI/Childhood Room Chinese")]
    public sealed class ChildhoodRoomChinese : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("只绑定 3D 房间根节点；不会扫描场景中的 2D 关卡。")]
        public Transform roomRoot;
        [Tooltip("该 session 使用的 HUD；只有处于 3D 房间时才翻译。")]
        public LabHud hud;
        [Tooltip("可选：指定随项目打包的中文字体。留空时尝试使用本机已安装的中文字体。")]
        public Font chineseFont;
        [Header("Student scene (explicit opt-in; existing child scenes are unchanged)")]
        public bool includeStudentStage;
        public StudentTestHud studentHud;
        [Tooltip("可选：学生关卡的镜中标牌根节点。仅翻译 TextMesh，不改玩法对象。")]
        public Transform studentWorldRoot;
        [Header("Adult room font only (explicit opt-in)")]
        public bool includeAdultRoomFont;
        public AdultStageHud adultHud;
        [Header("Adult stage signs and HUD (explicit opt-in)")]
        public bool includeAdultStage;
        public Transform adultWorldRoot;
        [Tooltip("Explicit opt-in for a copied adult test scene; formal scenes keep their existing rules.")]
        public bool includeAdultTestScene;

        private static readonly List<ChildhoodRoomChinese> active = new List<ChildhoodRoomChinese>();
        private readonly List<Text> uiTexts = new List<Text>();
        private readonly List<TextMesh> worldTexts = new List<TextMesh>();
        private readonly Dictionary<int, TextEntry> entries = new Dictionary<int, TextEntry>();
        private readonly List<int> removedEntries = new List<int>();
        private float nextDiscovery;
        private Font dynamicFont;
        private bool attemptedFont;
        private bool wasPresenting;

        private sealed class TextEntry
        {
            public Text ui;
            public TextMesh world;
            public string source, translated;
            public Font originalFont;
            public Material originalMaterial;
            public string Value { get { return ui != null ? ui.text : world != null ? world.text : null; } }
            public bool Exists { get { return ui != null || world != null; } }
            public void SetValue(string value) { if (ui != null) ui.text = value; else if (world != null) world.text = value; }
        }

        private bool Applies
        {
            get
            {
                return !GameLanguage.IsEnglish && isActiveAndEnabled && session != null && session.gameObject.scene == gameObject.scene &&
                    (session.State == null || (session.State.Age == LifeAge.Child && session.State.Mode == WorldMode.Room) ||
                        (includeStudentStage && session.State.Age == LifeAge.Student) ||
                        ((includeAdultRoomFont || includeAdultStage) && (gameObject.scene.name == "Level03" || includeAdultTestScene) &&
                            session.State.Age == LifeAge.Adult && (includeAdultStage || session.State.Mode == WorldMode.Room)));
            }
        }
        private void OnEnable()
        {
            if (session == null) session = GetComponent<GameSession>();
            if (hud == null) hud = GetComponentInParent<LabHud>();
            if (!active.Contains(this)) active.Add(this);
            nextDiscovery = 0;
        }
        private void LateUpdate() { RefreshPresentation(); }
        private void OnDisable() { active.Remove(this); RestorePresentation(); }
        private void OnDestroy()
        {
            active.Remove(this);
            if (dynamicFont != null)
            {
                if (Application.isPlaying) Destroy(dynamicFont);
                else DestroyImmediate(dynamicFont);
            }
        }

        private static ChildhoodRoomChinese For(GameSession owner)
        {
            if (owner == null) return null;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var value = active[i];
                if (value != null && value.session == owner && value.Applies) return value;
            }
            return null;
        }

        /// <summary>Translate only in the explicitly enabled session and presentation scope.</summary>
        public static string Translate(GameSession owner, string original)
        {
            var localizer = For(owner);
            return localizer != null ? localizer.TranslateCurrent(original) : original;
        }

        private string TranslateCurrent(string original)
        {
            if ((includeAdultRoomFont || includeAdultStage) && session != null && session.State != null && session.State.Age == LifeAge.Adult)
                return includeAdultStage ? AdultChineseText.Translate(original) : original;
            return includeStudentStage && session != null && session.State != null && session.State.Age == LifeAge.Student
                ? StudentChineseText.Translate(original) : TranslateLabel(original);
        }

        /// <summary>Returns the opted-in scene's font, or null when no Chinese font can be resolved.</summary>
        public static Font ResolveFont(GameSession owner)
        {
            var localizer = For(owner);
            return localizer != null ? localizer.GetFont() : null;
        }

        private Font GetFont()
        {
            if (chineseFont != null) return chineseFont;
            if (attemptedFont) return dynamicFont;
            attemptedFont = true;
            string[] installed = Font.GetOSInstalledFontNames();
            string[] candidates = { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC", "Noto Sans SC", "PingFang SC", "WenQuanYi Micro Hei", "Arial Unicode MS" };
            foreach (string candidate in candidates)
            {
                if (!Array.Exists(installed, name => string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase))) continue;
                dynamicFont = Font.CreateDynamicFontFromOSFont(candidate, 32);
                dynamicFont.name = "ChildhoodChinese_Runtime";
                dynamicFont.hideFlags = HideFlags.DontSave;
                break;
            }
            return dynamicFont;
        }

        /// <summary>Can be called after creating a new label; normal HUD updates are handled in LateUpdate.</summary>
        public void RefreshPresentation(bool discoverNow = false)
        {
            if (!Applies)
            {
                if (wasPresenting) RestorePresentation();
                return;
            }
            wasPresenting = true;
            if (discoverNow || Time.unscaledTime >= nextDiscovery)
            {
                DiscoverTexts();
                nextDiscovery = Time.unscaledTime + .5f;
            }
            Font font = GetFont();
            foreach (TextEntry entry in entries.Values)
            {
                if (!entry.Exists) continue;
                string current = entry.Value;
                if (current != entry.translated)
                {
                    if (current != entry.source)
                    {
                        entry.source = current;
                        entry.translated = TranslateCurrent(current);
                    }
                    if (current != entry.translated) entry.SetValue(entry.translated);
                }
                if (font == null) continue;
                if (entry.ui != null)
                {
                    if (entry.ui.font != font) entry.ui.font = font;
                }
                else if (entry.world != null && entry.world.font != font)
                {
                    entry.world.font = font;
                    Renderer renderer = entry.world.GetComponent<Renderer>();
                    if (renderer != null) renderer.sharedMaterial = font.material;
                }
            }
        }

        private void DiscoverTexts()
        {
            uiTexts.Clear(); worldTexts.Clear();
            if (roomRoot != null && roomRoot.gameObject.scene == session.gameObject.scene)
                roomRoot.GetComponentsInChildren(true, worldTexts);
            if (hud != null && hud.session == session && hud.gameObject.scene == session.gameObject.scene)
                hud.GetComponentsInChildren(true, uiTexts);
            if (includeStudentStage && studentHud != null && studentHud.session == session && studentHud.gameObject.scene == session.gameObject.scene)
                uiTexts.AddRange(studentHud.GetComponentsInChildren<Text>(true));
            if ((includeAdultRoomFont || includeAdultStage) && adultHud != null && adultHud.session == session && adultHud.gameObject.scene == session.gameObject.scene)
                uiTexts.AddRange(adultHud.GetComponentsInChildren<Text>(true));
            if (includeStudentStage && studentWorldRoot != null && studentWorldRoot.gameObject.scene == session.gameObject.scene)
                worldTexts.AddRange(studentWorldRoot.GetComponentsInChildren<TextMesh>(true));
            if (includeAdultStage && adultWorldRoot != null && adultWorldRoot.gameObject.scene == session.gameObject.scene)
                worldTexts.AddRange(adultWorldRoot.GetComponentsInChildren<TextMesh>(true));
            var subtitle = session.GetComponent<ChildhoodRoomSubtitle>();
            if (subtitle != null && subtitle.session == session && subtitle.Label != null)
                uiTexts.Add(subtitle.Label);
            foreach (Text text in uiTexts)
            {
                int id = text.GetInstanceID();
                if (!entries.ContainsKey(id)) entries.Add(id, new TextEntry { ui = text, originalFont = text.font });
            }
            foreach (TextMesh text in worldTexts)
            {
                int id = text.GetInstanceID();
                if (entries.ContainsKey(id)) continue;
                Renderer renderer = text.GetComponent<Renderer>();
                entries.Add(id, new TextEntry { world = text, originalFont = text.font, originalMaterial = renderer != null ? renderer.sharedMaterial : null });
            }
            removedEntries.Clear();
            foreach (var entry in entries) if (!entry.Value.Exists) removedEntries.Add(entry.Key);
            foreach (int id in removedEntries) entries.Remove(id);
        }

        private void RestorePresentation()
        {
            foreach (TextEntry entry in entries.Values)
            {
                if (!entry.Exists) continue;
                if (entry.Value == entry.translated) entry.SetValue(entry.source);
                if (entry.ui != null) entry.ui.font = entry.originalFont;
                else if (entry.world != null)
                {
                    entry.world.font = entry.originalFont;
                    Renderer renderer = entry.world.GetComponent<Renderer>();
                    if (renderer != null) renderer.sharedMaterial = entry.originalMaterial;
                }
            }
            entries.Clear(); nextDiscovery = 0; wasPresenting = false;
        }

        private static readonly Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "MIRROR OF LIFE", "生命之镜" }, { "CHILD", "儿童" }, { "Child", "儿童" },
            { "01 / MIRROR  [ E ]", "01 / 镜子 [ E ]" }, { "BUBBLE WAND", "泡泡棒" },
            { "LEVEL 01", "第一关" }, { "CHILD LEVEL 01 / PROTOTYPE", "儿童篇 / 第一关" },
            { "CHILD / ROUTE 01", "儿童篇 / 路线一" }, { "CHILD / ROUTE 02", "儿童篇 / 路线二" },
            { "SCHOOL / E HAND IN WAND", "学校 / E 上交泡泡棒" },
            { "1 UNIT BLOCKS / 1 UNIT SLOTS", "一格积木 / 一格缺口" },
            { "TAB > ROOM > E PICK UP", "TAB 返回房间 > E 拾取积木" },
            { "CLICK >", "左键进入摆放 >" }, { "WASD / Q Z > CLICK", "WASD 移动 / Q Z 旋转 > 左键确认" },
            { "F / BUBBLE AROUND JAY", "F / 用泡泡包裹角色" }, { "A / D STEER", "A / D 控制方向" },
            { "3 SECOND TIMER", "泡泡倒计时 3 秒" }, { "LEVEL 01 / SUPPLY TABLE", "第一关 / 道具桌" },
            { "BUILDING BLOCKS", "积木" }, { "E PICK UP > CLICK PLACE", "E 拾取 > 左键摆放" },
            { "SLOPE TEST", "斜坡测试" }, { "GROWTH", "成长" }, { "GAP", "缺口" },
            { "CARRY BLOCK TO MIRROR", "把积木带到镜子前" }, { "ALIGN PROJECTION > ENTER", "调整投影 > 进入镜中" },
            { "M1 COMPLETE", "M1 已完成" }, { "CHILD / M1 SYSTEMS LAB", "儿童篇 / M1 功能测试" },
            { "CHILD  /  FOUNDATION TEST", "儿童 / 基础测试" },
            { "STUDENT  /  FOUNDATION TEST", "学生 / 基础测试" },
            { "ADULT  /  FOUNDATION TEST", "中年 / 基础测试" },
            { "ELDER  /  FOUNDATION TEST", "老年 / 基础测试" }, { "ELDER: USE CANE FIRST", "老年：请先使用拐杖" },
            { "M0 + M1 / ACCEPTANCE LAB", "M0 + M1 / 验收测试" },
            { "MIRROR GRID / PLACEMENT", "镜中网格 / 摆放积木" },
            { "W / S  Up / Down one cell", "W / S  上移 / 下移一格" },
            { "A / D  Left / Right one cell", "A / D  左移 / 右移一格" },
            { "Q / Z  Rotate 90 degrees", "Q / Z  旋转 90 度" },
            { "LEFT CLICK  Store block in mirror", "鼠标左键  将积木放入镜中" },
            { "C  Return block to room", "C  将积木放回房间" }, { "ESC  Pause", "ESC  暂停" },
            { "MIRROR WORLD", "镜中世界" }, { "A / D  Move / Steer bubble", "A / D  移动 / 控制泡泡方向" },
            { "F  Use bubble wand (cooldown)", "F  使用泡泡棒（有冷却）" }, { "F  Requires bubble wand", "F  需要先拾取泡泡棒" },
            { "SPACE  Pop bubble / Jump", "空格  戳破泡泡 / 跳跃" }, { "E  Switch / NPC", "E  开关 / 与人物互动" },
            { "TAB  Return to room", "TAB  返回房间" }, { "R  Reset current puzzle", "R  重置当前谜题" },
            { "BACKSPACE  Checkpoint", "退格键  返回检查点" }, { "THE ROOM", "房间" },
            { "WASD Move   MOUSE Aim", "WASD 移动   鼠标 环顾" }, { "E Interact / Pick up", "E 互动 / 拾取" },
            { "CLICK Open mirror grid", "鼠标左键 打开镜中网格" }, { "GRID: WASD Move / Q Z Rotate", "网格：WASD 移动 / Q Z 旋转" },
            { "X Drop nearby / C Return home", "X 就近丢下 / C 放回原位" },
            { "X / Drop nearby   C / Return home", "X 就近丢下   C 放回原位" },
            { "Block held. Left click places it in the mirror; X drops it nearby; C returns it home.", "已拿起积木。左键放入镜中，X 就近丢下，C 放回原位。" },
            { "Not enough room to drop the block. Step back or face a clear space.", "空间不足，无法丢下积木。请退后或朝向空旷处。" },
            { "Block dropped nearby. Aim at it and press E to pick it up again.", "积木已丢在附近。对准积木按 E 可再次拾取。" },
            { "C Return held block", "C 放回手中的积木" }, { "ESC Pause / Release cursor", "ESC 暂停 / 释放鼠标" },
            { "CLICK Place / Confirm", "鼠标左键 摆放 / 确认" }, { "WHEEL Placement distance", "鼠标滚轮 调整摆放距离" },
            { "Q/Z Roll T/G Pitch F/H Yaw", "Q/Z 翻转  T/G 俯仰  F/H 转向" },
            { "LIVE MIRROR / AIM > ROTATE > CLICK", "实时镜像 / 对准 > 旋转 > 左键确认" },
            { "PAUSED", "已暂停" }, { "ESC to resume", "按 ESC 继续" },
            { "Confirmed grid blocks stay inside the mirror.", "确认后，积木留在镜中并下落至支撑面。" },
            { "Room return clears their platforms and ejects the blocks.", "返回房间时，投影平台消失，积木从镜中弹出。" },
            { "Bubble lifetime, cooldown, rise speed and size are editable", "泡泡的持续时间、冷却、上升速度和大小" },
            { "in Bubble_Prototype. Movement values are prototype settings.", "可在泡泡配置中调整；移动参数仍为测试值。" },
            { "Pick up bubble wand", "拾取泡泡棒" }, { "Pick up triangular ramp", "拾取三角积木" },
            { "Pick up square block", "拾取方形积木" }, { "Pick up long building block", "拾取长积木" },
            { "Enter mirror", "进入镜中世界" }, { "Enter the mirror", "进入镜中世界" }, { "Floor mirror", "落地镜" },
            { "Mirror", "镜子" }, { "Switch A", "开关 A" }, { "Switch B", "开关 B" },
            { "Activate switch", "启动开关" },
            { "School teacher", "老师" }, { "Teacher", "老师" }, { "School NPC", "老师" }, { "School", "学校" },
            { "Rotate linked platform", "旋转关联平台" }, { "Open linked lid", "打开盖子" },
            { "Read lab instructions", "阅读操作说明" }, { "Acquire test token", "拾取测试物品" },
            { "Cane", "拐杖" }, { "Delivery station", "交付处" }, { "bubble_wand", "泡泡棒" },
            { "Available", "可拾取" }, { "Owned", "已持有" }, { "Delivered", "已上交" },
            { "Handed in", "已上交" }, { "Not picked up", "未拾取" }, { "None", "无" },
            { "Room", "房间" }, { "Side", "镜中世界" }, { "Not restricted", "无限制" },
            { "Not available at this age", "当前年龄无法使用" }, { "Open", "已开启" }, { "Complete", "已完成" },
            { "Close linked door", "关闭关联门" }, { "Open linked door", "打开关联门" },
            { "Bubble wand handed in", "泡泡棒已上交" }, { "Ask about the locked doors", "询问锁门" },
            { "Hand in bubble wand", "上交泡泡棒" }, { "Deliver test token", "交付测试物品" },
            { "Put cane away", "收起拐杖" }, { "Use cane (elder only)", "使用拐杖（仅老年）" },
            { "PLACING", "摆放中" }, { "PLACED", "已放置" },
            { "Explore the room. Face the mirror and press E.", "探索房间，对准镜子后按 E 进入。" },
            { "Inside the mirror. A / D move; Space pops a carried bubble, or jumps if this age can jump; F uses the wand when ready; Tab returns.", "已进入镜中。A / D 移动；空格戳破泡泡；F 使用泡泡棒；TAB 返回房间。" },
            { "Inside the mirror. A / D move; Tab returns to the room.", "已进入镜中。A / D 移动，TAB 返回房间。" },
            { "2D paused. Projected platforms cleared; stored blocks eject back into the room. Position, jumps and inventory are kept.", "镜中世界已暂停。投影平台已清除，积木弹回房间；角色位置、跳跃次数和库存已保留。" },
            { "2D paused. Position, remaining jumps and inventory are kept. Face the mirror and press E to return.", "镜中世界已暂停，角色位置、跳跃次数和库存已保留。面对镜子按 E 返回。" },
            { "Returned to the checkpoint.", "已返回最近的检查点。" },
            { "Checkpoint reached. Earlier progress is kept.", "已激活检查点，之前的进度已保留。" },
            { "Outside the level: checkpoint restored.", "已离开关卡范围，返回检查点。" },
            { "Checkpoint blocked: no safe stage start exists on this side-world plane.", "检查点被挡住，当前镜中地图没有安全起点。" },
            { "Checkpoint blocked: the stage start is blocked too. Move the blocks or reset.", "检查点与关卡起点都被挡住，请移动积木或重置。" },
            { "Current unfinished puzzle reset. Growth, completed puzzles and delivery are preserved.", "已重置当前未完成的谜题；成长、已完成谜题与交付进度已保留。" },
            { "Continue along the connected path.", "沿着相连的道路继续前进。" },
            { "F uses the bubble wand when ready. SPACE pops your bubble.", "冷却结束后按 F 使用泡泡棒，空格戳破泡泡。" },
            { "Return to the room (TAB) and pick up the bubble wand (E).", "按 TAB 返回房间，再按 E 拾取泡泡棒。" },
            { "Uphill blocked. Return to the room and use the cane.", "无法上坡，请返回房间使用拐杖。" },
            { "Follow the acceptance route.", "沿测试路线继续前进。" },
            { "Aligning view / Opening mirror placement...", "正在对准视角 / 打开镜中摆放…" },
            { "Leaving the mirror / Returning to the room...", "正在离开镜中 / 返回房间…" },
            { "Aligning view / Entering the mirror...", "正在对准视角 / 进入镜中…" },
            { "Block returned to its home position.", "积木已返回原位。" },
            { "E / Pick up    WASD / Explore    Mouse / Look", "E 拾取    WASD 探索    鼠标 环顾" },
            { "WASD / Move one cell   Q/Z / Rotate 90 degrees   LEFT CLICK / Confirm   C / Return", "WASD 移动一格   Q/Z 旋转 90 度   鼠标左键 确认   C 放回" },
            { "Blocked placement / Move to clear cells   WASD / Move   Q/Z / Rotate   C / Return", "位置被占用，请移到空格   WASD 移动   Q/Z 旋转   C 放回" },
            { "LEFT CLICK / Confirm floating placement   WHEEL / Distance   Q/Z T/G F/H / Rotate   C / Return", "鼠标左键 确认摆放   滚轮 调整距离   Q/Z T/G F/H 旋转   C 放回" },
            { "LEFT CLICK / Place block   Q/Z T/G F/H / Rotate   C / Return", "鼠标左键 摆放积木   Q/Z T/G F/H 旋转   C 放回" },
            { "Block held. Left click opens the mirror grid. WASD moves one cell; Q/Z rotates 90 degrees.", "已拿起积木。左键打开镜中网格，WASD 移动一格，Q/Z 旋转 90 度。" },
            { "Block held. Left click to place, then click again to leave it floating. Rotation: Q/Z, T/G, F/H.", "已拿起积木。左键进入摆放，再次左键确认；Q/Z、T/G、F/H 旋转。" },
            { "The block does not fit the visible mirror grid.", "积木超出了可见的镜中网格。" },
            { "WASD moves one cell. Q/Z rotates 90 degrees. Left click confirms; C returns the block.", "WASD 移动一格，Q/Z 旋转 90 度；左键确认，C 放回积木。" },
            { "Aim and use the wheel to position the block. Left click confirms; C returns it.", "移动视角并滚动鼠标滚轮来摆放积木；左键确认，C 放回。" },
            { "This block needs a CarryableBlock component before floating placement.", "这块积木尚未配置可搬运组件。" },
            { "That grid cell overlaps terrain, Jay or another block. Move to clear cells before confirming.", "该位置与地形、角色或其他积木重叠，请移到空位后确认。" },
            { "Placement overlaps the room, another block or the player. Aim at a clear space.", "积木与房间、其他积木或角色重叠，请选择空位。" },
            { "Block stored in the mirror. Place another block, or enter the mirror. Stored blocks eject when you return.", "积木已放入镜中。可继续摆放或进入镜中；返回房间时积木会弹出。" },
            { "Block placed. Pick up another block, or enter the mirror.", "积木已放置。可以拿起另一块积木，或进入镜中。" },
            { "This object has no defined use at this age.", "当前年龄无法使用这个物品。" },
            { "Item acquired. Its inventory state survives switching and puzzle reset.", "已拾取道具。切换世界或重置谜题后仍会保留。" },
            { "This item is already Owned.", "已经持有该道具。" }, { "This item is already Delivered.", "该道具已经上交。" },
            { "Pick up the bubble wand in the room first.", "请先在房间里拾取泡泡棒。" },
            { "Bubble burst. Jay resumes falling; the wand cooldown continues.", "泡泡已破裂，角色开始下落；泡泡棒继续冷却。" },
            { "Not enough room to surround Jay with a bubble.", "周围空间不足，无法生成包裹角色的泡泡。" },
            { "Not enough headroom for a bubble.", "头顶空间不足，无法生成泡泡。" },
            { "Jay is inside the bubble. A / D steer; SPACE bursts it; F creates another bubble when ready.", "已进入泡泡。A / D 控制方向，空格戳破泡泡；冷却结束后可按 F 再次使用。" },
            { "The bubble touched terrain and burst.", "泡泡碰到地形，破裂了。" },
            { "The bubble burst against the obstacle.", "泡泡碰到障碍物，破裂了。" },
            { "This switch is already on. The linked door stays open.", "开关已开启，关联门将保持打开。" },
            { "This switch has no linked door.", "这个开关尚未连接门。" },
            { "The door cannot close while the player is in its opening.", "角色还在门口，暂时无法关门。" },
            { "Switch activated. The linked door is open.", "开关已启动，关联门已打开。" },
            { "Switch off. The linked door is closed.", "开关已关闭，关联门已关上。" },
            { "Child level complete. The bubble wand has been handed in.", "儿童关卡已完成，泡泡棒已上交。" },
            { "The bubble wand is already handed in. Open the remaining linked doors.", "泡泡棒已上交，请打开剩余的关联门。" },
            { "Open both linked doors before handing in the bubble wand. Keep it for the remaining route.", "请先打开两扇关联门，再上交泡泡棒；剩余路段还需要使用它。" },
            { "Bring the bubble wand from the room first.", "请先从房间带来泡泡棒。" },
            { "Bubble wand handed in. Open both linked doors to complete this level.", "泡泡棒已上交；打开两扇关联门即可完成本关。" },
            { "Confirm placement or press C to return the held block before entering.", "请先确认摆放，或按 C 放回手中的积木，再进入镜中。" },
            { "Confirm or cancel the current placement before entering.", "请先确认或取消当前摆放，再进入镜中。" },
            { "Carry the block in front of the mirror, inside its opening.", "请把积木带到镜面范围内。" },
            { "Every projected block needs a unique blockId.", "积木标识重复，暂时无法生成投影。" },
            { "Face the mirror before entering.", "请先面对镜子。" },
            { "A projection overlaps Jay. Move that block to a clear position.", "投影与角色重叠，请把积木移到空位。" },
            { "Projection geometry is unavailable.", "无法读取积木的投影形状。" }, { "Projection shape is invalid.", "积木投影形状无效。" },
            { "Projection overlaps Jay.", "积木投影与角色重叠。" },
            { "Projection overlaps another placed block.", "积木投影与其他积木重叠。" },
            { "Projection collision shape is unavailable.", "无法读取投影的碰撞形状。" },
            { "Invalid placement: the block would overlap Jay. Original position kept.", "无法摆放：积木会与角色重叠，已保留原位置。" },
            { "The next scene could not load. Your progress is unchanged.", "下一场景加载失败，当前进度已保留。" },
            { "Pick up the long block with E. Carry it to the mirror, move/aim to align its orthographic silhouette across the gap, then enter with E. C returns it to the table. R resets the unfinished projection.", "按 E 拾取积木，带到镜前后用左键进入摆放；WASD 移动，Q/Z 旋转，左键确认。面对镜子按 E 进入；C 放回积木，R 重置当前谜题。" },
            { "Token delivered. It will not respawn after switching, reset or growth.", "测试物品已交付，切换、重置或成长后不会重新出现。" },
            { "Bring the test token first; a delivered item cannot be delivered again.", "请先带来测试物品；已交付的物品不能重复交付。" },
            { "Complete the bridge test before reaching the growth node.", "请先完成桥梁测试，再前往成长节点。" },
            { "Bridge test complete. Its state will survive puzzle resets.", "桥梁测试已完成，重置谜题后仍会保留进度。" },
            { "M1 acceptance route complete. Full story puzzles and the ending belong to later milestones.", "M1 测试路线已完成，后续将加入完整关卡与结局。" },
            { "Rotation updated in the mirror world. Both appearance and collision use the same transform.", "镜中的平台已旋转，外观与碰撞同步更新。" },
            { "Open / closed state is preserved when returning to the mirror.", "再次进入镜中时，开合状态会保留。" }
        };

        /// <summary>Known authored labels only. Unknown/custom prose is preserved, never guessed or rewritten globally.</summary>
        public static string TranslateLabel(string original)
        {
            if (string.IsNullOrEmpty(original)) return original;
            string result;
            if (labels.TryGetValue(original, out result)) return result;
            if (original.IndexOf('\n') >= 0)
            {
                string[] lines = original.Split('\n');
                bool changed = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    string translated = TranslateLine(line);
                    changed |= translated != line;
                    lines[i] = translated;
                }
                return changed ? string.Join("\n", lines) : original;
            }
            return TranslateLine(original);
        }

        private static string TranslateLine(string original)
        {
            string result;
            if (labels.TryGetValue(original, out result)) return result;
            if (original.StartsWith("Bubble wand cooldown: ", StringComparison.Ordinal))
                return "泡泡棒冷却：" + Seconds(original.Substring("Bubble wand cooldown: ".Length).TrimEnd('.'));
            if (original.StartsWith("Unsafe fall (", StringComparison.Ordinal) && original.EndsWith("m): checkpoint restored.", StringComparison.Ordinal))
                return "跌落高度过大（" + original.Substring("Unsafe fall (".Length, original.Length - "Unsafe fall (".Length - "m): checkpoint restored.".Length) + " 米），已返回检查点。";
            const string blocked = "Checkpoint blocked. Returned to the safe stage start; your saved checkpoint is kept. ";
            if (original.StartsWith(blocked, StringComparison.Ordinal))
                return "检查点被挡住，已返回安全起点；原检查点仍保留。" + TranslateLabel(original.Substring(blocked.Length));
            if (original.StartsWith("Projection overlaps ", StringComparison.Ordinal)) return "积木投影与场景物体重叠，请换一个位置。";
            if (original.StartsWith("E / Talk to ", StringComparison.Ordinal)) return "E / 与" + TranslateLabel(original.Substring(12)) + "交谈";
            if (original.StartsWith("Mode ", StringComparison.Ordinal)) return "世界 " + TranslateLabel(original.Substring(5));
            if (original.StartsWith("Jumps ", StringComparison.Ordinal)) return "跳跃 " + original.Substring(6);
            if (original.StartsWith("Safe drop ", StringComparison.Ordinal)) return "安全落差 " + TranslateLabel(original.Substring(10)).Replace("m / checkpoint", " 米 / 返回检查点");
            if (original.StartsWith("Slope ", StringComparison.Ordinal)) return "最大坡度 " + original.Substring(6).Replace(" degrees", " 度");
            if (original.StartsWith("Wand ", StringComparison.Ordinal)) return "泡泡棒 " + TranslateLabel(original.Substring(5));
            if (original.StartsWith("Bubble ", StringComparison.Ordinal)) return "泡泡 " + Seconds(TranslateLabel(original.Substring(7)));
            if (original.StartsWith("Placed blocks ", StringComparison.Ordinal)) return "已放置积木 " + original.Substring(14);
            if (original.StartsWith("Grid cell ", StringComparison.Ordinal)) return "网格 " + original.Substring(10).Replace("m", " 米");
            if (original.StartsWith("2D clock ", StringComparison.Ordinal)) return "镜中时间 " + Seconds(original.Substring(9));
            if (original.StartsWith("Completed ", StringComparison.Ordinal)) return "已完成 " + original.Substring(10);
            if (original.StartsWith("PLACING ", StringComparison.Ordinal)) return "摆放中 " + original.Substring(8);
            if (original.StartsWith("PLACED ", StringComparison.Ordinal)) return "已放置 " + original.Substring(7);
            if (IsSeconds(original)) return Seconds(original);
            // Prompts are composed from exact display names and exact action fragments.
            // Splitting keeps arbitrary names intact and makes repeated passes idempotent.
            if (original.IndexOf(" / ", StringComparison.Ordinal) >= 0)
            {
                string[] parts = original.Split(new[] { " / " }, StringSplitOptions.None);
                bool changed = false;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!labels.TryGetValue(parts[i], out result)) continue;
                    parts[i] = result; changed = true;
                }
                if (changed) return string.Join(" / ", parts);
            }
            return original;
        }

        private static bool IsSeconds(string text)
        {
            if (text.Length < 2 || text[text.Length - 1] != 's') return false;
            for (int i = 0; i < text.Length - 1; i++) if (!char.IsDigit(text[i]) && text[i] != '.' && text[i] != ',') return false;
            return true;
        }
        private static string Seconds(string text) { return IsSeconds(text) ? text.Substring(0, text.Length - 1) + " 秒" : text; }
    }
}
