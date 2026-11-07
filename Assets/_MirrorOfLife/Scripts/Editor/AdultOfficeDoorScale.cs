using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
namespace MirrorOfLife.Editor
{
    public static class AdultOfficeDoorScale
    {
        const string Art="Assets/_MirrorOfLife/Art/AdultOfficeSynty2D";
        const string Root="_AdultOfficeDoorFrames_Level03";
        static string PathOf(Transform t){return t.parent?PathOf(t.parent)+"/"+t.name:t.name;}
        static void Changed(Object o){EditorUtility.SetDirty(o);if(PrefabUtility.IsPartOfPrefabInstance(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
        static Mesh Source(string n){var m=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Meshes/"+n+".asset");if(!m)throw new Exception("Source mesh missing "+n);return m;}
        static Bounds Turned(Bounds b,Quaternion q){var r=new Bounds(q*b.center,Vector3.zero);for(int i=0;i<8;i++)r.Encapsulate(q*new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));return r;}
        static Mesh Fit(Mesh source,Bounds box,Quaternion turn,Transform parent,string name)
        {
            var b=Turned(source.bounds,turn);var matrix=parent.worldToLocalMatrix*Matrix4x4.Translate(box.center)*Matrix4x4.Scale(new Vector3(box.size.x/b.size.x,box.size.y/b.size.y,box.size.z/b.size.z))*Matrix4x4.Translate(-b.center)*Matrix4x4.Rotate(turn);
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32,name=name};var parts=new List<CombineInstance>();for(int i=0;i<source.subMeshCount;i++)parts.Add(new CombineInstance{mesh=source,subMeshIndex=i,transform=matrix});mesh.CombineMeshes(parts.ToArray(),false,true);mesh.RecalculateBounds();
            string path=Art+"/Meshes/"+name+".asset";if(AssetDatabase.LoadMainAssetAtPath(path))throw new Exception("Door revision asset already exists "+path);AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static MeshRenderer StaticPiece(Transform parent,Mesh source,Material mat,Bounds box,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=Fit(source,box,Quaternion.Euler(0,180,0),go.transform,name);
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=Enumerable.Repeat(mat,source.subMeshCount).ToArray();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;return r;
        }
        public static string Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="Level03"||scene.isDirty)throw new Exception("Require saved Edit Level03");
            var world=GameObject.Find("_MirrorWorld").transform;var route=world.Find("Level03_Adult");if(world.Find(Root))throw new Exception("Door revision already installed");
            var doors=route.GetComponentsInChildren<LockedDoor>(true);if(doors.Length!=5)throw new Exception("Five doors required");
            var source=Source("SM_Bld_Door_02");var wall=Source("SM_Bld_Wall_Blank_01");var pillar=Source("SM_Bld_Pillar_Interior_01");
            var leafMat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/M_M_PolygonOffice_01_A_Near_Gate.mat");
            if(!leafMat)leafMat=doors[0].GetComponent<Renderer>().sharedMaterial;
            var wallMat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/M_PolygonOffice_01_A_Wall.mat");if(!wallMat)throw new Exception("Wall material missing");
            var root=new GameObject(Root).transform;root.SetParent(world,false);var report=new List<object>();
            foreach(var d in doors.OrderBy(v=>v.name))
            {
                var box=d.solidCollider as BoxCollider;if(!box)throw new Exception("Expected original box");var oldBounds=box.bounds;var before=EditorJsonUtility.ToJson(box);var filter=d.GetComponent<MeshFilter>();var oldMesh=AssetDatabase.GetAssetPath(filter.sharedMesh);
                float floor=d.name=="Door_D"?3.7f:d.name=="Door_E"?4.9f:0f;const float height=1.85f;float x=oldBounds.center.x;
                var center=box.center;center.y=box.transform.InverseTransformPoint(new Vector3(x,floor+height*.5f,40)).y;var size=box.size;size.y=height/Mathf.Abs(box.transform.lossyScale.y);box.center=center;box.size=size;Changed(box);
                filter.sharedMesh=Fit(source,new Bounds(new Vector3(x,floor+height*.5f,40.3f),new Vector3(.85f,height,.20f)),Quaternion.Euler(0,180,0),filter.transform,"OfficeLeaf_"+d.name);Changed(filter);
                var visual=d.GetComponent<Renderer>();visual.sharedMaterials=Enumerable.Repeat(leafMat,source.subMeshCount).ToArray();Changed(visual);
                var group=new GameObject(d.name+"_Architecture").transform;group.SetParent(root,false);
                float top=oldBounds.max.y;float upperHeight=top-floor-height;
                if(upperHeight>.02f){var upper=new Bounds(new Vector3(x,(floor+height+top)*.5f,40),new Vector3(.98f,upperHeight,2));var r=StaticPiece(group,wall,wallMat,upper,"OfficeHeader_"+d.name);var solid=r.gameObject.AddComponent<BoxCollider>();solid.center=r.transform.InverseTransformPoint(upper.center);solid.size=new Vector3(oldBounds.size.x,upperHeight,oldBounds.size.z);solid.sharedMaterial=box.sharedMaterial;}
                StaticPiece(group,pillar,wallMat,new Bounds(new Vector3(x-.46f,floor+height*.5f,40.20f),new Vector3(.07f,height,.28f)),"OfficeFrameLeft_"+d.name);
                StaticPiece(group,pillar,wallMat,new Bounds(new Vector3(x+.46f,floor+height*.5f,40.20f),new Vector3(.07f,height,.28f)),"OfficeFrameRight_"+d.name);
                StaticPiece(group,pillar,wallMat,new Bounds(new Vector3(x,floor+height+.035f,40.18f),new Vector3(.99f,.07f,.28f)),"OfficeFrameTop_"+d.name);
                report.Add(new{path=PathOf(d.transform),floor,height,visualWidth=.85f,originalBox=before,updatedBox=EditorJsonUtility.ToJson(box),oldMesh,newMesh=AssetDatabase.GetAssetPath(filter.sharedMesh),staticHeaderHeight=upperHeight,collisionWidthRetained=oldBounds.size.x,bindingsRetained=true});
            }
            string prefab="Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty/Sections/PF_OfficeDoorArchitecture.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject,prefab,InteractionMode.AutomatedAction);foreach(var guid in AssetDatabase.FindAssets("OfficeLeaf_ t:Mesh",new[]{Art+"/Meshes"}))AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
            EditorSceneManager.MarkSceneDirty(scene);System.IO.File.WriteAllText("Documentation/Verification/AdultOfficeDetail_20261027/DoorInstall.json",JsonConvert.SerializeObject(report,Formatting.Indented));
            return "Five office doors resized to 1.85m x .85m; original plate bindings and .3m gate thickness retained. Five visible static headers preserve the route. Scene unsaved for review.";
        }
    }
}

