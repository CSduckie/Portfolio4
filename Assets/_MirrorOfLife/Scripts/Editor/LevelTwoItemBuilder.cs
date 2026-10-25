using System;
using UnityEditor;
using UnityEngine;
namespace MirrorOfLife.Editor
{
    public static partial class LevelTwoBuilder
    {
        static partial void BuildSuitcase(Transform room)
        {
            string prefabPath = PrefabFolder + "/PF_PortableSuitcase.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<PortableSuitcase>(prefabPath);
            if (asset == null)
            {
                var temporary = new GameObject("PF_PortableSuitcase", typeof(BoxCollider), typeof(PortableSuitcase));
                var suitcase = temporary.GetComponent<PortableSuitcase>();
                suitcase.solid = temporary.GetComponent<BoxCollider>();
                suitcase.solid.size = suitcase.closedSize;
                var closed = Point("ClosedVisual", temporary.transform, Vector3.zero);
                Cube("Shell", closed, Vector3.zero, suitcase.closedSize, blue, false);
                Cube("Handle", closed, new Vector3(0,.54f,0), new Vector3(.55f,.2f,.14f), dark, false);
                var open = Point("OpenVisual", temporary.transform, Vector3.zero);
                Cube("LeftHalf", open, new Vector3(-1.125f,0,0), new Vector3(2.25f,.16f,1.8f), blue, false);
                Cube("RightHalf", open, new Vector3(1.125f,0,0), new Vector3(2.25f,.16f,1.8f), blue, false);
                Cube("Hinge", open, Vector3.zero, new Vector3(.055f,.17f,1.81f), white, false);
                open.gameObject.SetActive(false);
                suitcase.closedVisuals = new[] { closed.gameObject };
                suitcase.openVisuals = new[] { open.gameObject };
                asset = PrefabUtility.SaveAsPrefabAsset(temporary,prefabPath).GetComponent<PortableSuitcase>();
                UnityEngine.Object.DestroyImmediate(temporary);
            }
            var controller = session.gameObject.AddComponent<SuitcaseController>();
            controller.session = session; controller.suitcasePrefab = asset;
            controller.maxHoldDistance = 5.5f; session.suitcase = controller;
            var pickup = Point("SuitcasePickup", room.Find("StudentSupplies"), new Vector3(7,.45f,.9f)).gameObject;
            var collider = pickup.AddComponent<BoxCollider>(); collider.size = new Vector3(1.2f,.8f,.7f);
            Cube("Shell",pickup.transform,Vector3.zero,new Vector3(1.2f,.7f,.7f),blue,false);
            Cube("Handle",pickup.transform,new Vector3(0,.45f,0),new Vector3(.45f,.2f,.12f),dark,false);
            var prop = pickup.AddComponent<LabInteractable>(); prop.session=session;prop.kind=InteractionKind.Acquire;
            prop.itemId="suitcase";prop.displayName="Pick up suitcase";prop.ageMask=2;
            prop.visual=pickup.GetComponentInChildren<Renderer>();prop.stageLinks=Array.Empty<WorldLink>();
            PrefabUtility.SaveAsPrefabAsset(pickup,PrefabFolder+"/PF_SuitcasePickup.prefab");
            Label("SuitcaseHint",lower,new Vector3(1.6f,4.1f,1),"V / SUITCASE    E / LIFT\nWASD / MOVE    F / UNFOLD",.035f);
        }
    }
}
