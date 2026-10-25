using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class ProjectedPlatform : MonoBehaviour
    {
        public string puzzleId;
        public MeshFilter meshFilter;
        public MeshCollider solid;
        public bool HasSnapshot { get; private set; }
        private Mesh shape;
        private MeshRenderer visual;
        private void Awake() { EnsureComponents(); }
        private void EnsureComponents()
        {
            if(meshFilter==null) meshFilter=GetComponent<MeshFilter>();
            if(solid==null) solid=GetComponent<MeshCollider>();
            if(visual==null) visual=GetComponent<MeshRenderer>();
            visual.shadowCastingMode=ShadowCastingMode.Off; visual.receiveShadows=false;
        }
        public void Configure(Vector2[] worldHull,float planeZ,float depth,bool collision)
        {
            EnsureComponents();
            solid.enabled=false; solid.sharedMesh=null;
            Mesh previous=shape;
            // Published collision keeps an immutable mesh; clearing/reusing a cooked mesh can invalidate PhysX's reference.
            if(shape==null || collision) { shape=new Mesh { name="OrthographicProjection_Runtime" }; if(!collision) shape.MarkDynamic(); }
            shape.Clear();
            int n=worldHull.Length;
            var vertices=new Vector3[n*2]; var triangles=new int[(n-2)*6+n*6];
            for(int i=0;i<n;i++)
            {
                vertices[i]=transform.InverseTransformPoint(new Vector3(worldHull[i].x,worldHull[i].y,planeZ-depth*0.5f));
                vertices[i+n]=transform.InverseTransformPoint(new Vector3(worldHull[i].x,worldHull[i].y,planeZ+depth*0.5f));
            }
            int at=0;
            for(int i=1;i<n-1;i++)
            {
                triangles[at++]=0; triangles[at++]=i+1; triangles[at++]=i;
                triangles[at++]=n; triangles[at++]=n+i; triangles[at++]=n+i+1;
            }
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                triangles[at++]=i; triangles[at++]=j; triangles[at++]=j+n;
                triangles[at++]=i; triangles[at++]=j+n; triangles[at++]=i+n;
            }
            shape.vertices=vertices; shape.triangles=triangles; shape.RecalculateNormals(); shape.RecalculateBounds();
            meshFilter.sharedMesh=shape; solid.convex=true; solid.sharedMesh=collision ? shape : null; solid.enabled=collision;
            if(previous!=null && previous!=shape) Destroy(previous);
            HasSnapshot=true; visual.enabled=true;
            Physics.SyncTransforms();
        }
        public void SetVisible(bool visible) { EnsureComponents(); visual.enabled=visible && HasSnapshot; }
        public void ClearSnapshot()
        {
            EnsureComponents(); HasSnapshot=false; solid.enabled=false; solid.sharedMesh=null; visual.enabled=false;
        }
        private void OnDestroy() { if(shape!=null) Destroy(shape); }
    }
}
