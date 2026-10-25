using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MirrorOfLife.Editor
{
    /// <summary>Prepares the imported bedroom assets without opening or changing any scene.</summary>
    public static class ChildhoodRoomAssetPreparation
    {
        public const string AssetRoot = "Assets/_MirrorOfLife/Art/ChildhoodRoom";
        const string LayoutPath = AssetRoot + "/UnityFullRoom/Room_Layout.json";
        const string MaterialsPath = AssetRoot + "/Materials";
        const string GrainShaderPath = AssetRoot + "/Shaders/ChildhoodRedwood.shader";

        [Serializable] sealed class Layout { public MaterialSpec[] materials; }
        [Serializable] sealed class MaterialSpec
        {
            public string name;
            public float[] baseColorLinear, baseColorSrgb, diffuseColorLinear;
            public float metallic, roughness, alpha = 1f, transmission;
        }
        [Serializable] sealed class PreparationReport
        {
            public bool success;
            public string layout = LayoutPath;
            public string colorEncoding = "sRGB material properties from Blender linear colors";
            public int materials, woodGrainMaterials, transparentMaterials, models, materialRemaps;
            public int verifiedRendererSlots;
            public string independentBuildReport;
        }

        [MenuItem("Tools/Mirror Of Life/Prepare Childhood Room Materials")]
        public static void PrepareFromMenu() { Debug.Log(Prepare()); }

        /// <summary>Creates shared materials, remaps every FBX, then rebuilds the six animated prefabs.</summary>
        public static string Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Prepare the room assets outside Play Mode.");
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(LayoutPath));
            if (layout?.materials == null || layout.materials.Length == 0)
                throw new InvalidDataException("Room_Layout.json has no material metadata.");

            // Locate the independent importer before making any asset changes. It lives outside this asmdef.
            Type builder = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MirrorOfLife.UnityIndependent.Editor.MOLIndependentAnimationImporter", false))
                .FirstOrDefault(t => t != null);
            MethodInfo build = builder?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(string) }, null);
            if (build == null)
                throw new InvalidOperationException("Compile MOLIndependentAnimationImporter before preparing room assets.");

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            AssetDatabase.ImportAsset(GrainShaderPath, ImportAssetOptions.ForceSynchronousImport);
            var grain = AssetDatabase.LoadAssetAtPath<Shader>(GrainShaderPath);
            if (lit == null || grain == null || ShaderUtil.ShaderHasError(grain))
                throw new InvalidOperationException("The URP Lit or Childhood Redwood shader is unavailable or has errors.");

            EnsureFolder(MaterialsPath);
            var report = new PreparationReport();
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var spec in layout.materials)
            {
                if (string.IsNullOrWhiteSpace(spec.name) || materials.ContainsKey(spec.name))
                    throw new InvalidDataException("Material names must be nonempty and unique.");
                bool wood = spec.name.StartsWith("CHILD_Redwood_0", StringComparison.Ordinal);
                bool transparent = spec.transmission > .5f || spec.alpha < .999f;
                string materialPath = MaterialsPath + "/" + spec.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(wood ? grain : lit) { name = spec.name };
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                else material.shader = wood ? grain : lit;
                ConfigureMaterial(material, spec, transparent);
                EditorUtility.SetDirty(material);
                materials.Add(spec.name, material);
                report.materials++;
                if (wood) report.woodGrainMaterials++;
                if (transparent) report.transparentMaterials++;
            }
            AssetDatabase.SaveAssets();

            var models = Directory.GetFiles(AssetRoot, "*.fbx", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            if (models.Length == 0) throw new FileNotFoundException("No room FBX assets were found.");
            foreach (string path in models)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("No ModelImporter for " + path);
                var sourceNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var key in importer.GetExternalObjectMap().Keys)
                    if (key.type == typeof(Material)) sourceNames.Add(key.name);
                foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    sourceNames.Add(material.name);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model != null)
                    foreach (var material in model.GetComponentsInChildren<Renderer>(true)
                        .SelectMany(r => r.sharedMaterials).Where(m => m != null))
                        sourceNames.Add(material.name);

                foreach (string name in sourceNames)
                {
                    if (!materials.TryGetValue(name, out var replacement))
                        throw new InvalidDataException("Unrecognized source material '" + name + "' in " + path);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), replacement);
                    report.materialRemaps++;
                }
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.preserveHierarchy = true;
                importer.bakeAxisConversion = true;
                importer.isReadable = true;
                importer.optimizeGameObjects = false;
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.useFileUnits = true;
                if (path.EndsWith("/ChildhoodRoom_Static.fbx", StringComparison.OrdinalIgnoreCase))
                    importer.importAnimation = false;
                importer.SaveAndReimport();
                VerifyMaterials(path, materials, report);
                report.models++;
            }

            object independentReport;
            try
            {
                independentReport = build.Invoke(null,
                    new object[] { AssetRoot + "/UnityIndependent/Independent_Animations.json" });
            }
            catch (TargetInvocationException error)
            {
                throw new InvalidOperationException("Independent room prefab rebuild failed.", error.InnerException ?? error);
            }
            if (independentReport == null ||
                !(bool)(independentReport.GetType().GetField("success")?.GetValue(independentReport) ?? false))
                throw new InvalidOperationException("Independent room prefab rebuild did not report success.");
            report.independentBuildReport = JsonUtility.ToJson(independentReport);
            // Build() reimports animated FBXs; ensure it retained all material remaps.
            report.verifiedRendererSlots = 0;
            foreach (string path in models) VerifyMaterials(path, materials, report);
            AssetDatabase.SaveAssets();
            report.success = true;
            return JsonUtility.ToJson(report, true);
        }

        static void ConfigureMaterial(Material material, MaterialSpec spec, bool transparent)
        {
            // Unity color properties are authored in sRGB; the shader upload converts them for Linear rendering.
            Color color;
            if (spec.baseColorSrgb != null && spec.baseColorSrgb.Length >= 3)
                color = ReadColor(spec.baseColorSrgb);
            else
                color = ReadColor(spec.baseColorLinear ?? spec.diffuseColorLinear).gamma;
            // URP Lit has no transmission. Preserve a clear, lightly tinted pane instead of an opaque white surface.
            color.a = spec.transmission > .5f
                ? Mathf.Clamp(1f - spec.transmission, .10f, .30f) : Mathf.Clamp01(spec.alpha);
            material.shaderKeywords = Array.Empty<string>();
            material.SetColor("_BaseColor", color);
            SetColor(material, "_Color", color);
            SetColor(material, "_EmissionColor", Color.black);
            SetFloat(material, "_WorkflowMode", 1f);
            SetFloat(material, "_Metallic", Mathf.Clamp01(spec.metallic));
            SetFloat(material, "_Smoothness", 1f - Mathf.Clamp01(spec.roughness));
            SetFloat(material, "_Glossiness", 1f - Mathf.Clamp01(spec.roughness));
            SetFloat(material, "_SpecularHighlights", 1f);
            SetFloat(material, "_EnvironmentReflections", 1f);
            SetFloat(material, "_ReceiveShadows", 1f);
            SetFloat(material, "_AlphaClip", 0f);
            SetFloat(material, "_AlphaToMask", 0f);
            SetFloat(material, "_Blend", 0f);
            SetFloat(material, "_BlendModePreserveSpecular", 0f);
            SetFloat(material, "_Surface", transparent ? 1f : 0f);
            SetFloat(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_ZWrite", transparent ? 0f : 1f);
            bool twoSided = transparent || spec.name.StartsWith("CHILD_PottedGrass_Leaf", StringComparison.Ordinal);
            SetFloat(material, "_Cull", (float)(twoSided ? CullMode.Off : CullMode.Back));
            if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            material.renderQueue = (int)(transparent ? RenderQueue.Transparent : RenderQueue.Geometry);
            material.SetShaderPassEnabled("ShadowCaster", !transparent);
            material.SetShaderPassEnabled("DepthOnly", !transparent);
            material.SetShaderPassEnabled("DepthNormals", !transparent);
            material.doubleSidedGI = twoSided;
            material.enableInstancing = true;
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        static Color ReadColor(float[] values)
        {
            if (values == null || values.Length < 3) throw new InvalidDataException("Missing material base color.");
            return new Color(values[0], values[1], values[2], values.Length > 3 ? values[3] : 1f);
        }
        static void SetFloat(Material material, string property, float value)
        { if (material.HasProperty(property)) material.SetFloat(property, value); }
        static void SetColor(Material material, string property, Color value)
        { if (material.HasProperty(property)) material.SetColor(property, value); }

        static void VerifyMaterials(string modelPath, Dictionary<string, Material> materials, PreparationReport report)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new InvalidDataException("Missing imported model " + modelPath);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null || !materials.TryGetValue(material.name, out var expected) || material != expected)
                        throw new InvalidDataException("Material remap failed on " + modelPath + "/" + renderer.name);
                    report.verifiedRendererSlots++;
                }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
