2026-10-27 Adult office / canonical rev7 + forthcoming Viewfinder style package
READ-ONLY PREPARATION. These are C#6 execute_code bodies; not installed/executed.
Only Root owns Unity MCP. No asset, scene, source model or runtime file was modified here.

Observed base
  Current formal Level03 scene SHA256:
  4883a23ba005d93821d939fb1cb318421f704ebb5dd0ea0c9653ab55e27c62b8
  Root's live capture: Before/Core_Baseline.json, 5539 serialized object records.
  Installed Art/AdultRoom/Room_Layout.json is revision4; source BedOrientation_20261026
  is revision7 / bed-heading-matches-student-20261026 (942 objects / 912 meshes /
  90 mesh colliders). These counts are reference, not a claim about unreleased style art.
  _Room3D, _AdultRoom_Model, StaticRoom and AnimatedFurniture stay identity.

Known non-negotiable boundaries
  Five existing functional GameObjects/components preserve IDs/references/scale/colliders.
  Two NotebookPatch Book meshes, six material slots, local scales (.525,.084,.385),
  Islands Book localX=-.222, Cube ProjectionShape and BookProjectionSource references
  remain byte/serialization identical. No book-material helper from original builder.
  Original mirror functional surface width 6.72 x height3.7 x thickness.12 stays.
  No _MirrorWorld, Student/Childhood/Senior, gameplay, inventory, stage, UI, camera lens,
  RenderSettings or global _Lighting changes in this 3D integration.
  Existing suitcase collider already matches .505 x .98 x .354, center(0,.04,0),
  as verified against this fresh baseline. Do not reapply the obsolete old-size hint.

Execute sequence (Root reviews all code and actual source freeze first)
  1. Review the new ViewfinderStyle_20261027 delivery and compare protected positions,
     local animation interfaces and dimensions against rev7. Verify exactly 11 input
     files (8 FBX,3 JSON), every hash, material names/images, source object paths.
     Missing freeze or changed gameplay coordinates => stop, do not guess.
  2. Root creates RoomIntegration_Receipt.json beside Before/, with exact source,
     target, beforeSha256 and sha256 for each 11 input files; approved new material
     names; layoutSha256/furnitureSha256. Never set prefabGeometryValidated yet.
     Example full schema is in RoomIntegration10Assets.cs.txt comments.
  3. Root executes 10Assets. It reuses only the audited two leaf helper methods,
     not any old whole builder. Material edits stay within AdultRoom/Materials,
     existing material/FBX GUIDs persist. All controlled bytes/meta are captured for
     rollback. Missing texture pipeline is rejected rather than silently discarded.
     Helper source is SHA-pinned; if changed, review the actual methods before repin.
  4. Read actual postimport hierarchy. Static and 3 pickup Model nodes are nested
     FBX instances; the 4 animated AssetRoot/Motion groups are ordinary clones.
     New canonical root/slipper nodes should arrive via nested FBX import. Existing
     90 static collider overrides may become orphaned if source fileIDs changed.
     Do not flatten source world TRS or unpack the imported hierarchy.
  5. Execute 15Prefabs. It updates the SAME nine prefab assets (static,3 pickups,
     4 parts,assembly), rebinds actual source meshes/materials, keeps all TRS scales,
     applies manifest collider policy and furniture canonical closed poses/home data.
     It verifies true mesh-vertex bounds and original animation endpoint equivalence;
     retains the 16 clips and four controllers. Missing nested nodes/unknown clone
     topology/orphan colliders fail closed. An exact new furniture mesh path plan is
     needed if the style package adds objects to the cloned furniture.
  6. Inspect ACTIVE scene geometry, including nested instance overrides. Merely
     fixing the prefab asset is not enough: verify active static 90 collisions and
     all manifest mesh bounds, pure pickup bounds, 4 part mesh/collider references,
     material mapping, local rendering layer bit4 and source roof/window settings.
     If live scene overrides differ, patch only those identified art components
     under the existing wrappers; preserve outer transforms and gameplay objects.
     Only after this passes set prefabGeometryValidated=true in the reviewed receipt.
  7. Execute 20Scene. This performs the one-time revision4 migration with Undo and
     full pre/post serialized-object identity/raw/reference comparison. Exceptions
     are exact Transform position/rotation, original Lab homePosition (plus both
     home/placed on the four Motion interactables), old Slippers active=false,
     and CM_Room author pose. It neither writes assets nor saves the scene.
  8. Root performs full baseline protection using Core_Baseline.json with an exact
     new-art allowlist (the source canonical subtree changes paths; do not globally
     ignore _Room3D). No 2D implementation should run concurrently with this phase.
     Then test E four doors/drawers, paired cupboard doors, five pickup/return actions,
     notebook grid/project/mirror enter-exit, floor/spawn collision and visual camera.
  9. Save with CM_Room explicitly at migrated ViewTarget pose, then capture Saved.
     Read saved YAML and protected identities. Any Cinemachine edit preview drift
     must be resolved on CM_Room only; never restore the stale old room-camera pose.

Final expected scene coordinates (Unity XYZ metres)
  BookClimb       (-4.02675,.857,-4.23)    yaw90
  BookIslands     (-4.02675,.857,-5.43)    yaw90
  Mouse           (1.85325,1.055,5.065)   yaw90
  WorkDocuments   (3.95325,1.015,5.065)   yaw90
  Suitcase        (3.29325,.465,3.4)      yaw90
  FloorMirror     (4.66325,.015,-.45)     yaw90 scale(1.4,1,1)
  mirror surface  (4.66325,2.015,-.45)    inherited local P(0,2,0)
  Floor           (-3.73675,-.235,-.45)   yaw90 scale(24,.5,21)
  Explorer        (-2.73675,.065,-.45)    yaw90
  CM_Room         (-2.73675,1.715,-.45)   yaw90 (real ViewTarget-derived author pose)
  _AdultRoomLighting (-3.73675,.015,-.45) yaw90; child local/light fields unchanged
  DrawerLower/Upper: (4.093249,.320/.690,3.574999), manifest quaternion ~identity
  ArchiveLeft:  (2.937253,.293,-5.202002), quaternion ~yaw180
  ArchiveRight: (.910254,.293,-5.202002), quaternion ~yaw180
  Exact values come from final frozen manifests. Source model is already canonical:
  never apply migration D to the imported Model or its outer wrappers.

Remaining dependencies / reviewed limits
  New source frozen table/material and topology report are not yet available at draft
  creation. There is no claim that these snippets have compiled or passed Unity tests.
  15Prefabs intentionally does not replace nested Model when hierarchy cannot map;
  root may choose a separately reviewed replacement of ONLY that art subtree, with
  90 colliders regenerated and original outer wrapper/prefab GUID retained. The old
  wrappers, furniture functional nodes, NotebookPatch and gameplay must survive.
  The local art light group initially inherits rigid migration. Any later deliberate
  aesthetic color/intensity edits need their own exact local-light delta in QA.
