using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Scene integration: all terrain, weights, plates, doors and wind settings come
    // from Level02. Only the input/camera clocks are driven deterministically here.
    public sealed class LevelTwoMechanismPlayTests
    {
        private const float Step = .01f;
        private GameSession session;
        private RoomInteractor user;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level02");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            user = session.checkpoints.interactor;
            session.enabled = false; session.room.enabled = false; session.side.enabled = false;
            user.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            // The animation suite covers crossing interpolation. EnterSide/EnterRoom
            // still execute their production PrepareEntry/CommitEntry/clear paths.
            session.transition.enabled = false;
            session.presentation.enabled = false;
            var rig = session.presentation.cameraRig;
            if (rig != null)
            {
                rig.enabled = false;
                if (rig.sideBrain != null) rig.sideBrain.enabled = false;
                if (rig.roomBrain != null) rig.roomBrain.enabled = false;
            }
            foreach (var balance in Object.FindObjectsByType<BalancePlatform>(FindObjectsSortMode.None))
                balance.enabled = false;
        }

        private T Named<T>(string name) where T : Component
        {
            var value = Object.FindObjectsByType<T>(FindObjectsSortMode.None).SingleOrDefault(o => o.name == name);
            Assert.IsNotNull(value, "Level02 must contain " + name);
            return value;
        }

        private void Settle(Vector3 feet)
        {
            session.side.Teleport(feet + Vector3.up * .06f);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "The authored approach must support Jay at " + feet);
        }

        private void FaceMirror()
        {
            var mirror = session.projection.mirrorSurface;
            session.room.AdoptViewPose(mirror.position - mirror.forward * 3,
                Quaternion.LookRotation(mirror.forward, Vector3.up));
            session.roomCamera.transform.SetPositionAndRotation(session.room.view.position, session.room.view.rotation);
            session.presentation.SyncMirrorView(); Physics.SyncTransforms();
        }

        [UnityTest] public IEnumerator RoomInventoryWeightFallsOntoPressureAAndRecallKeepsDoorPermanentlyOpen()
        {
            var plate = Named<WeightedPressurePlate>("Pressure_A");
            var door = Named<LockedDoor>("Door_A");
            var owner = session.weights;
            Assert.IsNotNull(owner); Assert.IsNotNull(owner.weightPrefab);
            Assert.Less(Vector3.Distance(new Vector3(.96f,.52f,1.12f),owner.weightPrefab.size),.001f);
            Assert.AreEqual(owner.weightPrefab.size,owner.weightPrefab.solid.size);
            Assert.AreEqual(owner.weightPrefab.size,owner.weightPrefab.transform.Find("WeightBody").localScale);
            Assert.AreEqual(2f,owner.weightPrefab.weight.mass,.001f);
            Assert.GreaterOrEqual(owner.itemIds.Length, 1);
            string itemId = owner.itemIds[0];
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.itemId == itemId);
            Assert.AreEqual(InteractionKind.Acquire, pickup.kind);
            Assert.IsNotNull(pickup.GetComponent<StudentWeightRoomPickup>());
            Assert.IsFalse(session.projection.blocks.Contains(pickup.GetComponent<CarryableBlock>()), "The shared ejection helper must not make this a projected room block.");
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.IsTrue(pickup.Interact(user));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(itemId));
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(user.IsPlacing);
            Assert.IsTrue(user.gridPlacement == null || !user.gridPlacement.IsActive);
            Assert.AreEqual(1, owner.AvailableCount);
            Assert.IsTrue(plate.latch); Assert.IsFalse(plate.allowPlayer);
            Assert.That(plate.doors, Does.Contain(door)); Assert.IsFalse(door.IsOpen);

            FaceMirror(); session.EnterSide(); Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Vector3 sensor = plate.sensor.bounds.center;
            // Stand right of the pad: the left approach is too close to the tall step
            // for the full-size take-out sweep. The right approach is clear before the door.
            Settle(new Vector3(sensor.x + 1.25f, plate.transform.position.y, sensor.z));
            Assert.IsTrue(owner.TryDeploy()); var value = owner.HeldWeight;
            Assert.IsNotNull(value); Assert.AreEqual(itemId, value.ItemId); Assert.IsTrue(value.IsHeld);
            // Use the same swept movement API as WASD: first lift clear, then align over the real plate.
            Vector2 raised = new Vector2(value.transform.position.x, plate.sensor.bounds.max.y + 2.5f);
            MoveWeightTo(owner, raised);
            MoveWeightTo(owner, new Vector2(sensor.x, raised.y));
            Vector3 suspended = value.transform.position;
            owner.Tick(.5f); plate.Evaluate();
            Assert.Less(Vector3.Distance(suspended, value.transform.position), .001f);
            Assert.IsFalse(value.weight.ContributesWeight); Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(owner.TryPlace()); Assert.IsFalse(value.IsHeld);
            Assert.GreaterOrEqual(value.weight.EffectiveMass, plate.requiredMass);
            owner.Tick(.04f); Assert.Less(value.transform.position.y, suspended.y);
            Assert.Greater(value.solid.bounds.min.y, plate.sensor.bounds.max.y + 1);
            for (int i = 0; i < 400; i++) { owner.Tick(Step); plate.Evaluate(); }
            Assert.IsTrue(value.IsSettled);
            Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.IsLatched);
            Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);
            Assert.GreaterOrEqual(value.solid.bounds.min.y, plate.transform.position.y - .02f);
            Assert.LessOrEqual(value.solid.bounds.min.y, plate.sensor.bounds.max.y + .02f);

            Settle(new Vector3(sensor.x - 1.3f, plate.transform.position.y, sensor.z));
            Assert.IsTrue(owner.TryRecall(value)); plate.Evaluate();
            Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            Assert.IsFalse(plate.IsPressed); Assert.IsTrue(plate.IsLatched); Assert.IsTrue(door.IsOpen);
            session.EnterRoom(); Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(itemId));
            FaceMirror(); session.EnterSide(); plate.Evaluate();
            Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);
            session.checkpoints.ResetCurrentPuzzle(); plate.Evaluate();
            Assert.IsTrue(door.IsOpen, "Recall, room return and ordinary retry keep the permanently solved door open.");
            yield return null;
        }

        private void MoveWeightTo(WeightInventoryController owner, Vector2 target)
        {
            for (int guard = 0; guard < 250; guard++)
            {
                Vector2 delta = target - (Vector2)owner.HeldWeight.transform.position;
                if (delta.sqrMagnitude < .000001f) break;
                Assert.IsTrue(owner.TryMoveHeld(Vector2.ClampMagnitude(delta, .04f)),
                    "The authored approach must allow the inventory weight to move above Pressure_A.");
            }
            Assert.Less(Vector2.Distance(target, owner.HeldWeight.transform.position), .003f);
        }

        [UnityTest] public IEnumerator AuthoredDiamondParticipatesInEInteractionsWithoutResavingItsLegacyTargetList()
        {
            var target = Named<HitSwitch>("Diamond_HitSwitch");
            var door = Named<LockedDoor>("Door_F");
            var ground = Named<Collider>("Lower_Ground_04");
            var bat = session.GetComponent<BatController>();
            var interactor = session.sideInteractor;
            Assert.IsNotNull(interactor);
            Assert.That(interactor.targets, Does.Contain(target), "The legacy serialized list must register the bat switch at startup.");
            session.EnterSide();
            Vector3 aim = target.targetCollider.bounds.center;
            Settle(new Vector3(aim.x + 2.3f, ground.bounds.max.y, aim.z));
            Assert.IsFalse(interactor.InteractNearest());
            Assert.IsTrue(session.State.Acquire(bat.itemId));
            Assert.AreSame(target, interactor.RefreshTarget());
            Assert.IsTrue(interactor.CurrentTargetUsesBatReach);
            Assert.IsTrue(interactor.InteractNearest());
            Assert.IsTrue(target.IsOn); Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(0, bat.CooldownRemaining);
            yield return null;
        }

        [UnityTest] public IEnumerator AuthoredDiamondCanBeAimedAtFromTheRightWithoutTheOverhangBlockingItsBatStrike()
        {
            var target = Named<HitSwitch>("Diamond_HitSwitch");
            var door = Named<LockedDoor>("Door_F");
            var ground = Named<Collider>("Lower_Ground_04");
            var overhang = Named<Collider>("Lower_Overhang_01");
            var bat = session.GetComponent<BatController>();
            Assert.IsNotNull(bat); Assert.That(target.doors, Does.Contain(door));
            Assert.IsTrue(session.State.Acquire(bat.itemId));
            session.EnterSide(); Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Vector3 aim = target.targetCollider.bounds.center;
            Settle(new Vector3(aim.x + 2.3f, ground.bounds.max.y, aim.z));
            Assert.Greater(session.side.transform.position.x, aim.x);
            Vector3 origin = session.side.transform.position + Vector3.up * bat.strikeHeight;
            Assert.Less(Vector3.Distance(origin, aim), bat.range);
            Assert.IsFalse(target.IsOn); Assert.IsFalse(door.IsOpen);
            session.sideCamera.transform.SetPositionAndRotation(
                new Vector3(session.side.transform.position.x + 2.4f, 3.2f, aim.z - 20), Quaternion.identity);
            session.presentation.SyncMirrorView();
            Vector3 viewport = session.sideCamera.WorldToViewportPoint(aim);
            Assert.That(viewport.x, Is.InRange(0f, 1f)); Assert.That(viewport.y, Is.InRange(0f, 1f));
            Assert.Greater(viewport.z, 0);
            // Follow the same camera ray -> side-plane point route as BatController.Update.
            Ray aimRay = session.sideCamera.ViewportPointToRay(viewport);
            var plane = new Plane(Vector3.forward, session.side.transform.position);
            float rayDistance; Assert.IsTrue(plane.Raycast(aimRay, out rayDistance));
            Assert.IsTrue(bat.TryStrike(aimRay.GetPoint(rayDistance)));
            Assert.AreNotEqual(overhang, bat.LastHit, "The authored overhang must leave a valid shot from the right.");
            Assert.AreEqual(target.targetCollider, bat.LastHit,
                "The actual cast must hit the diamond before any terrain or closed door.");
            Assert.IsTrue(target.IsOn); Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);
            var plate = Named<WeightedPressurePlate>("Pressure_OnBalance");
            Assert.That(plate.doors, Does.Contain(door));
            for (int i = 0; i < 10; i++) plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.IsTrue(door.IsOpen,
                "An empty latched plate must not close the door opened by the diamond.");
            session.EnterRoom(); session.EnterSide(); plate.Evaluate();
            Assert.IsTrue(target.IsOn); Assert.IsTrue(door.IsOpen);
            yield return null;
        }

        [UnityTest] public IEnumerator LightingGrassBesideTheBalanceLetsJayRideWindOntoTheFourPointFiveMetrePillar()
        {
            var grass = Named<BurnableGrass>("Grass_02");
            var balance = Named<BalancePlatform>("Balance_02");
            Bounds pan = balance.rightSurface.bounds;
            Bounds pillar = Named<Collider>("Upper_Pillar_03").bounds;
            Bounds floor = Named<Collider>("Upper_Ground_06").bounds;
            Assert.AreEqual(4.5f, pillar.max.y - floor.max.y, .01f);
            Assert.Greater(pillar.min.x, grass.transform.position.x);
            Assert.IsTrue(session.State.Acquire(grass.itemId));
            session.EnterSide(); Assert.AreEqual(WorldMode.Side, session.State.Mode);
            // The drawing places the pan above the grass: ignite from its side, jump
            // above the pan edge, then enter the rising column. Do not fly through it.
            Settle(new Vector3(pan.min.x - .45f, floor.max.y, grass.transform.position.z));
            Assert.IsFalse(grass.ContainsPlayer());
            session.sideInteractor.RefreshTargets();
            Assert.AreSame(grass, session.sideInteractor.RefreshTarget());
            Assert.IsTrue(session.sideInteractor.InteractNearest()); Assert.IsTrue(grass.IsBurning);
            Assert.IsTrue(session.side.TryJump());
            bool secondJump = false, abovePan = false, rodeWind = false, crossing = false;
            float targetX = pillar.min.x + .7f;
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 650; i++)
            {
                if (!abovePan && !secondJump && session.side.VerticalSpeed <= 0 && !session.side.Grounded)
                { Assert.IsTrue(session.side.TryJump()); secondJump = true; }
                if (session.side.transform.position.y > pan.max.y + .18f) abovePan = true;
                if (session.side.transform.position.y >= pillar.max.y + .2f) crossing = true;
                if (grass.ContainsPlayer()) rodeWind = true;
                grass.Tick(Step);
                float desiredX = crossing ? targetX : grass.transform.position.x;
                float delta = desiredX - session.side.transform.position.x;
                session.side.Tick(abovePan && Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0, false, Step);
                if (crossing && session.side.Grounded && Mathf.Abs(session.side.transform.position.x - targetX) < .15f) break;
            }
            Assert.IsTrue(abovePan); Assert.IsTrue(rodeWind); Assert.IsTrue(crossing);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "This must be physical traversal, never a respawn shortcut.");
            Assert.IsTrue(session.side.Grounded); Assert.IsTrue(grass.IsBurning, "The authored eight-second duration must allow this route.");
            Assert.AreEqual(targetX, session.side.transform.position.x, .15f);
            Assert.AreEqual(pillar.max.y, session.side.transform.position.y, .12f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(grass.itemId));
            yield return null;
        }
    }
}
