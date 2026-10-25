Computer chair / under-desk cabinet local source QA

84_ComputerCabinetGeometry.py runs in disposable background Blender. It reads the
saved Before backup and final main source, evaluates only nearby geometry for BVH
collision/support queries, and never saves a blend or writes Unity Assets.

Protected baseline comparison covers raw vertices, topology, UVs, material slots,
parent hierarchy, world matrices, modifier names/types/visibility. The only original
pickup moved is Visual_game_console, preserving its local geometry and orientation.
1461 other baseline objects remain protected. CableTray is the sole permitted
static adjustment: local vertex Y *= .46/.68, world centre Y = -.90; its topology,
UVs, materials, hierarchy and every other matrix/vertex component are checked.

Local checks cover new chair vs desk/cabinet, cabinet vs existing desk components,
GBA vs surrounding meshes, all ten actual chair wheels, cabinet plinth, shelf support,
cabinet opening clearances and nine unobstructed horizontal front-approach samples.
Runtime camera reach, E pickup and capsule traversal remain the main agent's Unity QA.

The initial report preserves the discovered three CableTray/cabinet mesh crossings
as Blender_ComputerCabinetGeometryQA_InitialCableTrayIssue.json. The main report is
updated only after re-reading a saved final source; source and backup hashes must
remain unchanged during each QA run. All measurements use Blender coordinates.
