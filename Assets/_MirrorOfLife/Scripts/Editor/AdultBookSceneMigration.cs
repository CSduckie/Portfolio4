using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    // Targeted migration: this never rebuilds the user's route or its mechanisms.
    public static class AdultBookSceneMigration
    {
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "Level03") throw new InvalidOperationException("Open Level03 first.");
            var session = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<GameSession>(true)).Single();
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            Configure(session, room);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void Configure(GameSession session, Transform room)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_MirrorOfLife/Art/Materials/Level03/M_Level03_BookShadow.mat");
            foreach (var old in room.GetComponentsInChildren<AdultBookProjection>(true).ToArray())
            {
                if (material == null && old.roomBook != null)
                    material = old.roomBook.GetComponent<Renderer>().sharedMaterial;
                if (old.projectedPlatform != null) UnityEngine.Object.DestroyImmediate(old.projectedPlatform.gameObject);
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            var token = room.GetComponentsInChildren<LabInteractable>(true)
                .FirstOrDefault(p => p.name == "BookPickup" && p.kind == InteractionKind.Acquire);
            if (token != null)
            {
                if (material == null) material = token.GetComponentInChildren<Renderer>().sharedMaterial;
                UnityEngine.Object.DestroyImmediate(token.gameObject);
            }
            if (material == null)
                material = AssetDatabase.FindAssets("BookShadow t:Material").Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault();
            MakeBook(session, room, "BookProjector_Climb", "adult_book_climb", "adult_BeforeBookClimb",
                new Vector3(-5.4f, 1.46f, 1.8f), new Vector3(3.78f, .39375f, .7f), material,
                "CLIMB BOOK / 5.88 m SHADOW\nE / TAKE   CLICK / PLACE\nAIM / MOVE XY   Q Z / ROLL");
            MakeBook(session, room, "BookProjector_Islands", "adult_book_islands", "adult_BeforeIslands",
                new Vector3(-3.9f, 1.46f, 1.8f), new Vector3(7.056f, .39375f, .7f), material,
                "ISLAND BOOK / 10.98 m SHADOW\nE / TAKE   CLICK / PLACE\nRIGHT PANEL / LIVE POSITION");
            if (room.Find("BookPlacementDesk") == null)
            {
                var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                desk.name = "BookPlacementDesk"; desk.transform.SetParent(room, false);
                desk.transform.localPosition = new Vector3(-4.65f, .69f, 1.8f);
                desk.transform.localScale = new Vector3(2.9f, 1.38f, 1.1f);
                if (material != null) desk.GetComponent<Renderer>().sharedMaterial = material;
            }
            session.projection.blocks = room.GetComponentsInChildren<CarryableBlock>(true)
                .Where(b => b.GetComponent<BookProjectionSource>() != null)
                .Concat(session.projection.blocks ?? Array.Empty<CarryableBlock>()).Where(b => b != null).Distinct().ToArray();
            session.projection.confirmedPlatformsUseGravity = true;
            foreach (var label in sceneLabels(session))
            {
                if (label.name == "ClimbShadowHint") label.text = "BOOK SHADOW / PLACE FROM THE ROOM\nQ Z / ROLL TO FORM A CLIMB";
                if (label.name == "IslandShadowHint") label.text = "BOOK SHADOW / PLACE FROM THE ROOM\nRIGHT PANEL / PREVIEW THE BRIDGE";
                if (label.name == "SuppliesHint") label.text = "MOUSE / WORK FILES\nBOOKS ON THE LEFT DESK / E TO TAKE";
            }
            EditorUtility.SetDirty(session.projection);
        }

        private static TextMesh[] sceneLabels(GameSession session)
        { return session.gameObject.scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<TextMesh>(true)).ToArray(); }

        private static void MakeBook(GameSession session, Transform room, string name, string id, string puzzle,
            Vector3 position, Vector3 magnification, Material material, string hint)
        {
            if (room.Find(name) != null) return;
            var root = new GameObject(name); root.transform.SetParent(room, false); root.transform.localPosition = position;
            var collider = root.AddComponent<BoxCollider>(); collider.size = new Vector3(.525f, .084f, .385f);
            var prop = root.AddComponent<LabInteractable>(); prop.session = session; prop.kind = InteractionKind.Move;
            prop.ageMask = 4; prop.displayName = name.EndsWith("Climb") ? "Pick up the climbing book" : "Pick up the island book";
            prop.itemId = "book"; prop.homePosition = root.transform.position; prop.stageLinks = Array.Empty<WorldLink>();
            prop.description = "Pick up, aim and rotate the book. The right panel shows its actual mirror projection.";
            var body = root.AddComponent<Rigidbody>(); body.mass = .5f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube); visual.name = "Book";
            visual.transform.SetParent(root.transform, false); visual.transform.localScale = collider.size;
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            if (material != null) visual.GetComponent<Renderer>().sharedMaterial = material;
            prop.visual = visual.GetComponent<Renderer>();
            var carryable = root.AddComponent<CarryableBlock>(); carryable.blockId = id; carryable.puzzleId = puzzle;
            var book = root.AddComponent<BookProjectionSource>(); book.projectionScale = magnification;
            book.worldUnitsPerSourceUnit = 2.962963f; book.previewOrthographicSize = 12.5f; book.storeInMirror = true;
            var instruction = new GameObject(name + "_Instruction"); instruction.transform.SetParent(room, false);
            instruction.transform.localPosition = position + new Vector3(-.65f, 1f, .3f);
            instruction.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var text = instruction.AddComponent<TextMesh>(); text.text = hint; text.fontSize = 80; text.characterSize = .018f;
            text.anchor = TextAnchor.UpperLeft; text.color = new Color(.08f, .13f, .22f);
        }
    }
}
