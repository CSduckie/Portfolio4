Adult mouse reference revision V2 — 2026-10-27

Latest source: MirrorOfLife_Adult_MouseReference.blend
Latest standalone visual: UnityExport/Models/Pickup_mouse.fbx
Integration contract and material reference: UnityExport/Mouse_Patch.json, Mouse_Materials.json
Matched closeups: Previews/Mouse_Original.png, Mouse_FirstRevision.png, Mouse_ReferenceRevision.png

The user supplied a low-poly mouse reference and asked for web modeling references.
Visual reference consulted: https://booth.pm/ja/items/7683969
No commercial asset was bought or downloaded; existing project geometry was revised.

The keys now form the actual front shell surface with a narrow center seam and a
recessed rear joint, instead of extra raised panels. The mouse keeps its existing
overall outer dimensions, base, wheel, position, pickup root, pivot and hierarchy.

Changes from frozen MouseButtons_20261027:
Adult_Mouse_PalmShell: front top faces split into the two buttons; narrow seam underlay.
Adult_Mouse_Button_0/1: integrated front shell portions with 3 mm internal thickness.
PalmShell now uses two material names: ADULT_Paper and ADULT_Graphite.
Buttons remain ADULT_Ceiling; base remains ADULT_Dark; wheel remains ADULT_Graphite.
Unity may reorder submeshes; retain material correspondence by name, not Blender indices.

Only replace the independent mouse visual asset, preserving the existing .meta/GUID,
Prefab root and gameplay Collider/LabInteractable/homePosition. No scene reimport,
scale change or coordinate migration is needed. This branch is the room source mouse;
the static room FBX continues to exclude the independently exported pickup.

All other furniture and assets, the original rev8 package, and the first mouse patch
are preserved. No Unity or Assets write was performed by this modeling task.
