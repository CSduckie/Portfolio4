using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultCheckpointAuditPlayTests
    {
        [UnityTest]
        public IEnumerator ResetWithSuitcaseOnCheckpointReturnsToClearGroundWithoutMovingTheSavedCheckpoint()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            var session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            var owner = session.adultSuitcase;
            var pickup = Object.FindFirstObjectByType<AdultSuitcasePickup>().GetComponent<LabInteractable>();
            Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
            var documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.itemId == "work_documents");
            Assert.IsTrue(documents.Interact(session.checkpoints.interactor));
            session.CompleteTransition(WorldMode.Side);
            var checkpoint = Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None)
                .Single(value => value.name == "Checkpoint_AfterStep");
            session.side.Teleport(checkpoint.RespawnPosition);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            checkpoint.Evaluate();
            Vector3 saved = session.checkpoints.CurrentPosition;
            Assert.AreEqual(checkpoint.RespawnPosition, saved);
            session.side.Teleport(saved + Vector3.right * 1.2f);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(owner.TryDeploy(), "The checkpoint's clear right approach must allow suitcase deployment.");
            var bag = owner.inventorySuitcase;
            Assert.IsTrue(owner.TryMoveTo(new Vector3(saved.x, bag.transform.position.y, saved.z)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(saved.x, .4f, saved.z)));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 100; i++) bag.TickGravity(.01f);
            Assert.IsTrue(bag.IsSettled);
            yield return null;
            var actor = session.side.GetComponent<CharacterController>();
            Vector3 scale = actor.transform.lossyScale;
            float fullRadius = Mathf.Min(actor.bounds.extents.y,
                actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            float radius = fullRadius - .004f;
            float lineHalf = Mathf.Max(0, actor.bounds.extents.y - fullRadius);
            Vector3 savedCenter = actor.bounds.center + saved - actor.transform.position;
            Assert.That(Physics.OverlapCapsule(savedCenter + Vector3.up * lineHalf,
                savedCenter - Vector3.up * lineHalf, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore),
                Has.Member(bag.solid), "The authored checkpoint is really obstructed by the placed suitcase.");
            int respawns = session.checkpoints.RespawnCount;
            session.checkpoints.ResetCurrentPuzzle();
            Physics.SyncTransforms();
            Vector3 center = actor.bounds.center;
            var contacts = Physics.OverlapCapsule(center + Vector3.up * lineHalf,
                center - Vector3.up * lineHalf, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Assert.That(contacts, Has.No.Member(bag.solid), "R reset must not embed Jay in a legitimately placed suitcase.");
            Assert.AreEqual(saved, session.checkpoints.CurrentPosition, "The saved checkpoint remains authored.");
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "Puzzle reset is not a death.");
            Assert.IsTrue(owner.HasDeployed, "Reset must not confiscate the player's placed suitcase.");
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded);
            yield return null;
            Assert.AreEqual(saved, session.checkpoints.CurrentPosition);
            Assert.AreEqual(saved.z, session.side.transform.position.z, .001f);
            Assert.IsTrue(session.State.CanUse("suitcase")); Assert.IsTrue(owner.IsCollected);
        }
    }
}
