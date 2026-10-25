namespace MirrorOfLife.Editor
{
    /// <summary>
    /// Static lavender regions traced from the supplied 998 x 311 route drawing.
    /// Image coordinates: origin at the top left, +X right, +Y down; right/bottom
    /// describe outer edges rather than inclusive pixel indices. Antialiased edges
    /// are rounded to the nearest pixel (approximately +/- 1 px).
    ///
    /// This is source geometry only: no Unity scale, section connection, traversal
    /// direction, spawn, checkpoint or mechanism meaning is assigned here. The cyan
    /// image borders, blue line segments, red bars, yellow points, green marks,
    /// coloured blocks and all other symbols are deliberately excluded.
    /// </summary>
    public static class LevelTwoLayoutData
    {
        public const int ImageWidth = 998;
        public const int ImageHeight = 311;
        public const float UpperBaselineY = 140f;
        public const float UpperIllustratedBottomY = 162f;
        public const float LowerBaselineY = 282f;
        public const float LowerIllustratedBottomY = 308f;

        public readonly struct TerrainRect
        {
            public readonly string id;
            public readonly float left, right, top, bottom;

            public TerrainRect(string id, float left, float right, float top, float bottom)
            {
                this.id = id;
                this.left = left;
                this.right = right;
                this.top = top;
                this.bottom = bottom;
            }
        }

        public readonly struct OpenSpan
        {
            public readonly string id;
            public readonly float left, right;
            public readonly string note;

            public OpenSpan(string id, float left, float right, string note)
            {
                this.id = id;
                this.left = left;
                this.right = right;
                this.note = note;
            }
        }

        // Adjacent rectangles share their outer X edges. Their bottom is the
        // illustrated purple extent, immediately above the excluded cyan divider.
        public static readonly TerrainRect[] UpperGround =
        {
            new TerrainRect("Upper_Ground_01", 0, 102, 140, 162),
            new TerrainRect("Upper_Step_01", 102, 150, 114, 162),
            new TerrainRect("Upper_Ground_02", 150, 258, 140, 162),
            new TerrainRect("Upper_Step_02", 258, 307, 88, 162),
            new TerrainRect("Upper_Ground_03", 307, 524, 140, 162),
            new TerrainRect("Upper_Step_03", 524, 573, 114, 162),
            new TerrainRect("Upper_Ground_04", 573, 688, 140, 162),
            new TerrainRect("Upper_Pillar_01", 688, 714, 65, 162),
            new TerrainRect("Upper_Ground_05", 714, 830, 140, 162),
            new TerrainRect("Upper_Pillar_02", 830, 856, 92, 162),
            new TerrainRect("Upper_Ground_06", 856, 971, 140, 162),
            new TerrainRect("Upper_Pillar_03", 971, 997, 65, 162)
        };

        // This upper rectangle is detached: retain the empty vertical space
        // between its bottom (92) and the ground surface (140).
        public static readonly TerrainRect[] UpperFloating =
        {
            new TerrainRect("Upper_Floating_01", 772, 799, 65, 92)
        };

        public static readonly TerrainRect[] LowerGround =
        {
            new TerrainRect("Lower_Ground_01", 0, 30, 282, 308),
            new TerrainRect("Lower_Pillar_01", 30, 55, 251, 308),
            new TerrainRect("Lower_Pillar_02", 112, 137, 251, 308),
            new TerrainRect("Lower_Ground_02", 137, 250, 282, 308),
            new TerrainRect("Lower_Step_01", 250, 276, 237, 308),
            new TerrainRect("Lower_Pillar_03", 276, 301, 206, 308),
            new TerrainRect("Lower_Ground_03", 301, 389, 282, 308),
            new TerrainRect("Lower_Plateau_01", 389, 445, 206, 308),
            new TerrainRect("Lower_Plateau_02", 503, 553, 228, 308),
            new TerrainRect("Lower_Ground_04", 553, 895, 282, 308)
        };

        // Both lower overhead solids stop at image Y=255. Purple does not fill
        // the space down to the Y=282 ground; red symbols in that space are not
        // included in these rectangles.
        public static readonly TerrainRect[] LowerOverhangs =
        {
            new TerrainRect("Lower_Overhang_01", 618, 686, 176, 255),
            new TerrainRect("Lower_Overhang_02", 753, 778, 198, 255)
        };

        // Explicit exclusions prevent a terrain builder from accidentally filling
        // these two breaks with a continuous base. The symbols/lines inside the
        // openings require the user's legend before receiving gameplay behaviour.
        public static readonly OpenSpan[] LowerOpenings =
        {
            new OpenSpan("Lower_Opening_01", 55, 112,
                "No lavender fill. The separate blue rectangle is an unassigned symbol."),
            new OpenSpan("Lower_Opening_02", 445, 503,
                "No lavender fill. The descending blue line is excluded; its meaning is unconfirmed.")
        };

        // The ascending blue segment near (206,282)-(250,237) is also excluded:
        // the static lavender surface beneath it remains flat at Y=282 until X=250.
        // No lavender terrain is visible after X=895 in the lower panel. Its blank
        // ending area and the written delivery instruction do not define collision.
    }
}
