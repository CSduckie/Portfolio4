Adult suitcase packing rig — 2026-10-27

Blender source: MirrorOfLife_Adult_Packing.blend
Independent FBX: UnityExport/Models/Pickup_suitcase.fbx
Integration contract: UnityExport/Suitcase_Packing.json
Ordered renderer materials: UnityExport/Materials.json
FBX SHA256: 14bb1c29d46ca51b4814a17264dbf3ac670be7b87aec8abe0c2a879e7cc68671

This source includes the final MouseReference_20261027 revision. The suitcase
package contains only the suitcase visual. The room's static FBX is unchanged.
The source and export default to the original standing, closed pose and retain
the original pickup root, nested wrapper transforms, scale and exterior bounds.

The actual hollow Body and Lid are separate meshes. LidPivot rotates around
its local X axis from 0 to -110 degrees. Its raw assembly pivot is
(-0.01707317, 0.00631362, 0.86938161). This includes a 12 mm raw Z clearance
correction for the original carry handle; closed exterior vertices are retained.

Independent animation takes (24 fps, 0.75 seconds each):
  Adult_Suitcase_Open
  Adult_Suitcase_Close
Only LidPivot has changing animation channels. Other room animation is retained.
Each FBX take also contains constant baked TRS channels on other exported
nodes. If using the alternative child PackingPose placement, filter imported
clips to LidPivot bindings first, or those constant channels can reset the
child pose. The agreed whole-functional-root placement leaves PackingPose at
identity and is compatible with these clips without that alternative.
Blender NLA ranges: Open 1–19, Close 33–51; FBX takes are each 0–18.

Runtime strategy agreed with the Unity coordinator:
  Rotate and ground the entire functional pickup root using renderer Bounds.
  Keep Suitcase_PackingPose at identity in that strategy.
  The manifest's flat child transform is an alternative visual-only reference.
  Do not combine both root and child flat rotations.
  Animate only the work-document visual toward ContentsTarget, with world
  rotation matching that target and final uniform world scale 0.70. Do not
  scale its gameplay root or collider. Target already cancels inherited scale.
  Reuse the closed suitcase appearance in 2D; sizing and gameplay belong to
  the Unity coordinator. No Unity scenes were edited by this modeling task.

Previews:
  Previews/Suitcase_Open.png
  Previews/Suitcase_FlatClosed.png

Verification:
  QA/Source_Isolation_QA.json — 1035 pre-existing objects preserved;
    20 frozen baseline files unchanged.
  QA/Motion_Geometry_QA.json — 111 angles checked, no Body/Lid penetration.
    Closed split-strap seam faces have zero-depth contact as documented.
  QA/Suitcase_Export_Source_QA.json — exporter invariants and actual paths.
  QA/Suitcase_Independent_QA.json — 22/22 binary-FBX checks passed: exact
    exterior triangles/materials, two lid-only takes, support plane, real
    hollow lining, and actual work-document fit at world scale 0.70.
  QA/audit_packing_export.py — independent binary-FBX audit entry point.

Use exact paths and per-renderer ordered material slots from the manifest;
do not assume Blender export names lack .001 suffixes or repeat the historical
coordinate migration. Keep existing functional root references and scripts.
