using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class BatStrikePlayTests
    {
        private GameSession session;
        private BatController bat;
        private HitSwitch target;
        private LockedDoor door;
        private Vector3 origin;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = false;
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1000, 0, 40));
            origin = session.side.transform.position + Vector3.up * .8f;
            bat = session.gameObject.AddComponent<BatController>();
            bat.session = session; bat.showStrike = false; bat.enabled = false;
            var leaf = Cube("RemoteHitDoor", origin + Vector3.right * 12, new Vector3(.3f, 2, 2));
            door = leaf.AddComponent<LockedDoor>(); door.session = session;
            var diamond = Cube("RemoteHitTarget", origin + Vector3.right * 4, Vector3.one * .4f);
            target = diamond.AddComponent<HitSwitch>();
            target.session = session; target.doors = new[] { door };
            Physics.SyncTransforms();
        }

        private GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.position = position; go.transform.localScale = size;
            return go;
        }

        [UnityTest] public IEnumerator DedicatedOwnedBatStrikeOpensSwitchImmediatelyAndPermanently()
        {
            Assert.IsFalse(bat.TryStrike(target.transform.position), "The 3D bat must first be acquired.");
            session.State.Acquire(bat.itemId);
            Assert.IsFalse(target.TryReceiveHit(bat), "A direct call outside an actual cast cannot forge a hit.");
            session.side.Teleport(target.transform.position - Vector3.up * .8f);
            Physics.SyncTransforms();
            yield return null;
            Assert.IsFalse(target.IsOn, "Ordinary player contact must not activate this mechanism.");
            session.side.Teleport(origin - Vector3.up * .8f);
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.AreEqual(target.targetCollider, bat.LastHit);
            Assert.IsTrue(target.IsOn, "The remote strike is immediate; it never waits for a flying ball.");
            Assert.IsTrue(door.IsOpen);
            bat.Tick(bat.cooldown + .01f);
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.IsTrue(target.IsOn); Assert.IsTrue(door.IsOpen);
            Assert.IsFalse(target.TryReceiveHit(bat));
        }

        [UnityTest] public IEnumerator SolidWallBlocksButOrdinaryTriggerDoesNotBlockRemoteHit()
        {
            session.State.Acquire(bat.itemId);
            var blocker = Cube("WallBeforeTarget", origin + Vector3.right * 2, new Vector3(.05f, 2, 2));
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.AreEqual(blocker.GetComponent<Collider>(), bat.LastHit);
            Assert.IsFalse(target.IsOn); Assert.IsFalse(door.IsOpen);
            blocker.GetComponent<Collider>().isTrigger = true;
            bat.Tick(bat.cooldown + .01f);
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.AreEqual(target.targetCollider, bat.LastHit);
            Assert.IsTrue(target.IsOn);
            yield return null;
        }

        [UnityTest] public IEnumerator RangeCooldownAndRoomFreezeAreEnforced()
        {
            session.State.Acquire(bat.itemId);
            target.transform.position = origin + Vector3.right * (bat.range + 1);
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.IsFalse(target.IsOn);
            Assert.IsFalse(bat.TryStrike(target.transform.position), "Strikes cannot bypass the cooldown.");
            float remaining = bat.CooldownRemaining;
            session.State.Mode = WorldMode.Room;
            bat.Tick(2);
            Assert.AreEqual(remaining, bat.CooldownRemaining, .0001f);
            Assert.IsFalse(bat.TryStrike(target.transform.position));
            session.State.Mode = WorldMode.Side;
            bat.Tick(bat.cooldown + .01f);
            target.transform.position = origin + Vector3.right * 4;
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.IsTrue(target.IsOn);
            yield return null;
        }

        [UnityTest] public IEnumerator ClosestTargetWinsAndOriginInsideWallCannotBypassOcclusion()
        {
            session.State.Acquire(bat.itemId);
            var nearerObject = Cube("NearestTarget", origin + Vector3.right * 2, Vector3.one * .3f);
            var nearer = nearerObject.AddComponent<HitSwitch>();
            nearer.session = session; nearer.doors = new[] { door };
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.IsTrue(nearer.IsOn); Assert.IsFalse(target.IsOn);
            nearer.targetCollider.enabled = false;
            Cube("WallAtOrigin", origin, Vector3.one * .25f);
            bat.Tick(bat.cooldown + .01f);
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(target.transform.position));
            Assert.AreEqual("WallAtOrigin", bat.LastHit.name);
            Assert.IsFalse(target.IsOn);
            yield return null;
        }
    }
}
