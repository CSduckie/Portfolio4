Monitor / plant / wastebasket update — minimal static-only integration

Prepared outside Assets; no live Blender/Unity calls made by this helper task.
Formal target is saved Level02. No pickup, 2D, camera/player or lighting changes.
Parent has successfully captured the new baseline: 6912 object records, seven
pickup roots and 1042 hashes. Do not overwrite Unity_Baseline.json.

Latest source intent reported by parent
The screen is 25% larger, then lowered 12 cm; shorten its stand while leaving the
base fixed. Final monitor Blender XYZ bounds size is (.055,.8625,.5175), with
bottom Z=1.012 and top Z=1.5295. Twelve screen meshes plus one stand change;
two plant objects are removed; seven existing paper balls are rearranged and
28 paper balls plus two folded papers are added. Other 1433 source objects are
reported unchanged. These visual results remain for parent inspection; no extra
gameplay tests or changes are introduced by the lowered display.

Existing production helpers, read-only source audit:
Assets/_MirrorOfLife/Scripts/Editor/StudentRoomModelIntegration.cs
  private static void PrepareModel(string path, Dictionary<string, Material> materials)
    Imports/remaps only the given model; configures readable mesh, hierarchy and axes;
    does not modify material assets. Requires every imported material name in the map.
  private static GameObject BuildRoomPrefab(Layout layout, int layer)
    Uses NewPreviewScene, builds only the dedicated static prefab, checks mesh bounds,
    restores declared mesh/box colliders, adds the window safety barrier, checks roof,
    saves PF_StudentRoom_Static.prefab and closes its preview scene in finally.
  private static void ValidateSceneGeometry(Layout layout, Transform staticRoom,
                                           Transform mirror, Transform player)
    Checks imported geometry bounds, .015 floor, .15 mirror clearance, excluded mirror
    preview surface and actual floor under the preserved player spawn.
  private static string SnapshotHierarchy(Transform root)
  private static string CameraSnapshot(UnityEngine.SceneManagement.Scene scene)
Layout is the existing public nested StudentRoomModelIntegration.Layout class.
Exact signatures are resolved with GetMethod and asserted before any mutation.

The full Integrate() would rebuild all seven pickup prefabs, replace StudentVisuals,
rewrite pickup home/pose/colliders and run PrepareMaterials. It is unnecessary here.
Do not call it or copy any Pickup_*.fbx for this three-part static edit.

Minimal sequence for the parent:
1. In clean formal Level02, run 00_CaptureBaseline.cs.txt once before art import.
   It reuses the recently compiled ComputerCorner capture schema, but removes every
   GBA exception: all seven pickup trees/poses/colliders/identities/assets are protected.
2. Parent exports source and copies only revised StudentRoom_Static.fbx, Room_Layout.json
   and Materials.json if the exported material inventory changed. Preserve all .meta.
   This edit must use existing materials; no material/shader/color changes are needed.
3. Run StaticOnly_Integration.cs.txt. It loads current Student material assets plus
   six shared floor materials by GUID, invokes PrepareModel only for the static FBX,
   then BuildRoomPrefab. It never calls PrepareMaterials or BuildPickupPrefab.
4. The method replaces only _Room3D/_StudentRoom_Model/StaticRoom in an Undo group.
   Same-named renderers preserve their previous renderingLayerMask, with room bit4
   retained; new renderers receive bit4. The old static root is disabled only while
   validating the replacement, then removed. Exactly one final StaticRoom is required.
   Immediate checks compare all seven pickup trees, _MirrorWorld, player/mirror,
   camera settings, session/transition/projection/presentation and material values.
5. Inspect the larger screen, absence of the requested plant, and paper-filled basket;
   save Level02 explicitly, then run 90_CompareBaseline.cs.txt once.
   A normal brief visual Play check is enough; no need to rerun full pickup/2D journeys
   unless these narrow checks reveal an actual problem or a gameplay change occurs.

Asset rollback note
The method backs up the existing static prefab and its .meta to BeforeStaticPrefab/.
Scene Undo does not roll back imported FBX or saved prefab files. Parent retains the
pre-edit source/export backup. It intentionally leaves sceneSaved=false for review.
It does not call global SaveAssets, which could persist unrelated pending changes.

Concise final protection
90 reuses the same capture, writes full snapshots/deltas to this evidence directory
and returns compact counts. All scene records outside StaticRoom must be equal;
all seven pickup records and persistent root/component IDs must be equal; all non-
static world poses, _MirrorWorld/cameras/player/mirror/gameplay/RenderSettings match.
All production scripts/HUD, all material files, seven pickup FBX/prefab files,
childhood/template and other scenes/settings hashes are protected. Only static FBX,
static prefab, Room_Layout and Materials manifest files/.meta are allowlisted.
The static subtree may contain only Transform/MeshFilter/MeshRenderer/MeshCollider/
BoxCollider, with all renderers receiving room bit4. No new lights or scripts.

This preparation is not an executed integration or final verification result.
