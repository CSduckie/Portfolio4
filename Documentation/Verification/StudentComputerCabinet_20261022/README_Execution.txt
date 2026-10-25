Student computer chair + under-desk cabinet — 2026-10-22

Preparation only: files in this new evidence directory. No live Unity/Blender calls,
Assets changes, main source edits or changes to historical evidence by this task.

1. Baseline
Run 00_CaptureBaseline.cs.txt once in saved clean formal Level02 before importing art.
It reuses the compiled StudentScreenBin capture schema and refuses to overwrite an
existing Unity_Baseline.json. Full captures stay on disk; tool output is compact.
Original seven pickup GameObject/LabInteractable/BoxCollider persistent IDs, complete
component records, _MirrorWorld, cameras/CM, player, mirror, materials and file hashes
are included. All seven pickup FBX/prefab files are protected in this round.

2. Static-only integration, before moving the GBA
Export the current source, then copy only StudentRoom_Static.fbx and Room_Layout.json;
Materials.json may be copied if its inventory changed. Keep existing .meta files.
The new chair and open cabinet are StudentV5_* static geometry using existing materials.
No pickup FBX, pickup prefab, shared material, runtime script or 2D asset is changed.

Run StaticOnly_Integration.cs.txt BEFORE moving the original GBA. It uses the existing
production helpers through exact reflection signatures:
  PrepareModel(string, Dictionary<string,Material>) — static FBX only, existing materials
  BuildRoomPrefab(StudentRoomModelIntegration.Layout, int) — static prefab only
  ValidateSceneGeometry(Layout, Transform staticRoom, Transform mirror, Transform player)
It does not call Integrate(), PrepareMaterials() or BuildPickupPrefab().
It backs up the old static prefab/.meta, replaces only StaticRoom with scene Undo,
preserves room renderingLayerMask bit4, and immediately asserts all seven pickup
trees remain unchanged during this static step. The mirror/player/2D/camera and
serialized materials are also compared before/after. It leaves sceneSaved=false.

3. Move only the original GBA root, as a separate parent-owned action
Use the new Room_Layout game_console position after the parent supplies/reviews the
open-compartment coordinates. Set the existing root world position and its original
LabInteractable.homePosition. Keep rotation (expected approximately Unity 270 degrees),
scale, local visual geometry, original root/component identity and all bindings.
The existing root BoxCollider center/size/rotation/material/trigger/enabled values
remain exactly equal: moving the root already moves its physical collider. If the
parent recalculates the collider from the same mesh, its serialized values must still
match the baseline. Do not replace it or resize it to make the cupboard easier to hit.
No other pickup is moved. Do not rerun full Integrate(), which would rewrite seven
pickup visuals and materials unnecessarily.

4. Review, save, compare
Check the chair and cabinet geometry; the cabinet's open front must leave a real
view/ray to the GBA and a normal player approach. Save formal Level02, then execute
90_CompareBaseline.cs.txt. This captures a current snapshot and compares:
  - Entire _MirrorWorld/cameras/player/mirror/gameplay/RenderSettings unchanged.
  - All seven original persistent pickup IDs unchanged.
  - Other six pickup records/poses/colliders/visuals/configuration exactly unchanged.
  - GBA only root position and homePosition change. Its rotation, scale, collider,
    visual bindings and all other local scene records remain exactly unchanged.
  - All GBA descendants inherit only the same world translation, within 1e-5 m.
  - GBA actual position equals the new authored layout; home equals actual position.
    Layout's non-position GBA geometry fields allow only 1e-5 numeric calculation noise.
  - Existing static source records remain equal within 1e-5; added source names must
    begin StudentV5_. No unrelated old furniture may be removed or changed.
    The sole approved old-geometry repair is StudentV3_ComputerDesk_CableTray:
    Blender Y mesh length shrinks from .68 to .46 and its center moves -.82 to -.90,
    preventing the new cabinet's back/top overlap. Only positionUnity.z, the four
    boundsUnity Z values, and the corresponding worldMatrixBlender[1][3] translation
    may differ. X/Y Unity bounds, rotation, scale, all other matrix elements, names,
    type, visibility and collision settings remain protected. Exact new Unity bounds
    min(-4.72,.7775,-1.13), max(-4.60,.8245,-.67), size(.12,.047,.46),
    center(-4.66,.801,-.90) and a .05 m cabinet gap are separately asserted at 1e-5.
  - Existing material files/values, all seven pickup asset files, scripts/HUD,
    other scenes, child/template and rendering settings hashes remain unchanged.
  - Static subtree contains only ordinary mesh/transform/collider components,
    stays at identity wrapper, and every renderer retains room bit4.

The only asset exceptions are static FBX, static prefab, Room_Layout and Materials
manifest files plus their .meta. Every unexpected object/file change is retained
in Unity_FinalVerification.json, alongside full snapshots and allowed deltas.
No GBA rotation or collider-size exception is silently inherited from ComputerCorner.

For this interaction-location change, one short fresh-Play GBA check is meaningful:
walk to the cabinet, verify the current camera ray first hits the original GBA,
press E once, confirm its full visual/collider group hides and inventory gets one
game_console. A second full seven-pickup/2D journey is unnecessary unless this check
or the static protection comparison finds a regression. Record the method honestly.

The parent has supplied the final position: Blender (-4.12,-.36,.501), or Unity
(-4.12,.501,-.36). Root rotation remains its original approximately 270 degrees;
local collider and visual geometry are unchanged. The validator asserts this exact
position as well as the layout value and original root rotation/configuration.
There are exactly 91 added static objects: StudentV5_ComputerChair_* (71 including
its root) and StudentV5_ComputerCabinet_* (20 including its root). Cabinet Unity
bounds are min(-4.64,.015,-.62), max(-4.047,.83,-.10), checked within 1e-5 m.
The GBA's original world collider must fit this envelope. This geometric envelope
check does not by itself prove a clear ray through the open compartment.
Source_Revision.json records the parent's final source edit. Historical evidence
and the immutable current baseline remain untouched.
No execution or final passing status is claimed by this preparation document.
