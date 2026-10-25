Student pickup revision — 2026-10-22

DELIVERY
StudentPickupsRevision.blend is the saved module, not a placed room. Seven identity
Visual_<itemId> roots intentionally overlap at world origin for individual export.
Append collection Student_PickupRevision: it explicitly contains all 59 objects
(seven roots and 52 direct mesh children), including the original three visuals.
This exact libraries.load collection entry point was tested in a fresh empty scene.
All mesh children are directly under their root, local transforms are identity,
root scale is (1,1,1), and geometry has bottom-center origin. No saved preview
camera/light/floor, animation, collider, rigidbody, or gameplay behavior exists.
Blender axes: Z up, front -Y. Standard room export: Unity=(Blender X,Z,Y).

REVISED OBJECTS — dimensions below are Unity width / height / depth in metres
Visual_student_weight_1: .52 / .22 / .22; Box center (0,.11,0); terracotta mark.
Visual_student_weight_2: .52 / .22 / .22; Box center (0,.11,0); teal mark.
Visual_student_weight_3: .52 / .22 / .22; Box center (0,.11,0); ochre mark.
Each is a horizontal X-axis dumbbell with two stacks of rubber-covered metal
discs, a steel grip, collar, end caps, and one/two/three small colour ticks.
One direct mesh per root; 2296 / 2324 / 2352 triangles respectively.
Normal resting height .22 m; root bottom Z=0. The flat 16-sided plate contact
patches span X[-.17646,.17646], Y[-.02188,.02188] at Z=0. This gives support at both
ends and on both sides, rather than balancing on a single corner or an upright loop.

At the parent's proposed source positions (-4.44,-3.85/-3.345/-2.84,1.22436),
use yaw 0 so the .52 long axis follows cabinet depth X. World X extents then
[-4.70,-4.18] fit top [-4.739,-4.172]; transverse .22 extents leave .285 m gaps
between the three objects. The physical contact patches have more edge clearance.
Do not apply the old -90-degree weight yaw. Retain item IDs and existing pickup roots.
The default horizontal pose stays below the existing .30 m low-block push threshold.
A .52 m long object rotated upright can exceed .30 m AABB height; geometry alone
cannot forbid that. No body constraints, motor changes, or behavior were added.

Visual_suitcase: .56 / 1.15 / .34 including the extended pull handle.
Full-root Box center (0,.575,0). Body, four wheels and top carry loop are about
.902 m high; the telescopic handle extends to 1.15 m. One direct mesh, 5280 triangles.
Hard-shell split body, front/rear ribs, four spinner assemblies with forks/swivel
stems/tyres/rims, two metal pull rails, top and side carrying handles, zipper rails
and two pull tabs, wrapped belt/buckle, luggage tag, and travel patch are included.
Four caster contact groups reach Z=0, one in each quadrant. Overall contact bounds
X[-.22259,.18844], Y[-.09839,.10951]. The side carry handle makes the visual body
slightly asymmetric inside the overall bottom-centered bounds; this is intentional.
All details, wheels, and extended handle belong to the same root mesh, so the entire
bag follows one pickup. No separate moving wheel or handle behavior is authored.

UNCHANGED OBJECTS
Visual_game_console: .320 / .173204 / .060816; center (0,.086602,0); 20 meshes.
Visual_lighter: .047288 / .120 / .029492; center (0,.060,0); 10 meshes.
Visual_baseball_bat: .079823 / .900 / .078722; center (0,.450,0); 18 meshes.
Original geometry, UVs, material slots, root properties, and local transforms match
their original hashes. The original source module is untouched. The handheld's
pre-existing 32 degenerate triangles were retained to honour the unchanged-geometry
scope; all four new revision meshes have zero degenerate triangles.

FILES / QA
build_pickups_revision.py deterministically reads the original module and writes
only this revision folder; it then creates previews in memory after saving.
StudentPickupsRevision_Manifest.json: dimensions, mesh/material list, linear colour
values, roughness/metallic values, support plane and floor-to-bounds-center offsets.
StudentPickupsRevision_Verification.json: reopened-file identity/direct-parent/
support checks, original three visual hashes, and source/output SHA-256 values.
verify_pickups_revision.py is read-only for models and writes only its QA report.
StudentPickupsRevision_Overview.png / Dumbbells_Detail.png / Luggage_Front.png /
Luggage_Rear.png were visually inspected. All use the actual final geometry.

Original module SHA-256:
de0ea02243af0bdb7fa3f4e762e52d90ae7877bf8ac9de1c696b5cce743f43fd
Revision blend SHA-256:
d50eefc6041650e5383aaaaa3fe87ec73b939ff7b778f7388e7daeb33627d50c
CollectionAppend_Verification.json records the collection-only fix and successful
actual append; no geometry, hierarchy transforms or material slots changed.
No live Blender/Unity calls, Unity Assets changes, or main room source edits were made.
