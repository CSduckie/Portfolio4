ADULT ROOM — VIEWFINDER STYLE / REVISION 8 / 2026-10-27

Source: MirrorOfLife_Adult_Viewfinder.blend (independent copy).
Baseline: ../MirrorOfLife_AdultOffice.blend, revision 7, unchanged on disk.
Canonical baseline package: ../BedOrientation_20261026/UnityExport.
Reference direction: Viewfinder's clear stylized forms plus the user's warm wood study image in ../../StyleReference.

ART CHANGES
34 existing named materials refined, with warm off-white plaster, blue-grey lower walls,
honey/walnut woods, matte paper, subdued green-blue fabrics and brushed metal.
5 new material names: ADULT_VF_QuiltLinen, ADULT_VF_QuiltSage,
ADULT_VF_PillowLinen, ADULT_VF_QuiltBinding, ADULT_VF_DeskPad.
Bed textile faces no longer share the wooden bedframe material.
133 existing static furniture bevels refined from 1 to 2 segments.
One new static, noninteractive object: Adult_VF_WorkDeskPad.
Existing geometry, local hierarchy, world layout, dimensions and gameplay roots preserved.
Actual affected export paths and bounds: Geometry_Changes.json.

PROTECTED
Student bed orientation (headboard toward +Unity Z / north wall), bed dimensions,
white desk's swapped location, frame's 12-degree rearward lean, mirror 6.72 x 3.70 m,
room shell and canonical coordinate root, 5 functional item roots, 4 moving furniture
parts / 8 separate animation clips. Original source vertex coordinates and UVs retained.
All changes belong to the Adult copy; template, Student, Elder and frozen packages untouched.

UNITY PACKAGE
UnityExport contains the complete 8 FBX + 3 JSON set.
Changed: Models/AdultRoom_Static.fbx, Room_Layout.json, Materials.json.
Byte-identical to rev7: 4 animated FBX, 3 pickup FBX and Furniture_Animations.json.
Embedded material colors in the copied files are historical. Apply rev8 Materials.json by name.
Renderer_MaterialSlots.json gives ordered material slots for every static renderer.
Materials.json is a GLOBAL NAME PALETTE; do not use its array index as a renderer slot index.

Bed_Main slots in the new static FBX:
0 MOL_WarmOak (wood frame, original name)
1 ADULT_VF_QuiltLinen (replaces bed-local MOL_HoneyOak)
2 ADULT_VF_QuiltSage (replaces bed-local MOL_SagePaint)
3 ADULT_VF_PillowLinen (replaces bed-local MOL_IvoryTrim)
4 ADULT_VF_QuiltBinding (new; nine duvet faces formerly in wood slot 0)
All other pre-existing renderer slot names/order retained.

INTEGRATION
Use Adult-only copies of material assets. MOL_* names are shared with other rooms;
do not recolor the common asset globally. Retain glass transparency/transmission,
not only base alpha. Keep existing mirror render texture and screen behavior.
NotebookPatch contains six-slot visual notebooks; retain slot semantics, do not
replace them with a one-material cube or let older material manifests overwrite rev8.
All old static export paths/sourceNames remain stable; new desk pad collider = none.
Do not rebuild prefab roots or colliders simply because bevel vertex counts changed.

The Unity scene was reported by the coordinator as still rev4 before this handoff.
If integrating from rev4, apply the already documented canonical coordinate migration
exactly ONCE, and the rev6 white desk/two notebook location adjustments.
Refer to ../BedReadingSwap_20261026/Integration_Notes.txt and current Room_Layout.json.
The FBX has canonical coordinates baked through its established parent hierarchy;
do not rotate or translate the new static model by the migration matrix again.
If integrating from rev7, this is only a visual/material update and adds the desk pad.

Do NOT blindly rerun legacy AdultRoomModelIntegration.cs: it contains older material
count/collider assertions and can collapse the existing six notebook slots to one.
Coordinator owns live Unity integration, final lighting and interaction regression.

PREVIEWS
Previews/Adult_WorkDesk.png, Adult_Interior.png and Adult_Reading.png are Blender Cycles renders.
Preview-only warm afternoon light is not exported as gameplay lighting.
Preview_Lighting.json records the render reference for the Unity lighting coordinator.
Roof remains render-visible; may be hidden in Blender viewport for inspection.

VALIDATION
QA/Export_Source_QA.json: original mesh/UV and non-preview transforms, frozen source,
942 old static paths, 8 unchanged files. Independent binary FBX audit also under QA/.
50 unedited FBX meshes serialize UV direct/index tables differently from rev7;
expanded triangle-corner UVs differ by at most 5.960464477539063e-08 (float32 rounding).
Their vertex positions, triangle topology, normals/smoothing and material indices are exact.
This is recorded in QA/DeskAudit_Rev8_SemanticAttributeDiff.json, not a geometry exception.
No live Unity state, .unity scenes, Assets/Runtime/Data or 2D world written by this task.
