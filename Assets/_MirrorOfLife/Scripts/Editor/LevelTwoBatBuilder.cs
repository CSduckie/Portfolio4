using System;
using UnityEditor;
using UnityEngine;
namespace MirrorOfLife.Editor
{
    public static partial class LevelTwoBuilder
    {
        static partial void BuildBat(Transform room, LockedDoor door)
        {
            var controller = session.gameObject.AddComponent<BatController>();
            controller.session = session; controller.range = 8; controller.strikeMaterial = amber;
            var root = Point("BaseballBat", room.Find("StudentSupplies"), new Vector3(6.95f, 1.42f, 2.75f));
            var collider = root.gameObject.AddComponent<BoxCollider>(); collider.size = new Vector3(1.15f, .2f, .2f);
            Cube("Grip", root, new Vector3(-.34f,0,0), new Vector3(.45f,.12f,.12f), dark, false);
            var barrel = Cube("Barrel", root, new Vector3(.2f,0,0), new Vector3(.65f,.2f,.2f), amber, false);
            var prop = root.gameObject.AddComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Acquire; prop.ageMask = 2;
            prop.itemId = "baseball_bat"; prop.displayName = "Pick up baseball bat";
            prop.visual = barrel.GetComponent<Renderer>(); prop.stageLinks = Array.Empty<WorldLink>();
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabFolder + "/PF_BaseballBatPickup.prefab");
            var hitRoot = Point("Diamond_HitSwitch", route, new Vector3(LowerStart + 41.55f, 3.42f, 0));
            var diamond = Cube("Diamond", hitRoot, Vector3.zero, new Vector3(.4f,.4f,.7f), red);
            diamond.transform.localRotation = Quaternion.Euler(0,0,45);
            var target = hitRoot.gameObject.AddComponent<HitSwitch>();
            target.session=session; target.doors=new[]{door};target.targetCollider=diamond.GetComponent<Collider>();
            target.visual=diamond.GetComponent<Renderer>();
            PrefabUtility.SaveAsPrefabAsset(hitRoot.gameObject, PrefabFolder + "/PF_RemoteHitSwitch.prefab");
            Label("StrikeHint", route, new Vector3(LowerStart + 37.5f, 5.8f, 1), "BAT EXTENDS E / SWITCH REACH", .035f);
        }
    }
}
