Level1 anti-aliasing and nearby block drop — 2026-10-21

FINAL STATUS — all requested AA/drop work and the discovered low-block push regression are complete.
- Tests_Final.json/xml: 26 passed, 0 failed, 0 skipped (10 push + 6 drop + 10 mirror/placement regressions).
- Final_AfterPush_EditorState.json: saved Level1, Edit Mode, dirty=false, runInBackground=false.
- Original spawn (0,.095,-5.41625), room eye localY1.65, CC height1.75/centerY.875/radius.3/skin.08/stepOffset.2 retained.
- Room remains SMAA High/renderer2; side/feed remain None/renderer1, effects and shadows off.
- Level1 has allowBlockDrop=true and pushLowBlocksBeforeStep=true. The new push option defaults false elsewhere.
- New 3.70m x 2.53m bed, courtyard sample, all 106 mirror-world 3D Colliders and daylight root remain present.
- SceneChanges_AfterPush.diff.txt shows exactly one new Level1 override: pushLowBlocksBeforeStep=1.
- ProtectedHashes.afterPush.json and Bed370_ProtectedHashes.afterPush.json preserve the protected rendering,
  daylight, Level02, latest Blender sources, room FBX/meta and layout files.
- Console at completion: no project errors; one MCP maintenance warning for clearing its orphan test job.

Low-block push resolution
- Real D/W diagnosis reproduced zero block displacement despite CanPushBlocks=true. The controller stepped
  over .16875m blocks beneath stepOffset=.2 and reported only downward movement contacts; normal/direction
  guards correctly rejected those contacts. See PushDiagnosticSummary.json and Tests_PushDiagnostic.json/xml.
- RoomMotor now optionally checks a short low sphere sweep before its actual horizontal movement. Initial
  overlaps and the first obstructing solid prevent pushing through a wall. Support-height and forward-point
  checks exclude the block underfoot; only ordinary Dynamic CarryableBlock bodies can enter the old queue.
- The query bottom uses the measured geometric feet (floor+skin). Height coverage includes the rotated small
  cube's maximum AABB height (.2923m) without changing model scale or controller calibration.
- Existing FixedUpdate impulse, mass response, horizontal speed cap and vertical velocity remain unchanged.
- First push-fix run passed 9/10. The remaining failure sampled Move directly after a FixedUpdate yield;
  the test helper now confirms actual Dynamic input and release samples before checking behavior. No physical
  assertion was relaxed. Final 26/26 includes wall, standing/walking off support, no input, disabled opt-in,
  held/placing/suspended/frozen states, pause/transition/grid/2D gates and a tilted small cube.
- Temporary collision diagnostics were removed from Assets; diagnostic source/results remain under Pending.
- Scope limit: this sweep was verified for the current Level1 collision configuration, not arbitrary custom
  include/exclude layer or IgnoreCollision settings. Other scenes keep the fallback disabled.

The sections below are historical AA/drop-stage evidence and intermediate failures, superseded by the final result above.

AA / drop implementation saved before bed 3.40m handoff
- Room only: SMAA High, existing renderer index2/post-processing/shadows retained.
- MirrorTransition now copies antialiasingQuality with antialiasing and renderer.
- Shared PC_RPAsset, PC_Renderer, DefaultVolumeProfile, Level1Room_Renderer,
  PF_ChildhoodDaylight and Level02 have unchanged SHA256 (ProtectedHashes.after.json).
- Side and MirrorFeed stay renderer1, AA None, post-processing/shadows off.
- 1920x1080 native ScreenCapture A/B: AA_A_None.png and AA_B_SMAA_High.png.
  Same pose, renderScale1, MSAA1; visible improvement on furniture edges/diagonal rails.
- Entry, exit and placement all retained SMAA High/index2 at runtime (AA_*.json).

X nearby drop
- Level1 RoomInteractor opt-in allowBlockDrop=true. Defaults false in other scenes.
- Child, normal held registered Move block only; excludes books, grid placement, 2D,
  pause/reset/transitions. X is free of existing T/G rotation. C remains ReturnHome.
- Configurable release distance .9m, below eye .55m, forward speed .6m/s.
- Origin overlap, conservative sphere sweep, actual shape destination checks; blocked
  drops retain held pose/state and request a clear space. No wall teleport.
- Reuses ReleaseToGravity, restores authored collision state, synchronizes Rigidbody,
  clears held/placement/highlight state; other stored sources/platforms remain intact.
- Chinese HUD and held prompt include X; Drop_Held_ChineseUI.png verifies layout.

Verification
- Tests_FirstAttempt: 7/17 passed. 10 failures exposed obsolete test assumptions:
  both shapes now MeshCollider; cube has a disabled legacy BoxCollider; actual room
  shape height is .16875m. Old mesh-component selection picked cube twice.
- Tests adapted to cube_/ramp_ IDs, authored Collider/Renderer states, active physical
  bounds. Behavior thresholds were not relaxed.
- Tests_SecondAttempt.json/xml: 16/17 passed. All 6 new X/E/drop/floor/repick/near-wall/
  mode/C-priority/repeat-home/other-stored-platform tests passed. Storage 4, placement
  transition 4, held-preview and C-orientation regressions passed.
- Remaining failure: existing RoomPush test moves Cube 0m, expected >.12m. Low block
  .16875m is below calibrated .2 stepOffset. This is being treated as a separate
  scale/collision regression; do not lower assertion or change character calibration.
- First run with mixed group/test filters executed zero tests and is NOT a pass.
  Second actual result recorded by project AcceptanceTestRunner; MCP lost its async
  completion callback after domain reload. Cleared the orphan only after Edit Mode
  and the saved XML showed the completed 17-test run.

Room floor evidence
- AA_PlacementAndDrop.json contains an obsolete landed=false probe. It read the
  disabled old BoxCollider (zero bounds) and used a guessed floor threshold.
- Correct evidence: Drop_RoomLanded_Sample1/2.json. Enabled MeshCollider body center
  .0993749, bottom .0149986, zero velocity, sleeping, unchanged across samples, then
  successful repick. Support ray hits Floor_Substrate; rest gap within contact margin.

Unresolved visual detail
- Certificate print still has small broken speckles after SMAA. Source/FBX layer gaps
  were verified by modeling (not coplanar). Runtime receive/cast shadows off on print
  did not remove them (Certificate_ShadowDiagnostic.png). No model/shadow edit saved.
- Room runtime near/far .05/40. Modeling has findings; continue diagnosis separately.

Handoff snapshot
- Level1 saved, Edit Mode, dirty=false, runInBackground=false, original spawn restored.
- Final_State.json records parameters. SceneChanges.diff.txt shows only 4 interactor
  fields and Room AA value changed; all furniture, lighting, 2D/calibration preserved.
- Console: 0 project errors, one MCP maintenance warning for clearing orphan test job.
- Editor released to modeling for already authorized bed 3.40m incremental sync;
  return required afterward for low-block pushing regression fix and verification.
