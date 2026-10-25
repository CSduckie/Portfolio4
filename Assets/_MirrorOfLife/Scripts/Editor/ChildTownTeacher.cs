using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    public static class ChildTownTeacher
    {
        const string SourcePath = "Assets/Synty/PolygonTown/Prefabs/Characters/SM_Chr_ShopKeeper_01.prefab";
        public const string MeshPath = "Assets/_MirrorOfLife/Art/ChildTown/Meshes/Teacher.asset";

        public static GameObject Create(Transform parent, Material material)
        {
            if (!material) throw new ArgumentNullException(nameof(material));
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            if (!source) throw new InvalidOperationException("Teacher source prefab is missing: " + SourcePath);

            GameObject temporary = null;
            Mesh baked = null;
            try
            {
                temporary = Object.Instantiate(source);
                temporary.name = "__ChildTownTeacherBake";
                temporary.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temporary.transform.localScale = Vector3.one;
                foreach (var t in temporary.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                foreach (var animator in temporary.GetComponentsInChildren<Animator>(true))
                    animator.enabled = false;

                var skin = temporary.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .SingleOrDefault(r => r.name == "Character_ShopKeeper_01" && r.enabled && r.gameObject.activeInHierarchy);
                if (!skin || !skin.sharedMesh)
                    throw new InvalidOperationException("The active Character_ShopKeeper_01 skin was not found.");

                var bones = temporary.GetComponentsInChildren<Transform>(true);
                LowerArm(bones, "l");
                LowerArm(bones, "r");
                baked = new Mesh { name = "Teacher" };
                skin.BakeMesh(baked, false);
                TransformMesh(baked, skin.transform.localToWorldMatrix);
                baked.RecalculateBounds();
                var bounds = baked.bounds;
                if (bounds.size.y < .01f) throw new InvalidOperationException("The baked teacher mesh has invalid bounds.");

                // Keep the feet and silhouette inside the existing NPC interaction volume.
                float heightScale = 1.75f / bounds.size.y;
                var scale = new Vector3(
                    Mathf.Min(heightScale, .65f / Mathf.Max(bounds.size.x, .0001f)),
                    heightScale,
                    Mathf.Min(heightScale, .6f / Mathf.Max(bounds.size.z, .0001f)));
                var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                TransformMesh(baked, Matrix4x4.Scale(scale) * Matrix4x4.Translate(-origin));
                baked.RecalculateBounds();
                baked.name = "Teacher";

                EnsureFolder("Assets/_MirrorOfLife/Art/ChildTown/Meshes");
                var persistent = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                if (persistent)
                {
                    EditorUtility.CopySerialized(baked, persistent);
                    EditorUtility.SetDirty(persistent);
                    AssetDatabase.SaveAssetIfDirty(persistent);
                }
                else
                {
                    if (AssetDatabase.LoadMainAssetAtPath(MeshPath))
                        throw new InvalidOperationException("Teacher.asset exists but is not a Mesh.");
                    AssetDatabase.CreateAsset(baked, MeshPath);
                    persistent = baked;
                    baked = null;
                    AssetDatabase.SaveAssetIfDirty(persistent);
                }

                var result = new GameObject("Teacher_Synty_Static");
                result.transform.SetPositionAndRotation(
                    new Vector3(283f, 3f, 39.65f + persistent.bounds.extents.z),
                    Quaternion.Euler(0f, 180f, 0f));
                result.transform.SetParent(parent, true);
                result.AddComponent<MeshFilter>().sharedMesh = persistent;
                var renderer = result.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = Enumerable.Repeat(material, persistent.subMeshCount).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return result;
            }
            finally
            {
                if (temporary) Object.DestroyImmediate(temporary);
                if (baked) Object.DestroyImmediate(baked);
            }
        }

        static void LowerArm(Transform[] bones, string side)
        {
            Transform Bone(string name) => bones.SingleOrDefault(t => t.name == name)
                ?? throw new InvalidOperationException("Teacher bone is missing: " + name);
            var upper = Bone("upperarm_" + side);
            var lower = Bone("lowerarm_" + side);
            var hand = Bone("hand_" + side);
            var toHand = hand.position - upper.position;
            if (toHand.sqrMagnitude < .000001f)
                throw new InvalidOperationException("Teacher arm has zero length: " + side);
            float outward = Mathf.Sign(toHand.x);
            if (outward == 0f) outward = side == "l" ? 1f : -1f;
            // Use actual shoulder-to-hand world direction instead of assuming bone axes.
            var hanging = new Vector3(outward * .10f, -1f, .035f).normalized;
            upper.rotation = Quaternion.FromToRotation(toHand, hanging) * upper.rotation;
            var forearm = hand.position - lower.position;
            var relaxed = new Vector3(outward * .035f, -1f, .09f).normalized;
            if (forearm.sqrMagnitude > .000001f)
                lower.rotation = Quaternion.FromToRotation(forearm, relaxed) * lower.rotation;
        }

        static void TransformMesh(Mesh mesh, Matrix4x4 matrix)
        {
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            mesh.vertices = vertices;
            var normals = mesh.normals;
            if (normals.Length == vertices.Length)
            {
                var normalMatrix = matrix.inverse.transpose;
                for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                mesh.normals = normals;
            }
            else mesh.RecalculateNormals();
            var tangents = mesh.tangents;
            float handedness = matrix.determinant < 0f ? -1f : 1f;
            for (int i = 0; i < tangents.Length; i++)
            {
                var direction = matrix.MultiplyVector(new Vector3(tangents[i].x, tangents[i].y, tangents[i].z)).normalized;
                tangents[i] = new Vector4(direction.x, direction.y, direction.z, tangents[i].w * handedness);
            }
            if (tangents.Length > 0) mesh.tangents = tangents;
            if (handedness < 0f)
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int first = indices[i]; indices[i] = indices[i + 1]; indices[i + 1] = first;
                    }
                    mesh.SetTriangles(indices, sub, false);
                }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
