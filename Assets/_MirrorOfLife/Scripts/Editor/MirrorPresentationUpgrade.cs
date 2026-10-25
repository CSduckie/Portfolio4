using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace MirrorOfLife.Editor
{
    /// <summary>Applies the mirror world's flat presentation without changing the room's materials or renderer.</summary>
    public static class MirrorPresentationUpgrade
    {
        const string Root=FoundationBuilder.Root;
        const string RenderFolder=Root+"/Art/Rendering";
        const string MaterialFolder=Root+"/Art/Materials/MirrorWorld";
        const string RendererPath=RenderFolder+"/SideWorld_NoEffectsRenderer.asset";
        public static void Apply(GameSession session)
        {
            if(session==null) throw new ArgumentNullException("session");
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before editing mirror presentation.");
            var world=GameObject.Find("_MirrorWorld");
            if(world==null) throw new InvalidOperationException("Open TestScene before applying mirror presentation.");
            EnsureFolder(RenderFolder); EnsureFolder(MaterialFolder);
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader==null) throw new InvalidOperationException("The URP Unlit shader is unavailable.");
            var copies=new Dictionary<Material,Material>();
            FlattenRenderers(world,shader,copies);
            string jayPath=Root+"/Prefabs/Player/PF_Jay.prefab";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(jayPath)!=null)
            {
                var jay=PrefabUtility.LoadPrefabContents(jayPath);
                try
                {
                    FlattenRenderers(jay,shader,copies);
                    PrefabUtility.SaveAsPrefabAsset(jay,jayPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(jay); }
            }
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline==null) throw new InvalidOperationException("The active pipeline must be URP.");
            int rendererIndex=EnsureSideRenderer(pipeline);
            ConfigureSideCamera(session.sideCamera,rendererIndex);
            ConfigureSideCamera(session.mirrorCamera,rendererIndex);
            session.presentation.mirrorRendererIndex=rendererIndex;
            Record(session.presentation);
            // CopyView selects the side renderer only for a side-view source; room transitions retain the room renderer.
            if(session.transition!=null && session.transition.transitCamera!=null)
            {
                var data=session.transition.transitCamera.GetComponent<UniversalAdditionalCameraData>();
                if(data==null) data=session.transition.transitCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing=false;
                data.antialiasing=AntialiasingMode.None;
                Record(data);
            }
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            AssetDatabase.SaveAssets();
        }
        private static void FlattenRenderers(GameObject root,Shader shader,Dictionary<Material,Material> copies)
        {
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                // TextMesh keeps its font shader and glyph texture; it already renders without lighting.
                if(renderer.GetComponent<TextMesh>()==null)
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                        if(materials[i]!=null) materials[i]=FlatMaterial(materials[i],shader,copies);
                    renderer.sharedMaterials=materials;
                }
                Record(renderer);
            }
        }
        private static Material FlatMaterial(Material source,Shader shader,Dictionary<Material,Material> copies)
        {
            string sourcePath=AssetDatabase.GetAssetPath(source);
            if(sourcePath.StartsWith(MaterialFolder+"/",StringComparison.Ordinal)) return source;
            Material material;
            if(copies.TryGetValue(source,out material)) return material;
            // New projected objects may already own an Unlit material; preserve that asset and its settings.
            if(source.shader==shader) { copies[source]=source; return source; }
            string guid=AssetDatabase.AssetPathToGUID(sourcePath);
            string id=string.IsNullOrEmpty(guid) ? Math.Abs(source.GetInstanceID()).ToString() : guid.Substring(0,8);
            string name=source.name;
            foreach(char invalid in Path.GetInvalidFileNameChars()) name=name.Replace(invalid,'_');
            if(name.StartsWith("M_",StringComparison.Ordinal)) name=name.Substring(2);
            string path=MaterialFolder+"/M_2D_"+name+"_"+id+".mat";
            material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)
            {
                material=new Material(shader); material.name=Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(material,path);
            }
            else material.shader=shader;
            Color color=source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") :
                (source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
            material.SetColor("_BaseColor",color);
            string textureProperty=source.HasProperty("_BaseMap") ? "_BaseMap" :
                (source.HasProperty("_MainTex") ? "_MainTex" : null);
            if(textureProperty!=null)
            {
                material.SetTexture("_BaseMap",source.GetTexture(textureProperty));
                material.SetTextureScale("_BaseMap",source.GetTextureScale(textureProperty));
                material.SetTextureOffset("_BaseMap",source.GetTextureOffset(textureProperty));
            }
            if(source.HasProperty("_Cull")) material.SetFloat("_Cull",source.GetFloat("_Cull"));
            EditorUtility.SetDirty(material);
            copies[source]=material; return material;
        }
        private static int EnsureSideRenderer(UniversalRenderPipelineAsset pipeline)
        {
            var pipelineObject=new SerializedObject(pipeline);
            var renderers=pipelineObject.FindProperty("m_RendererDataList");
            if(renderers==null || renderers.arraySize==0)
                throw new InvalidOperationException("The URP renderer list is unavailable.");
            var renderer=AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            if(renderer==null)
            {
                int defaultIndex=pipelineObject.FindProperty("m_DefaultRendererIndex").intValue;
                var original=renderers.GetArrayElementAtIndex(defaultIndex).objectReferenceValue as ScriptableRendererData;
                if(original==null) throw new InvalidOperationException("The room renderer is unavailable.");
                renderer=UnityEngine.Object.Instantiate(original);
                renderer.name="SideWorld_NoEffectsRenderer";
                renderer.rendererFeatures.Clear();
                AssetDatabase.CreateAsset(renderer,RendererPath);
            }
            renderer.rendererFeatures.Clear();
            var rendererObject=new SerializedObject(renderer);
            var featureMap=rendererObject.FindProperty("m_RendererFeatureMap");
            if(featureMap!=null && featureMap.isArray) { featureMap.arraySize=0; rendererObject.ApplyModifiedPropertiesWithoutUndo(); }
            EditorUtility.SetDirty(renderer);
            for(int i=0;i<renderers.arraySize;i++)
                if(renderers.GetArrayElementAtIndex(i).objectReferenceValue==renderer) return i;
            int index=renderers.arraySize;
            renderers.arraySize=index+1;
            renderers.GetArrayElementAtIndex(index).objectReferenceValue=renderer;
            pipelineObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return index;
        }
        private static void ConfigureSideCamera(Camera camera,int rendererIndex)
        {
            if(camera==null) throw new InvalidOperationException("A side-view camera reference is missing.");
            var data=camera.GetComponent<UniversalAdditionalCameraData>();
            if(data==null) data=camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows=false; data.renderPostProcessing=false;
            data.antialiasing=AntialiasingMode.None; data.dithering=false;
            data.SetRenderer(rendererIndex); Record(data);
        }
        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
        private static void Record(UnityEngine.Object target)
        {
            EditorUtility.SetDirty(target);
            if(PrefabUtility.IsPartOfPrefabInstance(target))
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
