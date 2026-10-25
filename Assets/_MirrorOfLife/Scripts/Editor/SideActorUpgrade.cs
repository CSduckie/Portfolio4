using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife.Editor
{
    public static class SideActorUpgrade
    {
        const string Root=FoundationBuilder.Root;
        const string MaterialPath=Root+"/Art/PhysicsMaterials/PM_Character_NoFriction.physicMaterial";
        const string MeshPath=Root+"/Art/Meshes/Mesh_JayCapsule.asset";
        public static void Apply(GameSession session)
        {
            if(Application.isPlaying || session==null) throw new InvalidOperationException("An editable TestScene is required.");
            EnsureFolder(Root+"/Art/PhysicsMaterials");
            var material=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MaterialPath);
            if(material==null)
            {
                material=new PhysicsMaterial("PM_Character_NoFriction");
                AssetDatabase.CreateAsset(material,MaterialPath);
            }
            material.staticFriction=0;material.dynamicFriction=0;material.bounciness=0;
            material.frictionCombine=PhysicsMaterialCombine.Minimum;material.bounceCombine=PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);
            var controller=session.side.GetComponent<CharacterController>();
            var mesh=BuildCapsule(controller.height,controller.radius);
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if(saved==null) {saved=mesh;AssetDatabase.CreateAsset(saved,MeshPath);}
            else {EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
            string path=Root+"/Prefabs/Player/PF_Jay.prefab";
            var contents=PrefabUtility.LoadPrefabContents(path);
            try {Configure(contents,material,saved);PrefabUtility.SaveAsPrefabAsset(contents,path);}
            finally {PrefabUtility.UnloadPrefabContents(contents);}
            Configure(session.side.gameObject,material,saved);
            EditorUtility.SetDirty(session.tuning);
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);AssetDatabase.SaveAssets();
        }
        private static void Configure(GameObject actor,PhysicsMaterial material,Mesh mesh)
        {
            var controller=actor.GetComponent<CharacterController>();controller.sharedMaterial=material;
            var body=actor.transform.Find("Body");
            body.GetComponent<MeshFilter>().sharedMesh=mesh;
            body.localPosition=controller.center;body.localRotation=Quaternion.identity;body.localScale=Vector3.one;
            var visual=body.GetComponent<Renderer>();visual.shadowCastingMode=ShadowCastingMode.Off;visual.receiveShadows=false;
            var head=actor.transform.Find("Head");if(head!=null) head.gameObject.SetActive(false);
            Record(controller);Record(body);Record(body.GetComponent<MeshFilter>());Record(visual);
            if(head!=null) Record(head.gameObject);
        }
        // A true capsule matches the controller's radius and straight section without scaling spherical caps.
        private static Mesh BuildCapsule(float height,float radius)
        {
            int sides=24,capRings=8;
            float halfStraight=Mathf.Max(0,height*0.5f-radius);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
            for(int half=0;half<2;half++)
            for(int ring=0;ring<=capRings;ring++)
            {
                float phi=half==0 ? -Mathf.PI*0.5f+ring*Mathf.PI*0.5f/capRings : ring*Mathf.PI*0.5f/capRings;
                float y=(half==0?-halfStraight:halfStraight)+Mathf.Sin(phi)*radius;
                float width=Mathf.Cos(phi)*radius;
                for(int side=0;side<=sides;side++)
                {
                    float theta=side*Mathf.PI*2/sides;
                    vertices.Add(new Vector3(Mathf.Cos(theta)*width,y,Mathf.Sin(theta)*width));
                    normals.Add(new Vector3(Mathf.Cos(theta)*Mathf.Cos(phi),Mathf.Sin(phi),Mathf.Sin(theta)*Mathf.Cos(phi)));
                    uv.Add(new Vector2((float)side/sides,(y+height*0.5f)/height));
                }
            }
            int rings=2*(capRings+1);var triangles=new List<int>();
            for(int ring=0;ring<rings-1;ring++)
            for(int side=0;side<sides;side++)
            {
                int a=ring*(sides+1)+side,b=a+1,c=a+sides+1,d=c+1;
                triangles.Add(a);triangles.Add(c);triangles.Add(b);
                triangles.Add(b);triangles.Add(c);triangles.Add(d);
            }
            var mesh=new Mesh {name="Mesh_JayCapsule"};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds();return mesh;
        }
        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            int split=path.LastIndexOf('/');string parent=path.Substring(0,split);
            EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(split+1));
        }
        private static void Record(UnityEngine.Object target)
        {
            EditorUtility.SetDirty(target);
            if(PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
