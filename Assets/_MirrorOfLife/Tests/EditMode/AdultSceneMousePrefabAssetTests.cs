using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    public sealed class AdultSceneMousePrefabAssetTests
    {
        private const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        private const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/PF_MouseDraggableBlock.prefab";
        private static readonly string[] Names = { "MouseBlock_01", "MouseBlock_02", "MouseBlock_03" };
        private static readonly Vector3[] Minimums =
        { new Vector3(224, -1.5f, 38.5f), new Vector3(238.5f, -1.5f, 38.5f), new Vector3(257, -1.5f, 38.5f) };
        private static readonly Vector3[] Maximums =
        { new Vector3(236, 5.5f, 41.5f), new Vector3(248.5f, 6, 41.5f), new Vector3(271, 7, 41.5f) };

        private static Bounds WorldBounds(BoxCollider area)
        {
            // Preview scenes need not participate in the running physics world.
            // Read the saved collider geometry without requiring physics updates.
            var bounds = new Bounds(area.transform.TransformPoint(area.center), Vector3.zero);
            Vector3 half = area.size * .5f;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        bounds.Encapsulate(area.transform.TransformPoint(area.center + Vector3.Scale(half, new Vector3(x, y, z))));
            return bounds;
        }

        [Test] public void SavedLevelContainsThreeConnectedPrefabInstancesWithIndependentAreasAndSerializedTargets()
        {
            Assert.IsFalse(Application.isPlaying, "Prefab asset links belong to the saved editor scene, not a runtime scene clone.");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(asset);
            var assetBlock = asset.GetComponentInChildren<AdultDraggableBlock>(true);
            Assert.IsNotNull(assetBlock); Assert.IsNotNull(assetBlock.movementBounds);
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                Assert.IsTrue(preview.IsValid() && preview.isLoaded);
                var sceneRoots = preview.GetRootGameObjects();
                var session = sceneRoots.SelectMany(root => root.GetComponentsInChildren<GameSession>(true)).Single();
                var controller = session.adultMouse;
                Assert.IsNotNull(controller);
                Assert.AreSame(session, controller.session);
                var blocks = sceneRoots.SelectMany(root => root.GetComponentsInChildren<AdultDraggableBlock>(true))
                    .Where(block => block.gameObject.activeInHierarchy).ToArray();
                Assert.AreEqual(3, blocks.Length, "The saved scene must not retain the replaced originals.");
                Assert.IsNotNull(controller.targets);
                Assert.AreEqual(3, controller.targets.Length, "Verify the saved references before any runtime registration can repair them.");
                var uniqueRoots = new HashSet<GameObject>();
                var uniqueAreas = new HashSet<BoxCollider>();
                for (int i = 0; i < Names.Length; i++)
                {
                    var block = blocks.Single(value => value.name == Names[i]);
                    Assert.AreSame(session, block.session);
                    Assert.AreEqual(1, controller.targets.Count(value => value == block));
                    Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(block.gameObject), block.name);
                    var root = PrefabUtility.GetNearestPrefabInstanceRoot(block.gameObject);
                    Assert.IsNotNull(root); Assert.IsTrue(uniqueRoots.Add(root), "Each block needs its own prefab instance.");
                    Assert.AreEqual(Names[i] + "_Prefab", root.name);
                    Assert.AreEqual(PrefabInstanceStatus.Connected, PrefabUtility.GetPrefabInstanceStatus(root));
                    Assert.AreEqual(PrefabPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(block.gameObject));
                    Assert.AreSame(assetBlock, PrefabUtility.GetCorrespondingObjectFromSource(block),
                        "The saved component must retain its association with the reusable asset component.");
                    Assert.AreSame(asset, PrefabUtility.GetCorrespondingObjectFromSource(root));

                    var area = block.movementBounds;
                    Assert.IsNotNull(area); Assert.IsTrue(uniqueAreas.Add(area));
                    Assert.AreEqual("MovementBounds", area.name);
                    Assert.AreEqual(preview, area.gameObject.scene);
                    Assert.AreSame(block.transform.parent, area.transform.parent);
                    Assert.IsFalse(area.transform.IsChildOf(block.transform));
                    Assert.AreSame(root, PrefabUtility.GetNearestPrefabInstanceRoot(area.gameObject));
                    Assert.AreSame(assetBlock.movementBounds, PrefabUtility.GetCorrespondingObjectFromSource(area),
                        "Every saved instance must reference its own area derived from the asset's area.");
                    Assert.IsTrue(area.isTrigger); Assert.IsTrue(area.enabled);
                    Assert.AreEqual(2, area.gameObject.layer);
                    Bounds region = WorldBounds(area);
                    Assert.Less(Vector3.Distance(Minimums[i], region.min), .001f, block.name + ": saved region minimum");
                    Assert.Less(Vector3.Distance(Maximums[i], region.max), .001f, block.name + ": saved region maximum");
                }
                Assert.AreEqual(3, uniqueRoots.Count);
                Assert.AreEqual(3, uniqueAreas.Count);
            }
            finally
            {
                // Never save, replace the active scene, or leave a preview loaded.
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
