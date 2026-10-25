// Incremental childhood additions importer. Existing room, animations and lighting are preserved.
namespace MirrorOfLife.Editor
{
    public static class ChildhoodAdditionsImport
    {
// Never calls Prepare(), Binder or the room builder.
// Run only after the four FBXs and Additions_Manifest.json have been copied to Assets.
// Saves additive assets/prefabs; leaves Level1TestScene dirty for visual review, unless saveScene=true.
const string package = "Assets/_MirrorOfLife/Art/ChildhoodAdditions";
const string manifestPath = package + "/Additions_Manifest.json";
const string sharedMaterials = "Assets/_MirrorOfLife/Art/ChildhoodRoom/Materials";
const string outlinePath = "Assets/_MirrorOfLife/Art/ChildhoodRoom/Shaders/ChildhoodInteractionOutline.shader";
const string undoLabel = "Add childhood awards, violin case and study decorations";

static void Require(bool condition, string message) { if (!condition) throw new System.InvalidOperationException(message); }
static string Absolute(string path) { return System.IO.Path.Combine(System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName, path); }
static void Folder(string path) {
    if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
    string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
    Folder(parent); UnityEditor.AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
}
static string Text(Newtonsoft.Json.Linq.JToken token, string fallback = "") { return token == null || token.Type == Newtonsoft.Json.Linq.JTokenType.Null ? fallback : (string)token; }
static float Number(Newtonsoft.Json.Linq.JToken token, float fallback = 0f) { return token == null || token.Type == Newtonsoft.Json.Linq.JTokenType.Null ? fallback : (float)token; }
static bool Flag(Newtonsoft.Json.Linq.JToken token, bool fallback = false) { return token == null || token.Type == Newtonsoft.Json.Linq.JTokenType.Null ? fallback : (bool)token; }
static UnityEngine.Vector3 Vector(Newtonsoft.Json.Linq.JToken token, UnityEngine.Vector3 fallback) {
    if (token == null) return fallback;
    if (token is Newtonsoft.Json.Linq.JArray) return new UnityEngine.Vector3(Number(token[0]), Number(token[1]), Number(token[2]));
    return new UnityEngine.Vector3(Number(token["x"]), Number(token["y"]), Number(token["z"]));
}
static UnityEngine.Quaternion Rotation(Newtonsoft.Json.Linq.JToken token) {
    if (token == null) return UnityEngine.Quaternion.identity;
    return new UnityEngine.Quaternion(Number(token["x"]), Number(token["y"]), Number(token["z"]), Number(token["w"], 1f)).normalized;
}
static string TrimBlenderSuffix(string name) {
    int n = name.Length;
    return n > 4 && name[n-4] == '.' && char.IsDigit(name[n-3]) && char.IsDigit(name[n-2]) && char.IsDigit(name[n-1]) ? name.Substring(0,n-4) : name;
}
static string Last(string path) { int i = path.LastIndexOf('/'); return i < 0 ? path : path.Substring(i+1); }
static bool MatchTake(string value, string target) { return value == target || (!string.IsNullOrEmpty(value) && (value.EndsWith("|"+target,System.StringComparison.Ordinal) || value.EndsWith("::"+target,System.StringComparison.Ordinal))); }
static string Snapshot(UnityEngine.Transform root) {
    var records = new System.Collections.Generic.SortedDictionary<int,string>();
    foreach (var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)) {
        records[t.gameObject.GetInstanceID()] = UnityEditor.EditorJsonUtility.ToJson(t.gameObject);
        foreach (var component in t.GetComponents<UnityEngine.Component>())
            if (component != null) records[component.GetInstanceID()] = UnityEditor.EditorJsonUtility.ToJson(component);
    }
    var lines = new System.Collections.Generic.List<string>();
    foreach (var entry in records) lines.Add(entry.Key+":"+entry.Value);
    return string.Join("\n",lines);
}
static string SnapshotObjects(UnityEngine.Object[] objects) {
    var lines = new System.Collections.Generic.List<string>();
    foreach (var o in objects) if (o != null) lines.Add(o.GetInstanceID()+":"+UnityEditor.EditorJsonUtility.ToJson(o));
    return string.Join("\n", lines);
}
static void Dirty(UnityEngine.Object target) {
    UnityEditor.EditorUtility.SetDirty(target);
    if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(target)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(target);
}
static UnityEngine.Transform FindUnique(UnityEngine.Transform root, string wanted, bool suffix = false) {
    UnityEngine.Transform result = null;
    foreach (var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)) {
        if (t.name != wanted && (!suffix || TrimBlenderSuffix(t.name) != wanted)) continue;
        Require(result == null, "Ambiguous object: "+wanted+" below "+root.name); result=t;
    }
    Require(result != null, "Missing object: "+wanted+" below "+root.name); return result;
}
static string ExportName(Newtonsoft.Json.Linq.JObject model, string sourceName) {
    var mappings=model["sourceExportMappings"];
    if (mappings is Newtonsoft.Json.Linq.JObject) return Text(mappings[sourceName],sourceName);
    if (mappings is Newtonsoft.Json.Linq.JArray)
        foreach (var record in mappings) if (Text(record["sourceName"])==sourceName) return Text(record["exportName"],sourceName);
    return sourceName;
}
static bool UnderSource(UnityEngine.Transform mesh, UnityEngine.Transform boundary, Newtonsoft.Json.Linq.JObject spec, string sourceName) {
    string exported=ExportName(spec,sourceName);
    bool wildcard=sourceName.EndsWith("*",System.StringComparison.Ordinal);
    string prefix=wildcard?sourceName.Substring(0,sourceName.Length-1):sourceName;
    for (var t=mesh; t!=null; t=t.parent) {
        if (t.name==exported || TrimBlenderSuffix(t.name)==sourceName || (wildcard && TrimBlenderSuffix(t.name).StartsWith(prefix,System.StringComparison.Ordinal))) return true;
        if(t==boundary)break;
    }
    return false;
}
static void Float(UnityEngine.Material material,string key,float value) { if(material.HasProperty(key))material.SetFloat(key,value); }
static void ConfigureMaterial(UnityEngine.Material material,Newtonsoft.Json.Linq.JObject spec) {
    bool preserveEmission=Flag(spec["preserveUnityEmission"]) && material.IsKeywordEnabled("_EMISSION");
    var priorEmission=preserveEmission?material.GetColor("_EmissionColor"):UnityEngine.Color.black;
    var colorData=(spec["baseColorSrgb"] ?? spec["baseColorLinear"] ?? spec["diffuseColorLinear"]) as Newtonsoft.Json.Linq.JArray;
    Require(colorData!=null && colorData.Count>=3,"Missing material color "+material.name);
    var color=new UnityEngine.Color(Number(colorData[0]),Number(colorData[1]),Number(colorData[2]),colorData.Count>3?Number(colorData[3],1):1);
    if(spec["baseColorSrgb"]==null)color=color.gamma;
    float transmission=Number(spec["transmission"]),alpha=Number(spec["alpha"],1);
    bool transparent=transmission>.5f || alpha<.999f;
    color.a=transmission>.5f?UnityEngine.Mathf.Clamp(1-transmission,.10f,.30f):UnityEngine.Mathf.Clamp01(alpha);
    material.shaderKeywords=System.Array.Empty<string>();
    material.SetColor("_BaseColor",color);
    if(material.HasProperty("_Color"))material.SetColor("_Color",color);
    if(material.HasProperty("_EmissionColor"))material.SetColor("_EmissionColor",UnityEngine.Color.black);
    var emissionData=spec["emissionColorLinear"] as Newtonsoft.Json.Linq.JArray;
    float emissionStrength=Number(spec["emissionStrength"]);
    if(emissionData!=null && emissionData.Count>=3 && emissionStrength>0){
        var emission=new UnityEngine.Color(Number(emissionData[0]),Number(emissionData[1]),Number(emissionData[2]),1f)*emissionStrength;
        material.SetColor("_EmissionColor",emission.gamma);material.EnableKeyword("_EMISSION");
    }
    if(preserveEmission){material.SetColor("_EmissionColor",priorEmission);material.EnableKeyword("_EMISSION");}
    Float(material,"_WorkflowMode",1); Float(material,"_Metallic",UnityEngine.Mathf.Clamp01(Number(spec["metallic"])));
    Float(material,"_Smoothness",1-UnityEngine.Mathf.Clamp01(Number(spec["roughness"],.7f)));
    Float(material,"_Glossiness",1-UnityEngine.Mathf.Clamp01(Number(spec["roughness"],.7f)));
    Float(material,"_SpecularHighlights",1); Float(material,"_EnvironmentReflections",1); Float(material,"_ReceiveShadows",1);
    Float(material,"_AlphaClip",0); Float(material,"_AlphaToMask",0); Float(material,"_Blend",0); Float(material,"_BlendModePreserveSpecular",0);
    Float(material,"_Surface",transparent?1:0); Float(material,"_ZWrite",transparent?0:1);
    Float(material,"_SrcBlend",(float)(transparent?UnityEngine.Rendering.BlendMode.SrcAlpha:UnityEngine.Rendering.BlendMode.One));
    Float(material,"_DstBlend",(float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero));
    Float(material,"_SrcBlendAlpha",(float)UnityEngine.Rendering.BlendMode.One);
    Float(material,"_DstBlendAlpha",(float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero));
    Float(material,"_Cull",(float)(transparent?UnityEngine.Rendering.CullMode.Off:UnityEngine.Rendering.CullMode.Back));
    if(transparent)material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
    material.SetOverrideTag("RenderType",transparent?"Transparent":"Opaque");
    material.renderQueue=(int)(transparent?UnityEngine.Rendering.RenderQueue.Transparent:UnityEngine.Rendering.RenderQueue.Geometry);
    material.SetShaderPassEnabled("ShadowCaster",!transparent); material.SetShaderPassEnabled("DepthOnly",!transparent); material.SetShaderPassEnabled("DepthNormals",!transparent);
    material.doubleSidedGI=transparent; material.enableInstancing=true;
    // URP validates _EMISSION from these flags when the material is reloaded.
    material.globalIlluminationFlags=material.IsKeywordEnabled("_EMISSION")
        ? UnityEngine.MaterialGlobalIlluminationFlags.BakedEmissive
        : UnityEngine.MaterialGlobalIlluminationFlags.None;
    Dirty(material);
}
static UnityEngine.AnimationClip SaveClip(UnityEngine.AnimationClip clip,string path) {
    var old=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>(path);
    if(old==null){UnityEditor.AssetDatabase.CreateAsset(clip,path);return clip;}
    UnityEditor.EditorUtility.CopySerialized(clip,old); UnityEngine.Object.DestroyImmediate(clip); Dirty(old);return old;
}
static void NonLoop(UnityEngine.AnimationClip clip) {
    clip.legacy=false; clip.wrapMode=UnityEngine.WrapMode.ClampForever;
    var settings=UnityEditor.AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime=false; settings.loopBlend=false;
    UnityEditor.AnimationUtility.SetAnimationClipSettings(clip,settings);
}
static UnityEngine.AnimationClip Extract(UnityEngine.AnimationClip source,string name,string lidName) {
    var result=new UnityEngine.AnimationClip{name=name,frameRate=source.frameRate,legacy=false};int count=0;
    foreach(var original in UnityEditor.AnimationUtility.GetCurveBindings(source)) {
        if(original.type!=typeof(UnityEngine.Transform) || (Last(original.path)!=lidName && TrimBlenderSuffix(Last(original.path))!=TrimBlenderSuffix(lidName)))continue;
        var binding=original;binding.path=lidName;
        var curve=UnityEditor.AnimationUtility.GetEditorCurve(source,original);
        UnityEditor.AnimationUtility.SetEditorCurve(result,binding,new UnityEngine.AnimationCurve(curve.keys){preWrapMode=UnityEngine.WrapMode.ClampForever,postWrapMode=UnityEngine.WrapMode.ClampForever});count++;
    }
    Require(count>0 && result.length>0,name+": no lid Transform animation found in "+source.name);
    result.EnsureQuaternionContinuity();NonLoop(result);return SaveClip(result,package+"/Animations/"+name+".anim");
}
static UnityEngine.AnimationClip Pose(UnityEngine.AnimationClip source,float time,string name) {
    var clip=new UnityEngine.AnimationClip{name=name,frameRate=source.frameRate,legacy=false};
    foreach(var binding in UnityEditor.AnimationUtility.GetCurveBindings(source)) {
        float value=UnityEditor.AnimationUtility.GetEditorCurve(source,binding).Evaluate(time);
        UnityEditor.AnimationUtility.SetEditorCurve(clip,binding,UnityEngine.AnimationCurve.Constant(0,1f/source.frameRate,value));
    }
    clip.EnsureQuaternionContinuity();NonLoop(clip);return SaveClip(clip,package+"/Animations/"+name+".anim");
}
static void Transition(UnityEditor.Animations.AnimatorState from,UnityEditor.Animations.AnimatorState to,bool atEnd,bool? value) {
    var t=from.AddTransition(to);t.hasExitTime=atEnd;t.exitTime=1;t.hasFixedDuration=true;t.duration=0;t.offset=0;t.canTransitionToSelf=false;
    t.interruptionSource=UnityEditor.Animations.TransitionInterruptionSource.None;
    if(value.HasValue)t.AddCondition(value.Value?UnityEditor.Animations.AnimatorConditionMode.If:UnityEditor.Animations.AnimatorConditionMode.IfNot,0,"IsOpen");
}
static UnityEditor.Animations.AnimatorController Controller(string id,UnityEngine.AnimationClip open,UnityEngine.AnimationClip close,UnityEngine.AnimationClip closedPose,UnityEngine.AnimationClip openPose) {
    string path=package+"/Controllers/"+id+".controller";
    var controller=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
    if(controller==null)controller=UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
    Require(controller.layers.Length==1,"Unexpected layers in "+path);var machine=controller.layers[0].stateMachine;
    foreach(var t in machine.anyStateTransitions)machine.RemoveAnyStateTransition(t);
    foreach(var t in machine.entryTransitions)machine.RemoveEntryTransition(t);
    foreach(var state in machine.states)machine.RemoveState(state.state);
    foreach(var sub in machine.stateMachines)machine.RemoveStateMachine(sub.stateMachine);
    controller.parameters=System.Array.Empty<UnityEngine.AnimatorControllerParameter>();controller.AddParameter("IsOpen",UnityEngine.AnimatorControllerParameterType.Bool);
    var closed=machine.AddState("Closed",new UnityEngine.Vector3(0,0));closed.motion=closedPose;closed.writeDefaultValues=false;
    var opening=machine.AddState("Opening",new UnityEngine.Vector3(240,0));opening.motion=open;opening.writeDefaultValues=false;
    var opened=machine.AddState("OpenIdle",new UnityEngine.Vector3(240,100));opened.motion=openPose;opened.writeDefaultValues=false;
    var closing=machine.AddState("Closing",new UnityEngine.Vector3(0,100));closing.motion=close;closing.writeDefaultValues=false;
    machine.defaultState=closed;Transition(closed,opening,false,true);Transition(opening,opened,true,null);Transition(opened,closing,false,false);Transition(closing,closed,true,null);
    Dirty(controller);return controller;
}


        public static string Run()
        {
Require(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode,"Exit Play Mode first.");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Require(scene.name=="Level1TestScene" && scene.isLoaded,"Level1TestScene must be active.");
UnityEngine.Transform room=null,mirrorWorld=null;
MirrorOfLife.GameSession session=null;
foreach(var root in scene.GetRootGameObjects()) {
    if(root.name=="_Room3D")room=root.transform;
    if(root.name=="_MirrorWorld")mirrorWorld=root.transform;
    foreach(var s in root.GetComponentsInChildren<MirrorOfLife.GameSession>(true)){Require(session==null,"Multiple GameSessions");session=s;}
}
Require(room!=null && mirrorWorld!=null && session!=null,"Missing room, mirror-world or GameSession.");
Require(room.position.sqrMagnitude<.000001f && UnityEngine.Quaternion.Angle(room.rotation,UnityEngine.Quaternion.identity)<.001f && UnityEngine.Vector3.Distance(room.lossyScale,UnityEngine.Vector3.one)<.0001f,"_Room3D must have identity transform.");
var oldArt=room.Find("_ChildhoodRoom_Model");var daylight=room.Find("_DaylightLighting");
Require(oldArt!=null && daylight!=null,"Expected existing room art and independent daylight rig.");
string mirrorBefore=Snapshot(mirrorWorld),daylightBefore=Snapshot(daylight);
var oldInteractionObjects=new System.Collections.Generic.List<UnityEngine.Object>();
int oldFurnitureCount=0;
foreach(var furniture in oldArt.GetComponentsInChildren<MirrorOfLife.AnimatedRoomFurniture>(true)) {
    oldFurnitureCount++;oldInteractionObjects.Add(furniture);oldInteractionObjects.Add(furniture.transform);
    oldInteractionObjects.Add(furniture.GetComponent<MirrorOfLife.LabInteractable>());oldInteractionObjects.Add(furniture.animator);
    oldInteractionObjects.Add(furniture.GetComponent<MirrorOfLife.ChildhoodRoomHighlight>());
}
Require(oldFurnitureCount==14,"Expected 14 preexisting independent furniture interactions; found "+oldFurnitureCount);
string interactionsBefore=SnapshotObjects(oldInteractionObjects.ToArray());
Require(System.IO.File.Exists(Absolute(manifestPath)),"Missing "+manifestPath);
var manifest=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(Absolute(manifestPath)));
var models=manifest["models"] as Newtonsoft.Json.Linq.JArray;var materialSpecs=manifest["materials"] as Newtonsoft.Json.Linq.JArray;
Require(models!=null && models.Count>0 && materialSpecs!=null,"Manifest requires models/materials arrays.");
var modelIds=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
foreach(Newtonsoft.Json.Linq.JObject spec in models) {
    string id=Text(spec["id"]),relative=Text(spec["model"]);
    Require(modelIds.Add(id) && System.Array.IndexOf(new[]{"AwardsDisplay","ViolinCase","StudyDesk","Decorations"},id)>=0,"Unsupported/duplicate model id: "+id);
    Require(relative.StartsWith("Models/",System.StringComparison.Ordinal) && !relative.Contains("..") && relative.EndsWith(".fbx",System.StringComparison.OrdinalIgnoreCase),"Model path must stay in Models/: "+relative);
    Require(System.IO.File.Exists(Absolute(package+"/"+relative)),"Missing model "+relative);
}
Require(modelIds.Contains("AwardsDisplay") && modelIds.Contains("ViolinCase"),"AwardsDisplay and ViolinCase are required.");
var oldLayout=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(Absolute("Assets/_MirrorOfLife/Art/ChildhoodRoom/UnityFullRoom/Room_Layout.json")));
var oldNameMap=new System.Collections.Generic.Dictionary<string,string>(System.StringComparer.Ordinal);
foreach(var row in oldLayout["objects"])oldNameMap[Text(row["sourceName"])]=Text(row["exportName"]);
var replacedTargets=new System.Collections.Generic.List<UnityEngine.GameObject>();
var allowedReplacements=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal){"Desk_Main","Child_Study_Root","Child_DeskBookStack_Root","Child_Desk_ExtraBook_04","Child_Desk_NewBook_01","Child_Desk_NewBook_02","Child_Desk_NewBook_03","Child_Desk_NewBook_04","Child_Desk_NewBook_05","Child_Desk_NewBook_06","Child_SchoolBackpack_Root"};
bool backpackHadSolid=false;
// New manifests list all replaced source descendants for provenance, but scene edits
// only disable the eleven explicit source roots. This preserves their exact internals.
var replacements=(manifest["replacedSourceRoots"] ?? manifest["replacedSourceNames"]) as Newtonsoft.Json.Linq.JArray;
if(replacements!=null)foreach(var value in replacements) {
    string sourceName=Text(value),exportName;
    if(!oldNameMap.TryGetValue(sourceName,out exportName)) {
        // Later full-room exports omit the study roots already supplied by this package.
        var excluded=oldLayout["excludedIndependentRootNames"] as Newtonsoft.Json.Linq.JArray;
        bool intentionallyExcluded=false;
        if(excluded!=null)foreach(var name in excluded)if(Text(name)==sourceName)intentionallyExcluded=true;
        Require(allowedReplacements.Contains(sourceName) && intentionallyExcluded && room.Find("_ChildhoodAdditions/StudyDesk")!=null,
            "Replacement absent from source map without an existing additive replacement: "+sourceName);
        continue;
    }
    var target=FindUnique(oldArt.Find("StaticRoom"),exportName);
    // Replacement is narrowly limited to the study desk and its authored tabletop props.
    Require(allowedReplacements.Contains(sourceName),"Unapproved replacement source: "+sourceName);
    if(sourceName=="Child_SchoolBackpack_Root")foreach(var collider in target.GetComponentsInChildren<UnityEngine.Collider>(true))if(collider.enabled && !collider.isTrigger)backpackHadSolid=true;
    replacedTargets.Add(target.gameObject);
}
var outline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Shader>(outlinePath);var lit=UnityEngine.Shader.Find("Universal Render Pipeline/Lit");
Require(outline!=null && lit!=null,"Missing existing outline or URP Lit shader.");
Folder(package+"/Materials");Folder(package+"/Animations");Folder(package+"/Controllers");Folder(package+"/Prefabs");
var materials=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>(System.StringComparer.Ordinal);
int materialReused=0,materialCreated=0,remaps=0;
foreach(Newtonsoft.Json.Linq.JObject spec in materialSpecs) {
    string name=Text(spec["name"]);Require(!string.IsNullOrEmpty(name) && !materials.ContainsKey(name) && name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())<0,"Invalid/duplicate material name: "+name);
    var material=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(sharedMaterials+"/"+name+".mat");
    if(material!=null){materials.Add(name,material);materialReused++;continue;}
    Require(name.StartsWith("CHADD_",System.StringComparison.Ordinal),"New additions material must use CHADD_ prefix: "+name);
    string path=package+"/Materials/"+name+".mat";
    material=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
    if(material==null){material=new UnityEngine.Material(lit){name=name};UnityEditor.AssetDatabase.CreateAsset(material,path);materialCreated++;}
    else material.shader=lit;
    ConfigureMaterial(material,spec);materials.Add(name,material);
}
UnityEditor.AssetDatabase.SaveAssets();
var prefabs=new System.Collections.Generic.Dictionary<string,UnityEngine.GameObject>();
var reports=new Newtonsoft.Json.Linq.JArray();
foreach(Newtonsoft.Json.Linq.JObject spec in models) {
    string id=Text(spec["id"]),path=package+"/"+Text(spec["model"]);bool animated=id=="ViolinCase";
    UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
    var importer=UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.ModelImporter;Require(importer!=null,"Missing ModelImporter "+path);
    importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;
    importer.preserveHierarchy=true;importer.bakeAxisConversion=true;importer.isReadable=true;importer.optimizeGameObjects=false;
    importer.globalScale=1;importer.useFileScale=true;importer.useFileUnits=true;importer.importAnimation=animated;
    if(animated){importer.animationType=UnityEditor.ModelImporterAnimationType.Generic;importer.avatarSetup=UnityEditor.ModelImporterAvatarSetup.NoAvatar;importer.animationCompression=UnityEditor.ModelImporterAnimationCompression.Off;importer.resampleCurves=true;importer.motionNodeName="";}
    importer.SaveAndReimport();
    var model=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);Require(model!=null,"Cannot load "+path);
    var names=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
    foreach(var key in importer.GetExternalObjectMap().Keys)if(key.type==typeof(UnityEngine.Material))names.Add(key.name);
    foreach(var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))if(asset is UnityEngine.Material)names.Add(asset.name);
    foreach(var renderer in model.GetComponentsInChildren<UnityEngine.Renderer>(true))foreach(var material in renderer.sharedMaterials)if(material!=null)names.Add(material.name);
    foreach(string name in names){UnityEngine.Material replacement;Require(materials.TryGetValue(name,out replacement),"Unknown source material "+name+" in "+id);importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),name),replacement);remaps++;}
    string openTake=Text(spec["openTake"],"ViolinCase_Open"),closeTake=Text(spec["closeTake"],"ViolinCase_Close");
    if(animated){
        var takes=new System.Collections.Generic.List<UnityEditor.ModelImporterClipAnimation>();
        foreach(string take in new[]{openTake,closeTake}){
            UnityEditor.ModelImporterClipAnimation found=null;
            foreach(var item in importer.defaultClipAnimations)if(MatchTake(item.takeName,take)||MatchTake(item.name,take)){Require(found==null,"Ambiguous take "+take);found=item;}
            Require(found!=null,"Missing take "+take+" in "+id);found.name=take;found.loop=false;found.loopTime=false;found.loopPose=false;found.keepOriginalOrientation=true;found.keepOriginalPositionXZ=true;found.keepOriginalPositionY=true;
            Require(found.lastFrame>found.firstFrame,"Empty take "+take);takes.Add(found);
        }
        importer.clipAnimations=takes.ToArray();
    }
    importer.SaveAndReimport();model=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    int slots=0;
    foreach(var renderer in model.GetComponentsInChildren<UnityEngine.Renderer>(true))foreach(var mat in renderer.sharedMaterials){UnityEngine.Material expected;Require(mat!=null && materials.TryGetValue(mat.name,out expected) && mat==expected,"Unmapped material in "+id+"/"+renderer.name);slots++;}
    var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
    try {
        var wrapper=new UnityEngine.GameObject(id);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper,preview);
        var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(model,preview);
        UnityEditor.PrefabUtility.UnpackPrefabInstance(instance,UnityEditor.PrefabUnpackMode.Completely,UnityEditor.InteractionMode.AutomatedAction);
        instance.transform.SetParent(wrapper.transform,false);
        // Preserve the imported model/AssetRoot axis correction. The wrapper owns world placement.
        foreach(var animator in instance.GetComponentsInChildren<UnityEngine.Animator>(true))UnityEngine.Object.DestroyImmediate(animator);
        foreach(var animation in instance.GetComponentsInChildren<UnityEngine.Animation>(true))UnityEngine.Object.DestroyImmediate(animation);
        foreach(var collider in instance.GetComponentsInChildren<UnityEngine.Collider>(true))UnityEngine.Object.DestroyImmediate(collider);
        foreach(var t in wrapper.GetComponentsInChildren<UnityEngine.Transform>(true))UnityEditor.GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);
        UnityEngine.Transform lid=null;UnityEngine.Animator lidAnimator=null;
        int curveCount=0;
        if(animated){
            string lidSource=Text(spec["lidSourceName"],"Child_ViolinCase_Lid");lid=FindUnique(instance.transform,ExportName(spec,lidSource),true);Require(lid.parent!=null,"Lid has no fixed parent.");
            UnityEngine.AnimationClip sourceOpen=null,sourceClose=null;
            foreach(var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))if(asset is UnityEngine.AnimationClip){if(asset.name==openTake)sourceOpen=(UnityEngine.AnimationClip)asset;if(asset.name==closeTake)sourceClose=(UnityEngine.AnimationClip)asset;}
            Require(sourceOpen!=null && sourceClose!=null,"Imported open/close clips missing.");
            var open=Extract(sourceOpen,id+"_Open",lid.name);var close=Extract(sourceClose,id+"_Close",lid.name);
            var closedPose=Pose(open,0,id+"_ClosedPose");var openPose=Pose(open,open.length,id+"_OpenPose");
            curveCount=UnityEditor.AnimationUtility.GetCurveBindings(open).Length;
            foreach(var binding in UnityEditor.AnimationUtility.GetCurveBindings(open)){
                var o=UnityEditor.AnimationUtility.GetEditorCurve(open,binding);var c=UnityEditor.AnimationUtility.GetEditorCurve(close,binding);
                Require(c!=null && UnityEngine.Mathf.Abs(o.Evaluate(0)-c.Evaluate(close.length))<.002f && UnityEngine.Mathf.Abs(o.Evaluate(open.length)-c.Evaluate(0))<.002f,"Open/close endpoints mismatch "+binding.propertyName);
            }
            lidAnimator=lid.parent.gameObject.AddComponent<UnityEngine.Animator>();lidAnimator.runtimeAnimatorController=Controller(id,open,close,closedPose,openPose);lidAnimator.applyRootMotion=false;lidAnimator.cullingMode=UnityEngine.AnimatorCullingMode.AlwaysAnimate;
            closedPose.SampleAnimation(lidAnimator.gameObject,0);
            var lab=wrapper.AddComponent<MirrorOfLife.LabInteractable>();lab.kind=MirrorOfLife.InteractionKind.Open;lab.displayName="小提琴盒";lab.description="按 E 打开或关闭小提琴盒。";lab.ageMask=1;lab.stageLinks=System.Array.Empty<MirrorOfLife.WorldLink>();lab.itemId="";lab.requiredItemId="";lab.visual=instance.GetComponentInChildren<UnityEngine.Renderer>(true);
            var furniture=wrapper.AddComponent<MirrorOfLife.AnimatedRoomFurniture>();furniture.animator=lidAnimator;furniture.openParameter="IsOpen";furniture.displayName="小提琴盒";furniture.doorRole=MirrorOfLife.ChildhoodCabinetDoor.None;furniture.pairedDoor=null;furniture.cabinetRoot=null;
            var highlight=wrapper.AddComponent<MirrorOfLife.ChildhoodRoomHighlight>();highlight.outlineShader=outline;highlight.widthPixels=1.25f;
            // Highlight the case shell, leaving the violin and bow unoutlined when the lid is open.
            var contents=new System.Collections.Generic.List<UnityEngine.Renderer>();
            foreach(var renderer in instance.GetComponentsInChildren<UnityEngine.Renderer>(true))
                if(renderer.name.StartsWith("Child_Violin_",System.StringComparison.Ordinal))contents.Add(renderer);
            Require(contents.Count>0,"No violin/bow contents found for highlight exclusion.");
            highlight.excludedRenderers=contents.ToArray();
        }
        int colliders=0;
        if(id=="AwardsDisplay"){
            var c=wrapper.AddComponent<UnityEngine.BoxCollider>();c.center=new UnityEngine.Vector3(0,.725f,0);c.size=new UnityEngine.Vector3(2.1f,1.45f,.46f);colliders++;
        }
        else if(id!="Decorations")foreach(var filter in instance.GetComponentsInChildren<UnityEngine.MeshFilter>(true)){
            if(filter.sharedMesh==null)continue;bool solid=false;
            var explicitNames=spec["colliderSourceNames"] as Newtonsoft.Json.Linq.JArray;
            if(explicitNames!=null){foreach(var name in explicitNames)if(UnderSource(filter.transform,instance.transform,spec,Text(name))){solid=true;break;}}
            else if(id=="StudyDesk")solid=UnderSource(filter.transform,instance.transform,spec,"Desk_Main") || UnderSource(filter.transform,instance.transform,spec,"DeskReturn*") || UnderSource(filter.transform,instance.transform,spec,"Desk_Return*") || UnderSource(filter.transform,instance.transform,spec,"StudyReturn*");
            else if(id=="ViolinCase"){
                string name=TrimBlenderSuffix(filter.name);
                solid=filter.transform==lid || filter.transform.IsChildOf(lid) || name.StartsWith("Child_ViolinCase_Base",System.StringComparison.Ordinal) || name.StartsWith("Child_ViolinCase_Shell",System.StringComparison.Ordinal) || name.StartsWith("Child_ViolinCase_Wall",System.StringComparison.Ordinal) || name.StartsWith("Child_ViolinCase_Rim",System.StringComparison.Ordinal);
            }
            if(id=="StudyDesk" && backpackHadSolid && UnderSource(filter.transform,instance.transform,spec,"Child_SchoolBackpack_Root"))solid=true;
            if(!solid)continue;
            var c=filter.gameObject.AddComponent<UnityEngine.MeshCollider>();c.sharedMesh=filter.sharedMesh;c.convex=false;c.isTrigger=false;colliders++;
        }
        Require(id=="Decorations" || colliders>0,"No solid collider configured for "+id+"; supply colliderSourceNames.");
        foreach(var renderer in instance.GetComponentsInChildren<UnityEngine.Renderer>(true)){
            bool glassOnly=renderer.sharedMaterials.Length>0;
            foreach(var material in renderer.sharedMaterials)if(material==null || !material.HasProperty("_Surface") || material.GetFloat("_Surface")<.5f)glassOnly=false;
            if(glassOnly){renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}
        }
        bool hasBounds=false;var exactBounds=new UnityEngine.Bounds();
        foreach(var filter in instance.GetComponentsInChildren<UnityEngine.MeshFilter>(true)){
            if(filter.sharedMesh==null)continue;
            var matrix=wrapper.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            foreach(var vertex in filter.sharedMesh.vertices){
                var point=matrix.MultiplyPoint3x4(vertex);
                if(!hasBounds){exactBounds=new UnityEngine.Bounds(point,UnityEngine.Vector3.zero);hasBounds=true;}
                else exactBounds.Encapsulate(point);
            }
        }
        Require(hasBounds,"No geometry bounds for "+id);
        var expected=spec["expectedBounds"];
        bool boundsChecked=expected!=null && expected["centerUnity"]!=null && expected["sizeUnity"]!=null;
        if(boundsChecked){
            var center=Vector(expected["centerUnity"],UnityEngine.Vector3.zero);var size=Vector(expected["sizeUnity"],UnityEngine.Vector3.zero);
            Require(UnityEngine.Vector3.Distance(center,exactBounds.center)<.003f && UnityEngine.Vector3.Distance(size,exactBounds.size)<.003f,
                id+": exported mesh bounds differ from Blender wrapper-local bounds. actual="+exactBounds.center.ToString("F5")+" / "+exactBounds.size.ToString("F5")+" expected="+center.ToString("F5")+" / "+size.ToString("F5"));
        }
        string prefabPath=package+"/Prefabs/"+id+".prefab";bool saved;
        var prefab=UnityEditor.PrefabUtility.SaveAsPrefabAsset(wrapper,prefabPath,out saved);Require(saved && prefab!=null,"Failed to save "+prefabPath);prefabs[id]=prefab;
        reports.Add(new Newtonsoft.Json.Linq.JObject{["id"]=id,["prefab"]=prefabPath,["materialSlots"]=slots,["colliders"]=colliders,["lidCurves"]=curveCount,["meshes"]=instance.GetComponentsInChildren<UnityEngine.MeshFilter>(true).Length,["boundsChecked"]=boundsChecked,
            ["boundsCenter"]=new Newtonsoft.Json.Linq.JObject{["x"]=exactBounds.center.x,["y"]=exactBounds.center.y,["z"]=exactBounds.center.z},
            ["boundsSize"]=new Newtonsoft.Json.Linq.JObject{["x"]=exactBounds.size.x,["y"]=exactBounds.size.y,["z"]=exactBounds.size.z}});
    }
    finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
}
UnityEditor.AssetDatabase.SaveAssets();
Require(mirrorBefore==Snapshot(mirrorWorld) && daylightBefore==Snapshot(daylight) && interactionsBefore==SnapshotObjects(oldInteractionObjects.ToArray()),"Protected scene state changed during asset preparation.");
UnityEditor.Undo.IncrementCurrentGroup();int undoGroup=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName(undoLabel);
try{
    var container=room.Find("_ChildhoodAdditions");
    if(container==null){var holder=new UnityEngine.GameObject("_ChildhoodAdditions");UnityEditor.Undo.RegisterCreatedObjectUndo(holder,undoLabel);container=holder.transform;UnityEditor.Undo.SetTransformParent(container,room,undoLabel);container.SetLocalPositionAndRotation(UnityEngine.Vector3.zero,UnityEngine.Quaternion.identity);container.localScale=UnityEngine.Vector3.one;}
    Require(container.localPosition.sqrMagnitude<.000001f && UnityEngine.Quaternion.Angle(container.localRotation,UnityEngine.Quaternion.identity)<.001f && UnityEngine.Vector3.Distance(container.localScale,UnityEngine.Vector3.one)<.0001f,"Existing additive wrapper is not identity.");
    foreach(Newtonsoft.Json.Linq.JObject spec in models){
        string id=Text(spec["id"]);var existing=container.Find(id);if(existing!=null)UnityEditor.Undo.DestroyObjectImmediate(existing.gameObject);
        var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefabs[id],scene);UnityEditor.Undo.RegisterCreatedObjectUndo(instance,undoLabel);UnityEditor.Undo.SetTransformParent(instance.transform,container,undoLabel);
        instance.transform.localPosition=Vector(spec["positionUnity"],UnityEngine.Vector3.zero);instance.transform.localRotation=Rotation(spec["rotationUnity"]);instance.transform.localScale=UnityEngine.Vector3.one;Dirty(instance.transform);
        if(id=="ViolinCase"){
            var lab=instance.GetComponent<MirrorOfLife.LabInteractable>();var highlight=instance.GetComponent<MirrorOfLife.ChildhoodRoomHighlight>();
            UnityEditor.Undo.RecordObject(lab,undoLabel);UnityEditor.Undo.RecordObject(highlight,undoLabel);lab.session=session;highlight.session=session;Dirty(lab);Dirty(highlight);
        }
    }
    foreach(var target in replacedTargets){UnityEditor.Undo.RecordObject(target,undoLabel);target.SetActive(false);Dirty(target);}
    UnityEngine.Physics.SyncTransforms();
    Require(mirrorBefore==Snapshot(mirrorWorld),"2D mirror-world state changed.");Require(daylightBefore==Snapshot(daylight),"Daylight rig changed.");Require(interactionsBefore==SnapshotObjects(oldInteractionObjects.ToArray()),"Existing 14 furniture interaction bindings changed.");
    Require(oldArt.GetComponentsInChildren<MirrorOfLife.AnimatedRoomFurniture>(true).Length==14,"Existing furniture count changed.");
    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.CollapseUndoOperations(undoGroup);
    bool sceneSaved=false;if(Flag(manifest["saveScene"])){sceneSaved=UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);Require(sceneSaved,"Could not save scene.");}
    var report=new Newtonsoft.Json.Linq.JObject{["success"]=true,["scene"]=scene.path,["sceneSaved"]=sceneSaved,["sceneDirty"]=scene.isDirty,["existingFurniturePreserved"]=oldFurnitureCount,["mirrorWorldPreserved"]=true,["daylightPreserved"]=true,["replacedStudyRoots"]=replacedTargets.Count,["backpackSolidPreserved"]=backpackHadSolid,["materialsReused"]=materialReused,["materialsCreated"]=materialCreated,["materialRemaps"]=remaps,["models"]=reports};
    System.IO.File.WriteAllText(Absolute(package+"/Import_Report.json"),report.ToString(Newtonsoft.Json.Formatting.Indented));
    return report.ToString(Newtonsoft.Json.Formatting.Indented);
}
catch{UnityEditor.Undo.RevertAllDownToGroup(undoGroup);throw;}

        }
    }
}
