Student computer cabinet: two independent animated drawers
2026-10-22. This file is an execution plan, not a claim that Unity runtime QA has passed.

Authorized production code
1. AnimatedRoomFurniture.cs: add interactionAgeMask = 1. TryInteract checks this bitmask instead of the hardcoded Child enum. Existing childhood furniture remains Child-only by default. LabInteractable.ageMask is still checked independently. New drawers set both masks to 2.
2. StudentComputerDrawerIntegration.cs: dedicated editor import/binding utility. RoomInteractor and LabInteractable stay unchanged. Existing E raycasts resolve each moving drawer's own LabInteractable. Pairing is None/null, so toggling one drawer cannot toggle its sibling.

Import order (parent owns live Editor)
1. This round's 00 baseline has been captured. Preserve the Before folder.
2. Copy revised static FBX/layout according to the reviewed source report. Do not call StudentRoomModelIntegration.Integrate or PrepareMaterials.
3. Execute StaticOnly_Integration.cs.txt. It replaces only StaticRoom and requires all seven pickup trees, mirror, 2D, player, cameras and gameplay bindings to remain exactly unchanged. Review, then save the formal Level02 scene.
4. Copy source UnityExport/Drawer_Animations.json to Assets/_MirrorOfLife/Art/StudentRoom/Drawer_Animations.json and Models/Drawer_Upper.fbx + Models/Drawer_Lower.fbx to that Art folder's Models directory. No material files are generated or overwritten.
5. Compile the two approved production scripts. Execute 50_ImportDrawers.cs.txt. It calls StudentComputerDrawerIntegration.Integrate(), writes Drawer_Integration.json, and intentionally leaves the scene unsaved for review.
6. Handle the separately approved GBA flat pose, its home position/collider and existing pickup visibility through the parent's narrow pickup update. Drawer integration deliberately protects all seven pickup roots and does not adjust the GBA.
7. Parent reviews/saves Level02, then runs the protection comparison and concise E-key runtime QA. Do not run the earlier whole-room migrations.

New scene hierarchy
_Room3D/_StudentRoom_Model/AnimatedDrawers/Drawer_Upper/AssetRoot/Motion
_Room3D/_StudentRoom_Model/AnimatedDrawers/Drawer_Lower/AssetRoot/Motion
Each scene drawer wrapper takes its closed position from the manifest, identity rotation and scale 1.
AssetRoot retains the effective FBX axis/scale conversion, owns the Animator, applyRootMotion=false, cullingMode=AlwaysAnimate.
Motion owns LabInteractable and AnimatedRoomFurniture. Its local animation is preserved from the FBX; the required WORLD displacement is Unity +X 0.32m.
Each drawer has 10 mesh renderers. Only its front, bottom, back, and two side panels receive MeshCollider, as explicitly declared in the source manifest. The three handle parts and two moving rails have no colliders. There is no whole-cabinet collider added by this tool.
All new renderers include renderingLayerMask bit 4, and no new GameObject is static.

Independent reusable resources
Assets/_MirrorOfLife/Prefabs/Rooms/Student/AnimatedDrawers/PF_Student_Drawer_Upper.prefab
Assets/_MirrorOfLife/Prefabs/Rooms/Student/AnimatedDrawers/PF_Student_Drawer_Lower.prefab
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Controllers/Drawer_Upper.controller
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Controllers/Drawer_Lower.controller
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Animations/Drawer_Upper_Open.anim
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Animations/Drawer_Upper_Close.anim
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Animations/Drawer_Upper_Closed.anim
Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers/Animations/Drawer_Upper_Opened.anim
The lower drawer has the same four filenames with Drawer_Lower.
Open/Close each last 15/24 = 0.625 seconds, do not loop, and have reciprocal endpoints. Closed/Opened are endpoint holds.
The controller has independent bool IsOpen and four states Closed -> Opening -> OpenIdle -> Closing. One E press requests the new state; no hold is required. If E is pressed again during motion, the current clip finishes, then the latest requested endpoint is applied through the reverse clip. No per-frame input component is added.
Prefab LabInteractable.session is intentionally null: the scene instance binds it to the existing Level02 GameSession. Reuse requires binding the instance to its own existing session.

Built-in import assertions
- Formal saved Level02 in idle Edit Mode; never switches/saves scenes.
- Exactly Drawer_Upper/Lower; exact source positions, identity placement rotation/scale, 0.32m travel and 0.625s duration.
- Exact ten source objects/five collidable panels per drawer, no static geometry outside Motion.
- FBX material slots reference existing unchanged StudentRoom materials.
- Open/Close endpoints agree; declared world travel and final closed renderer bounds match the source.
- Existing seven pickup trees, _MirrorWorld, player, mirror, all camera settings, gameplay bindings and all material serialized values stay unchanged through this import.
- Scene edits have an Undo group; generated dedicated assets are not rolled back by scene Undo. Parent backups remain authoritative.

Validation performed by file-only agent
The changed Runtime and Editor code compiled offline with the installed Unity 6000.2.12f1 Roslyn compiler and the project's existing Runtime/Editor response-file references (both exit code 0, no diagnostics). Output is under OfflineCompile and outside Assets.
No live Unity or Blender operations were performed by this agent. Imported takes, bounds, scene bindings and E interaction still require the parent's live execution/verification.
