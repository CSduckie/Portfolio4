using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    public static partial class LevelThreeBuilder
    {
        // Updates only the suitcase/removed-entrance flow. Never rebuilds the authored terrain.
        [MenuItem("Mirror of Life/Revise Adult Suitcase Inventory")]
        public static void ReviseSuitcaseInventory()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play and wait for compilation first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Open Level03 before applying its suitcase revision.");
            var session = Components<GameSession>(scene).Single();
            var owner = session.adultSuitcase;
            var route = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld")
                .transform.Find("Level03_Adult");
            var bags = Components<AdultWorkSuitcase>(scene).Where(b => b.owner == owner).ToArray();
            var bag = owner.inventorySuitcase != null ? owner.inventorySuitcase :
                bags.FirstOrDefault(b => b.name == "WorkSuitcase_A");
            if (bag == null) throw new InvalidOperationException("The authored suitcase is missing.");
            var pickup = Components<LabInteractable>(scene).Single(p => p.name == "SuitcasePickup");
            if (route.GetComponentsInChildren<Transform>(true).Any(t => t.name == "CompanyDoor"))
                throw new InvalidOperationException("This revision expects the user's company door removal.");

            // Keep the existing suitcase artwork, but store one inactive instance outside every gate.
            bag.gameObject.SetActive(false);
            bag.name = "WorkSuitcase_Inventory";
            bag.transform.SetParent(route, false);
            bag.transform.localPosition = Vector3.zero;
            owner.inventorySuitcase = bag;
            foreach (var extra in bags) if (extra != bag) UnityEngine.Object.DestroyImmediate(extra.gameObject);
            ConfigureAdultSuitcasePickup(pickup, owner);

            foreach (var entrance in Components<AdultCompanyEntrance>(scene))
                UnityEngine.Object.DestroyImmediate(entrance.gameObject);
            foreach (var text in route.GetComponentsInChildren<TextMesh>(true))
            {
                if (text.name == "CompanyHint") UnityEngine.Object.DestroyImmediate(text.gameObject);
                else if (text.name == "GateHint")
                    text.text = text.transform.parent.name.Replace("Gate_", "GATE ")
                        + " / PLACE YOUR SUITCASE ON BUTTON\nV / TAKE OUT OR RECALL AFTER CROSSING";
            }
            foreach (var goal in Components<AdultLevelGoal>(scene))
                goal.requiredPuzzleIds = goal.requiredPuzzleIds.Where(id => id != "adult_company_entry").ToArray();
            foreach (var text in Components<TextMesh>(scene))
                if (text.name == "SuppliesHint")
                    text.text = "MOUSE / BOOK / WORK FILES\nSUITCASE ON THE FLOOR / E TO PICK UP";
            session.sideInteractor.targets = route.GetComponentsInChildren<SideInteractable>(true);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the suitcase revision.");
            Selection.activeGameObject = pickup.gameObject;
            Debug.Log("Level03 suitcase revision saved: one room pickup and one stored suitcase, no preplaced gate luggage.");
        }
    }
}
