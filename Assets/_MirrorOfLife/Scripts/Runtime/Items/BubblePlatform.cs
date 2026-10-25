using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife
{
    public sealed class BubblePlatform : MonoBehaviour
    {
        public TextMesh countdown;
        public Collider solid;
        public float RemainingSeconds { get; private set; }
        public float WorldRadius { get; private set; }
        public bool IsAlive { get; private set; }
        private BubbleController owner;
        public void Configure(BubbleController controller,BubbleTuning settings)
        {
            Configure(controller,settings,controller.RequiredRadius);
        }
        public void Configure(BubbleController controller,BubbleTuning settings,float radius)
        {
            owner=controller; RemainingSeconds=settings.lifetimeSeconds; IsAlive=true;
            WorldRadius=Mathf.Max(0.15f,radius);
            transform.localScale=Vector3.one*(WorldRadius*2f);
            if(solid==null) solid=GetComponent<Collider>();
            if(solid!=null) { solid.enabled=true; Physics.IgnoreCollision(solid,owner.session.side.GetComponent<CharacterController>(),true); }
            foreach(var r in GetComponentsInChildren<Renderer>()) { r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false; }
            RefreshCounter();
        }
        public void Tick(float dt)
        {
            if(!IsAlive || dt<=0f) return;
            RemainingSeconds=Mathf.Max(0,RemainingSeconds-dt);
            RefreshCounter();
            if(RemainingSeconds<=0) Pop();
        }
        private void RefreshCounter()
        {
            if(countdown!=null) countdown.text=RemainingSeconds.ToString("0.0");
        }
        public void Pop()
        {
            if(!IsAlive) return;
            IsAlive=false; RemainingSeconds=0;
            if(solid!=null) solid.enabled=false;
            foreach(var r in GetComponentsInChildren<Renderer>()) r.enabled=false;
            if(owner!=null) owner.OnBubblePopped(this);
            Destroy(gameObject);
        }
    }
}
