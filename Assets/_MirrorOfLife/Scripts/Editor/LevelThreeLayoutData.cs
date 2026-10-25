namespace MirrorOfLife.Editor
{
    /// <summary>
    /// Lavender terrain traced from the supplied 734 x 241 adult-stage drawing.
    /// Pixels use the image's top-left origin; outer edges have about 1 px uncertainty.
    /// This file preserves the drawing's terrain proportions. LevelThreeRouteBuilder
    /// adds the confirmed mechanisms, player-clearance adjustments and the descent
    /// connecting the upper and lower drawing bands in the playable scene.
    /// </summary>
    public static class LevelThreeLayoutData
    {
        public const int ImageWidth = 734, ImageHeight = 241;
        public const float UpperBaseline = 84f;
        public const float Scale = .1f;
        public const float LowerBaseline = 203f;

        public readonly struct TerrainRect
        {
            public readonly string id;
            public readonly float left, right, top, bottom;
            public TerrainRect(string id, float left, float right, float top, float bottom)
            {
                this.id = id;
                this.left = left; this.right = right; this.top = top; this.bottom = bottom;
            }
        }

        public static readonly TerrainRect[] Upper =
        {
            new TerrainRect("Upper_Base_Left", 16, 505, 84, 103),
            new TerrainRect("Upper_Base_Depression", 505, 532, 95, 103),
            new TerrainRect("Upper_Base_Right", 532, 721, 84, 103),
            new TerrainRect("Upper_Step", 92, 128, 65, 84),
            new TerrainRect("Upper_Arch_Roof", 297, 332, 52, 64),
            new TerrainRect("Upper_Arch_Right", 322, 332, 64, 84),
            new TerrainRect("Upper_Arch_Left", 297, 302, 64, 84),
            new TerrainRect("Upper_LongRoof_Left", 364, 399, 52, 64),
            new TerrainRect("Upper_LongRoof_Right", 399, 437, 52, 59),
            new TerrainRect("Upper_SmallStep", 423, 437, 71, 84),
            new TerrainRect("Upper_Floating_01", 470, 506, 46, 66),
            new TerrainRect("Upper_Floating_02", 625, 661, 47, 66),
            new TerrainRect("Upper_EndPillar", 685, 721, 47, 84)
        };

        public static readonly TerrainRect[] Lower =
        {
            new TerrainRect("Lower_StartGround", 16, 80, 203, 222),
            new TerrainRect("Lower_Step", 80, 107, 188, 222),
            new TerrainRect("Lower_Depression_01", 107, 154, 214, 222),
            new TerrainRect("Lower_BossPlateau", 154, 274, 195, 222),
            new TerrainRect("Lower_Depression_02", 274, 335, 214, 222),
            new TerrainRect("Lower_TallStep", 335, 384, 154, 222),
            new TerrainRect("Lower_ArchFloor", 384, 454, 178, 222),
            new TerrainRect("Lower_ArchRoof", 400, 454, 135, 163),
            new TerrainRect("Lower_FloatingStep", 31, 39, 146, 170),
            new TerrainRect("Lower_FloatingFoot", 31, 74, 170, 180),
            new TerrainRect("Lower_Island_01", 507, 579, 195, 222),
            new TerrainRect("Lower_Island_02", 602, 639, 168, 222),
            new TerrainRect("Lower_Island_03", 668, 704, 198, 222)
        };
    }
}
