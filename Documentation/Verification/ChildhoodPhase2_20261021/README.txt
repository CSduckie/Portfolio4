Childhood room / Phase 2 proportional adjustment
2026-10-21 America/New_York

AUTHORIZED SEQUENCE
The Level1 development chat first matched the character, view and mirror floor
clearance to Level02, then released Unity to the modeling chat. The coordinator
authorized proportional furniture/room adjustments and matching template shell.
Level02 and the authored 2D world remain unchanged.

SAVED MODEL RESULT
Childhood: ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend
Template: ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend
Unity: Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity
Architecture uniformly 1.05 around finished floor .015 m:
  clear interior 9.8175 x 12.2325 m; clear height 4.70925 m;
  roof underside 4.72425 m; roof thickness .168 m.
Main cabinets, bookshelf, alarm/plant and matched contents: 1.10.
Chair: 1.15. Round rug and bedside small rug: 1.10.
Bed: retained latest 2.30 x 2.70 m; desk, backpack, violin case and gameplay toys
retain their sizes. Assemblies translate with the expanded walls and have
additional small spacing adjustments to keep doors/corners and window clear.
The template uses the same building/mirror geometry with its basic furnishings.

FIXED LEVEL02 CALIBRATION
Character height 1.75 m, view local Y 1.65 m, FOV 65 degrees.
Finished floor .015; grounded body Y .095; actual world eye Y 1.745.
Mirror aperture 6.72 x 3.70 m; frame outer 7.14 x 4.00 m.
Reflective bottom .15 m above finished floor; functional surface Unity centre
(4.66325,2.015001,-.45), yaw90, parent scale1. Source Blender centre (4.66325,-.45,2.015).
Source mesh origin differs from its geometric centre; use renderer/mesh bounds.
Projection multiplier 2; world scale 2.962964; real toy bounds .16875 m.

SYNCHRONIZATION
11 existing FBXs and 3 manifests replaced in place with original .meta GUIDs.
StaticRoom continues to be a live model-prefab instance. Existing independent
and additive prefabs received only required local transforms and outer placement.
Nested boxes stay local scale1 under the 1.10 toy cabinet; no double scaling.
15 animation references, paired doors, material remaps and colliders preserved.
Gameplay blocks/wand and home positions moved before Play so home caches refresh.
Scripts 48 and 49 are idempotent source migrations with complete .blend backups.
50 is an incremental Unity transform sync; 51 verification-folder method body
sets gameplay targets from the frozen baseline rather than accumulating offsets.
Do not rerun old Prepare/Integration/Binder/ChildhoodRoomRefinementSync migrations.

EXECUTED PLAY ACCEPTANCE
- All 5 gameplay block home caches match their new authored homes.
- Cube and triangle produce 1 x 1 projected bounds before/after a 90 degree turn.
- Cube at (183,5), triangle at (184,7) fall vertically onto the actual Start
  platform (X180..186, topY0) and settle within .003 m of its top.
- Production gravityOnlyInSide=false: gravity already runs in Room; preserved.
- Mirror Room -> Side -> Room completed through normal transitions.
- Both stored objects eject outward at 2.2 m/s on the first completed frame,
  visible, colliding, dynamic, gravity enabled, published platforms removed.
- Returned grounded eye remains Y1.745 and pitch0 across subsequent frames.
- All 15 furniture animators reach OpenIdle then Closed, all animated local
  node poses match the initial closed snapshot exactly after closing.
- One injected keyboard E through the actual Input System/RoomInteractor ray
  opens both wardrobe doors; the second door receives no separate interaction.
  Temporary input device, focus and camera are restored afterwards.
- Violin/bow 41 renderers exactly excluded; only 35 case-shell renderers eligible
  for the existing thin white 1.25 px highlight.
- Cube and triangle ResetHome errors are exactly0 after the roundtrip.
- PS D-pad repair and bed size visually inspected in Unity captures.
- No Unity console warnings/errors after runtime checks.

GEOMETRY / PRESERVATION EVIDENCE
Source_Phase2_Report.json: final source bounds, clearances and transform groups.
Template_Phase2_Reopen.json: saved template reopened and measured independently.
Unity_PrefabSync.json: existing prefab/node synchronization.
Unity_Phase2Gameplay_Report.json: gameplay placements and protected values.
QA_*.json and QA_*.png: actual Play measurements and screenshots.
Unity_FinalGeometry_Validation.json: final read-only dimensions/containment check.
_MirrorWorld_Before.jsonl and _MirrorWorld_AfterQA.jsonl: identical component
records (normalize CRLF/LF), including all references and authored transforms.
Level02 SHA256: 67E7C7213FB8CDB04D8795A1CEBEED0531AE33A2A4F9068319ED0C3D0939FEF5.

LIGHTING HANDOFF
Model/Play QA finished and scene saved in Edit Mode. Unity was explicitly handed
back to the Level1 development chat for expanded-room light/sky/Volume fitting,
preserving slightly yellow afternoon sunlight and clear image settings.
Lighting completion evidence is recorded separately when that chat releases Unity.

ADDITIONAL USER REQUEST: LEANING MUSIC STAND
The user added a music stand beside the violin case while lighting work continued.
52_music_stand.py creates a static 27-mesh low-poly metal folding stand, 12 degree
backward lean, about .50 x .44 x 1.28 m world bounds. The initial structural-wall
clearance did not account for the projecting blue dado. On the user's report,
the entire stand moved +.059 m Blender Y; every part is now checked against the
actual wall, dado, dado cap and skirting AABBs, with zero overlap.
Final minimum Y=-6.04525; blue dado face=-6.05325, leaving .008 m clearance.
The violin-case side gap is .0863 m, wardrobe gap .2848 m. Existing 1055 objects,
107 materials and 50 actions remain, plus one stand root and 27 mesh children.
Separate source export: ArtSource/SharedRoom/Childhood/UnityMusicStand.
Source backup: MirrorOfLife_ChildhoodRoom_PreMusicStand_52.blend.
Template is unchanged by this prop addition. See MusicStand_Source.json.

FINAL UNITY COMPLETION
MusicStand imported as an independent static prefab under
_Room3D/_ChildhoodAdditions/MusicStand and saved in Level1TestScene.
27 meshes / 28 source nodes match; actual Unity vertex bounds agree with Blender.
Every stand mesh was checked against 27 wall/dado/skirting meshes: zero overlaps.
All existing scene components and 15 furniture animation bindings were preserved.
Final read-only room geometry validation: 59 checks passed, no failures/warnings.
MusicStand_Unity_Fixed.png shows the corrected complete frame beside the case.
MusicStand_Unity_Final.json records saved Edit Mode, dirty=false and renderer=2.

Expanded-layout lighting and SSAO grain correction are complete; details and A/B
screenshots are in Lighting_Noise_Report.txt and Lighting/Noise evidence folders.
The Level1-only renderer and mirror-transition renderer inheritance are retained.
2D is unchanged; Level02 retains its recorded SHA256. Final console: no warnings
or errors. Blender source, template and final Unity hashes are recorded separately.
