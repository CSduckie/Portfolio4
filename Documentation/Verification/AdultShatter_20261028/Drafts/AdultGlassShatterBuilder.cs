// DRAFT ONLY. Install/run through the Unity MCP owner after the runtime fields exist.
// Uses original mesh surfaces. No substitute shard mesh or artificial cap surfaces.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    public static class AdultGlassShatterBuilder
    {
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string MeshFolder = "Assets/_MirrorOfLife/Art/Effects/GlassShatter/Meshes";
        const string PrefabFolder = "Assets/_MirrorOfLife/Prefabs/Effects/GlassShatter";
        const double RelativeAreaTolerance = .002;
        const double TinyTriangleArea = 1e-12;
        const int GlassRegions = 12;
        const int FrameRegions = 14;

        sealed class Vertex
        {
            public Vector3 p, n;
            public Vector2 uv;
            public Color color;
            public static Vertex Lerp(Vertex a, Vertex b, float t)
            {
                return new Vertex { p = Vector3.LerpUnclamped(a.p, b.p, t),
                    n = Vector3.LerpUnclamped(a.n, b.n, t),
                    uv = Vector2.LerpUnclamped(a.uv, b.uv, t),
                    color = Color.LerpUnclamped(a.color, b.color, t) };
            }
        }
        sealed class Triangle { public Vertex a, b, c; }
        sealed class Projection
        {
            public int a, b;
            public Vector2 min, extent;
            public string Name { get { return "XYZ"[a].ToString() + "XYZ"[b]; } }
            public Vector2 At(Vector3 p)
            { return new Vector2((Axis(p, a) - min.x) / extent.x, (Axis(p, b) - min.y) / extent.y); }
        }
        sealed class Shard
        {
            public string name, path;
            public Mesh mesh;
            public Material material;
            public Vector3 center;
            public int layer, sortingLayer, sortingOrder;
            public double area;
        }
        sealed class SurfaceAudit
        {
            public string name, projection;
            public int regions, pieces;
            public double sourceArea, resultArea;
        }
        sealed class Plan
        {
            public AdultBreakableGlass target;
            public Transform origin;
            public string stem, prefabPath;
            public GameObject prefab;
            public readonly List<Shard> shards = new List<Shard>();
            public readonly List<SurfaceAudit> audit = new List<SurfaceAudit>();
            public readonly Dictionary<Object, string> sourceSnapshot = new Dictionary<Object, string>();
            public VisualShatterBurst previousPrefab;
            public Transform previousOrigin;
        }

        public static string BuildActiveScene()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating, "Use settled Edit Mode.");
            Scene scene = SceneManager.GetActiveScene();
            Need(scene.path == ScenePath && SceneManager.sceneCount == 1, "Open formal Level03 alone.");
            var targets = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AdultBreakableGlass>(true))
                .OrderBy(g => g.puzzleId, StringComparer.Ordinal).ToArray();
            Need(targets.Length > 0, "No AdultBreakableGlass exists in active Level03.");
            var plans = new List<Plan>();
            var created = new List<string>();
            Scene preview = default(Scene);
            bool hasPreview = false, fieldsAssigned = false;
            int reused = 0;
            try
            {
                // All cutting and area checks happen in memory before an asset or scene field changes.
                foreach (var target in targets)
                {
                    Plan p = Prepare(target, plans);
                    Need(plans.Count(q => q.prefabPath == p.prefabPath) == 1,
                        "Duplicate target name would share a shatter prefab: " + p.stem);
                }
                foreach (Plan p in plans)
                {
                    p.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.prefabPath);
                    if (p.prefab) { ValidatePrefab(p); reused++; }
                    else Need(!AssetExists(p.prefabPath), "Existing non-prefab asset at " + p.prefabPath);
                    foreach (Shard s in p.shards)
                    {
                        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(s.path);
                        if (existing) ValidateMesh(existing, s.mesh, s.path);
                        else Need(!AssetExists(s.path), "Existing non-mesh asset at " + s.path);
                    }
                }
                Folder(MeshFolder); Folder(PrefabFolder);
                preview = EditorSceneManager.NewPreviewScene(); hasPreview = true;
                foreach (Plan p in plans)
                {
                    if (p.prefab) continue; // Validated identical output is reused, never overwritten.
                    foreach (Shard s in p.shards)
                    {
                        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(s.path);
                        if (existing) { Object.DestroyImmediate(s.mesh); s.mesh = existing; }
                        else { AssetDatabase.CreateAsset(s.mesh, s.path); created.Add(s.path); AssetDatabase.SaveAssetIfDirty(s.mesh); }
                    }
                    GameObject staged = new GameObject("PF_" + p.stem + "_Shatter");
                    SceneManager.MoveGameObjectToScene(staged, preview);
                    try
                    {
                        staged.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        staged.transform.localScale = Vector3.one;
                        staged.AddComponent<VisualShatterBurst>();
                        foreach (Shard s in p.shards)
                        {
                            var go = new GameObject(s.name); go.layer = s.layer;
                            go.transform.SetParent(staged.transform, false);
                            go.transform.localPosition = s.center;
                            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
                            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = s.material;
                            r.sortingLayerID = s.sortingLayer; r.sortingOrder = s.sortingOrder;
                            Configure(r);
                        }
                        Need(!AssetExists(p.prefabPath), "Refusing to overwrite a newly appeared prefab: " + p.prefabPath);
                        p.prefab = PrefabUtility.SaveAsPrefabAsset(staged, p.prefabPath);
                        Need(p.prefab, "Could not save " + p.prefabPath); created.Add(p.prefabPath);
                        ValidatePrefab(p);
                    }
                    finally { Object.DestroyImmediate(staged); }
                }
                // Only the two explicitly requested component fields are assigned.
                // Source MeshFilters, transforms, renderers, collider references and puzzle IDs stay intact.
                foreach (Plan p in plans) ValidateSourceUnchanged(p);
                fieldsAssigned = true;
                foreach (Plan p in plans)
                {
                    Undo.RecordObject(p.target, "Assign actual-mesh glass shatter");
                    p.target.shatterPrefab = p.prefab.GetComponent<VisualShatterBurst>();
                    p.target.shatterOrigin = p.origin;
                    EditorUtility.SetDirty(p.target);
                    if (PrefabUtility.IsPartOfPrefabInstance(p.target)) PrefabUtility.RecordPrefabInstancePropertyModifications(p.target);
                }
                foreach (Plan p in plans) ValidateSourceUnchanged(p);
                EditorSceneManager.MarkSceneDirty(scene);
                var log = new StringBuilder();
                log.AppendLine("Actual-mesh shatter prepared for " + plans.Count + " glass obstacles; " +
                    plans.Sum(p => p.shards.Count) + " pieces; reused " + reused + " identical prefabs.");
                foreach (Plan p in plans)
                {
                    log.AppendLine(p.stem + " -> " + p.shards.Count + " pieces; origin=" + PathOf(p.origin));
                    foreach (SurfaceAudit a in p.audit)
                        log.AppendLine("  " + a.name + " plane=" + a.projection + " pieces=" + a.pieces + "/" + a.regions +
                            " area=" + a.sourceArea.ToString("G9", System.Globalization.CultureInfo.InvariantCulture) + " -> " +
                            a.resultArea.ToString("G9", System.Globalization.CultureInfo.InvariantCulture) +
                            " relativeError=" + RelativeError(a.sourceArea, a.resultArea).ToString("G6", System.Globalization.CultureInfo.InvariantCulture));
                }
                log.AppendLine("No source geometry, route or collision was changed. Scene UNSAVED. No shadows/probes/colliders on fragments.");
                log.AppendLine("Runtime contract: instantiate shatterPrefab at shatterOrigin.position with Quaternion.identity and scale 1; geometry already contains the source world rotation/scale.");
                return log.ToString();
            }
            catch
            {
                if (fieldsAssigned) foreach (Plan p in plans) if (p.target)
                {
                    p.target.shatterPrefab = p.previousPrefab; p.target.shatterOrigin = p.previousOrigin;
                    EditorUtility.SetDirty(p.target);
                    if (PrefabUtility.IsPartOfPrefabInstance(p.target)) PrefabUtility.RecordPrefabInstancePropertyModifications(p.target);
                }
                // Roll back only asset paths created by THIS invocation, never existing/source assets.
                for (int i = created.Count - 1; i >= 0; i--)
                {
                    string path = created[i];
                    if (path.StartsWith(MeshFolder + "/", StringComparison.Ordinal) || path.StartsWith(PrefabFolder + "/", StringComparison.Ordinal))
                        AssetDatabase.DeleteAsset(path);
                }
                throw;
            }
            finally
            {
                if (hasPreview) EditorSceneManager.ClosePreviewScene(preview);
                foreach (Plan p in plans) foreach (Shard s in p.shards)
                    if (s.mesh && !EditorUtility.IsPersistent(s.mesh)) Object.DestroyImmediate(s.mesh);
            }
        }

        static Plan Prepare(AdultBreakableGlass target, List<Plan> plans)
        {
            Need(target.closedVisuals != null && target.closedVisuals.Length > 0,
                "Explicit closedVisuals required: " + target.name);
            Need(target.closedVisuals.All(r => r != null && r is MeshRenderer),
                "Every closed visual must be a valid MeshRenderer: " + target.name);
            var renderers = target.closedVisuals.Cast<MeshRenderer>().Distinct().ToArray();
            Need(renderers.All(r => r.gameObject.scene == target.gameObject.scene), "Cross-scene closed visual.");
            var p = new Plan { target = target, origin = renderers[0].transform, stem = Safe(target.name),
                previousPrefab = target.shatterPrefab, previousOrigin = target.shatterOrigin };
            plans.Add(p); // Register early so any validation failure cleans already-created transient meshes.
            p.prefabPath = PrefabFolder + "/PF_" + p.stem + "_Shatter.prefab";
            Vector3 origin = p.origin.position;
            Need(Finite(origin), "Invalid shatter origin.");
            for (int ri = 0; ri < renderers.Length; ri++)
            {
                MeshRenderer r = renderers[ri]; var f = r.GetComponent<MeshFilter>();
                Need(f && f.sharedMesh && f.sharedMesh.isReadable, "Readable source MeshFilter required: " + PathOf(r.transform));
                Mesh mesh = f.sharedMesh;
                Snapshot(p, r); Snapshot(p, r.transform); Snapshot(p, f);
                Vector3[] positions = mesh.vertices, normals = mesh.normals;
                Vector2[] uv = mesh.uv; Color[] colors = mesh.colors;
                Need(positions.Length > 0 && normals.Length == positions.Length && uv.Length == positions.Length,
                    "Source positions/normals/atlas UVs are required: " + mesh.name);
                Need(r.sharedMaterials.Length >= mesh.subMeshCount && r.sharedMaterials.All(m => m && m.shader),
                    "Missing material slots in " + r.name);
                Matrix4x4 matrix = r.localToWorldMatrix;
                Need(Mathf.Abs(matrix.determinant) > 1e-10f, "Singular source transform.");
                Matrix4x4 normalMatrix = matrix.inverse.transpose;
                var vertices = new Vertex[positions.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 wp = matrix.MultiplyPoint3x4(positions[i]) - origin;
                    Vector3 wn = normalMatrix.MultiplyVector(normals[i]).normalized;
                    Need(Finite(wp) && Finite(wn) && Finite(uv[i].x) && Finite(uv[i].y), "Nonfinite source vertex.");
                    vertices[i] = new Vertex { p = wp, n = wn, uv = uv[i], color = colors.Length == positions.Length ? colors[i] : Color.white };
                }
                for (int si = 0; si < mesh.subMeshCount; si++)
                {
                    Need(mesh.GetTopology(si) == MeshTopology.Triangles, "Only triangle source surfaces are supported.");
                    int[] indices = mesh.GetTriangles(si); Need(indices.Length % 3 == 0, "Invalid triangle index count.");
                    var triangles = new List<Triangle>(); double sourceArea = 0;
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        Vertex a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                        if (matrix.determinant < 0) { Vertex swap = b; b = c; c = swap; }
                        double area = Area(a.p, b.p, c.p);
                        if (area <= TinyTriangleArea) continue;
                        triangles.Add(new Triangle { a = a, b = b, c = c }); sourceArea += area;
                    }
                    Need(triangles.Count > 0 && sourceArea > TinyTriangleArea, "Empty source submesh " + mesh.name + ":" + si);
                    Material material = r.sharedMaterials[si];
                    bool glass = material.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0;
                    Projection projection = ChooseProjection(triangles, glass);
                    int count = glass ? GlassRegions : FrameRegions;
                    Vector2[] seeds = Seeds(count, ri * 101 + si * 1709);
                    int startCount = p.shards.Count; double totalArea = 0;
                    for (int cell = 0; cell < seeds.Length; cell++)
                    {
                        var output = new List<Vertex>();
                        foreach (Triangle t in triangles)
                        {
                            var polygon = new List<Vertex> { t.a, t.b, t.c };
                            for (int other = 0; other < seeds.Length && polygon.Count >= 3; other++)
                            {
                                if (other == cell) continue;
                                Vector2 direction = seeds[other] - seeds[cell];
                                float limit = .5f * (seeds[other].sqrMagnitude - seeds[cell].sqrMagnitude);
                                polygon = Clip(polygon, projection, direction, limit);
                            }
                            for (int k = 1; k + 1 < polygon.Count; k++)
                                if (Area(polygon[0].p, polygon[k].p, polygon[k + 1].p) > TinyTriangleArea)
                                { output.Add(polygon[0]); output.Add(polygon[k]); output.Add(polygon[k + 1]); }
                        }
                        if (output.Count == 0) continue;
                        string name = (glass ? "Glass" : "Frame") + "_R" + ri.ToString("D2") + "_S" + si.ToString("D2") + "_C" + cell.ToString("D2");
                        Shard shard = MakeShard(output, material, r, name, MeshFolder + "/" + p.stem + "_" + name + ".asset");
                        p.shards.Add(shard); totalArea += shard.area;
                    }
                    Need(p.shards.Count > startCount, "Clipping removed an entire source submesh.");
                    double error = RelativeError(sourceArea, totalArea);
                    Need(error <= RelativeAreaTolerance, "Surface area not conserved for " + p.stem + "/" + ri + "/" + si + ": " + error);
                    p.audit.Add(new SurfaceAudit { name = r.name + "/submesh" + si, projection = projection.Name,
                        regions = count, pieces = p.shards.Count - startCount, sourceArea = sourceArea, resultArea = totalArea });
                }
            }
            Need(p.shards.Count >= 8, "Unexpectedly few fracture pieces: " + p.stem);
            Need(RelativeError(p.audit.Sum(a => a.sourceArea), p.shards.Sum(s => s.area)) <= RelativeAreaTolerance,
                "Combined surface area validation failed: " + p.stem);
            return p;
        }

        static Projection ChooseProjection(List<Triangle> triangles, bool glass)
        {
            int a = 1, b = 2; // Frame is cut in the room's YZ plane.
            if (glass)
            {
                // Transparent pane faces must share a cell. Choose the projection with
                // greatest source surface area, rather than choosing its thickness axis.
                double best = -1;
                for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++)
                {
                    double area = 0;
                    foreach (Triangle t in triangles)
                        area += Math.Abs((Axis(t.b.p, i) - Axis(t.a.p, i)) * (Axis(t.c.p, j) - Axis(t.a.p, j)) -
                            (Axis(t.b.p, j) - Axis(t.a.p, j)) * (Axis(t.c.p, i) - Axis(t.a.p, i))) * .5;
                    if (area > best) { best = area; a = i; b = j; }
                }
            }
            var points = triangles.SelectMany(t => new[] { t.a.p, t.b.p, t.c.p }).ToArray();
            float x0 = points.Min(p => Axis(p, a)), x1 = points.Max(p => Axis(p, a));
            float y0 = points.Min(p => Axis(p, b)), y1 = points.Max(p => Axis(p, b));
            Need(x1 - x0 > 1e-6f && y1 - y0 > 1e-6f, "Degenerate fracture projection.");
            return new Projection { a = a, b = b, min = new Vector2(x0, y0), extent = new Vector2(x1 - x0, y1 - y0) };
        }
        static Vector2[] Seeds(int count, int salt)
        {
            // Isotropic cells in normalized plane coordinates: the narrow glass is NOT
            // divided into twelve horizontal strips. The same seeds cut front and back.
            var seeds = new List<Vector2>(); int rows = Mathf.CeilToInt(Mathf.Sqrt(count));
            int basic = count / rows, remainder = count % rows, index = 0;
            for (int row = 0; row < rows; row++)
            {
                int columns = basic + (row < remainder ? 1 : 0);
                for (int column = 0; column < columns; column++)
                {
                    float dx = Noise(salt + index * 37 + 11) * .28f, dy = Noise(salt + index * 53 + 47) * .28f;
                    seeds.Add(new Vector2((column + .5f + dx) / columns, (row + .5f + dy) / rows)); index++;
                }
            }
            return seeds.ToArray();
        }
        static float Noise(int seed)
        {
            unchecked { uint x = (uint)(seed + 1); x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return (x & 0xffff) / 65535f - .5f; }
        }
        static List<Vertex> Clip(List<Vertex> input, Projection projection, Vector2 normal, float limit)
        {
            var output = new List<Vertex>(); if (input.Count == 0) return output;
            Vertex previous = input[input.Count - 1]; float pd = Vector2.Dot(projection.At(previous.p), normal) - limit;
            foreach (Vertex current in input)
            {
                float cd = Vector2.Dot(projection.At(current.p), normal) - limit;
                bool pi = pd <= 0, ci = cd <= 0;
                if (pi != ci)
                {
                    float denominator = pd - cd;
                    Need(Mathf.Abs(denominator) > 1e-20f, "Invalid clipping crossing.");
                    output.Add(Vertex.Lerp(previous, current, Mathf.Clamp01(pd / denominator)));
                }
                if (ci) output.Add(current);
                previous = current; pd = cd;
            }
            return output;
        }
        static Shard MakeShard(List<Vertex> output, Material material, MeshRenderer source, string name, string path)
        {
            double area = 0, cx = 0, cy = 0, cz = 0;
            for (int i = 0; i < output.Count; i += 3)
            {
                Vector3 a = output[i].p, b = output[i + 1].p, c = output[i + 2].p;
                double w = Area(a, b, c); area += w;
                cx += (a.x + b.x + c.x) / 3.0 * w; cy += (a.y + b.y + c.y) / 3.0 * w; cz += (a.z + b.z + c.z) / 3.0 * w;
            }
            Need(area > TinyTriangleArea, "Empty shard.");
            Vector3 center = new Vector3((float)(cx / area), (float)(cy / area), (float)(cz / area));
            var vertices = new Vector3[output.Count]; var normals = new Vector3[output.Count];
            var uv = new Vector2[output.Count]; var colors = new Color[output.Count]; var triangles = new int[output.Count];
            for (int i = 0; i < output.Count; i++)
            { vertices[i] = output[i].p - center; normals[i] = output[i].n.normalized; uv[i] = output[i].uv; colors[i] = output[i].color; triangles[i] = i; }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices; mesh.normals = normals; mesh.uv = uv; mesh.colors = colors;
            mesh.SetTriangles(triangles, 0, true); mesh.RecalculateBounds();
            // Recheck the stored, recentered float geometry, not merely the clipping accumulator.
            double storedArea = 0;
            for (int i = 0; i < vertices.Length; i += 3) storedArea += Area(vertices[i], vertices[i + 1], vertices[i + 2]);
            Need(RelativeError(area, storedArea) <= RelativeAreaTolerance, "Recentering lost surface precision.");
            return new Shard { name = name, path = path, mesh = mesh, material = material, center = center,
                area = storedArea, layer = source.gameObject.layer, sortingLayer = source.sortingLayerID, sortingOrder = source.sortingOrder };
        }

        static void ValidatePrefab(Plan p)
        {
            Need(p.prefab && p.prefab.GetComponent<VisualShatterBurst>(), "Existing prefab lacks VisualShatterBurst: " + p.prefabPath);
            Transform root = p.prefab.transform;
            Need(root.localPosition.sqrMagnitude < 1e-10f && Quaternion.Angle(root.localRotation, Quaternion.identity) < .001f &&
                Vector3.Distance(root.localScale, Vector3.one) < 1e-6f, "Shatter root must have identity transform.");
            Need(root.childCount == p.shards.Count, "Existing prefab shard count differs; refusing overwrite: " + p.prefabPath);
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
                Need(c && (c is Transform || c is MeshFilter || c is MeshRenderer || (c is VisualShatterBurst && c.transform == root)),
                    "Unexpected component in shatter prefab: " + p.prefabPath);
            foreach (Shard s in p.shards)
            {
                Transform t = root.Find(s.name); Need(t, "Existing prefab missing shard: " + s.name);
                Need(t.childCount == 0 && Vector3.Distance(t.localPosition, s.center) <= 1e-5f &&
                    Quaternion.Angle(t.localRotation, Quaternion.identity) < .001f && Vector3.Distance(t.localScale, Vector3.one) < 1e-6f,
                    "Existing shard transform differs; refusing overwrite: " + s.name);
                var f = t.GetComponent<MeshFilter>(); var r = t.GetComponent<MeshRenderer>();
                Need(f && f.sharedMesh && r && r.sharedMaterials.Length == 1 && r.sharedMaterial == s.material,
                    "Missing/mismatched existing shard geometry or source material: " + s.name);
                Need(AssetDatabase.GetAssetPath(f.sharedMesh) == s.path, "Shard points outside its expected mesh asset path.");
                ValidateMesh(f.sharedMesh, s.mesh, s.path);
                Need(r.shadowCastingMode == ShadowCastingMode.Off && !r.receiveShadows && r.lightProbeUsage == LightProbeUsage.Off &&
                    r.reflectionProbeUsage == ReflectionProbeUsage.Off && r.sortingLayerID == s.sortingLayer &&
                    r.sortingOrder == s.sortingOrder && t.gameObject.layer == s.layer, "Unsafe/mismatched existing renderer: " + s.name);
            }
        }
        static void ValidateMesh(Mesh actual, Mesh expected, string path)
        {
            Need(actual && expected && actual.isReadable && actual.vertexCount == expected.vertexCount && actual.subMeshCount == 1,
                "Existing generated mesh differs; refusing overwrite: " + path);
            Vector3[] a = actual.vertices, b = expected.vertices, an = actual.normals, bn = expected.normals;
            Vector2[] au = actual.uv, bu = expected.uv; Color[] ac = actual.colors, bc = expected.colors;
            Need(an.Length == bn.Length && au.Length == bu.Length && ac.Length == bc.Length && actual.triangles.SequenceEqual(expected.triangles),
                "Existing generated mesh topology/attributes differ: " + path);
            for (int i = 0; i < a.Length; i++)
                Need(Vector3.Distance(a[i], b[i]) <= 1e-5f && Vector3.Distance(an[i], bn[i]) <= 1e-5f &&
                    Vector2.Distance(au[i], bu[i]) <= 1e-6f && ColorDistance(ac[i], bc[i]) <= 1e-5f,
                    "Existing generated mesh surface differs; refusing overwrite: " + path);
        }
        static void Configure(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.allowOcclusionWhenDynamic = false;
        }
        static void Snapshot(Plan p, Object o) { if (!p.sourceSnapshot.ContainsKey(o)) p.sourceSnapshot.Add(o, EditorJsonUtility.ToJson(o)); }
        static void ValidateSourceUnchanged(Plan p)
        { foreach (var pair in p.sourceSnapshot) Need(pair.Key && EditorJsonUtility.ToJson(pair.Key) == pair.Value, "Source object changed during build."); }
        static bool AssetExists(string path) { return !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)); }
        static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; int i = path.LastIndexOf('/'); Need(i > 0, "Invalid output folder."); Folder(path.Substring(0, i)); AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1)); }
        static string Safe(string value)
        { string s = new string(value.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray()); Need(s.Length > 0, "Empty target name."); return s; }
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
        static float Axis(Vector3 p, int a) { return a == 0 ? p.x : a == 1 ? p.y : p.z; }
        static double Area(Vector3 a, Vector3 b, Vector3 c)
        {
            double ux = (double)b.x - a.x, uy = (double)b.y - a.y, uz = (double)b.z - a.z;
            double vx = (double)c.x - a.x, vy = (double)c.y - a.y, vz = (double)c.z - a.z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            return .5 * Math.Sqrt(x * x + y * y + z * z);
        }
        static double RelativeError(double a, double b) { return Math.Abs(a - b) / Math.Max(a, 1e-20); }
        static float ColorDistance(Color a, Color b) { return Mathf.Max(Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g)), Mathf.Max(Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a))); }
        static bool Finite(float x) { return !float.IsNaN(x) && !float.IsInfinity(x); }
        static bool Finite(Vector3 p) { return Finite(p.x) && Finite(p.y) && Finite(p.z); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
