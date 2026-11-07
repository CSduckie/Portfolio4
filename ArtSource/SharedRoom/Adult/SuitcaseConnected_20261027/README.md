# Connected suitcase hinge and retractable handle

The suitcase retracts its telescopic handle before opening. Three fitted mechanical hinges connect the lid to the body. The hinge axis moves inward by 0.02 source units to reduce the open seam; the obsolete strap, zipper teeth and rail on this hinge edge are removed. The other three zipper edges remain, with the zipper core kept on the body side so it clears the opening lid.

## Deliverables

- `MirrorOfLife_Adult_Connected.blend`: full-room source saved at frame 1, standing, closed, handle extended.
- `UnityExport/Models/Pickup_suitcase.fbx`: independent suitcase, 15 nodes and 8 meshes.
- `UnityExport/Suitcase_Packing.json`: complete hierarchy, raw and semantic poses, bounds, and animation contract.
- `Rig_Config.json`: source-space configuration and explicitly replaced original faces.
- `Previews/Suitcase_Connected_Open.png`: open suitcase with retracted handle and fitted hinges.

FBX SHA-256: `a01326957128be896f581d31274e507da133aff22acb17052da2758ba0c12b7d`.

## Motion

| Independent take | Duration | Motion |
| --- | --- | --- |
| Adult_Suitcase_Handle_Retract | 0.25 seconds | HandleSlide local raw Z: 0 to -0.22770 |
| Adult_Suitcase_Open | 0.75 seconds | LidPivot local raw Z: 0 to -110 degrees |
| Adult_Suitcase_Close | 0.75 seconds | LidPivot local raw Z: -110 to 0 degrees |
| Adult_Suitcase_Handle_Extend | 0.25 seconds | HandleSlide local raw Z: -0.22770 to 0 |

The inherited scale makes handle travel approximately 0.19008 metres. The fully retracted grip clears the fixed sleeve by 1 mm in source coordinates. The new source hinge pivot is `(-0.25999999046, 0.0063136201, 0.4873642623)`; its axis and opening angle remain unchanged.

Source NLA preview: retract frames 1–7, open 8–26, close 34–52, extend 53–59. Opening must finish retraction first. Closing must finish lid closure before extension. The handle remains retracted while the case is open or while document packing is cancelled in the placed state.

Every FBX take contains constant curves on other nodes. Runtime should sequentially interpolate the two calibrated transforms, or strip unrelated constant curves before sequencing clips. Do not mix two raw full-hierarchy clips concurrently. Sample actual Unity-imported takes to determine local endpoints; the manifest's semantic coordinate conversion is not the imported child basis.

Keep the existing functional pickup root, collider, rigidbody, flat placement, inventory logic, and 2D collider. Preserve the already-corrected Unity ContentsTarget orientation and the packed document's 0.70 world scale. The closed visual envelope only shrinks, by at most 6.36 mm; its measured outward difference is numerical noise below 0.001 mm.

For this revision's visual dimensions, use the manifest's top-level `standingClosedBoundsPickupLocalUnity` / `sourceStandingClosedBoundsPickupLocalUnity`, or measure the actual imported FBX. The nested `pickupInterface.localBoundsUnity` is inherited baseline metadata for the original pickup interface, not the updated visual envelope. The new X maximum is approximately 0.235968 metres instead of 0.242323 metres; the other five bounds faces are unchanged within floating-point tolerance.

## Verification

- `QA/Suitcase_Independent_QA.json`: 30/30 checks passed on the frozen FBX, including all four real animation takes, handle travel, root/target stability, ground support, file fit, and frozen previous packages.
- `QA/Connected_Motion_Geometry_QA.json`: all cross-half mesh pairs clear through 110 sampled opening angles, including the remaining zipper core. Mounting leaves intentionally embed into their own shell.
- `QA/Suitcase_Export_Source_QA.json`: source isolation and all four source-animation phases passed.
- 4472 unchanged original exterior triangles and their materials remain precisely mapped; maximum retained vertex error is below 1 micrometre. Removed or reconstructed faces are listed explicitly in the configuration and provenance.
- `QA/Live_Before.blend`: preserves the live Blender state, including the user's scrubbed animation frame, before this revision. Earlier packages were not overwritten.

Unity integration is saved in `Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity`. The independent 3D and 2D visuals bind the new HandleSlide, and existing functional roots and colliders remain. The eight prior suitcase interaction checks and three new handle-order/pause/cancellation checks passed; the coordinating chat also passed three outline checks. The first combined run had one evidence-helper path lookup failure, corrected and rerun successfully in `PackingFlow_Final1.xml` alongside the other 13 passes in `Combined_First14.xml`.

Actual Unity gameplay capture: `Documentation/Verification/AdultCaseConnected_20261027/Screenshots/20261028_034306_766/Open.png`. The same directory's `Closing.png` shows the packed document lying inside before lid closure. Both captures came from the real E/left-click flow.

Actual Unity take sampling is recorded in `Documentation/Verification/AdultCaseConnected_20261027/ImportedMotionContract.json`: imported HandleSlide retracts by local `(0, 0, +0.227699935)`, while the lid uses local Z -110 degrees and pivot `(-0.259999782, 0.00631404, -0.487364233)`. These values differ from the source-space direction because of the imported FBX child basis. The existing ContentsTarget local X -90-degree correction remains required.
