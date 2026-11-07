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
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color InvalidColor = new Color(1f, .22f, .2f, .8f);
        private Renderer colorSource;
        private MaterialPropertyBlock colors;
        private Color? originalColor;
        private bool invalidPlacement;
        private void Awake() { EnsureComponents(); }
        private void EnsureComponents()
        {
            if(meshFilter==null) meshFilter=GetComponent<MeshFilter>();
            if(solid==null) solid=GetComponent<MeshCollider>();
            if(visual==null) visual=GetComponent<MeshRenderer>();
            visual.shadowCastingMode=ShadowCastingMode.Off; visual.receiveShadows=false;
        }
        public void Configure(Vector2[] worldHull,float planeZ,float depth,bool collision,Renderer sourceVisual=null)
        {
            EnsureComponents();
            if (colorSource != sourceVisual || collision) invalidPlacement = false;
            colorSource = sourceVisual;
            ApplyColor();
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
        public void SetInvalidPlacement(bool invalid)
        {
            invalidPlacement = invalid;
            ApplyColor();
        }
        private void ApplyColor()
        {
            Material source = colorSource != null ? colorSource.sharedMaterial : null;
            bool matchSource = source != null && source.HasProperty(BaseColor);
            if (!matchSource && !invalidPlacement && !originalColor.HasValue) return;

            if (colors == null) colors = new MaterialPropertyBlock();
            Color tint = InvalidColor;
            if (matchSource && !invalidPlacement)
            {
                colorSource.GetPropertyBlock(colors);
                tint = colors.HasColor(BaseColor) ? colors.GetColor(BaseColor) : source.GetColor(BaseColor);
            }

            visual.GetPropertyBlock(colors);
            if (!originalColor.HasValue)
            {
                var material = visual.sharedMaterial;
                originalColor = colors.HasColor(BaseColor) ? colors.GetColor(BaseColor) :
                    material != null && material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Color.white;
            }
            if (!matchSource && !invalidPlacement)
            {
                tint = originalColor.Value;
                originalColor = null;
            }
            if (!colors.HasColor(BaseColor) || colors.GetColor(BaseColor) != tint)
            {
                colors.SetColor(BaseColor, tint);
                visual.SetPropertyBlock(colors);
            }
        }
        public void SetVisible(bool visible)
        {
            EnsureComponents(); visual.enabled=visible && HasSnapshot;
            if (visual.enabled) ApplyColor();
        }
        public void ClearSnapshot()
        {
            EnsureComponents(); HasSnapshot=false; solid.enabled=false; solid.sharedMesh=null; visual.enabled=false;
            colorSource = null;
            SetInvalidPlacement(false);
        }
        private void OnDestroy() { if(shape!=null) Destroy(shape); }
    }
}
