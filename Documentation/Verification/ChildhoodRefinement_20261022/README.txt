Childhood room refinement — 2026-10-22 UTC

SUPERSEDED 2026-10-21 America/New_York: Phase 1 and phase 2 model synchronization
are complete. Bed/PS/frame fixes and enlarged architecture are in Level1TestScene.
Current authoritative report: ../ChildhoodPhase2_20261021/README.txt.
The earlier measurements and migration instructions below are historical and
must not be re-applied to the current scene.

User approved the exact greybox mirror aperture 6.72 x 3.70 m, including expansion
of the finished bedroom to fit it. This supersedes the initially proposed 10% enlargement.

Saved Blender files:
ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend
ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend
Both rooms: interior 9.35 x 11.65 x 4.50 m. Reflective aperture 6.72 x 3.70 m;
Blender surface center (4.4295, -0.45, 2.23). Existing 14 cm frame border retained.
Reflective bottom/top: 0.38 / 4.08 m; full frame 0.24 / 4.22 m.
Roof bottom 4.50 m, thickness 0.16 m, visible in Unity/render, hidden in Blender viewport.
Template remains the simple common room with its original basic furnishings.

Desk and backpack shifted 22 cm left; desk props follow. Books now have varied
offsets/angles, uneven 8/4/6 piles, and staggered upright books. A teal fabric pencil
case with zipper, pull and label sits between the open book and homework.
Furniture retains its dimensions: north group moves +1.70 m Blender Y, south
group -1.70 m; original floor books remain near the chair. Lamp moves up 1.30 m.

Unity scene: Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
Incremental source export: scripts 34 and 39. New source refinements: 40 and 41.
Additions importer preserves the authored Unity tube emission on reimport.
ChildhoodRoomRefinementSync replaces the static shell and moves existing animated
prefab roots without rebuilding their 14 interaction bindings. Violin case adds
the 15th binding. 41 violin/bow Renderers are excluded from highlight; 35 case-shell
renderers retain the thin white interaction silhouette.

Mirror calibration:
Unity surface center (4.4295, 2.23, -0.45), aperture 6.72 x 3.70, thickness .02.
projectionWorldScale = 2.962964; blockGeometryScale = 2 (Level1 only).
Physical toy meshes/colliders remain small enough for the existing box. A shared
projection helper calibrates their 2D footprints without enlarging the toys.
groundAlignedView is enabled only here; standing eye remains 1.305 m, controller
height 1.40 m. The transition fits the off-center tall mirror from a level view.
Actual return pose (-1.154959, 1.304999, -.449999), pitch 0; side orthoSize 5.60000372.

Verification:
- 6/6 MirrorCalibrationTests passed: 3 rotated block poses, non-block/book isolation,
  and 60/70-degree grounded camera fitting with real ground probes.
- Actual EnterSide / EnterRoom roundtrip completed through GameSession API.
- Violin case interaction reached OpenIdle and Closed; runtime highlight mesh list
  contains no Child_Violin_ renderer. Native GameView captures stored here.
- All 15 furniture bindings present; no missing scripts/materials; Console error0/warning0.
- _MirrorWorld 679 component records unchanged after sorting and removing transient
  instance-ID prefixes. Test runner scene reload regenerated IDs; content is identical.
- Template independently reopened in background Blender and bounds/roof verified.
- Previous Blender files backed up as PreRefinement40 / PreMirrorExpansion41 and
  template PreRefinement41. Original template SHA256 retained in Template_After.json.

Current screenshots:
ExpandedMirror_GameView.png
Desk_PencilCase_GameView.png
Violin_NoOutline_GameView.png
Template_Enlarged_Cutaway.png

Lighting positions followed the relocated furniture/window; original light colors,
intensities, tube emission and clarity settings were preserved. The responsible chat
“项目功能开发” was asked to review coverage and update its prefab; see Lighting_Review.txt
when that follow-up completes. No 2D geometry is in that lighting task's scope.
