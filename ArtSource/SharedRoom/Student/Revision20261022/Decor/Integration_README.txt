Student decor module — fixed for integration, 2026-10-22

Append collection Student_Decor_Revision from StudentDecorRevision.blend.
Root StudentV2_Decor_Root has identity TRS. Geometry uses main room Blender
coordinates; do not reposition the root. All 122 objects have StudentV2_ names.
The module contains 98 meshes / 91,878 triangles. Text is converted to mesh;
materials are ordinary independent materials. No image textures are required.

Remove the old roots and their descendants:
  Student_WallArt_Root
  Child_BedsideSlipper_L
  Child_BedsideSlipper_R
Do not remove the existing baseball bat, bed, bedside table or noticeboard.

Contents: fourteen original illustrated movie/game posters with typography;
four sneakers (two pairs), one baseball glove, two enlarged replacement
closed-toe slippers, and an independent dusty violin case beside the bed.
The closed case retains its separate lid and interior violin/bow geometry,
but has no animation or gameplay bindings. It is static decor for this module.
Four case shell meshes carry unity_collider='mesh'; other meshes use 'none'.

All fourteen actual printed faces point into the room. North posters clear
the noticeboard, west posters clear the window, south posters clear the
wardrobe. No posters are placed across the east mirror. Case-to-bed clearance
is 0.206 m and case-to-slipper clearances are 0.428 / 0.458 m.

The case top itself supplies the matte dust layer (20% sRGB lighter than its
original navy). Millimetre-size dust speckles and three shallow finger wipes
are offset above the measured top surface. Preview confirms no white flakes
or black intersections. Poster contact sheet preserves each mesh's local
transform; every poster is shown front-on.

Decor_Verification.json contains 13 passing structural / geometry checks.
Its moduleSha256 matches the final .blend:
c2c798e96a2312ce98bed6a15d1c927da5e5d1f4b434b03476858608e2f93da3
Main Student and Childhood source files were read only and were not modified.
No Unity / live Blender operations were performed by this module task.
