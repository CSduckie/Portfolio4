using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    /// <summary>Binds imported room instances only. The caller owns saving the scene.</summary>
    public static class ChildhoodRoomInteractionBinder
    {
        private const string SceneName = "Level1TestScene";
        private const string UndoName = "Bind childhood room interactions";
        private const string ConsoleMessage = "你现在没做完作业，不可以玩。";
        private const string OpenParameter = "IsOpen";
        private const string OutlineShaderPath = "Assets/_MirrorOfLife/Art/ChildhoodRoom/Shaders/ChildhoodInteractionOutline.shader";
        private static readonly Dictionary<string, string> PartNames = new Dictionary<string, string>
        {
            { "Child_BedsideTable_Drawer", "床头柜抽屉" },
            { "Child_GameCabinet_Drawer_00", "游戏柜抽屉一" },
            { "Child_GameCabinet_Drawer_01", "游戏柜抽屉二" },
            { "Child_Wardrobe_Door_L", "衣柜左门" },
            { "Child_Wardrobe_Door_R", "衣柜右门" },
            { "Child_Wardrobe_Drawer", "衣柜抽屉" },
            { "Child_Cabinet_Door_L", "玩具柜左门" },
            { "Child_Cabinet_Door_R", "玩具柜右门" },
            { "Child_BlockBox_Flap_Front", "积木箱前盖" },
            { "Child_BlockBox_Flap_Back", "积木箱后盖" },
            { "Child_BlockBox_Flap_Left", "积木箱左盖" },
            { "Child_BlockBox_Flap_Right", "积木箱右盖" },
            { "Child_BubbleBox_Flap_Front", "泡泡棒盒前盖" },
            { "Child_BubbleBox_Flap_Back", "泡泡棒盒后盖" }
        };

        /// <summary>
        /// Bind every independent AssetRoot/Motion animation below roomRoot. Console roots
        /// are explicit; omitted arguments never trigger an inventory-console name search.
        /// Existing mesh solids and animation controllers/poses are left intact.
        /// </summary>
        public static string Bind(GameSession session, Transform roomRoot,
            GameObject psConsole = null, GameObject gbaConsole = null)
        {
            ValidateSceneObject(session, nameof(session));
            ValidateSceneObject(roomRoot, nameof(roomRoot));
            Scene scene = session.gameObject.scene;
            RequireSameScene(roomRoot.gameObject, scene, nameof(roomRoot));
            ValidateConsole(psConsole, scene, nameof(psConsole));
            ValidateConsole(gbaConsole, scene, nameof(gbaConsole));
            if (psConsole != null && psConsole == gbaConsole)
                throw new ArgumentException("PS 和 GBA 必须指向不同的物体。");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出运行模式后绑定儿童房交互。");
            LabHud hud = FindSessionHud(scene, session);
            var outlineShader = AssetDatabase.LoadAssetAtPath<Shader>(OutlineShaderPath);
            if (outlineShader == null) throw new InvalidOperationException("儿童房描边 Shader 尚未导入：" + OutlineShaderPath);

            var report = new BindingReport();
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            try
            {
                var subtitle = FindUniqueInScene<ChildhoodRoomSubtitle>(scene);
                RequireSessionOwner(subtitle, session);
                if (subtitle == null) subtitle = Undo.AddComponent<ChildhoodRoomSubtitle>(session.gameObject);
                Undo.RecordObject(subtitle, UndoName);
                subtitle.session = session;
                subtitle.bottomMargin = ChildhoodRoomSubtitle.DefaultBottomMargin;
                Record(subtitle);

                var chinese = FindUniqueInScene<ChildhoodRoomChinese>(scene);
                RequireSessionOwner(chinese, session);
                if (chinese == null) chinese = Undo.AddComponent<ChildhoodRoomChinese>(session.gameObject);
                Undo.RecordObject(chinese, UndoName);
                chinese.session = session;
                chinese.roomRoot = roomRoot;
                chinese.hud = hud;
                // Null lets the runtime presentation component choose its Chinese font.
                if (subtitle.font == null && chinese.chineseFont != null)
                {
                    subtitle.font = chinese.chineseFont;
                    Record(subtitle);
                }
                Record(chinese);

                foreach (var animator in roomRoot.GetComponentsInChildren<Animator>(true))
                    BindFurniture(session, roomRoot, animator, report);
                BindDoorPair(roomRoot, "Wardrobe", "Child_Wardrobe_Door_L", "Child_Wardrobe_Door_R",
                    ChildhoodCabinetDoor.WardrobeLeft, ChildhoodCabinetDoor.WardrobeRight, report);
                BindDoorPair(roomRoot, "ToyCabinet", "Child_Cabinet_Door_L", "Child_Cabinet_Door_R",
                    ChildhoodCabinetDoor.ToyCabinetLeft, ChildhoodCabinetDoor.ToyCabinetRight, report);

                BindConsole(session, subtitle, psConsole, "PS 游戏机", report);
                BindConsole(session, subtitle, gbaConsole, "GBA 掌机", report);
                BindRoomHighlights(session, roomRoot, outlineShader, report);
                foreach (string id in PartNames.Keys)
                    if (!report.FoundIds.Contains(id)) report.MissingIds.Add(id);

                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                return report.ToString();
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        /// <summary>
        /// Optional, read-only discovery using the two exact exported model-root names,
        /// ignoring a single trailing Blender .ddd numeric suffix.
        /// An absent or ambiguous match returns null and a diagnostic; Bind remains explicit.
        /// </summary>
        public static string FindConsoleRoots(Transform roomRoot,
            out GameObject psConsole, out GameObject gbaConsole)
        {
            ValidateSceneObject(roomRoot, nameof(roomRoot));
            var diagnostics = new List<string>();
            psConsole = FindExactRoot(roomRoot, "Child_PS_Console", diagnostics);
            gbaConsole = FindExactRoot(roomRoot, "Child_GBA_Handheld", diagnostics);
            return diagnostics.Count == 0 ? "已找到 PS 与 GBA 的唯一模型根节点。" : string.Join("\n", diagnostics);
        }

        [MenuItem("Tools/Mirror Of Life/Childhood Room/Bind Selected Room Interactions")]
        private static void BindSelectedRoom()
        {
            var root = Selection.activeTransform;
            ValidateSceneObject(root, "选中的房间根节点");
            var session = FindUniqueInScene<GameSession>(root.gameObject.scene);
            if (session == null) throw new InvalidOperationException("当前场景缺少 GameSession。");
            string discovery = FindConsoleRoots(root, out var ps, out var gba);
            Debug.Log(discovery + "\n" + Bind(session, root, ps, gba), root);
        }

        private static void BindFurniture(GameSession session, Transform roomRoot,
            Animator animator, BindingReport report)
        {
            string path = HierarchyPath(animator.transform);
            Transform motion = animator.transform.Find("Motion");
            if (animator.name != "AssetRoot" || motion == null || motion.parent != animator.transform)
            {
                report.Skipped.Add(path + "：不是独立 AssetRoot/Motion 动画结构。");
                return;
            }
            if (!HasOpenBool(animator.runtimeAnimatorController))
            {
                report.Skipped.Add(path + "：控制器缺少 IsOpen bool 参数。");
                return;
            }
            var existing = motion.GetComponent<LabInteractable>();
            if (existing != null && existing.GetComponent<AnimatedRoomFurniture>() == null)
            {
                report.Skipped.Add(HierarchyPath(motion) + "：已有其他 LabInteractable，未覆盖。");
                return;
            }

            string id = FindPartId(animator.transform, roomRoot);
            string displayName;
            if (id != null)
            {
                displayName = PartNames[id];
                if (!report.FoundIds.Add(id))
                    report.UnresolvedNames.Add(path + "：标准部件编号重复（" + id + "），请确认不是重复导入。");
            }
            else
            {
                displayName = "柜门或抽屉";
                report.UnresolvedNames.Add(path + "：使用临时名称“" + displayName + "”。");
            }

            var furniture = GetOrAdd<AnimatedRoomFurniture>(motion.gameObject);
            Undo.RecordObject(furniture, UndoName);
            furniture.animator = animator;
            furniture.openParameter = OpenParameter;
            furniture.displayName = displayName;
            furniture.doorRole = ChildhoodCabinetDoor.None;
            furniture.pairedDoor = null;
            furniture.cabinetRoot = null;
            Record(furniture);
            ConfigureLab(GetOrAdd<LabInteractable>(motion.gameObject), session,
                InteractionKind.Open, displayName, "按 E 打开或关闭" + displayName + "。");

            ClearStatic(animator.gameObject);
            foreach (Transform part in motion.GetComponentsInChildren<Transform>(true))
                ClearStatic(part.gameObject);
            AddMeshColliders(motion, report);
            ReportAncestorSolids(motion, roomRoot, report);
            report.FurnitureBound++;
        }

        private static void BindDoorPair(Transform roomRoot, string cabinetName, string leftId, string rightId,
            ChildhoodCabinetDoor leftRole, ChildhoodCabinetDoor rightRole, BindingReport report)
        {
            // Require the explicit imported furniture wrapper, not the room or a name-similar cabinet.
            Transform cabinet = roomRoot.Find(cabinetName);
            if (cabinet == null)
            {
                report.Skipped.Add(cabinetName + "：未找到家具根节点，未配置双门联动。");
                return;
            }
            AnimatedRoomFurniture left = null, right = null;
            int leftCount = 0, rightCount = 0;
            foreach (var part in cabinet.GetComponentsInChildren<AnimatedRoomFurniture>(true))
            {
                string id = FindPartId(part.transform, cabinet);
                if (id == leftId) { left = part; leftCount++; }
                if (id == rightId) { right = part; rightCount++; }
            }
            if (leftCount != 1 || rightCount != 1)
            {
                report.Skipped.Add(cabinetName + "：左右门必须各有一个，实际为 " + leftCount + "/" + rightCount + "，未配置联动。");
                return;
            }
            Undo.RecordObjects(new Object[] { left, right }, UndoName);
            left.doorRole = leftRole; right.doorRole = rightRole;
            left.pairedDoor = right; right.pairedDoor = left;
            left.cabinetRoot = right.cabinetRoot = cabinet;
            Record(left); Record(right);
            report.DoorPairsBound++;
        }

        private static void BindRoomHighlights(GameSession session, Transform roomRoot, Shader shader, BindingReport report)
        {
            Transform room3D = roomRoot;
            while (room3D != null && room3D.name != "_Room3D") room3D = room3D.parent;
            if (room3D == null)
                throw new InvalidOperationException("房间模型必须位于 _Room3D 内，才能限定儿童房高亮范围。");
            foreach (var prop in room3D.GetComponentsInChildren<LabInteractable>(true))
            {
                if (prop.session != session) continue;
                var highlight = GetOrAdd<ChildhoodRoomHighlight>(prop.gameObject);
                Undo.RecordObject(highlight, UndoName);
                highlight.session = session;
                highlight.outlineShader = shader;
                highlight.widthPixels = 1.25f;
                Record(highlight);
                report.OutlinesBound++;
            }
        }

        private static void BindConsole(GameSession session, ChildhoodRoomSubtitle subtitle,
            GameObject root, string displayName, BindingReport report)
        {
            if (root == null)
            {
                report.Skipped.Add(displayName + "：未提供根节点，未绑定。");
                return;
            }
            var lab = root.GetComponent<LabInteractable>();
            if (lab != null && root.GetComponent<ChildhoodGameConsole>() == null)
            {
                report.Skipped.Add(HierarchyPath(root.transform) + "：已有其他 LabInteractable，未覆盖。");
                return;
            }
            foreach (var childLab in root.GetComponentsInChildren<LabInteractable>(true))
                if (childLab != lab)
                {
                    report.Skipped.Add(HierarchyPath(root.transform) + "：内部已有独立交互，请提供准确的游戏机根节点。");
                    return;
                }
            var console = GetOrAdd<ChildhoodGameConsole>(root);
            Undo.RecordObject(console, UndoName);
            console.session = session;
            console.subtitle = subtitle;
            console.displayName = displayName;
            Record(console);
            ConfigureLab(GetOrAdd<LabInteractable>(root), session, InteractionKind.Inspect,
                displayName, ConsoleMessage);
            AddMeshColliders(root.transform, report);
            report.ConsolesBound++;
        }

        private static void ConfigureLab(LabInteractable lab, GameSession session,
            InteractionKind kind, string displayName, string description)
        {
            Undo.RecordObject(lab, UndoName);
            lab.session = session;
            lab.kind = kind;
            lab.displayName = displayName;
            lab.description = description;
            lab.ageMask = 1;
            lab.stageLinks = Array.Empty<WorldLink>();
            lab.itemId = "";
            lab.requiredItemId = "";
            if (lab.visual == null) lab.visual = lab.GetComponentInChildren<Renderer>(true);
            Record(lab);
        }

        private static void AddMeshColliders(Transform root, BindingReport report)
        {
            int meshCount = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.GetComponentInParent<LabInteractable>() != root.GetComponent<LabInteractable>())
                    continue;
                meshCount++;
                if (HasSolidBetween(filter.transform, root, report)) continue;
                Bounds bounds = filter.sharedMesh.bounds;
                Vector3 size = bounds.size;
                if (!Finite(bounds.center) || !Finite(size) || size.sqrMagnitude < 0.00000001f)
                {
                    report.Skipped.Add(HierarchyPath(filter.transform) + "：网格包围盒无效，未创建碰撞体。");
                    continue;
                }
                var collider = Undo.AddComponent<BoxCollider>(filter.gameObject);
                collider.center = bounds.center;
                // Keep thin lids raycastable without expanding to the whole cabinet bounds.
                collider.size = new Vector3(Mathf.Max(size.x, 0.001f), Mathf.Max(size.y, 0.001f), Mathf.Max(size.z, 0.001f));
                Record(collider);
                report.CollidersAdded++;
            }
            if (meshCount == 0 && root.GetComponentsInChildren<Collider>(true).Length == 0)
                report.Skipped.Add(HierarchyPath(root) + "：没有网格或碰撞体，需要手动配置交互碰撞体。");
        }

        private static bool HasSolidBetween(Transform leaf, Transform root, BindingReport report)
        {
            bool found = false;
            for (Transform t = leaf; t != null; t = t.parent)
            {
                foreach (Collider collider in t.GetComponents<Collider>())
                    if (!collider.isTrigger)
                    {
                        found = true;
                        if (!collider.enabled)
                            report.DisabledSolids.Add(HierarchyPath(t) + "（" + collider.GetType().Name + "）");
                    }
                if (t == root) break;
            }
            return found;
        }

        private static void ReportAncestorSolids(Transform motion, Transform root, BindingReport report)
        {
            for (Transform t = motion.parent; t != null; t = t.parent)
            {
                foreach (Collider collider in t.GetComponents<Collider>())
                    if (!collider.isTrigger && collider.enabled)
                        report.AncestorSolids.Add(HierarchyPath(t));
                if (t == root) break;
            }
        }

        private static bool HasOpenBool(RuntimeAnimatorController controller)
        {
            while (controller is AnimatorOverrideController overrides)
                controller = overrides.runtimeAnimatorController;
            if (!(controller is AnimatorController editable)) return false;
            foreach (var parameter in editable.parameters)
                if (parameter.name == OpenParameter && parameter.type == AnimatorControllerParameterType.Bool)
                    return true;
            return false;
        }

        private static string FindPartId(Transform start, Transform root)
        {
            for (Transform t = start; t != null; t = t.parent)
            {
                if (PartNames.ContainsKey(t.name)) return t.name;
                if (t == root) break;
            }
            return null;
        }

        private static GameObject FindExactRoot(Transform root, string name, List<string> diagnostics)
        {
            GameObject found = null;
            int count = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (WithoutBlenderSuffix(t.name) == name) { found = t.gameObject; count++; }
            if (count == 1) return found;
            diagnostics.Add(name + "：找到 " + count + " 个根节点，请显式传入目标。");
            return null;
        }

        private static string WithoutBlenderSuffix(string name)
        {
            int suffix = name.Length - 4;
            if (suffix < 0 || name[suffix] != '.') return name;
            for (int i = suffix + 1; i < name.Length; i++)
                if (name[i] < '0' || name[i] > '9') return name;
            return name.Substring(0, suffix);
        }

        private static T FindUniqueInScene<T>(Scene scene) where T : Component
        {
            T result = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (T candidate in root.GetComponentsInChildren<T>(true))
                {
                    if (result != null)
                        throw new InvalidOperationException(scene.name + " 内有多个 " + typeof(T).Name + "，请先保留一个明确的场景实例。");
                    result = candidate;
                }
            return result;
        }

        private static void RequireSessionOwner(Component component, GameSession session)
        {
            if (component != null && component.gameObject != session.gameObject)
                throw new InvalidOperationException(component.GetType().Name + " 位于 " +
                    HierarchyPath(component.transform) + "。请先迁移到 GameSession 所在物体 " +
                    HierarchyPath(session.transform) + "，再绑定儿童房交互，以免生成重复的场景呈现组件。");
        }

        private static LabHud FindSessionHud(Scene scene, GameSession session)
        {
            LabHud result = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (LabHud candidate in root.GetComponentsInChildren<LabHud>(true))
                {
                    if (candidate.session != session) continue;
                    if (result != null)
                        throw new InvalidOperationException("同一 GameSession 关联了多个 LabHud：" +
                            HierarchyPath(result.transform) + "、" + HierarchyPath(candidate.transform) +
                            "。请保留一个明确的房间 HUD 后重试。");
                    result = candidate;
                }
            if (result == null)
                throw new InvalidOperationException(scene.name + " 内没有关联此 GameSession 的 LabHud。" +
                    "请先在房间 HUD 上配置 session 引用，再绑定中文提示。");
            return result;
        }

        private static void ValidateSceneObject(Component component, string argument)
        {
            if (component == null) throw new ArgumentNullException(argument);
            ValidateSceneObject(component.gameObject, argument);
        }

        private static void ValidateSceneObject(GameObject target, string argument)
        {
            if (target == null) throw new ArgumentNullException(argument);
            Scene scene = target.scene;
            if (EditorUtility.IsPersistent(target) || !scene.IsValid() || !scene.isLoaded ||
                scene.name != SceneName || PrefabStageUtility.GetPrefabStage(target) != null)
                throw new ArgumentException(argument + " 必须是已加载的 Level1TestScene 场景实例，不能是预制体资源。", argument);
        }

        private static void ValidateConsole(GameObject console, Scene scene, string argument)
        {
            if (console == null) return;
            ValidateSceneObject(console, argument);
            RequireSameScene(console, scene, argument);
        }

        private static void RequireSameScene(GameObject target, Scene scene, string argument)
        {
            if (target.scene != scene) throw new ArgumentException(argument + " 与 GameSession 不在同一个场景。", argument);
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            var existing = target.GetComponent<T>();
            return existing != null ? existing : Undo.AddComponent<T>(target);
        }

        private static void ClearStatic(GameObject target)
        {
            if (GameObjectUtility.GetStaticEditorFlags(target) == 0) return;
            Undo.RecordObject(target, UndoName);
            GameObjectUtility.SetStaticEditorFlags(target, 0);
            Record(target);
        }

        private static void Record(Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target))
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static bool Finite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        private static string HierarchyPath(Transform transform)
        {
            string result = transform.name;
            for (Transform t = transform.parent; t != null; t = t.parent) result = t.name + "/" + result;
            return result;
        }

        private sealed class BindingReport
        {
            public int FurnitureBound, ConsolesBound, CollidersAdded, DoorPairsBound, OutlinesBound;
            public readonly HashSet<string> FoundIds = new HashSet<string>();
            public readonly HashSet<string> AncestorSolids = new HashSet<string>();
            public readonly HashSet<string> DisabledSolids = new HashSet<string>();
            public readonly List<string> MissingIds = new List<string>();
            public readonly List<string> UnresolvedNames = new List<string>();
            public readonly List<string> Skipped = new List<string>();

            public override string ToString()
            {
                var text = new StringBuilder("儿童房交互绑定完成（尚未保存场景）。\n");
                text.AppendLine("独立动画部件：" + FurnitureBound + "；游戏机：" + ConsolesBound + "；新增网格碰撞体：" + CollidersAdded + "。");
                text.AppendLine("同步双门柜：" + DoorPairsBound + "；儿童房白色细描边：" + OutlinesBound + "。");
                Append(text, "未找到的标准部件（若仅绑定部分家具，可忽略相应项）", MissingIds);
                Append(text, "待确认的名称", UnresolvedNames);
                Append(text, "跳过或待配置", Skipped);
                Append(text, "保留的祖先实体碰撞体（请检查是否遮挡门/抽屉射线）", AncestorSolids);
                Append(text, "保留的停用实体碰撞体（未新增替代碰撞体，请检查交互射线能否命中）", DisabledSolids);
                return text.ToString();
            }

            private static void Append(StringBuilder text, string title, ICollection<string> items)
            {
                if (items.Count == 0) return;
                text.AppendLine(title + "：");
                foreach (string item in items) text.AppendLine("- " + item);
            }
        }
    }
}
