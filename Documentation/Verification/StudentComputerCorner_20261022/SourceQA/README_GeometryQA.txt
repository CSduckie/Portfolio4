Computer-corner saved-source geometry QA

83_ComputerCornerGeometry.py opens the Before .blend backup and final student-room
source in a separate background Blender process. It never saves or exports either
file and does not access live Blender, Unity, or Assets.

Run only after the source owner confirms the final main source was saved:
E:/steam/steamapps/common/Blender/blender.exe --background --factory-startup --disable-autoexec --python E:/Portfolio4/Documentation/Verification/StudentComputerCorner_20261022/SourceQA/83_ComputerCornerGeometry.py

Outputs:
- Blender_ComputerCornerGeometryQA.json: complete measured evidence.
- Blender_ComputerCornerGeometryQA_Summary.txt: compact result and exceptions.

Checks:
- The 1226 protected baseline objects retain local mesh vertices, topology, UVs,
  material-slot references, evaluated world vertices, parents and world matrices.
  This covers the old L desk/chair/lamp/books/slippers/bed/mirror and six unmoved pickups.
- Only the authorized sneaker/old decorative console/controller/cable branches are
  removed, and all new objects belong to the independent computer desk branch.
- The original computer and functional GBA retain local geometry and move rigidly;
  mat resizing is explicitly permitted and its final bounds are checked separately.
  The final 14 named monitor/screen meshes also receive the authorized +X 10 mm
  clearance adjustment, checked exactly; speakers and the GBA do not receive it.
- Seven gameplay pickup IDs persist, with one original GBA and one monitor.
- Evaluated triangle BVH surface crossings are checked against external scene meshes
  for GBA, keyboard, mouse, monitor, tower and desk frame. Internal assembly overlaps
  are excluded; 0.2 mm is the broad-phase tolerance for near-contact line decoration.
- Actual underside points are checked for GBA, keyboard body, mouse body, monitor
  base, all four desk feet and all four tower feet. Cables are not treated as feet.
- Monitor/wall distance includes both vertex-to-face and finite-edge distance;
  whole-wall AABBs alone are not accepted as wall-clearance measurements.
- Desk/bat/glove/supply-cabinet horizontal separations are reported.
- Source and baseline SHA256 are unchanged during the run.

The JSON is evidence for the recorded source hash only. It does not replace Unity
pickup/return, physical-collider, walking-route, lighting or visual screenshot QA.
It checks surface crossings of separate groups, not arbitrary manifoldness or all
intentional internal overlaps of every pre-existing decorative model.
