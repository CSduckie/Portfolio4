2026-10-22 / Child Level 01 school, shop, bases and left-moving clouds

User request: replace the residential-looking school with a Blender low-poly
school; use existing Shop assets; align the two left house bases; drift clouds left.

Delivered source: ArtSource/ChildTownSchool/LittleOakSchool.blend
Authoring script: ArtSource/ChildTownSchool/build_school.py
Export: Assets/_MirrorOfLife/Art/ChildTownSchool/Models/LittleOakSchool.fbx
School: 11 meshes, 4772 triangles, classroom window rows, paired entrance doors,
projecting canopy, clock, school sign, open-book crest. Independent flat palette
materials use the established ChildTownPalette shader in Unity.
Scene: Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
Rebuild entry: MirrorOfLife.Editor.ChildTownSunnyPass.Apply()
SchoolPass.Build is called once with the new Sunny root during the full rebuild.

School art footprint: X276.125..283.875, bottom Y3.02, front Z44.8.
Existing SchoolPlatform, NPC, goal, steps, triggers and gameplay were not moved.
Native Shop02 now forms TOWN MARKET on the connector street, around X233.1.
The decorative tree in front of this storefront is hidden and preserved.
Two left house grey-skirt upper edges are both Y0.05; roofs remain Y3.9.
Measured doorway bottoms: Start 0.017696, Left 0.021802, horizontal road Y0.012.
Cloud speeds -0.20/-0.25/-0.30/-0.35; all 14 active clouds drift left in local
coordinates under the existing parallax parent and wrap to the right edge.

Validation: protected baseline current + saved scene checks pass. Original
colliders 106 + previously authorized left extension 1 = 107, unchanged here.
Actual Play Mode inspected school and shop. 14 negative-speed/wrap checks pass;
live drift sample agrees with speed and elapsed simulation time (Cloud_Checks.txt).
Rebuild performed again to check exactly one new school and one market remain.
During repeated rebuild, corrected an existing material self-copy assertion and
road-mesh asset name mismatch in SunnyPass; no visual/physics changes from those fixes.
Unity left in Edit Mode, saved, runInBackground=false.

01_School / 02_Market / 03_Houses are unobstructed scene-camera art previews.
04_School_Runtime / 05_Market_Runtime show actual HUD gameplay captures; school
runtime capture predates only the final decorative fence/hedge and sign alignment.
Blender_School.png is the source model preview; School_Town_Review.png is the review sheet.
