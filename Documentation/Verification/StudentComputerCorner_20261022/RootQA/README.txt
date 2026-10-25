Level02 computer corner regression — preparation only, not an executed test result
2026-10-22

No Unity or Blender access was used while preparing these files. No Assets, production script,
scene, source model or prefab was edited. Only this RootQA documentation folder was written.

REUSE DECISION
Reuse the previously executed RootJourneyQA input driver, whose reviewed source SHA-256 is
238E6BD9928DA242AF63DB82DC17F710771AA2A3ABC9F3D6444A59E14B7C9E78.
Source: Documentation/Verification/Level01To02Flow_20261022/Pending/RootJourneyQA.cs.txt
The earlier StudentRoomRevisionQA is shorter but has a hard-coded old game_console route,
weaker background-input cleanup, and a 180-second overall budget. Do not duplicate it here.
The selected driver already uses real synthetic Keyboard/Mouse input, production RoomMotor
walking, first-hit ray validation, one E press, inventory uniqueness, entire collectible renderer/
collider hiding assertions, normal mirror transition, screenshot capture, error counters, and
input-routing restoration. It previously passed the full Level01-to-Level02 journey.

ADAPTATION
01_InstallAdaptedDriver.cs.txt is an MCP execute_code method body, not a production source.
It reads and verifies the original source, then changes ONLY driver identity (including device
names and SessionState scope), evidence folder, and Begin's fresh scene/age/three-item guard.
New temporary class: RootComputerCornerQA.
New temporary file: Assets/_MirrorOfLife/Scripts/Editor/RootComputerCornerQA.cs.
Fresh required state: formal Level02 / Student / Room, game_console + lighter + baseball_bat
Available, no menu or transitions. The old Level1/Child/wand Begin guard cannot be used unchanged.
There is no giant copied source in this folder. The original remains untouched.

ROUTE CONFIGURATION
Run 00_InspectTargets through MCP after the modeler releases Unity. Inspect final furniture and
real Collider bounds. Populate Route.json with three target sections (any useful pickup order)
and collision-safe walking destinations in Unity XZ: { "x": -3.2, "z": -1.4 }.
Each section's waypoints start at the PREVIOUS section's last destination; its last point must
allow an unobstructed view ray to the collectible from standing eye height. The route should
start via the central aisle, approach the NEW computer desk, then reach lighter and bat without
crossing furniture. Do not use the old north desk game_console position or let the added desk
block the bat/cabinet. Set reviewedAgainstFinalScene=true only after checking those routes.
mirrorWaypoints is the actual walk back through the central aisle and toward the mirror.
Known previous mirror approach was (2.6,-0.45); validate the preserved mirror before reusing it.
Last known lighter approach was (-3.2,-3.345); bat (-3.25,-2.05). These are historical candidates,
NOT certified paths after the new west-side desk. Empty defaults intentionally refuse to run.
Mirror interaction hierarchy is resolved from the actual GameSession, not hard-coded.

EXECUTION ORDER — parent/operator owns Unity
1. Obtain editor ownership. Check MCP editor/state, formal Level02, saved clean Edit, no errors.
2. Capture baseline hashes (Level02, imported static/console visuals, protected gameplay/config).
3. Inspect targets and fill Route.json; run 01 installer through MCP. Wait compilation; Console.
4. Start fresh Play and wait for GameSession initialization. Run 02_StartRoute through MCP.
5. Poll 03_CompactStatus; allow actual frames/time. Do not press physical game controls.
6. It walks, aims, captures each object before/after E, then enters mirror normally and captures
   the Side inventory. Each E internally asserts Owned exactly once and zero active renderers/
   colliders under that collectible. All coordinates are walking goals, never teleport targets.
7. When Idle, inspect screenshots; specifically the GBA must be recognizable on the new desk,
   old desk computer removed, both sneaker pairs removed, bat/glove and bedside slippers kept.
   Check lower-left inventory icons after entry; state assertions alone do not validate pixels.
8. Run 04_AssertAndFinish. It checks 3 unique Owned items, hidden roots, Student Side input,
   zero errors/respawns/resumes/discarded steps, writes Runtime_Acceptance.json and calls Finish.
9. Stop Play normally; NEVER save runtime positions. Verify settings/devices restored. Run
   99_RemoveDriver through MCP; wait compilation, read Console; leave clean Level02 in Edit.
10. Compare hashes: QA must not change the authored scene, prefab, or gameplay/config assets.

FAILURE HANDLING / CLEANUP
Driver failure preserves evidence and restores routing. Inspect actual collisions/ray first hit;
do not disable colliders, move player, grant inventory, or call Interact directly to force a pass.
05_StopDriver explicitly stops an active run before normal Play stop. The inherited driver also
cleans on Play exit, assembly reload, and editor quit; SessionState restores interrupted routing.
Finish()/Stop() restores runInBackground and InputSystem focus/editor routing to their original
values and removes only its named temporary devices, restoring previous devices as current.
Resume exists but 04 refuses to call a resumed run a clean pass. If a route-only adaptation was
needed, preserve failed evidence, Stop, exit Play, start fresh and rerun the revised route.
99 removes only the temporary C# asset and its .meta via AssetDatabase.DeleteAsset. It refuses
while Play/compilation/routing/devices are still active. Nothing is placed into production builds.

COMPATIBILITY / SCOPE
Unity 6000.2.12f1, existing Input System + Newtonsoft + project assemblies; original source
already compiled in this project. Method bodies use existing MCP C#6 conventions. The new
guard/adaptation still needs compilation in Unity; no execution is claimed by these draft files.
Only direct yaw/private pitch aim and RoomMotor.SyncCamera(true) are used as orientation aids.
No transform positions, item grants, time scale, manual physics, camera bindings or transitions
are edited. No full Level01 journey or console F minigame replay is needed for this room-layout
scope unless new gameplay changes occur. GBA appearance still requires visual inspection.
