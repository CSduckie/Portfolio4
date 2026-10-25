Student Computer Corner — source/integration protection, 2026-10-22

Ownership
Parent owns live Blender and Unity. This preparation only writes SourceQA documents;
no main source, Assets, production editor/runtime script or scene is edited here.
The parent successfully ran 00_CaptureBaseline in saved formal Level02:
6292 object records, 718 _MirrorWorld records, seven Acquire roots, 1042 file hashes.
Unity_Baseline.json exists and must not be overwritten. It records the old GBA at
Unity (4.10,.898,5.09). No final comparison or runtime pass is claimed by this README.

Execute-code method bodies
00_CaptureBaseline.cs.txt: read-only scene capture, refuses existing baseline.
90_CompareBaseline.cs.txt: read-only current capture plus strict comparison.
Both require saved formal Level02, stopped Play and idle compilation. Neither saves,
loads, changes objects, imports assets or runs the production Integrate operation.
Both write complete JSON outside Assets and return only compact status/counts.
Capture_Common.cs.txt / Compare_Tail.cs.txt are authoring pieces; do not run alone.
Use the assembled 00/90 files. C#6/CodeDom style, no local functions.

Protection and exact exceptions
- Entire _MirrorWorld tree, all existing cameras/Cinemachine and player records,
  gameplay/session/inventory/HUD, mirror surface/transition/projection/presentation,
  RenderSettings and all scene records outside the two art subtrees remain equal.
- Seven original GameObject, LabInteractable and root BoxCollider persistent
  GlobalObjectIds must remain equal. This detects replacement of a gameplay root.
- Other six pickups are compared as complete saved records: poses, configs,
  colliders, renderers, materials, and complete non-GBA hierarchy records. Their
  original FBX, FBX.meta, visual prefab and prefab.meta hashes remain protected.
- Only _Room3D/_StudentRoom_Model/StaticRoom and
  _Room3D/GameConsole/StudentVisual are art subtree exceptions. Full changed-record
  lists are still written. No MonoBehaviour, Camera, Light, Rigidbody or other new
  behavior is permitted within these visual subtrees.
- On _Room3D/GameConsole only: root local position/rotation/Euler hint;
  LabInteractable.homePosition and its necessary visual binding;
  existing BoxCollider.center and size. Scale, enabled/trigger/material/contact
  settings, IDs, kind, ageMask, description, session/stageLinks and all other fields
  remain protected. Cleared old child visuals keep their exact local records;
  their world poses may inherit the approved root movement.
- GBA final position must be (-4.22,.898,-.20). Its actual rotation must equal
  Room_Layout.json's new quaternion; no guessed Blender-to-Unity yaw sign.
  Its home must equal the root position, and collider bounds must agree both with
  the new manifest and evaluated imported mesh vertices within 2 mm.
  Local scale remains exactly equal. World lossyScale uses 1e-5 tolerance because
  the new yaw produced (1.00000024,1,1.00000024) from an exact unit local scale.
  Re-exported GBA local bounds use the same 1e-5 tolerance: the observed center-Z
  difference is only -3.9115548e-8 m from the transformed inverse calculation.
- Effective mirror size remains 6.72 x 3.70; camera shadow-disable flags and existing
  pushLowBlocksBeforeStep=true remain checked without changing them.

File policy
All production scripts, including StudentRoomModelIntegration.cs and ConsoleHud.cs,
tests, other scenes, ProjectSettings, render configs and dependencies are hashed.
The childhood main .blend and template main .blend are explicitly protected.
All six shared CHILD_Redwood_00..04/Edge material files/.meta and their serialized
settings are protected. Materials used by the six other pickups or other protected
scene objects are protected even if they live in the StudentRoom material folder.
Unity built-in resources remain serialized references/material records; they are
not treated as files such as Library/unity default resources.

The general art allowlist contains these dedicated assets (plus their .meta):
  Art/StudentRoom/Models/StudentRoom_Static.fbx
  Art/StudentRoom/Models/Pickup_game_console.fbx
  Art/StudentRoom/Room_Layout.json
  Art/StudentRoom/Materials.json
  Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab
  Prefabs/Levels/Level02/StudentVisuals/PF_StudentVisual_game_console.prefab
