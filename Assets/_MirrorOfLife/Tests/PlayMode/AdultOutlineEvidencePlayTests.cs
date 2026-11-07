using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Selection/presentation diagnostics in the saved scene, not continuous route coverage.
    // Only player diagnostic poses are assigned. Interactors, GameSession and the real
    // presentation/Cinemachine run normally; no SetSelected/RefreshSelection calls.
    public sealed class AdultOutlineEvidencePlayTests
    {
        GameSession session;
        RoomInteractor roomUser;
        AdultSideInteractionHighlight sideOutline;
        ChildhoodRoomHighlight[] roomOutlines;
        Keyboard keyboard;
        Mouse mouse;
        Key[] keys = new Key[0];
        Vector3? pointerWorld;
        Vector2 pointerScreen = new Vector2(-100, -100);
        int inputFrames;
        string folder;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            roomUser = session.checkpoints.interactor;
            sideOutline = session.GetComponent<AdultSideInteractionHighlight>(); Assert.IsNotNull(sideOutline);
            roomOutlines = Object.FindObjectsByType<ChildhoodRoomHighlight>(FindObjectsSortMode.None)
                .Where(p => p.gameObject.scene == session.gameObject.scene).ToArray();
            // Freeze locomotion only. Automatic target selection and render submission remain live.
            session.room.enabled = session.side.enabled = false;
            Assert.IsTrue(session.enabled && roomUser.enabled && session.sideInteractor.enabled);
            Assert.IsTrue(session.presentation.isActiveAndEnabled);
            Assert.IsNotNull(sideOutline.outlineShader); Assert.IsTrue(sideOutline.outlineShader.isSupported);
            Assert.AreEqual(1.25f, sideOutline.widthPixels, .001f);
            session.CompleteTransition(WorldMode.Room);
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                "Documentation/Verification/AdultCaseLongEdge_20261027/Highlight/Screenshots",
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(folder);
            yield return Frames(3);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (session != null) session.CancelAdultOperations();
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            TestContext.WriteLine("Outline screenshot requests and measured evidence: " + folder);
            yield return null;
        }

        void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            Vector2 point = pointerWorld.HasValue ? (Vector2)session.sideCamera.WorldToScreenPoint(pointerWorld.Value) : pointerScreen;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
        }
        void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent(); mouse.MakeCurrent(); inputFrames++;
        }
        IEnumerator Frames(int count)
        {
            int target = inputFrames + count; float end = Time.realtimeSinceStartup + 30f;
            while (inputFrames < target && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "Dynamic input stopped before the real Update/LateUpdate.");
            yield return null;
        }
        IEnumerator Press(Key key)
        {
            keys = new[] { key }; yield return Frames(2);
            keys = new Key[0]; yield return Frames(2);
        }
        LabInteractable RoomProp(string name)
        {
            return Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(p => p.gameObject.scene == session.gameObject.scene && p.name == name);
        }
        void AimRoom(LabInteractable prop, Vector3 eye)
        {
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            var actor = session.room.GetComponent<CharacterController>();
            float eyeHeight = session.room.view.position.y - session.room.transform.position.y;
            actor.enabled = false; session.room.transform.position = eye - Vector3.up * eyeHeight; actor.enabled = true;
            AdultBookTestFlow.AimRoomView(session, eye,
                Quaternion.LookRotation(prop.GetComponent<Collider>().bounds.center - eye, Vector3.up));
            Physics.SyncTransforms();
        }
        void AssertRoomRay(LabInteractable expected)
        {
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(roomUser.view.transform.position, roomUser.view.transform.forward,
                out hit, session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "The actual room ray must hit the authored prop.");
            Assert.AreSame(expected, hit.collider.GetComponentInParent<LabInteractable>(),
                "A nearer collider must not be bypassed by the diagnostic.");
            var outline = expected.GetComponent<ChildhoodRoomHighlight>(); Assert.IsNotNull(outline);
            Assert.IsTrue(outline.includeAdultRoom && outline.OwnsHighlight && outline.IsSelected);
            Assert.AreEqual(1.25f, outline.widthPixels, .001f);
            Assert.IsNotNull(outline.outlineShader); Assert.IsTrue(outline.outlineShader.isSupported);
            Assert.AreEqual(1, roomOutlines.Count(p => p.IsSelected), "Only the actual first-hit room prop may be selected.");
            Assert.IsTrue(expected.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh != null &&
                f.sharedMesh.isReadable && f.GetComponentInParent<LabInteractable>() == expected &&
                f.GetComponent<Renderer>() != null && f.GetComponent<Renderer>().enabled),
                "Selected state alone is insufficient: a readable visible source mesh is required.");
            Assert.AreEqual(0, sideOutline.VisibleMeshCount);
        }
        void AssertSideCleared()
        {
            Assert.IsNull(sideOutline.SelectedInteraction); Assert.IsNull(sideOutline.HoveredBlock);
            Assert.AreEqual(0, sideOutline.VisibleMeshCount);
        }
        void StandSide(Vector3 feet)
        {
            session.side.Teleport(feet + Vector3.up * .06f); Physics.SyncTransforms();
            for (int i = 0; i < 150 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The diagnostic must stand on the actual authored platform.");
        }

        [UnityTest] public IEnumerator RealRoomRaySelectsMouseAndCaseAndLookingAwayOrPausingClearsThem()
        {
            // Current room coordinates, not the older AuthoredRoomApproach revision.
            var pickup = RoomProp("MousePickup");
            AimRoom(pickup, new Vector3(1.85f, 1.305f, 3.8f)); yield return Frames(3);
            AssertRoomRay(pickup); yield return Capture("01_Mouse_Targeted");
            AdultBookTestFlow.AimRoomView(session, roomUser.view.transform.position,
                Quaternion.LookRotation(Vector3.up, Vector3.forward));
            yield return Frames(3);
            Assert.IsFalse(roomOutlines.Any(p => p.IsSelected), "Looking at the ceiling must clear the prop silhouette.");
            yield return Capture("02_Room_LookedAway");

            var suitcase = RoomProp("SuitcasePickup");
            AimRoom(suitcase, new Vector3(3.25f, 1.305f, 2.3f)); yield return Frames(3);
            AssertRoomRay(suitcase); yield return Capture("03_Case_Targeted");
            yield return Press(Key.Escape); Assert.IsTrue(session.MenuOpen);
            Assert.IsFalse(roomOutlines.Any(p => p.IsSelected)); AssertSideCleared();
            yield return Press(Key.Escape); Assert.IsFalse(session.MenuOpen);
            yield return Frames(2); AssertRoomRay(suitcase);
            session.CompleteTransition(WorldMode.Side); yield return Frames(3);
            Assert.IsFalse(roomOutlines.Any(p => p.IsSelected), "Room silhouettes cannot leak into side view.");
        }

        [UnityTest] public IEnumerator RealSideSelectionShowsBossBesidePlayerAndClearsOnPauseAndTabReturn()
        {
            var boss = Object.FindObjectsByType<AdultBossInteraction>(FindObjectsSortMode.None)
                .Single(p => p.gameObject.scene == session.gameObject.scene);
            Assert.IsFalse(boss.IsComplete);
            Bounds initialBoss = VisibleBounds(boss.transform);
            session.CompleteTransition(WorldMode.Side);
            StandSide(new Vector3(boss.transform.position.x - 1.2f, initialBoss.min.y, boss.transform.position.z));
            yield return WaitForStableStandingPose();
            yield return Capture("04_Boss_BeforeAssert", boss);
            Assert.AreSame(boss, session.sideInteractor.CurrentTarget, "Use the real nearest eligible E target.");
            Assert.AreSame(boss, sideOutline.SelectedInteraction);
            Assert.IsTrue(sideOutline.Active); Assert.Greater(sideOutline.VisibleMeshCount, 0);
            Assert.IsNull(sideOutline.HoveredBlock);
            Assert.IsFalse(roomOutlines.Any(p => p.IsSelected));
            Bounds playerBounds = PlayerBounds(), bossBounds = VisibleBounds(boss.transform);
            Assert.That(bossBounds.size.y / playerBounds.size.y, Is.InRange(.90f, 1.10f),
                "The rendered boss and player should have comparable height; do not compare the retained blocker collider.");
            Assert.Less(Mathf.Abs(bossBounds.min.y - playerBounds.min.y), .12f,
                "Both silhouettes must stand on the same authored floor for a meaningful height comparison.");
            AssertInView(session.sideCamera, playerBounds); AssertInView(session.sideCamera, bossBounds);
            yield return Capture("04_Boss_And_Player", boss);
            yield return Press(Key.Escape); Assert.IsTrue(session.MenuOpen); AssertSideCleared();
            yield return Press(Key.Escape); Assert.IsFalse(session.MenuOpen); yield return Frames(2);
            Assert.AreSame(boss, sideOutline.SelectedInteraction); Assert.Greater(sideOutline.VisibleMeshCount, 0);
            yield return Press(Key.Tab);
            float end = Time.realtimeSinceStartup + 20f;
            while ((session.State.Mode != WorldMode.Room || session.IsTransitioning) && Time.realtimeSinceStartup < end)
            { AssertSideCleared(); yield return null; }
            Assert.AreEqual(WorldMode.Room, session.State.Mode); Assert.IsFalse(session.IsTransitioning);
            yield return Frames(2); AssertSideCleared();
            Assert.IsFalse(boss.IsComplete, "Selecting or hiding an outline must not perform the interaction.");
        }

        [UnityTest] public IEnumerator ActualScreenPointerHighlightsEligibleBlockWithoutStartingDragAndLeavingViewportClearsIt()
        {
            var pickup = RoomProp("MousePickup");
            AimRoom(pickup, new Vector3(1.85f, 1.305f, 3.8f)); yield return Frames(3);
            AssertRoomRay(pickup); yield return Press(Key.E);
            Assert.IsTrue(session.State.CanUse(session.adultMouse.itemId), "Collect the real room mouse via E.");
            session.CompleteTransition(WorldMode.Side); StandSide(new Vector3(224f, 0, 40f));
            var block = session.adultMouse.targets.Single(p => p != null && p.name == "MouseBlock_01");
            pointerWorld = block.solid.bounds.center; yield return Frames(5);
            Vector3 originalPosition = block.transform.position; Quaternion originalRotation = block.transform.rotation;
            Assert.IsTrue(session.adultMouse.CanBeginDrag(block));
            Assert.IsTrue(session.sideCamera.pixelRect.Contains(mouse.position.ReadValue()));
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(session.sideCamera.ScreenPointToRay(mouse.position.ReadValue()), out hit,
                1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(block, hit.collider.GetComponentInParent<AdultDraggableBlock>());
            Assert.AreSame(block, sideOutline.HoveredBlock); Assert.Greater(sideOutline.VisibleMeshCount, 0); var availability = block.GetComponentsInChildren<LineRenderer>(true).Single(r => r.name == "Mouse draggable outline"); Assert.IsFalse(availability.enabled);
            Assert.IsFalse(session.adultMouse.IsDragging, "Hover must not consume an interaction or start dragging.");
            yield return Capture("05_MouseBlock_Hovered");
            pointerWorld = null; pointerScreen = session.sideCamera.pixelRect.min - Vector2.one * 10f;
            yield return Frames(3);
            Assert.IsNull(sideOutline.HoveredBlock, "A pointer outside the output camera cannot retain the block target."); Assert.IsTrue(availability.enabled); Assert.AreEqual((Color32)block.outlineColor, (Color32)availability.startColor);
            Assert.IsFalse(session.adultMouse.IsDragging);
            Assert.Less(Vector3.Distance(originalPosition, block.transform.position), .005f);
            Assert.Less(Quaternion.Angle(originalRotation, block.transform.rotation), .001f);
        }

IEnumerator WaitForStableStandingPose()
{
    var visual = session.side.GetComponent<SideCharacterVisual>();
    Assert.IsNotNull(visual); var animator = visual.animator; Assert.IsNotNull(animator);
    float stableSeconds = 0f, deadline = Time.realtimeSinceStartup + 10f;
    while (stableSeconds < .2f && Time.realtimeSinceStartup < deadline)
    {
        yield return null;
        bool idle = session.side.Grounded && animator.GetBool("Grounded") &&
            Mathf.Abs(session.side.HorizontalSpeed) < .001f &&
            !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).IsName("Idle");
        stableSeconds = idle ? stableSeconds + Time.deltaTime : 0f;
    }
    Assert.GreaterOrEqual(stableSeconds, .2f,
        "Measure a real grounded Idle pose, after the fixed 0.10s animation transition; frame count alone is not elapsed animation time.");
}

// Optional independent diagnostic if BakeMesh and the visible standing picture disagree.
// This source has readable vertices, ordinary four-weight skinning and no blend shapes.
// Skin vertex world position is sum(bone.localToWorldMatrix * bindPose * sourceVertex * weight).
// It therefore avoids both BakeMesh(useScale) ambiguity and the conservative Renderer.bounds.
static Bounds CpuSkinnedWorldBounds(SkinnedMeshRenderer skin)
{
    var source = skin.sharedMesh;
    Assert.IsNotNull(source); Assert.IsTrue(source.isReadable);
    Assert.AreEqual(0, source.blendShapeCount, "This diagnostic intentionally does not approximate blend shapes.");
    var vertices = source.vertices; var weights = source.boneWeights; var poses = source.bindposes; var bones = skin.bones;
    Assert.AreEqual(vertices.Length, weights.Length);
    var matrices = new Matrix4x4[poses.Length];
    for (int i = 0; i < poses.Length; i++)
    { Assert.IsNotNull(bones[i]); matrices[i] = bones[i].localToWorldMatrix * poses[i]; }
    Bounds result = new Bounds();
    for (int i = 0; i < vertices.Length; i++)
    {
        BoneWeight w = weights[i]; Vector3 p = Vector3.zero;
        if (w.weight0 > 0) p += matrices[w.boneIndex0].MultiplyPoint3x4(vertices[i]) * w.weight0;
        if (w.weight1 > 0) p += matrices[w.boneIndex1].MultiplyPoint3x4(vertices[i]) * w.weight1;
        if (w.weight2 > 0) p += matrices[w.boneIndex2].MultiplyPoint3x4(vertices[i]) * w.weight2;
        if (w.weight3 > 0) p += matrices[w.boneIndex3].MultiplyPoint3x4(vertices[i]) * w.weight3;
        if (i == 0) result = new Bounds(p, Vector3.zero); else result.Encapsulate(p);
    }
    return result;
}


        Bounds PlayerBounds()
        {
            var visual = session.side.GetComponent<SideCharacterVisual>();
            Assert.IsNotNull(visual); Assert.IsNotNull(visual.facingRoot);
            return VisibleBounds(visual.facingRoot);
        }
        static Bounds VisibleBounds(Transform root)
        {
            bool found = false; Bounds bounds = new Bounds();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.GetComponent<TextMesh>() != null) continue;
                var skin = renderer as SkinnedMeshRenderer;
                Mesh mesh = null; bool temporary = false;
                if (skin != null && skin.sharedMesh != null) { var sb = CpuSkinnedWorldBounds(skin); if (!found) { bounds = sb; found = true; } else bounds.Encapsulate(sb); continue; }
                else { var filter = renderer.GetComponent<MeshFilter>(); if (filter != null) mesh = filter.sharedMesh; }
                if (mesh == null) continue;
                Assert.IsTrue(mesh.isReadable, "Measured visual mesh must be readable: " + renderer.name);
                foreach (var vertex in mesh.vertices)
                {
                    Vector3 point = renderer.transform.TransformPoint(vertex);
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; } else bounds.Encapsulate(point);
                }
                if (temporary) Object.Destroy(mesh);
            }
            Assert.IsTrue(found, "No active visible geometry for " + root.name); return bounds;
        }
        static void AssertInView(Camera camera, Bounds bounds)
        {
            foreach (var point in new[] { bounds.center, new Vector3(bounds.center.x, bounds.min.y, bounds.center.z),
                new Vector3(bounds.center.x, bounds.max.y, bounds.center.z) })
            {
                Vector3 p = camera.WorldToViewportPoint(point);
                Assert.Greater(p.z, 0); Assert.That(p.x, Is.InRange(0f, 1f)); Assert.That(p.y, Is.InRange(0f, 1f));
            }
        }
        [Serializable] sealed class Evidence
        {
            public string label, mode, sideTarget, hoveredBlock, screenshot;
            public string[] selectedRoomObjects;
            public int requestFrame, visibleMeshCount;
            public bool paused, sideOutlineActive, roomCameraEnabled, sideCameraEnabled, mirrorCameraEnabled, dragging;
            public Vector3 playerPosition, cameraPosition;
            public Quaternion cameraRotation;
            public Bounds playerVisibleBounds, bossVisibleBounds;
            public float bossToPlayerHeightRatio, footDifference;
        }
        IEnumerator Capture(string label, AdultBossInteraction boss = null)
        {
            yield return null;
            var camera = session.State.Mode == WorldMode.Side ? session.sideCamera : session.roomCamera;
            var evidence = new Evidence {
                label = label, mode = session.State.Mode.ToString(), requestFrame = Time.frameCount,
                screenshot = label + ".png", selectedRoomObjects = roomOutlines.Where(p => p.IsSelected).Select(p => p.name).ToArray(),
                sideTarget = sideOutline.SelectedInteraction != null ? sideOutline.SelectedInteraction.name : "",
                hoveredBlock = sideOutline.HoveredBlock != null ? sideOutline.HoveredBlock.name : "",
                visibleMeshCount = sideOutline.VisibleMeshCount, paused = session.MenuOpen, sideOutlineActive = sideOutline.Active,
                roomCameraEnabled = session.roomCamera.isActiveAndEnabled, sideCameraEnabled = session.sideCamera.isActiveAndEnabled,
                mirrorCameraEnabled = session.mirrorCamera != null && session.mirrorCamera.isActiveAndEnabled,
                dragging = session.adultMouse.IsDragging, playerPosition = session.side.transform.position,
                cameraPosition = camera.transform.position, cameraRotation = camera.transform.rotation
            };
            if (boss != null)
            {
                evidence.playerVisibleBounds = PlayerBounds(); evidence.bossVisibleBounds = VisibleBounds(boss.transform);
                evidence.bossToPlayerHeightRatio = evidence.bossVisibleBounds.size.y / evidence.playerVisibleBounds.size.y;
                evidence.footDifference = evidence.bossVisibleBounds.min.y - evidence.playerVisibleBounds.min.y;
            }
            File.WriteAllText(Path.Combine(folder, label + ".json"), JsonUtility.ToJson(evidence, true));
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, evidence.screenshot));
            // Do not use WaitForEndOfFrame: an unfocused Editor can suspend it indefinitely.
            yield return null; yield return null;
            // The root checks saved pixels visually; selection counters alone do not prove the shader drew white.
        }
    }
}
