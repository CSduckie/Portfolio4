using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Explicit scene migration only. The caller owns backups, interaction binding and saving.
    public static class ChildhoodRoomModelIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity";
        public const string RoomRootName = "_ChildhoodRoom_Model";
        const string ArtRoot = "Assets/_MirrorOfLife/Art/ChildhoodRoom";
        const string ModelPath = ArtRoot + "/UnityFullRoom/Models/ChildhoodRoom_Static.fbx";
        const string LayoutPath = ArtRoot + "/UnityFullRoom/Room_Layout.json";
        const string MeshFolder = ArtRoot + "/Generated/GameplayMeshes";
        const string UndoLabel = "Integrate childhood room model";
        const float MirrorWidth = 6.72f, MirrorHeight = 3.70f;
        static readonly string[] BlockIds = { "cube_0", "cube_1", "ramp_4", "ramp_5", "ramp_6" };
        static readonly string[] BlockArtNames = {
            "Child_Block_Cube_01", "Child_Block_Cube_02", "Child_Block_Ramp_01",
            "Child_Block_Ramp_02", "Child_Block_Ramp_03"
        };
        static readonly HashSet<string> GrayboxNames = new HashSet<string>(StringComparer.Ordinal) {
            "Floor", "Wall_Left", "Wall_Right", "Wall_Front", "Wall_Back", "AgeAccent",
            "Desk_LinkedObjects", "Desk_State", "PlacementSocket", "DeskLabel", "StateLabel", "AgeTitle",
            "Dressing_Child", "Dressing_Student", "Dressing_Adult", "Dressing_Elder"
        };

        [Serializable] public sealed class Layout
        {
            public int schemaVersion;
            public Group[] groups;
            public ModelObject[] objects;
            public Anchor[] anchors;
            public string optionalRoofExportName;
        }
        [Serializable] public sealed class Group
        {
            public string id, prefab, parentGroupId;
            public bool instantiateAsRoomRoot;
            public Vector3 positionUnity, scaleUnity;
            public Quaternion rotationUnity;
        }
        [Serializable] public sealed class ModelObject
        {
            public string sourceName, exportName, exportPath, type;
            public bool defaultVisible;
            public Vector3 positionUnity, dimensionsUnity;
        }
        [Serializable] public sealed class Anchor
        {
            public string sourceName;
            public Vector3 positionUnity;
            public Quaternion rotationUnity;
        }
        [Serializable] public sealed class MeshReport
        {
            public string id, source, asset;
            public Vector3 position, boundsSize;
            public int vertices, materials;
        }
        [Serializable] public sealed class Report
        {
            public bool success, sceneSaved, gameplayReferencesPreserved, mirrorWorldPreserved;
            public string scene, roomRoot;
            public int furnitureRoots, independentAnimators, staticMeshColliders, disabledGrayboxObjects;
            public Vector3 playerPosition, mirrorPosition, mirrorSize;
            public Vector3 previousMirrorSize;
            public Vector3 playerEyePosition, groundedMirrorExitEye;
            public float playerViewLocalY, playerControllerHeight;
            public bool roofVisible;
            public float projectionWorldScale, previousProjectionWorldScale, roomGeometryScale;
            public bool sideViewScalePreserved;
            public MeshReport[] gameplayMeshes;
        }

        public static string Integrate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
                "Stop Play Mode and wait for compilation before integrating the room.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            Require(scene.IsValid() && scene.isLoaded && SceneManager.GetActiveScene() == scene,
                "Open Level1TestScene as the active scene first. This method does not switch or save scenes.");
            Require(File.Exists(Absolute(LayoutPath)), "Missing room layout: " + LayoutPath);
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Absolute(LayoutPath)));
            Require(layout != null && layout.schemaVersion == 1 && layout.objects != null && layout.groups != null,
                "Unsupported or incomplete Room_Layout.json.");
            var staticAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Require(staticAsset != null, "Import the complete static room FBX first: " + ModelPath);
            var groups = layout.groups.Where(g => g.instantiateAsRoomRoot).ToArray();
            Require(groups.Length == 4 && groups.Select(g => g.id).Distinct().Count() == 4 &&
                new[] { "BedsideTable", "GameStorage", "Wardrobe", "ToyCabinet" }.All(id => groups.Any(g => g.id == id)),
                "Expected exactly four furniture roots; BlockBox and BubbleBox must remain nested in ToyCabinet.");
            var furnitureAssets = groups.ToDictionary(g => g.id, g => {
                string path = ArtRoot + "/" + g.prefab;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(asset != null, "Missing independent furniture prefab: " + path);
                return asset;
            });
            var session = UniqueInScene<GameSession>(scene);
            Require(session.room != null && session.projection != null && session.presentation != null &&
                session.transition != null && session.room.view != null,
                "Level 1 player, projection, presentation and transition bindings are required.");
            var room = UniqueSceneRoot(scene, "_Room3D");
            var mirrorWorld = UniqueSceneRoot(scene, "_MirrorWorld");
            Require(ApproximatelyIdentity(room), "_Room3D must have an identity world transform.");
            string mirrorWorldBefore = SnapshotHierarchy(mirrorWorld);
            var surface = session.projection.mirrorSurface;
            Require(surface != null && surface == session.transition.mirrorSurface &&
                session.presentation.mirrorSurfaceRenderer != null &&
                session.presentation.mirrorSurfaceRenderer.transform == surface,
                "Existing projection, transition and presentation must share the same mirror surface.");
            Require(surface.parent != null && surface.parent.name == "FloorMirror" && surface.parent.parent == room,
                "Expected the legacy mirror surface directly under _Room3D/FloorMirror.");
            var mirrorMesh = surface.GetComponent<MeshFilter>();
            Require(mirrorMesh != null && mirrorMesh.sharedMesh != null &&
                Vector3.Distance(mirrorMesh.sharedMesh.bounds.size, Vector3.one) < .001f &&
                mirrorMesh.sharedMesh.bounds.center.sqrMagnitude < .000001f,
                "The gameplay mirror must retain a centered unit Cube mesh and its original UVs.");
            var blocks = BlockIds.Select(id => {
                var matches = room.GetComponentsInChildren<CarryableBlock>(true).Where(b => b.blockId == id).ToArray();
                Require(matches.Length == 1, "Expected one existing gameplay block with ID " + id);
                Require(matches[0].GetComponent<LabInteractable>() != null, "Missing block interactable: " + id);
                return matches[0];
            }).ToArray();
            Require(session.projection.blocks != null && blocks.All(b => session.projection.blocks.Contains(b)),
                "Existing projection block references do not match the five Level 1 gameplay blocks.");
            Vector3 previousMirrorSize = surface.lossyScale;
            float previousProjectionScale = session.presentation.projectionWorldScale;
            Require(previousMirrorSize.x > 0f && previousMirrorSize.y > 0f && previousProjectionScale > 0f,
                "Existing mirror dimensions and projection scale must be positive.");
            float roomGeometryScale = MirrorWidth / previousMirrorSize.x;
            Require(Mathf.Abs(roomGeometryScale - MirrorHeight / previousMirrorSize.y) < .0002f,
                "The new mirror must retain the old aperture aspect ratio to preserve the 2D view exactly.");
            // Re-importing the expanded room must not repeatedly resize already calibrated blocks.
            if (Mathf.Abs(previousMirrorSize.x - MirrorWidth) < .00001f &&
                Mathf.Abs(previousMirrorSize.y - MirrorHeight) < .00001f) roomGeometryScale = 1f;
            float calibratedProjectionScale = previousProjectionScale / roomGeometryScale;
            float previousBlockGeometryScale = Mathf.Max(.01f, session.projection.blockGeometryScale);
            float calibratedBlockGeometryScale = previousBlockGeometryScale * roomGeometryScale;
            var originalBlockSizes = blocks.Select(b => GeometryBounds(b.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.gameObject.activeInHierarchy &&
                    f.GetComponent<Renderer>() != null && f.GetComponent<Renderer>().enabled)).size).ToArray();
            // Keep the small toys inside their authored box; only their projected silhouettes grow.
            var newBlockSizes = originalBlockSizes.ToArray();
            for (int i = 0; i < newBlockSizes.Length; i++)
                Require(Vector3.Distance(newBlockSizes[i] * calibratedProjectionScale * calibratedBlockGeometryScale,
                    originalBlockSizes[i] * previousProjectionScale * previousBlockGeometryScale) < .0001f,
                    "The room calibration would change the 2D footprint of " + BlockIds[i]);
            var wandMatches = room.GetComponentsInChildren<LabInteractable>(true)
                .Where(p => p.kind == InteractionKind.Acquire && p.itemId == "bubble_wand").ToArray();
            Require(wandMatches.Length == 1, "Expected one existing bubble_wand pickup.");
            var wand = wandMatches[0];
            var controller = UniqueInScene<LevelOneController>(scene);
            foreach (var target in blocks.Select(b => b.transform).Concat(new[] { wand.transform, session.room.transform }))
            {
                Require(target.parent != null && ApproximatelyIdentity(target.parent),
                    target.name + " needs an identity gameplay parent before replacing its world-space geometry.");
                Require(controller.legacyRoomItems == null || !target.IsChildOf(controller.legacyRoomItems.transform),
                    target.name + " is under legacyRoomItems, which LevelOneController disables at Start.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                var art = GetOrCreateContainer(room, RoomRootName);
                var staticRoom = InstantiateOrReuse(staticAsset, art, "StaticRoom");
                SetPose(staticRoom, Vector3.zero, Quaternion.identity, Vector3.one);
                // Keep each imported AssetRoot conversion intact; placement is on the outer prefab wrapper.
                foreach (var group in groups)
                {
                    var instance = InstantiateOrReuse(furnitureAssets[group.id], art, group.id);
                    SetPose(instance, group.positionUnity, group.rotationUnity, group.scaleUnity);
                }
                Require(art.GetComponentsInChildren<Animator>(true).All(a => !a.applyRootMotion),
                    "Independent furniture Animators must not apply root motion.");
                var sources = BlockArtNames.Select(n => FindArt(art, n)).ToArray();
                var wandSource = FindArt(art, "Child_BubbleWand");
                foreach (var source in sources.Concat(new[] { wandSource }))
                    RequireReadableGeometry(source);
                var mirrorSource = FindStaticObject(staticRoom, layout, "Mirror_Surface");
                var mirrorRenderer = mirrorSource.GetComponent<Renderer>();
                Require(mirrorRenderer != null, "Missing imported mirror preview Renderer.");
                var mirrorBounds = TransformedMeshBounds(mirrorSource.GetComponent<MeshFilter>());
                Require(mirrorBounds.size.x < .03f &&
                    Mathf.Abs(mirrorBounds.size.z - MirrorWidth) < .03f &&
                    Mathf.Abs(mirrorBounds.size.y - MirrorHeight) < .03f,
                    "Static FBX axis conversion or mirror dimensions are incorrect; expected east-wall aperture 6.72 x 3.70m.");

                var meshReports = new List<MeshReport>();
                for (int i = 0; i < blocks.Length; i++)
                    meshReports.Add(ReplaceGameplayGeometry(blocks[i].gameObject, sources[i], BlockIds[i], true,
                        newBlockSizes[i], session));
                meshReports.Add(ReplaceGameplayGeometry(wand.gameObject, wandSource, "bubble_wand", false, Vector3.zero, session));
                Record(wand);
                wand.kind = InteractionKind.Acquire;
                wand.itemId = "bubble_wand";
                wand.ageMask = 1;
                Dirty(wand);
                for (int i = 0; i < blocks.Length; i++)
                {
                    Record(blocks[i]);
                    blocks[i].blockId = BlockIds[i];
                    blocks[i].puzzleId = "level1_blocks";
                    Dirty(blocks[i]);
                }
                Record(session.projection);
                session.projection.blocks = blocks;
                session.projection.source = blocks[0].GetComponent<LabInteractable>();
                session.projection.blockGeometryScale = calibratedBlockGeometryScale;
                Dirty(session.projection);

                ConfigureMirror(surface, mirrorBounds.center);
                SetActive(mirrorSource.gameObject, false);
                foreach (var spec in layout.objects.Where(o => !o.defaultVisible || o.sourceName == "Presentation_Ground"))
                    SetActive(FindStaticObject(staticRoom, layout, spec.sourceName).gameObject, false);
                Require(!string.IsNullOrEmpty(layout.optionalRoofExportName), "Missing optional roof metadata.");
                var roof = FindStaticObject(staticRoom, layout, "Room_Roof_Optional");
                var roofSpec = layout.objects.Single(o => o.sourceName == "Room_Roof_Optional");
                Require(roofSpec.exportName == layout.optionalRoofExportName, "Optional roof metadata does not match the roof object.");
                SetActive(roof.gameObject, roofSpec.defaultVisible);

                Record(session.presentation);
                // Mirror and block calibration retain the existing 2D lens and one-cell footprints.
                session.presentation.projectionWorldScale = calibratedProjectionScale;
                // The model already contains the chosen blue and warm ivory palette.
                session.presentation.roomAccents = Array.Empty<Renderer>();
                session.presentation.ageDressing = Array.Empty<GameObject>();
                session.presentation.roomTitle = null;
                Dirty(session.presentation);
                int grayboxCount = DisableGraybox(room, session);
                int colliderCount = AddStaticColliders(art, staticRoom, layout);
                RequireMirrorFloorClearance(surface, mirrorSource.GetComponent<MeshFilter>(), staticRoom);
                var start = (layout.anchors ?? Array.Empty<Anchor>()).SingleOrDefault(a => a.sourceName == "Anchor_PlayerStart");
                Require(start != null, "Missing Anchor_PlayerStart.");
                Vector3 groundedMirrorExitEye = ConfigurePlayer(session, start, surface, staticRoom);

                Require(mirrorWorldBefore == SnapshotHierarchy(mirrorWorld),
                    "The 2D mirror-world hierarchy, transforms, text or serialized components changed unexpectedly.");
                Require(blocks.All(b => b.gameObject.activeInHierarchy) && wand.gameObject.activeInHierarchy &&
                    session.room.gameObject.activeInHierarchy, "A required gameplay object is hidden by a disabled ancestor.");
                Require(surface == session.projection.mirrorSurface && surface == session.transition.mirrorSurface &&
                    session.presentation.mirrorSurfaceRenderer.transform == surface, "Mirror references changed unexpectedly.");
                Require(Mathf.Abs(surface.lossyScale.y * calibratedProjectionScale -
                    previousMirrorSize.y * previousProjectionScale) < .0002f,
                    "The calibrated mirror would change the existing 2D camera's vertical framing.");
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                return JsonUtility.ToJson(new Report {
                    success = true, sceneSaved = false, scene = scene.path,
                    roomRoot = "_Room3D/" + RoomRootName, furnitureRoots = groups.Length,
                    independentAnimators = art.GetComponentsInChildren<Animator>(true).Length,
                    staticMeshColliders = colliderCount, disabledGrayboxObjects = grayboxCount,
                    gameplayReferencesPreserved = true, mirrorWorldPreserved = true,
                    playerPosition = session.room.transform.position, mirrorPosition = surface.position,
                    mirrorSize = surface.lossyScale, projectionWorldScale = session.presentation.projectionWorldScale,
                    previousMirrorSize = previousMirrorSize, previousProjectionWorldScale = previousProjectionScale,
                    roomGeometryScale = roomGeometryScale, sideViewScalePreserved = true,
                    playerEyePosition = session.room.view.position, groundedMirrorExitEye = groundedMirrorExitEye,
                    playerViewLocalY = session.room.view.localPosition.y,
                    playerControllerHeight = session.room.GetComponent<CharacterController>().height,
                    roofVisible = roof.gameObject.activeInHierarchy,
                    gameplayMeshes = meshReports.ToArray()
                }, true);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        static MeshReport ReplaceGameplayGeometry(GameObject target, Transform source, string id,
            bool isBlock, Vector3 desiredSize, GameSession session)
        {
            var filters = source.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            var worldBounds = GeometryBounds(filters);
            if (isBlock)
                Require(Vector3.Distance(worldBounds.size, Vector3.one * .2f) < .008f,
                    source.name + " must measure 0.2m on every axis; got " + worldBounds.size);
            float bakeScale = isBlock ? desiredSize.x / worldBounds.size.x : 1f;
            Require(bakeScale > 0f && (!isBlock || Vector3.Distance(worldBounds.size * bakeScale, desiredSize) < .001f),
                "Imported block geometry does not match the original logical block proportions: " + id);
            Vector3 placement = worldBounds.center;
            if (isBlock) placement.y += .5f * (desiredSize.y - worldBounds.size.y);
            var combines = new List<CombineInstance>();
            var materials = new List<Material>();
            var worldToBaked = Matrix4x4.Scale(Vector3.one * bakeScale) * Matrix4x4.Translate(-worldBounds.center);
            foreach (var filter in filters)
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                Require(renderer != null, "Missing MeshRenderer on " + filter.name);
                var sourceMaterials = renderer.sharedMaterials;
                Require(sourceMaterials.Length >= filter.sharedMesh.subMeshCount,
                    "Missing material slots on " + filter.name);
                for (int submesh = 0; submesh < filter.sharedMesh.subMeshCount; submesh++)
                {
                    combines.Add(new CombineInstance {
                        mesh = filter.sharedMesh, subMeshIndex = submesh,
                        transform = worldToBaked * filter.transform.localToWorldMatrix
                    });
                    materials.Add(sourceMaterials[submesh]);
                }
            }
            var baked = new Mesh { name = "Childhood_" + id, indexFormat = IndexFormat.UInt32 };
            baked.CombineMeshes(combines.ToArray(), false, true, false);
            baked.RecalculateBounds();
            string assetPath = MeshFolder + "/Childhood_" + id + ".asset";
            EnsureAssetFolder(MeshFolder);
            var meshAsset = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (meshAsset == null)
            {
                AssetDatabase.CreateAsset(baked, assetPath);
                meshAsset = baked;
            }
            else
            {
                Record(meshAsset);
                EditorUtility.CopySerialized(baked, meshAsset);
                Object.DestroyImmediate(baked);
                EditorUtility.SetDirty(meshAsset);
            }
            SetPose(target.transform, placement, Quaternion.identity, Vector3.one);
            SetActive(target, true);
            var meshFilter = target.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = Undo.AddComponent<MeshFilter>(target);
            var meshRenderer = target.GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = Undo.AddComponent<MeshRenderer>(target);
            Record(meshFilter); meshFilter.sharedMesh = meshAsset; Dirty(meshFilter);
            Record(meshRenderer); meshRenderer.sharedMaterials = materials.ToArray(); meshRenderer.enabled = true; Dirty(meshRenderer);
            foreach (var renderer in target.GetComponentsInChildren<Renderer>(true).Where(r => r != meshRenderer))
            {
                Record(renderer); renderer.enabled = false; Dirty(renderer);
                // Acquire.Refresh enables descendant Renderers, including inactive ones. Keep superseded art inactive.
                if (renderer.gameObject != target) SetActive(renderer.gameObject, false);
            }
            foreach (var collider in target.GetComponentsInChildren<Collider>(true))
            { Record(collider); collider.enabled = false; Dirty(collider); }
            if (isBlock)
            {
                var collider = target.GetComponent<MeshCollider>();
                if (collider == null) collider = Undo.AddComponent<MeshCollider>(target);
                Record(collider);
                collider.sharedMesh = null;
                collider.convex = true;
                collider.isTrigger = false;
                collider.sharedMesh = meshAsset;
                collider.enabled = true;
                Dirty(collider);
                var body = target.GetComponent<Rigidbody>();
                Require(body != null, "Carryable block has no Rigidbody: " + id);
                Record(body); body.isKinematic = false; body.useGravity = true; Dirty(body);
            }
            else
            {
                var collider = target.GetComponent<BoxCollider>();
                if (collider == null) collider = Undo.AddComponent<BoxCollider>(target);
                Record(collider);
                collider.center = meshAsset.bounds.center;
                var size = meshAsset.bounds.size;
                collider.size = new Vector3(Mathf.Max(.045f, size.x), Mathf.Max(.045f, size.y), Mathf.Max(.045f, size.z));
                collider.isTrigger = false;
                collider.enabled = true;
                Dirty(collider);
            }
            var prop = target.GetComponent<LabInteractable>();
            Record(prop);
            prop.session = session;
            prop.homePosition = target.transform.position;
            prop.visual = meshRenderer;
            prop.stageLinks = Array.Empty<WorldLink>();
            if (isBlock) prop.kind = InteractionKind.Move;
            Dirty(prop);
            SetActive(source.gameObject, false);
            return new MeshReport { id = id, source = source.name, asset = assetPath, position = target.transform.position,
                boundsSize = meshAsset.bounds.size, vertices = meshAsset.vertexCount, materials = materials.Count };
        }

        static void ConfigureMirror(Transform surface, Vector3 center)
        {
            var parent = surface.parent;
            SetPose(parent, Vector3.zero, Quaternion.identity, Vector3.one);
            SetActive(parent.gameObject, true);
            foreach (Transform child in parent)
                if (child != surface) SetActive(child.gameObject, false);
            SetPose(surface, center, Quaternion.Euler(0f, 90f, 0f), new Vector3(MirrorWidth, MirrorHeight, .02f));
            SetActive(surface.gameObject, true);
            var renderer = surface.GetComponent<Renderer>();
            Record(renderer); renderer.enabled = true; Dirty(renderer);
            var collider = surface.GetComponent<BoxCollider>();
            Require(collider != null, "The original mirror BoxCollider is missing.");
            Record(collider); collider.size = Vector3.one; collider.center = Vector3.zero;
            collider.isTrigger = false; collider.enabled = true; Dirty(collider);
            var prop = surface.GetComponent<LabInteractable>();
            Require(prop != null && prop.kind == InteractionKind.Mirror, "The original mirror interactable is missing.");
            Record(prop); prop.homePosition = surface.position; Dirty(prop);
        }

        static Vector3 ConfigurePlayer(GameSession session, Anchor start, Transform mirror, Transform staticRoom)
        {
            var motor = session.room;
            var capsule = motor.GetComponent<CharacterController>();
            var view = motor.view;
            var rig = session.presentation.cameraRig;
            Require(capsule != null && capsule.enabled && capsule.detectCollisions,
                "The room player needs an enabled, colliding CharacterController.");
            Require(view.parent == motor.transform && view.localPosition.x * view.localPosition.x +
                view.localPosition.z * view.localPosition.z < .000001f,
                "Expected a centered ViewTarget directly under the room player.");
            Require(rig != null && rig.IsConfigured && rig.roomViewTarget == view &&
                session.roomCamera != null && session.tuning != null,
                "The existing room camera rig must share RoomMotor's ViewTarget.");
            Quaternion yaw = Quaternion.Euler(0f, start.rotationUnity.eulerAngles.y, 0f);
            Require(Quaternion.Angle(start.rotationUnity, yaw) < .01f, "Player start must be level.");
            float localEyeY = view.localPosition.y;
            Require(localEyeY > capsule.radius && localEyeY < capsule.height,
                "Preserve a suitable existing standing eye height inside the player controller.");
            Record(capsule);
            capsule.enabled = false;
            try
            {
                Record(session.transition);
                session.transition.groundAlignedView = true;
                Dirty(session.transition);
                SetPose(motor.transform, start.positionUnity + Vector3.up * .05f, yaw, Vector3.one);
                SetPose(view, new Vector3(0f, localEyeY, 0f),
                    Quaternion.identity, Vector3.one);
                Physics.SyncTransforms();
                Vector3 desiredEye = view.position;
                float spawnFloorY = RequireRoomFloor(desiredEye, staticRoom);
                // Use the runtime exit solver: skin penetration makes floor height alone insufficient.
                Vector3 settledEye = motor.GroundedEyePosition(desiredEye, yaw);
                Vector3 settledBody = settledEye - (view.position - motor.transform.position);
                Require(Mathf.Abs(settledBody.y - spawnFloorY) <= capsule.skinWidth + .025f,
                    "The player ground probe did not settle at the room floor.");
                SetPose(motor.transform, settledBody, yaw, Vector3.one);
                SetPose(view, new Vector3(0f, localEyeY, 0f), Quaternion.identity, Vector3.one);
                Physics.SyncTransforms();
                Vector3 groundedSpawnEye = motor.GroundedEyePosition(desiredEye, yaw);
                Require(Vector3.Distance(groundedSpawnEye, view.position) < .005f,
                    "The player ground probe did not preserve the standing eye height at spawn.");

                // Match MirrorTransition.AlignedPosition without invoking a transition or changing its settings.
                float tangent = Mathf.Tan(session.roomCamera.fieldOfView * Mathf.Deg2Rad * .5f);
                Require(tangent > 0f && session.roomCamera.aspect > 0f, "Invalid room camera lens.");
                float verticalReach = mirror.lossyScale.y * .5f + Mathf.Abs(mirror.position.y - groundedSpawnEye.y);
                float fitDistance = Mathf.Max(verticalReach / (tangent * .78f),
                    mirror.lossyScale.x / (2f * tangent * session.roomCamera.aspect * .78f));
                Vector3 exitEye = mirror.position - mirror.forward * Mathf.Max(session.tuning.mirrorStandOff, fitDistance);
                exitEye.y = groundedSpawnEye.y;
                float exitFloorY = RequireRoomFloor(exitEye, staticRoom);
                Require(Mathf.Abs(exitFloorY - spawnFloorY) < .005f,
                    "Spawn and mirror return need the same floor elevation for a level eye-height handoff.");
                Vector3 groundedExitEye = motor.GroundedEyePosition(exitEye,
                    Quaternion.LookRotation(mirror.forward, Vector3.up));
                Require(Vector3.Distance(groundedExitEye, exitEye) < .005f,
                    "The mirror return position is obstructed or its grounded eye height differs from the player standing eye.");

                // Only refresh the 3D output. Bind/brain-wide updates can also affect the existing 2D rig.
                Record(rig.roomVirtualCamera.transform);
                Record(session.roomCamera.transform);
                rig.roomVirtualCamera.ForceCameraPosition(view.position, view.rotation);
                rig.roomVirtualCamera.CancelDamping(true);
                session.roomCamera.transform.SetPositionAndRotation(view.position, view.rotation);
                Dirty(rig.roomVirtualCamera.transform);
                Dirty(session.roomCamera.transform);
                return groundedExitEye;
            }
            finally
            {
                capsule.enabled = true;
                Dirty(capsule);
                Physics.SyncTransforms();
            }
        }

        static void RequireMirrorFloorClearance(Transform surface, MeshFilter importedSurface, Transform staticRoom)
        {
            const float expectedClearance = .15f, tolerance = .005f;
            Physics.SyncTransforms();
            // Probe just inside the room, outside the live mirror's solid collider. The first
            // support must be a Floor_ structural surface, never a mirror foot or an interactable.
            float inset = Mathf.Max(.1f, Mathf.Abs(surface.lossyScale.z) * .5f + .05f);
            float floorY = RequireRoomFloor(surface.position - surface.forward * inset, staticRoom);
            float importedClearance = TransformedMeshBounds(importedSurface).min.y - floorY;
            float gameplayClearance = TransformedMeshBounds(surface.GetComponent<MeshFilter>()).min.y - floorY;
            Require(Mathf.Abs(importedClearance - expectedClearance) <= tolerance &&
                Mathf.Abs(gameplayClearance - expectedClearance) <= tolerance,
                $"Mirror import rejected: the aperture bottom must be {expectedClearance:F3} m above the local finished Floor_ surface " +
                $"(tolerance {tolerance:F3} m). Imported clearance={importedClearance:F3} m, gameplay clearance={gameplayClearance:F3} m, floor Y={floorY:F3}. " +
                "Correct the room model's mirror mounting height before integrating.");
        }

        static float RequireRoomFloor(Vector3 eye, Transform staticRoom)
        {
            Require(Physics.Raycast(eye, Vector3.down, out var hit, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.transform.IsChildOf(staticRoom) && Canonical(hit.transform.name).StartsWith("Floor_", StringComparison.Ordinal) &&
                Vector3.Dot(hit.normal, Vector3.up) > .95f,
                "No unobstructed Floor_ structural surface below the room probe at " + eye);
            return hit.point.y;
        }

        static int DisableGraybox(Transform room, GameSession session)
        {
            int count = 0;
            foreach (Transform child in room)
                if (GrayboxNames.Contains(child.name) || child.name.StartsWith("FloorGuide_", StringComparison.Ordinal))
                { SetActive(child.gameObject, false); count++; }
            var items = room.Find("Level01Items");
            Require(items != null && items.gameObject.activeInHierarchy, "Level01Items must remain active.");
            var stand = items.Find("BubbleWandStand");
            if (stand != null) { SetActive(stand.gameObject, false); count++; }
            // Keep the live projection preview entirely untouched: it may belong to the 2D world.
            return count;
        }

        static int AddStaticColliders(Transform art, Transform staticRoom, Layout layout)
        {
            var staticNames = new Dictionary<Transform, string>();
            foreach (var spec in layout.objects.Where(o => o.type == "MESH"))
                staticNames[FindStaticObject(staticRoom, layout, spec.sourceName)] = spec.sourceName;
            int count = 0;
            foreach (var filter in art.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.gameObject.activeInHierarchy ||
                    (!filter.transform.IsChildOf(staticRoom) && filter.GetComponentInParent<Animator>() != null)) continue;
                string name = staticNames.TryGetValue(filter.transform, out var sourceName) ? sourceName : Canonical(filter.name);
                bool structural = name.StartsWith("Wall_", StringComparison.Ordinal) ||
                    name.StartsWith("Floor_", StringComparison.Ordinal) || name == "Room_Roof_Optional" ||
                    name == "Door_Leaf" || name == "Door_Threshold" ||
                    name == "Window_Glass_Closed" || name == "Window_InnerSill" ||
                    name == "Bed_Main" || name == "Chair_Desk" || name == "Child_Bookshelf_Case" ||
                    name.StartsWith("WritingDesk_", StringComparison.Ordinal) ||
                    name == "Child_BedsideTable_Body" || name == "Child_GameCabinet_Body" ||
                    name == "Child_GameCabinet_MidShelf" || name == "Child_Wardrobe_Case" ||
                    name == "Child_Wardrobe_OakTop" || name == "Child_Wardrobe_UpperShelf" ||
                    name == "Child_Cabinet_Body" || name == "Child_Cabinet_OakTop" ||
                    name.StartsWith("Child_Cabinet_UpperShelf_", StringComparison.Ordinal) ||
                    (name.StartsWith("Child_Box_", StringComparison.Ordinal) &&
                     (name.Contains("_Body") || name.Contains("_Cardboard") || name.Contains("_Base") ||
                      name.Contains("_Side") || name.Contains("_Front") || name.Contains("_Back") || name.EndsWith("_Lid", StringComparison.Ordinal)) &&
                     !name.Contains("Tape") && !name.Contains("Label"));
                if (!structural) continue;
                var collider = filter.GetComponent<MeshCollider>();
                if (collider == null) collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                Record(collider);
                collider.convex = false;
                collider.isTrigger = false;
                collider.sharedMesh = filter.sharedMesh;
                collider.enabled = true;
                Dirty(collider);
                count++;
            }
            Require(count >= 15, "Too few structural colliders; inspect imported model names and axis conversion.");
            return count;
        }

        static Transform GetOrCreateContainer(Transform parent, string name)
        {
            var container = parent.Find(name);
            if (container == null)
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, UndoLabel);
                container = go.transform;
                Undo.SetTransformParent(container, parent, UndoLabel);
            }
            SetPose(container, Vector3.zero, Quaternion.identity, Vector3.one);
            SetActive(container.gameObject, true);
            return container;
        }
        static Transform InstantiateOrReuse(GameObject asset, Transform parent, string name)
        {
            var matches = parent.Cast<Transform>().Where(t => t.name == name).ToArray();
            Require(matches.Length <= 1, "Duplicate integration root: " + name);
            if (matches.Length == 1)
            {
                Require(PrefabUtility.GetCorrespondingObjectFromSource(matches[0].gameObject) == asset,
                    "Existing " + name + " is not an instance of the expected room asset.");
                SetActive(matches[0].gameObject, true);
                return matches[0];
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            Require(instance != null, "Could not instantiate " + name);
            Undo.RegisterCreatedObjectUndo(instance, UndoLabel);
            instance.name = name;
            Dirty(instance);
            return instance.transform;
        }
        static Transform FindStaticObject(Transform model, Layout layout, string sourceName)
        {
            var specs = layout.objects.Where(o => o.sourceName == sourceName).ToArray();
            Require(specs.Length == 1, "Missing or duplicate metadata for " + sourceName);
            var spec = specs[0];
            var exact = model.Find(spec.exportPath);
            if (exact != null) return exact;
            var matches = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == spec.exportName).ToArray();
            Require(matches.Length == 1, "Cannot uniquely resolve " + spec.exportPath);
            return matches[0];
        }
        static Transform FindArt(Transform root, string name)
        {
            var matches = root.GetComponentsInChildren<Transform>(true).Where(t => Canonical(t.name) == name).ToArray();
            Require(matches.Length == 1, "Expected one imported art object " + name + "; found " + matches.Length);
            return matches[0];
        }
        static string Canonical(string name)
        {
            while (name.Length > 4 && name[name.Length - 4] == '.' && name.Substring(name.Length - 3).All(char.IsDigit))
                name = name.Substring(0, name.Length - 4);
            return name;
        }
        static void RequireReadableGeometry(Transform source)
        {
            var filters = source.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            Require(filters.Length > 0, "No mesh geometry found under " + source.name);
            foreach (var filter in filters)
                Require(filter.sharedMesh.isReadable, "Enable Read/Write on the source FBX before baking gameplay meshes: " + filter.name);
        }
        static Bounds GeometryBounds(IEnumerable<MeshFilter> filters)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var filter in filters)
                foreach (var point in filter.sharedMesh.vertices)
                {
                    var world = filter.transform.TransformPoint(point);
                    if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                    else bounds.Encapsulate(world);
                }
            Require(!first, "Cannot bake empty mesh geometry.");
            return bounds;
        }
        static Bounds TransformedMeshBounds(MeshFilter filter)
        {
            Require(filter != null && filter.sharedMesh != null, "Mirror preview has no mesh bounds.");
            var local = filter.sharedMesh.bounds;
            var bounds = new Bounds(filter.transform.TransformPoint(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                bounds.Encapsulate(filter.transform.TransformPoint(corner));
            }
            return bounds;
        }
        static T UniqueInScene<T>(Scene scene) where T : Component
        {
            var found = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
            Require(found.Length == 1, "Expected exactly one " + typeof(T).Name + " in Level1TestScene.");
            return found[0];
        }
        static Transform UniqueSceneRoot(Scene scene, string name)
        {
            var roots = scene.GetRootGameObjects().Where(r => r.name == name).ToArray();
            Require(roots.Length == 1, "Expected one scene root " + name);
            return roots[0].transform;
        }
        static bool ApproximatelyIdentity(Transform t)
        {
            return t.position.sqrMagnitude < .000001f && Quaternion.Angle(t.rotation, Quaternion.identity) < .001f &&
                Vector3.Distance(t.lossyScale, Vector3.one) < .0001f;
        }
        static string SnapshotHierarchy(Transform root)
        {
            return string.Join("\n", root.GetComponentsInChildren<Transform>(true).SelectMany(t =>
                    new Object[] { t.gameObject }.Concat(t.GetComponents<Component>().Where(c => c != null).Cast<Object>()))
                .OrderBy(o => o.GetInstanceID()).Select(o => o.GetInstanceID() + ":" + EditorJsonUtility.ToJson(o)));
        }
        static void SetPose(Transform t, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            Require(localScale.x > 0f && localScale.y > 0f && localScale.z > 0f, "Invalid scale for " + t.name);
            Record(t);
            t.SetLocalPositionAndRotation(localPosition, localRotation.normalized);
            t.localScale = localScale;
            Dirty(t);
        }
        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf == active) return;
            Record(go); go.SetActive(active); Dirty(go);
        }
        static void Record(Object obj) { if (obj != null) Undo.RecordObject(obj, UndoLabel); }
        static void Dirty(Object obj)
        {
            if (obj == null) return;
            EditorUtility.SetDirty(obj);
            if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        }
        static void EnsureAssetFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
        static string Absolute(string path) { return Path.Combine(Directory.GetParent(Application.dataPath).FullName, path); }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