The paths above are under Assets/_MirrorOfLife/.
The parent's final plan leaves the GBA local geometry unchanged, so an additional
strict check requires Pickup_game_console.fbx AND its .meta hashes to stay equal.
Only StudentRoom_Static.fbx and the two manifests need copying from this export.
Dedicated StudentRoom/Materials/*.mat may change or be added only when they are
not in the baseline's protected material set. Protected-file removals/additions and
changes are all reported; temporary QA scripts must be removed before final 90.
The permitted exact asset list is read from this round's baseline, not expanded
using whatever a final scene happens to reference.

Audit of current export and production integration
ArtSource/SharedRoom/Student/README.txt describes the previous finished revision.
Its historical full-room rebuild scripts must not be rerun to implement this edit.
03_export_student_room.py always exports the static room and all seven pickups.
It excludes roots marked unity_independent_pickup from static geometry, exports
their local meshes at unit wrapper scale, and writes placement/local bounds into
Room_Layout.json. Exporting files into ArtSource does not require copying all seven
to Assets: copy only changed static + game_console FBX and the two manifests.
Keep the six other imported FBX files and their .meta intact to avoid unnecessary
FBX local-ID churn. Preserve existing .meta for the two updated models as well.

StudentRoomModelIntegration.Integrate() currently rebuilds the dedicated static
prefab AND all seven visual prefabs, replaces all seven StudentVisual instances,
and rewrites all seven pose/home/collider bindings from the manifest. It also
rewrites fixed mirror/player poses and existing presentation/transition settings.
Those writes are authorized only insofar as their protected final values remain
identical. This round does not exempt them or change the production tool.
It calls PrepareMaterials for all exported materials; the six floor materials
are special-cased by GUID and should never be regenerated. Unchanged other pickup
materials must also remain unchanged. Rebuilding an unchanged visual prefab may
still be investigated if its protected serialized file hash changes.
PrepareModel uses readable meshes, retains hierarchy and axis conversion, and
imports no animations/lights/colliders. This supports the vertex-based GBA check.

Integrate itself does not save the scene and it resets generated renderers from
the prefab. Restore the room's existing renderingLayerMask bit4 on newly generated
static/GBA renderers as in the previous approved integration, while preserving
all protected renderer configuration. Do not rerun lighting or shared room builders.
Saved clean Edit is required before 90. A failure is evidence to inspect, not a
reason to broaden exception lists. Full snapshots/deltas are on disk for diagnosis.

Reviewed source delta
Approved_SourceDelta.json is a read-only evidence copy of the parent's
Source_ComputerCorner.json, frozen SHA256:
c70cdaf634595325930ae11b1cdcde081aa41c7a025c4d2f7f4b9da0e8e0bc64.
The final validator requires this hash and exact 35 removed / 188 added / 41 moved
source-name counts. New objects must use StudentV3_ComputerDesk_ names.
It compares every baseline/final static layout record by sourceName, with numeric
tolerance 1e-5. Only the approved names may disappear/appear; approved existing
moved names may change transforms, world bounds and export path, but not type,
collider mode, visibility or unit scale. All unrelated furniture remains protected
even though it shares the static FBX. Complete source-layout deltas are written.
The one explicitly reviewed scale exception is StudentV2_Gaming_DeskMat: shorten
world X depth from .61 to .44 m without changing its local mesh. Only this exact
sourceName may change scaleUnity. A separate assertion requires world bounds
size (.44,.0036,.82) and center (-4.30,.8968,-.85), each component within 1e-5 m.
The parent has a separate source geometry audit for exact mesh/topology/material
preservation; this JSON comparison does not replace that audit.

Expected visual edit scope from current task and RootQA brief
Move the computer setup off the original study table into a separate west-side
computer corner; put the recognizable GBA on that desk at the authorized transform.
Remove both sneaker pairs (four shoe roots), keep the baseball bat/glove and bedside
slippers. Existing bed/mirror/room dimensions and other six functional pickups stay
fixed. The new identity root is StudentV3_ComputerDesk_Root; collection
Student_ComputerCorner_20261022. The module reuses eleven existing StudentV2
materials. No new floor or shader is required. Existing Gaming retains twenty
objects which move with the setup, while the GBA has twenty-one source objects;
all other source world matrices are reported unchanged by the parent.

Final outputs
Unity_FinalSnapshot.json: full current capture with normalized numeric JSON.
Unity_FinalVerification.json: all checks, unexpected object/file/material/layout
changes and complete allowed deltas. Console output is intentionally compact.
Runtime acceptance remains separate: RootQA handles actual walking, first-hit ray,
E pickup, complete hiding and normal mirror entry. Do not call static equality a
proof of actual visibility, reachability or inventory behavior.
