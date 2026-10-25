using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class BubblePlayTests
    {
        private GameSession session;
        private BubbleController bubbles;
        private BubbleTuning originalTuning,temporaryTuning;
        private GameObject fixture;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        private const float PlaneZ=70f;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene"); yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            session.room.enabled=false;session.side.enabled=false;
            bubbles=session.bubbles;Assert.IsNotNull(bubbles);Assert.IsNotNull(bubbles.bubblePrefab);
            bubbles.enabled=false; originalTuning=bubbles.tuning;
            temporaryTuning=Object.Instantiate(originalTuning);bubbles.tuning=temporaryTuning;
            temporaryTuning.useCooldown=0;temporaryTuning.popOnTerrain=false;
            temporaryTuning.lifetimeSeconds=3;temporaryTuning.radius=0.5f;
            fixture=new GameObject("Bubble_TestFixture");
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Floor";floor.transform.SetParent(fixture.transform);
            floor.transform.position=new Vector3(0,-0.5f,PlaneZ);floor.transform.localScale=new Vector3(30,1,4);
            session.State.Mode=WorldMode.Side;session.RestoreWorldView();
            session.side.Teleport(new Vector3(0,0.06f,PlaneZ));
            session.checkpoints.SetCheckpoint(new Vector3(0,0.06f,PlaneZ),"bubble_fixture");
            Physics.SyncTransforms();
            keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectKeyboard;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(bubbles!=null) {bubbles.ClearBubble();bubbles.tuning=originalTuning;}
            if(temporaryTuning!=null) Object.Destroy(temporaryTuning);
            if(fixture!=null) Object.Destroy(fixture);yield return null;
        }
        private void PushInput()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic) {keyboard.MakeCurrent();inputFrames++;}
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys=(Key[])keys.Clone();int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
            requestedKeys=new Key[0];target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private void Acquire() {Assert.IsTrue(session.State.Acquire("bubble_wand"));}
        private void AssertMounted()
        {
            Assert.IsTrue(bubbles.IsCarrying);Assert.IsNotNull(bubbles.ActiveBubble);Assert.IsTrue(bubbles.ActiveBubble.IsAlive);
            var actor=session.side.GetComponent<CharacterController>();
            Bounds bounds=actor.bounds;var bubble=bubbles.ActiveBubble;
            Assert.Less(Vector3.Distance(bounds.center,bubble.transform.position),0.003f);
            Assert.Less(Vector3.Distance(bubbles.PlayerCenter,bubble.transform.position),0.003f);
            Assert.Greater(bubble.WorldRadius,temporaryTuning.radius,"A small configured radius must expand to surround the child.");
            for(int x=-1;x<=1;x+=2)
            for(int y=-1;y<=1;y+=2)
            for(int z=-1;z<=1;z+=2)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z));
                Assert.LessOrEqual(Vector3.Distance(corner,bubble.transform.position),bubble.WorldRadius+0.003f,
                    "The actual sphere must enclose the complete capsule, including its ends and sides.");
            }
            Physics.SyncTransforms();Assert.IsNotNull(bubble.solid);Assert.IsTrue(bubble.solid.enabled);
            Assert.Less(Vector3.Distance(bounds.center,bubble.solid.bounds.center),0.005f);
            Assert.Less(Vector3.Distance(Vector3.one*bubble.WorldRadius*2,bubble.solid.bounds.size),0.01f);
        }
        [UnityTest] public IEnumerator ChildGeneratesBubbleAroundCapsuleAndSteersUpWithoutAnyJump()
        {
            Acquire();Assert.IsTrue(bubbles.TryUse());AssertMounted();
            Vector3 before=session.side.transform.position;
            Assert.IsFalse(session.side.TryJump());Assert.AreEqual(0,session.side.Air.JumpsUsed);
            for(int i=0;i<10;i++) session.side.Tick(1,false,0.02f);
            Vector3 after=session.side.transform.position;
            Assert.AreEqual(temporaryTuning.horizontalSpeed*0.2f,after.x-before.x,0.025f);
            Assert.AreEqual(temporaryTuning.riseSpeed*0.2f,after.y-before.y,0.025f);
            AssertMounted();Assert.AreEqual(0,session.side.Air.JumpsUsed);
            float x=after.x;for(int i=0;i<5;i++) session.side.Tick(-1,false,0.02f);
            Assert.Less(session.side.transform.position.x,x-0.1f);yield return null;
        }
        [UnityTest] public IEnumerator NonDefaultLifetimeUpdatesVisibleCountdownAndBurstsAtZero()
        {
            Acquire();temporaryTuning.lifetimeSeconds=0.7f;temporaryTuning.riseSpeed=0;
            Assert.IsTrue(bubbles.TryUse());var bubble=bubbles.ActiveBubble;
            Assert.AreEqual(0.7f,bubble.RemainingSeconds,0.001f);Assert.IsNotNull(bubble.countdown);
            session.side.Tick(0,false,0.2f);
            Assert.AreEqual(0.5f,bubble.RemainingSeconds,0.001f);Assert.AreEqual("0.5",bubble.countdown.text);
            session.side.Tick(0,false,0.51f);
            Assert.IsFalse(bubbles.IsCarrying);Assert.IsNull(bubbles.ActiveBubble);Assert.IsFalse(bubble.IsAlive);
            Assert.AreEqual(0,bubble.RemainingSeconds,0.001f);Assert.IsFalse(bubble.solid.enabled);
            float before=session.side.transform.position.y;
            session.side.Tick(0,false,0.1f);Assert.Less(session.side.transform.position.y,before);
            Assert.Less(session.side.VerticalSpeed,0);
            yield return null;
        }
        [UnityTest] public IEnumerator RepeatedUseDestroysOldBubbleAndKeepsOneWithoutExtraMidairLift()
        {
            Acquire();Assert.IsTrue(bubbles.TryUse());var previous=bubbles.ActiveBubble;
            session.side.Tick(0,false,0.3f);
            Vector3 before=session.side.transform.position;
            Assert.IsTrue(bubbles.TryUse());var replacement=bubbles.ActiveBubble;
            Assert.AreNotSame(previous,replacement);Assert.IsFalse(previous.IsAlive);
            Assert.AreEqual(temporaryTuning.lifetimeSeconds,replacement.RemainingSeconds,0.001f);
            Assert.Less(Vector3.Distance(before,session.side.transform.position),0.01f,"Replacing a bubble in the air cannot lift Jay again.");
            AssertMounted();yield return null;
            Assert.AreEqual(1,Object.FindObjectsByType<BubblePlatform>(FindObjectsSortMode.None).Count(b=>b.IsAlive));
        }
        [UnityTest] public IEnumerator RealFUsesAndReplacesTheWandWhileELeavesTheBubbleUnchanged()
        {
            Acquire();bubbles.enabled=true;
            yield return Press(Key.F);AssertMounted();var first=bubbles.ActiveBubble;
            yield return Press(Key.E);Assert.AreSame(first,bubbles.ActiveBubble);
            yield return Press(Key.F);AssertMounted();Assert.AreNotSame(first,bubbles.ActiveBubble);
            Assert.AreEqual(1,Object.FindObjectsByType<BubblePlatform>(FindObjectsSortMode.None).Count(b=>b.IsAlive));
        }
        [UnityTest] public IEnumerator MissingDeliveredOrWrongWorldAndAgeCannotUseTheWand()
        {
            Assert.IsFalse(bubbles.TryUse());Assert.IsNull(bubbles.ActiveBubble);
            Acquire();session.State.Mode=WorldMode.Room;Assert.IsFalse(bubbles.TryUse());
            session.State.Mode=WorldMode.Side;Assert.IsTrue(bubbles.TryUse());
            Assert.IsTrue(session.State.Deliver("bubble_wand"));bubbles.enabled=true;session.Notify();yield return null;
            Assert.IsFalse(bubbles.IsCarrying);Assert.IsFalse(bubbles.TryUse());
            Assert.IsTrue(session.Advance(LifeAge.Child,"bubble_age_test"));
            bubbles.itemId="owned_age_test_wand";Assert.IsTrue(session.State.Acquire(bubbles.itemId));
            Assert.IsFalse(bubbles.TryUse());Assert.IsNull(bubbles.ActiveBubble);
        }
        [UnityTest] public IEnumerator MenuAndBothMirrorTransitionsFreezeBubbleAndResumeOnReentry()
        {
            Acquire();Assert.IsTrue(bubbles.TryUse());var bubble=bubbles.ActiveBubble;
            Vector3 feet=session.side.transform.position,center=bubble.transform.position;
            float remaining=bubble.RemainingSeconds;
            yield return Press(Key.Escape);Assert.IsTrue(session.MenuOpen);
            bubbles.Tick(1,0.5f);yield return new WaitForSeconds(0.12f);
            Assert.AreEqual(remaining,bubble.RemainingSeconds,0.001f);
            Assert.Less(Vector3.Distance(feet,session.side.transform.position),0.001f);
            yield return Press(Key.Escape);Assert.IsFalse(session.MenuOpen);
            session.EnterRoom();Assert.IsTrue(session.IsTransitioning);
            bubbles.Tick(1,0.4f);Assert.AreEqual(remaining,bubble.RemainingSeconds,0.001f);
            yield return WaitForCrossing();Assert.AreEqual(WorldMode.Room,session.State.Mode);
            bubbles.Tick(-1,0.4f);Assert.AreSame(bubble,bubbles.ActiveBubble);
            Assert.AreEqual(remaining,bubble.RemainingSeconds,0.001f);
            Assert.Less(Vector3.Distance(center,bubble.transform.position),0.001f);
            session.EnterSide();Assert.IsTrue(session.IsTransitioning);
            bubbles.Tick(1,0.4f);yield return WaitForCrossing();
            Assert.AreEqual(remaining,bubble.RemainingSeconds,0.001f);
            session.side.Tick(1,false,0.1f);
            Assert.AreEqual(remaining-0.1f,bubble.RemainingSeconds,0.001f);
            Assert.Greater(session.side.transform.position.x,feet.x+0.1f);
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        [UnityTest] public IEnumerator ExpiringBubbleKeepsChildSafeFallLimitAndRespawnClearsIt()
        {
            Acquire();session.side.Teleport(new Vector3(0,2.5f,PlaneZ));
            temporaryTuning.lifetimeSeconds=0.15f;temporaryTuning.riseSpeed=0.5f;
            Assert.IsTrue(bubbles.TryUse());session.side.Tick(0,false,0.1f);
            Assert.GreaterOrEqual(session.side.Air.PeakFeetY,2.54f);
            int before=session.checkpoints.RespawnCount;
            for(int i=0;i<100 && session.checkpoints.RespawnCount==before;i++) session.side.Tick(0,false,0.02f);
            Assert.Greater(session.checkpoints.RespawnCount,before);
            Assert.IsFalse(bubbles.IsCarrying);Assert.IsNull(bubbles.ActiveBubble);
            Assert.Less(Vector3.Distance(session.checkpoints.CurrentPosition,session.side.transform.position),0.02f);
            Assert.AreEqual(0,session.side.Air.JumpsUsed);yield return null;
        }
        [UnityTest] public IEnumerator RespawnAndPuzzleResetClearBubbleAndPreserveDeliveredItems()
        {
            Acquire();Assert.IsTrue(bubbles.TryUse());
            session.checkpoints.SetCheckpoint(new Vector3(2,0.06f,PlaneZ),"bubble_fixture");
            session.checkpoints.Respawn("Bubble fixture respawn");
            Assert.IsNull(bubbles.ActiveBubble);Assert.IsFalse(bubbles.IsCarrying);
            Assert.Less(Vector3.Distance(session.side.transform.position,session.checkpoints.CurrentPosition),0.01f);
            Assert.IsTrue(bubbles.TryUse());session.State.Acquire("delivered_fixture");session.State.Deliver("delivered_fixture");
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsNull(bubbles.ActiveBubble);Assert.IsFalse(bubbles.IsCarrying);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("delivered_fixture"));
            Assert.AreEqual(LifeAge.Child,session.State.Age);yield return null;
        }

        [UnityTest] public IEnumerator WrappedSphereClearsGroundWithSmallLiftAndRemainsAroundTheCapsule()
        {
            Acquire();var actor=session.side.GetComponent<CharacterController>();
            float feet=session.side.transform.position.y;
            Assert.IsTrue(bubbles.TryUse());AssertMounted();var bubble=bubbles.ActiveBubble;
            float lift=session.side.transform.position.y-feet;
            Assert.GreaterOrEqual(lift,0);Assert.Less(lift,0.25f,"Creating a surrounding shell on level ground needs only a small clearance lift.");
            Assert.GreaterOrEqual(bubble.solid.bounds.min.y,0.02f);
            Assert.Less(bubble.solid.bounds.min.y,0.08f);
            Vector3 before=session.side.transform.position;
            session.side.Tick(1,false,0.15f);AssertMounted();
            Assert.AreEqual(temporaryTuning.horizontalSpeed*0.15f,session.side.transform.position.x-before.x,0.02f);
            Assert.AreEqual(temporaryTuning.riseSpeed*0.15f,session.side.transform.position.y-before.y,0.02f);
            Assert.AreEqual(0,session.side.Air.JumpsUsed);Assert.IsFalse(session.side.TryJump());
            yield return null;
        }
        private GameObject Obstacle(string name,Vector3 position,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(fixture.transform);
            go.transform.position=position;go.transform.localScale=size;go.layer=0;Physics.SyncTransforms();return go;
        }
        [UnityTest] public IEnumerator ShellRejectsTightSpacesAndBurstsAtItsOwnBoundaryBeforeTheCapsuleTouchesWall()
        {
            Acquire();var actor=session.side.GetComponent<CharacterController>();
            Vector3 before=session.side.transform.position;float radius=bubbles.RequiredRadius;
            var closeWall=Obstacle("ShellClearanceWall",new Vector3(radius*0.7f,3,PlaneZ),new Vector3(0.1f,6,4));
            Assert.Greater(closeWall.GetComponent<Collider>().bounds.min.x,actor.bounds.max.x);
            Assert.IsFalse(bubbles.TryUse());Assert.IsNull(bubbles.ActiveBubble);
            Assert.Less(Vector3.Distance(before,session.side.transform.position),0.005f);
            closeWall.SetActive(false);Physics.SyncTransforms();
            var ceiling=Obstacle("ShellClearanceCeiling",new Vector3(0,actor.bounds.max.y+0.18f,PlaneZ),new Vector3(3,0.12f,3));
            Assert.Greater(ceiling.GetComponent<Collider>().bounds.min.y,actor.bounds.max.y);
            Assert.IsFalse(bubbles.TryUse());Assert.IsNull(bubbles.ActiveBubble);
            Assert.Less(Vector3.Distance(before,session.side.transform.position),0.005f);
            ceiling.SetActive(false);Physics.SyncTransforms();
            var travelWall=Obstacle("ShellTravelWall",new Vector3(radius+1.2f,3,PlaneZ),new Vector3(0.2f,6,4));
            temporaryTuning.popOnTerrain=true;
            Assert.IsTrue(bubbles.TryUse());AssertMounted();var bubble=bubbles.ActiveBubble;
            int frames=0,respawns=session.checkpoints.RespawnCount;
            while(bubbles.IsCarrying && frames++<80) session.side.Tick(1,false,0.02f);
            Assert.Less(frames,80);Assert.IsFalse(bubbles.IsCarrying);Assert.IsFalse(bubble.IsAlive);
            Assert.Greater(travelWall.GetComponent<Collider>().bounds.min.x-actor.bounds.max.x,0.2f,
                "The surrounding bubble must contact terrain before the narrower character capsule.");
            Assert.AreEqual(respawns,session.checkpoints.RespawnCount);yield return null;
        }
        // Existing geometry/lifetime cases intentionally use zero cooldown. These cases exercise
        // the configured gameplay clock independently of rendered-frame duration.
        private void AssertCooldown(float remaining,float duration)
        {
            Assert.AreEqual(remaining,bubbles.CooldownRemaining,0.001f);
            Assert.AreEqual(duration,bubbles.CooldownDuration,0.001f);
            Assert.AreEqual(duration>0?remaining/duration:0,bubbles.CooldownNormalized,0.001f);
            Assert.AreEqual(remaining>0,bubbles.IsOnCooldown);
        }
        [UnityTest] public IEnumerator FourSecondCooldownSurvivesPopRespawnAndResetThenAllowsReuse()
        {
            temporaryTuning.useCooldown=4;Acquire();Assert.IsTrue(bubbles.TryUse());
            var first=bubbles.ActiveBubble;AssertCooldown(4,4);
            Assert.IsFalse(bubbles.TryUse());Assert.AreSame(first,bubbles.ActiveBubble);
            bubbles.TickCooldown(0.5f);AssertCooldown(3.5f,4);
            Assert.IsTrue(bubbles.TryPopBubble());Assert.IsNull(bubbles.ActiveBubble);
            Assert.IsTrue(first==null || !first.IsAlive);AssertCooldown(3.5f,4);
            session.checkpoints.Respawn("Cooldown survives respawn");AssertCooldown(3.5f,4);
            bubbles.TickCooldown(1);session.checkpoints.ResetCurrentPuzzle();AssertCooldown(2.5f,4);
            Assert.IsTrue(session.State.CanUse("bubble_wand"));
            // A Space pop also consumes the current frame; advance the frame before testing readiness.
            yield return null;
            bubbles.TickCooldown(2);AssertCooldown(0.5f,4);Assert.IsFalse(bubbles.TryUse());
            bubbles.TickCooldown(0.5f);AssertCooldown(0,4);
            Assert.IsTrue(bubbles.TryUse());AssertMounted();AssertCooldown(4,4);
        }
        [UnityTest] public IEnumerator CooldownAndPopInputFreezeInRoomMenuAndBothMirrorTransitions()
        {
            temporaryTuning.useCooldown=4;Acquire();Assert.IsTrue(bubbles.TryUse());
            var bubble=bubbles.ActiveBubble;bubbles.TickCooldown(1);AssertCooldown(3,4);
            yield return Press(Key.Escape);Assert.IsTrue(session.MenuOpen);
            Assert.IsFalse(session.SideRunning);Assert.IsFalse(bubbles.TryPopBubble());
            bubbles.TickCooldown(100);AssertCooldown(3,4);Assert.AreSame(bubble,bubbles.ActiveBubble);
            yield return Press(Key.Escape);Assert.IsFalse(session.MenuOpen);
            session.EnterRoom();Assert.IsTrue(session.IsTransitioning);
            Assert.IsFalse(bubbles.TryPopBubble());bubbles.TickCooldown(100);AssertCooldown(3,4);
            yield return WaitForCrossing();Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsTrue(session.tuning.pauseSideWorldInRoom);Assert.IsFalse(session.SideRunning);
            Assert.IsFalse(bubbles.TryPopBubble());bubbles.TickCooldown(100);AssertCooldown(3,4);
            session.EnterSide();Assert.IsTrue(session.IsTransitioning);
            Assert.IsFalse(bubbles.TryPopBubble());bubbles.TickCooldown(100);AssertCooldown(3,4);
            yield return WaitForCrossing();Assert.IsTrue(session.SideRunning);
            Assert.AreSame(bubble,bubbles.ActiveBubble);bubbles.TickCooldown(3);AssertCooldown(0,4);
            Assert.IsTrue(bubbles.TryUse());Assert.AreNotSame(bubble,bubbles.ActiveBubble);
        }
        [UnityTest] public IEnumerator MissingInventoryWrongWorldAndInsufficientShellSpaceNeverStartCooldown()
        {
            temporaryTuning.useCooldown=4;
            Assert.IsFalse(bubbles.TryUse());AssertCooldown(0,4);
            Acquire();session.State.Mode=WorldMode.Room;
            Assert.IsFalse(bubbles.TryUse());AssertCooldown(0,4);
            session.State.Mode=WorldMode.Side;session.RestoreWorldView();
            Vector3 before=session.side.transform.position;
            var wall=Obstacle("FailedUseCooldownWall",new Vector3(bubbles.RequiredRadius*0.7f,3,PlaneZ),
                new Vector3(0.1f,6,4));
            Assert.IsFalse(bubbles.TryUse());Assert.IsNull(bubbles.ActiveBubble);AssertCooldown(0,4);
            Assert.Less(Vector3.Distance(before,session.side.transform.position),0.005f);
            wall.SetActive(false);Physics.SyncTransforms();
            Assert.IsTrue(bubbles.TryUse());AssertMounted();AssertCooldown(4,4);yield return null;
        }
        [UnityTest] public IEnumerator RealSpacePopsCarriedBubbleAndResumesGravityWithoutJumpOrCooldownReset()
        {
            temporaryTuning.useCooldown=4;temporaryTuning.lifetimeSeconds=10;temporaryTuning.riseSpeed=0;
            Acquire();session.side.Teleport(new Vector3(0,2,PlaneZ));Assert.IsTrue(bubbles.TryUse());
            var bubble=bubbles.ActiveBubble;float feet=session.side.transform.position.y;
            Assert.IsFalse(session.side.TryJump());Assert.AreEqual(0,session.side.Air.JumpsUsed);
            bubbles.enabled=true;session.side.enabled=true;
            yield return Press(Key.Space);
            Assert.IsNull(bubbles.ActiveBubble);Assert.IsFalse(bubbles.IsCarrying);
            Assert.IsTrue(bubble==null || !bubble.IsAlive);
            Assert.AreEqual(0,session.side.Air.JumpsUsed);Assert.Less(session.side.VerticalSpeed,0);
            Assert.LessOrEqual(session.side.transform.position.y,feet+0.002f);
            Assert.IsTrue(bubbles.IsOnCooldown);Assert.Less(bubbles.CooldownRemaining,4);
            Assert.AreEqual(4,bubbles.CooldownDuration,0.001f);
        }
        [UnityTest] public IEnumerator SimultaneousSpaceAndFConsumePopWithoutCreatingReplacementOrJump()
        {
            // Zero cooldown makes F otherwise eligible, so this proves input priority rather than cooldown rejection.
            temporaryTuning.useCooldown=0;temporaryTuning.lifetimeSeconds=10;temporaryTuning.riseSpeed=0;
            Acquire();session.side.Teleport(new Vector3(0,2,PlaneZ));Assert.IsTrue(bubbles.TryUse());
            var bubble=bubbles.ActiveBubble;bubbles.enabled=true;session.side.enabled=true;
            yield return Press(Key.Space,Key.F);
            Assert.IsNull(bubbles.ActiveBubble);Assert.IsFalse(bubbles.IsCarrying);
            Assert.IsTrue(bubble==null || !bubble.IsAlive);
            Assert.AreEqual(0,Object.FindObjectsByType<BubblePlatform>(FindObjectsSortMode.None).Count(b=>b.IsAlive));
            Assert.AreEqual(0,session.side.Air.JumpsUsed);Assert.Less(session.side.VerticalSpeed,0);
            AssertCooldown(0,0);
        }
        [UnityTest] public IEnumerator InventoryHudReflectsPickupCooldownPauseAndDeliveryInTheSideWorld()
        {
            var canvasObject=new GameObject("Inventory_TestCanvas",typeof(RectTransform),typeof(Canvas));
            canvasObject.transform.SetParent(fixture.transform,false);
            canvasObject.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var hudObject=new GameObject("Inventory_TestHud",typeof(RectTransform),typeof(CanvasGroup));
            hudObject.transform.SetParent(canvasObject.transform,false);
            var hud=hudObject.AddComponent<InventoryHud>();hud.session=session;hud.Build();hud.Refresh();
            Assert.IsTrue(hud.IsVisible);Assert.AreEqual(0,hud.DisplayedItemCount);
            Assert.IsFalse(hud.IsDisplaying("bubble_wand"));
            Acquire();Assert.IsTrue(session.State.Acquire("test_token"));hud.Refresh();
            Canvas.ForceUpdateCanvases();
            var wandIcon=hud.GetComponentsInChildren<InventoryItemIcon>().Single(icon=>icon.ItemId=="bubble_wand");
            var iconRenderer=wandIcon.GetComponent<CanvasRenderer>();
            Assert.IsNotNull(iconRenderer,"The owned-item icon must have a CanvasRenderer to be visible.");
            Assert.IsNotNull(iconRenderer.GetMesh());
            Assert.Greater(iconRenderer.GetMesh().vertexCount,0,"The wand icon must submit visible UI geometry.");
            Assert.AreEqual(2,hud.DisplayedItemCount);Assert.AreEqual("bubble_wand",hud.DisplayedItemId(0));
            Assert.AreEqual("test_token",hud.DisplayedItemId(1));Assert.AreEqual("",hud.CooldownText("bubble_wand"));
            temporaryTuning.useCooldown=4;Assert.IsTrue(bubbles.TryUse());hud.Refresh();
            Assert.AreEqual("4.0s",hud.CooldownText("bubble_wand"));Assert.AreEqual(1,hud.CooldownFill("bubble_wand"),0.001f);
            bubbles.TickCooldown(2);hud.Refresh();
            Assert.AreEqual("2.0s",hud.CooldownText("bubble_wand"));Assert.AreEqual(0.5f,hud.CooldownFill("bubble_wand"),0.001f);
            yield return Press(Key.Escape);hud.Refresh();
            Assert.IsTrue(hud.IsVisible);Assert.AreEqual(hud.pausedAlpha,hudObject.GetComponent<CanvasGroup>().alpha,0.001f);
            bubbles.TickCooldown(20);hud.Refresh();Assert.AreEqual("2.0s",hud.CooldownText("bubble_wand"));
            yield return Press(Key.Escape);
            session.State.Mode=WorldMode.Room;hud.Refresh();Assert.IsFalse(hud.IsVisible);
            session.State.Mode=WorldMode.Side;hud.Refresh();Assert.IsTrue(hud.IsVisible);
            Assert.IsTrue(session.State.Deliver("bubble_wand"));bubbles.ClearBubble();hud.Refresh();
            Assert.AreEqual(1,hud.DisplayedItemCount);Assert.AreEqual("test_token",hud.DisplayedItemId(0));
            Assert.IsFalse(hud.IsDisplaying("bubble_wand"));Assert.AreEqual("",hud.CooldownText("bubble_wand"));
            Assert.AreEqual(0,hud.CooldownFill("bubble_wand"),0.001f);
        }

    }
}
