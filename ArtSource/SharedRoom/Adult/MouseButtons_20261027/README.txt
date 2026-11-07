Adult Level03 mouse button visual patch — 2026-10-27

Source: MirrorOfLife_Adult_MouseButtons.blend (independent complete room source).
Model to integrate: UnityExport/Models/Pickup_mouse.fbx.
Contract/material references: UnityExport/Mouse_Patch.json, Mouse_Materials.json.
Before/after matched close-ups: Previews/Mouse_Before.png, Mouse_After.png.

Only Adult_Mouse_Button_0 and Adult_Mouse_Button_1 geometry/bevels changed.
Each key is reduced from 73 x 98 x 17 mm to a tapered 44/37 x 65 x 5 mm surface.
Keys follow the existing palm shell with 3 mm exposure, instead of broad raised blocks.
Palm shell, base, wheel, overall external dimensions, node transforms, hierarchy,
names, material slots and pickup root interface remain unchanged.
Low-poly faceted shading and the existing rev8 Adult material palette are retained.

Only one mouse branch exists in the room source. The independent pickup FBX is
exported from that exact branch, so in-room and pickup visuals stay consistent.
The frozen rev8 static room FBX excludes this branch; do not reimport the whole room.

Unity: replace the existing Pickup_mouse visual asset preserving its .meta/GUID
and the existing mouse prefab/functional root. Keep its Collider, LabInteractable,
homePosition and scene root transform. Use current material references by NAME.
No migration, scale, pivot, animation, gameplay or scene-script change is required.
This task did not operate Unity or modify the frozen rev8 source/export package.

Source and export checks are under QA/; the independent FBX audit follows delivery.
