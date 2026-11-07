using UnityEngine;
using UnityEngine.UI;
namespace MirrorOfLife
{
    // Imported inventory sprites retain the original component and unknown-item fallback.
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Mirror Of Life/UI/Inventory Item Icon")]
    public sealed class InventoryItemIcon : MaskableGraphic
    {
        [SerializeField] private string itemId = "";
        private Sprite displayedSprite;
        public string ItemId { get { return itemId; } }
        public Sprite DisplayedSprite { get { return displayedSprite; } }
        public override Texture mainTexture
        { get { return displayedSprite != null ? displayedSprite.texture : Texture2D.whiteTexture; } }
        protected override void OnEnable() { base.OnEnable(); SetItem(itemId); }
        public void SetItem(string value)
        {
            value = value ?? "";
            var library = UiIconLibrary.Default;
            var sprite = library != null ? library.GetItemSprite(value) : null;
            if (itemId == value && displayedSprite == sprite) return;
            itemId = value;
            displayedSprite = sprite;
            SetAllDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (displayedSprite != null)
            {
                PopulateSprite(mesh);
                return;
            }
            if (itemId == "bubble_wand")
            {
                Line(mesh, new Vector2(.12f,-.39f), new Vector2(-.10f,.01f), .08f);
                Ring(mesh, new Vector2(-.16f,.18f), .20f, .045f);
                Ring(mesh, new Vector2(.27f,.31f), .09f, .025f);
                Ring(mesh, new Vector2(.35f,.04f), .045f, .02f);
            }
            else if (itemId == "game_console")
            {
                Line(mesh, new Vector2(-.4f,-.27f), new Vector2(.4f,-.27f), .045f);
                Line(mesh, new Vector2(.4f,-.27f), new Vector2(.4f,.27f), .045f);
                Line(mesh, new Vector2(.4f,.27f), new Vector2(-.4f,.27f), .045f);
                Line(mesh, new Vector2(-.4f,.27f), new Vector2(-.4f,-.27f), .045f);
                Line(mesh, new Vector2(-.15f,-.16f), new Vector2(.15f,-.16f), .025f);
                Line(mesh, new Vector2(.15f,-.16f), new Vector2(.15f,.16f), .025f);
                Line(mesh, new Vector2(.15f,.16f), new Vector2(-.15f,.16f), .025f);
                Line(mesh, new Vector2(-.15f,.16f), new Vector2(-.15f,-.16f), .025f);
                Line(mesh, new Vector2(-.33f,0), new Vector2(-.21f,0), .04f);
                Line(mesh, new Vector2(-.27f,-.06f), new Vector2(-.27f,.06f), .04f);
                Ring(mesh, new Vector2(.26f,.045f), .033f, .023f);
                Ring(mesh, new Vector2(.32f,-.045f), .033f, .023f);
            }
            else if (itemId == "lighter")
            {
                Line(mesh, new Vector2(-.20f,-.36f), new Vector2(.20f,-.36f), .05f);
                Line(mesh, new Vector2(.20f,-.36f), new Vector2(.20f,.11f), .05f);
                Line(mesh, new Vector2(.20f,.11f), new Vector2(-.20f,.11f), .05f);
                Line(mesh, new Vector2(-.20f,.11f), new Vector2(-.20f,-.36f), .05f);
                Line(mesh, new Vector2(-.17f,.18f), new Vector2(.11f,.18f), .07f);
                Line(mesh, new Vector2(.03f,.24f), new Vector2(-.03f,.34f), .045f);
                Line(mesh, new Vector2(-.03f,.34f), new Vector2(.06f,.46f), .045f);
                Line(mesh, new Vector2(.06f,.46f), new Vector2(.13f,.32f), .045f);
                Line(mesh, new Vector2(.13f,.32f), new Vector2(.03f,.24f), .045f);
            }
            else if (itemId == "suitcase")
            {
                Line(mesh, new Vector2(-.36f,-.29f), new Vector2(.36f,-.29f), .05f);
                Line(mesh, new Vector2(.36f,-.29f), new Vector2(.36f,.22f), .05f);
                Line(mesh, new Vector2(.36f,.22f), new Vector2(-.36f,.22f), .05f);
                Line(mesh, new Vector2(-.36f,.22f), new Vector2(-.36f,-.29f), .05f);
                Line(mesh, new Vector2(-.14f,.22f), new Vector2(-.14f,.37f), .05f);
                Line(mesh, new Vector2(-.14f,.37f), new Vector2(.14f,.37f), .05f);
                Line(mesh, new Vector2(.14f,.37f), new Vector2(.14f,.22f), .05f);
                Line(mesh, new Vector2(-.20f,-.27f), new Vector2(-.20f,.20f), .035f);
                Line(mesh, new Vector2(.20f,-.27f), new Vector2(.20f,.20f), .035f);
                Line(mesh, new Vector2(-.40f,-.11f), new Vector2(-.32f,-.11f), .05f);
                Line(mesh, new Vector2(.32f,-.11f), new Vector2(.40f,-.11f), .05f);
            }
            else if (itemId == "baseball_bat")
            {
                // Broad barrel, tapered shaft and grip make the bat distinct at slot size.
                Line(mesh, new Vector2(-.31f,-.36f), new Vector2(-.11f,-.12f), .055f);
                Line(mesh, new Vector2(-.11f,-.12f), new Vector2(.14f,.23f), .09f);
                Line(mesh, new Vector2(.14f,.23f), new Vector2(.31f,.39f), .15f);
                Line(mesh, new Vector2(-.36f,-.32f), new Vector2(-.27f,-.40f), .05f);
                Line(mesh, new Vector2(-.25f,-.23f), new Vector2(-.18f,-.29f), .025f);
                Line(mesh, new Vector2(-.20f,-.17f), new Vector2(-.13f,-.23f), .025f);
            }
            else if (itemId == "mouse")
            {
                // Rounded shell, split buttons, scroll wheel and a short cable.
                const int segments = 24;
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments;
                    Line(mesh, new Vector2(Mathf.Cos(a) * .25f, Mathf.Sin(a) * .33f - .04f),
                        new Vector2(Mathf.Cos(b) * .25f, Mathf.Sin(b) * .33f - .04f), .045f);
                }
                Line(mesh, new Vector2(-.23f,.07f), new Vector2(.23f,.07f), .035f);
                Line(mesh, new Vector2(0,.29f), new Vector2(0,.07f), .025f);
                Line(mesh, new Vector2(0,.20f), new Vector2(0,.12f), .07f);
                Line(mesh, new Vector2(0,.30f), new Vector2(.04f,.40f), .035f);
                Line(mesh, new Vector2(.04f,.40f), new Vector2(.18f,.43f), .035f);
            }
            else if (itemId == "book")
            {
                // An open spread and central spine read differently from stacked files.
                Line(mesh, new Vector2(0,-.31f), new Vector2(0,.23f), .045f);
                Line(mesh, new Vector2(0,.23f), new Vector2(-.36f,.35f), .04f);
                Line(mesh, new Vector2(-.36f,.35f), new Vector2(-.36f,-.20f), .04f);
                Line(mesh, new Vector2(-.36f,-.20f), new Vector2(0,-.31f), .04f);
                Line(mesh, new Vector2(0,.23f), new Vector2(.36f,.35f), .04f);
                Line(mesh, new Vector2(.36f,.35f), new Vector2(.36f,-.20f), .04f);
                Line(mesh, new Vector2(.36f,-.20f), new Vector2(0,-.31f), .04f);
                for (int i = 0; i < 3; i++)
                {
                    float y = .17f - i * .12f;
                    Line(mesh, new Vector2(-.27f,y), new Vector2(-.09f,y-.06f), .025f);
                    Line(mesh, new Vector2(.09f,y-.06f), new Vector2(.27f,y), .025f);
                }
            }
            else if (itemId == "work_documents")
            {
                // Offset rear page and a folded front corner identify a file bundle.
                Line(mesh, new Vector2(-.34f,-.24f), new Vector2(-.34f,.38f), .035f);
                Line(mesh, new Vector2(-.34f,.38f), new Vector2(.16f,.38f), .035f);
                Line(mesh, new Vector2(-.23f,-.35f), new Vector2(.30f,-.35f), .04f);
                Line(mesh, new Vector2(.30f,-.35f), new Vector2(.30f,.15f), .04f);
                Line(mesh, new Vector2(.30f,.15f), new Vector2(.14f,.29f), .04f);
                Line(mesh, new Vector2(.14f,.29f), new Vector2(-.23f,.29f), .04f);
                Line(mesh, new Vector2(-.23f,.29f), new Vector2(-.23f,-.35f), .04f);
                Line(mesh, new Vector2(.14f,.29f), new Vector2(.14f,.15f), .03f);
                Line(mesh, new Vector2(.14f,.15f), new Vector2(.30f,.15f), .03f);
                for (int i = 0; i < 3; i++)
                    Line(mesh, new Vector2(-.13f,.04f-i*.12f), new Vector2(.18f,.04f-i*.12f), .03f);
            }
            else if (itemId == "company_key")
            {
                Ring(mesh, new Vector2(-.19f,.20f), .16f, .05f);
                Line(mesh, new Vector2(-.08f,.09f), new Vector2(.32f,-.31f), .07f);
                Line(mesh, new Vector2(.17f,-.16f), new Vector2(.29f,-.04f), .06f);
                Line(mesh, new Vector2(.28f,-.27f), new Vector2(.40f,-.15f), .06f);
            }
            else if (itemId.StartsWith("student_weight_"))
            {
                // Three closed books share the existing monochrome line style.
                for (int i = 0; i < 3; i++)
                {
                    float x = i == 1 ? -.29f : -.35f;
                    float y = -.31f + i * .22f;
                    Line(mesh, new Vector2(x,y), new Vector2(x+.66f,y), .04f);
                    Line(mesh, new Vector2(x+.66f,y), new Vector2(x+.66f,y+.17f), .04f);
                    Line(mesh, new Vector2(x+.66f,y+.17f), new Vector2(x,y+.17f), .04f);
                    Line(mesh, new Vector2(x,y+.17f), new Vector2(x,y), .04f);
                    Line(mesh, new Vector2(x+.10f,y+.085f), new Vector2(x+.59f,y+.085f), .02f);
                }
            }
            else if (itemId == "cane")
            {
                Line(mesh, new Vector2(-.16f,-.38f), new Vector2(-.16f,.23f), .075f);
                Line(mesh, new Vector2(-.16f,.23f), new Vector2(-.04f,.35f), .075f);
                Line(mesh, new Vector2(-.04f,.35f), new Vector2(.14f,.35f), .075f);
                Line(mesh, new Vector2(.14f,.35f), new Vector2(.24f,.23f), .075f);
                Line(mesh, new Vector2(.24f,.23f), new Vector2(.24f,.10f), .075f);
            }
            else if (itemId == "test_token")
            {
                Ring(mesh, Vector2.zero, .33f, .055f);
                Line(mesh, new Vector2(0,.20f), new Vector2(.16f,0), .04f);
                Line(mesh, new Vector2(.16f,0), new Vector2(0,-.20f), .04f);
                Line(mesh, new Vector2(0,-.20f), new Vector2(-.16f,0), .04f);
                Line(mesh, new Vector2(-.16f,0), new Vector2(0,.20f), .04f);
            }
            else if (!string.IsNullOrEmpty(itemId))
            {
                Line(mesh, new Vector2(-.28f,-.27f), new Vector2(.28f,-.27f), .05f);
                Line(mesh, new Vector2(.28f,-.27f), new Vector2(.28f,.27f), .05f);
                Line(mesh, new Vector2(.28f,.27f), new Vector2(-.28f,.27f), .05f);
                Line(mesh, new Vector2(-.28f,.27f), new Vector2(-.28f,-.27f), .05f);
                Line(mesh, new Vector2(-.10f,0), new Vector2(.10f,0), .05f);
            }
            else
            {
                Line(mesh, new Vector2(-.07f,0), new Vector2(.07f,0), .025f);
                Line(mesh, new Vector2(0,-.07f), new Vector2(0,.07f), .025f);
            }
        }
        private void PopulateSprite(VertexHelper mesh)
        {
            Rect bounds = GetPixelAdjustedRect();
            Vector2 sourceSize = displayedSprite.rect.size;
            float scale = Mathf.Min(bounds.width / Mathf.Max(1, sourceSize.x),
                bounds.height / Mathf.Max(1, sourceSize.y));
            Vector2 half = sourceSize * scale * .5f;
            Vector2 center = bounds.center;
            Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(displayedSprite);
            mesh.AddVert(center + new Vector2(-half.x, -half.y), color, new Vector2(uv.x, uv.y));
            mesh.AddVert(center + new Vector2(-half.x, half.y), color, new Vector2(uv.x, uv.w));
            mesh.AddVert(center + new Vector2(half.x, half.y), color, new Vector2(uv.z, uv.w));
            mesh.AddVert(center + new Vector2(half.x, -half.y), color, new Vector2(uv.z, uv.y));
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
        private void Ring(VertexHelper mesh, Vector2 center, float radius, float width)
        {
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                float b = (i + 1) * Mathf.PI * 2 / segments;
                Line(mesh, center + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                    center + new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius, width);
            }
        }
        private void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width)
        {
            Vector2 d = (b-a).normalized;
            Vector2 n = new Vector2(-d.y,d.x)*width*.5f;
            Rect r = rectTransform.rect;
            float scale = Mathf.Min(r.width,r.height);
            int start = mesh.currentVertCount;
            mesh.AddVert(r.center+(a-n)*scale,color,Vector2.zero);
            mesh.AddVert(r.center+(a+n)*scale,color,Vector2.zero);
            mesh.AddVert(r.center+(b+n)*scale,color,Vector2.zero);
            mesh.AddVert(r.center+(b-n)*scale,color,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
