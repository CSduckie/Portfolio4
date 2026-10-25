using UnityEngine;
namespace MirrorOfLife
{
    [DefaultExecutionOrder(-20)]
    public sealed class BubbleController : MonoBehaviour
    {
        public GameSession session;
        public BubbleTuning tuning;
        public BubblePlatform bubblePrefab;
        public Transform bubbleRoot;
        public string itemId="bubble_wand";
        public BubblePlatform ActiveBubble { get; private set; }
        public bool IsCarrying { get { return ActiveBubble!=null && ActiveBubble.IsAlive; } }
        public Vector3 PlayerCenter
        {
            get
            {
                var cc=PlayerController;
                return cc!=null?cc.bounds.center:transform.position;
            }
        }
        public float RequiredRadius { get { return tuning!=null?tuning.RadiusFor(PlayerController):0f; } }
        private CharacterController PlayerController
        {
            get { return session!=null && session.side!=null?session.side.GetComponent<CharacterController>():null; }
        }
        public float CooldownRemaining { get; private set; }
        private float activeCooldownDuration;
        private int poppedFrame=-1;
        public float CooldownDuration
        {
            get { return IsOnCooldown ? activeCooldownDuration : tuning!=null ? Mathf.Max(0f,tuning.useCooldown) : 0f; }
        }
        public float CooldownNormalized
        { get { return CooldownDuration>0f ? Mathf.Clamp01(CooldownRemaining/CooldownDuration) : 0f; } }
        public bool IsOnCooldown { get { return CooldownRemaining>0f; } }
        public bool JumpSuppressedThisFrame { get { return poppedFrame==Time.frameCount; } }
        public void TickCooldown(float dt)
        {
            if(session==null || session.State==null || !session.SideRunning || dt<=0f) return;
            CooldownRemaining=Mathf.Max(0f,CooldownRemaining-dt);
        }
        public bool TryPopBubble()
        {
            if(session==null || !session.SideInputActive || !IsCarrying) return false;
            poppedFrame=Time.frameCount;
            ClearBubble();
            session.Tell("Bubble burst. Jay resumes falling; the wand cooldown continues.");
            return true;
        }
        private void Update()
        {
            if(session==null || session.State==null) return;
            TickCooldown(Time.deltaTime);
            if(session.State.Age!=LifeAge.Child || !session.State.CanUse(itemId)) ClearBubble();
            // Pop precedes F. The same Space press is consumed by the bubble, never by jumping.
            if(session.SideInputActive && session.input.JumpPressed && TryPopBubble()) return;
            if(session.SideInputActive && session.input.UsePressed && !JumpSuppressedThisFrame) TryUse();
        }
        private bool TerrainOverlaps(Vector3 center,float radius,CharacterController actor)
        {
            foreach(var collider in Physics.OverlapSphere(center,Mathf.Max(0.01f,radius-0.005f),session.side.groundMask,QueryTriggerInteraction.Ignore))
            {
                if(collider==actor || collider.transform.IsChildOf(session.side.transform)) continue;
                if(ActiveBubble!=null && collider.transform.IsChildOf(ActiveBubble.transform)) continue;
                return true;
            }
            return false;
        }
        public bool TryUse()
        {
            if(session==null || !session.SideInputActive || session.State.Age!=LifeAge.Child || tuning==null || bubblePrefab==null) return false;
            if(!session.State.CanUse(itemId)) { session.Tell("Pick up the bubble wand in the room first."); return false; }
            if(JumpSuppressedThisFrame) return false;
            if(IsOnCooldown)
            { session.Tell("Bubble wand cooldown: "+CooldownRemaining.ToString("0.0")+"s."); return false; }
            var side=session.side; var cc=PlayerController;
            if(cc==null || !cc.enabled) return false;
            float radius=RequiredRadius;
            Vector3 center=cc.bounds.center;
            Vector3 originalFeet=side.transform.position;
            float lift=0f;
            // Only a fresh bubble on a supported floor may clear the ground. Renewing in
            // the air never creates another upward step, even when close to a platform.
            if(!IsCarrying && !side.Air.IsAirborne && side.VerticalSpeed<=0f)
            {
                RaycastHit floor;
                Vector3 capsuleFeet=cc.bounds.center-Vector3.up*cc.bounds.extents.y;
                if(Physics.Raycast(capsuleFeet+Vector3.up*0.3f,Vector3.down,out floor,0.52f,side.groundMask,QueryTriggerInteraction.Ignore) &&
                    floor.normal.y>0.2f && Vector3.Angle(floor.normal,Vector3.up)<=session.Profile.maxSlope+0.5f && capsuleFeet.y-floor.point.y<=0.22f)
                    lift=Mathf.Max(0f,floor.point.y+(radius+Mathf.Max(0.005f,tuning.terrainClearance))/floor.normal.y-center.y);
            }
            Vector3 proposedCenter=center+Vector3.up*lift;
            if(TerrainOverlaps(proposedCenter,radius,cc))
            { session.Tell("Not enough room to surround Jay with a bubble."); return false; }
            RaycastHit ceiling;
            float straightHalf=Mathf.Max(0,cc.bounds.extents.y-cc.radius);
            if(lift>0.001f && Physics.CapsuleCast(center+Vector3.up*straightHalf,center-Vector3.up*straightHalf,
                cc.radius,Vector3.up,out ceiling,lift,side.groundMask,QueryTriggerInteraction.Ignore))
            { session.Tell("Not enough headroom for a bubble."); return false; }
            if(lift>0.001f)
            {
                side.MoveWithBubble(Vector3.up*lift);
                if(Mathf.Abs(side.transform.position.y-originalFeet.y-lift)>0.015f || TerrainOverlaps(cc.bounds.center,radius,cc))
                {
                    side.MoveWithBubble(originalFeet-side.transform.position); side.Air.Reset(originalFeet.y);
                    session.Tell("Not enough room to surround Jay with a bubble."); return false;
                }
            }
            ClearBubble();
            var bubble=Instantiate(bubblePrefab,cc.bounds.center,Quaternion.identity,bubbleRoot!=null?bubbleRoot:side.transform.parent);
            bubble.name="Bubble_Active"; bubble.Configure(this,tuning,radius); ActiveBubble=bubble;
            side.MoveWithBubble(Vector3.zero);
            bubble.transform.position=cc.bounds.center;
            activeCooldownDuration=Mathf.Max(0f,tuning.useCooldown);
            CooldownRemaining=activeCooldownDuration;
            session.Tell("Jay is inside the bubble. A / D steer; SPACE bursts it; F creates another bubble when ready.");
            return true;
        }
        public void Tick(float horizontal,float dt)
        {
            if(!IsCarrying || session==null || !session.SideRunning || dt<=0) return;
            ActiveBubble.Tick(dt);
            if(!IsCarrying) return;
            ActiveBubble.transform.position=PlayerCenter;
            Vector3 movement=new Vector3(Mathf.Clamp(horizontal,-1,1)*tuning.horizontalSpeed*dt,tuning.riseSpeed*dt,0);
            RaycastHit hit;
            if(tuning.popOnTerrain && movement.sqrMagnitude>0.000001f && Physics.SphereCast(ActiveBubble.transform.position,
                Mathf.Max(0.01f,ActiveBubble.WorldRadius-0.005f),movement.normalized,out hit,movement.magnitude,session.side.groundMask,QueryTriggerInteraction.Ignore))
            { ActiveBubble.Pop(); session.Tell("The bubble touched terrain and burst."); return; }
            CollisionFlags flags=session.side.MoveWithBubble(movement);
            if(!IsCarrying) return;
            ActiveBubble.transform.position=PlayerCenter;
            if(tuning.popOnTerrain && (flags & (CollisionFlags.Above|CollisionFlags.Sides))!=0)
            { ActiveBubble.Pop(); session.Tell("The bubble burst against the obstacle."); }
        }
        public void OnBubblePopped(BubblePlatform bubble) { if(ActiveBubble==bubble) ActiveBubble=null; }
        public void ClearBubble()
        {
            var previous=ActiveBubble; ActiveBubble=null;
            if(previous!=null) previous.Pop();
        }
        private void OnDisable() { ClearBubble(); }
    }
}

