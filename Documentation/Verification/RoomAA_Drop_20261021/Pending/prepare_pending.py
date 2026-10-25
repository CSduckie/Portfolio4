from pathlib import Path
import hashlib
import json
import difflib

root = Path(r'E:\Portfolio4').resolve()
out = root / 'Documentation/Verification/RoomAA_Drop_20261021/Pending'
out.mkdir(parents=True, exist_ok=True)
paths = {
    'GameInput': 'Assets/_MirrorOfLife/Scripts/Runtime/Player/GameInput.cs',
    'RoomInteractor': 'Assets/_MirrorOfLife/Scripts/Runtime/Interaction/RoomInteractor.cs',
    'LabHud': 'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/LabHud.cs',
    'ChildhoodRoomChinese': 'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/ChildhoodRoomChinese.cs',
}
sources = {}
manifest = {}
for name, rel in paths.items():
    data = (root / rel).read_bytes()
    sources[name] = data.decode('utf-8-sig').replace('\r\n', '\n')
    manifest[name] = {'source': rel, 'source_sha256': hashlib.sha256(data).hexdigest().upper(),
                      'source_bytes': len(data), 'source_newline': 'CRLF' if b'\r\n' in data else 'LF',
                      'pending': name + '.cs.txt'}

def replace_once(name, old, new):
    assert sources[name].count(old) == 1, (name, old[:100], sources[name].count(old))
    sources[name] = sources[name].replace(old, new, 1)

replace_once('GameInput',
    '        public bool CancelPressed { get { return Keys != null && Keys.cKey.wasPressedThisFrame; } }',
    '        public bool CancelPressed { get { return Keys != null && Keys.cKey.wasPressedThisFrame; } }\n'
    '        public bool DropHeldPressed { get { return Keys != null && Keys.xKey.wasPressedThisFrame; } }')

replace_once('RoomInteractor',
    '        public MirrorGridPlacement gridPlacement;\n',
    '''        public MirrorGridPlacement gridPlacement;
        [Header("Nearby block drop (opt-in)")]
        [Tooltip("Enable only in the child room that allows X to drop held building blocks nearby.")]
        public bool allowBlockDrop;
        [Min(.1f)] public float blockDropDistance = .9f;
        [Min(0f)] public float blockDropBelowEye = .55f;
        [Min(0f)] public float blockDropForwardSpeed = .6f;
''')

replace_once('RoomInteractor',
    '        public bool IsPlacing { get; private set; }\n',
    '''        public bool IsPlacing { get; private set; }
        public bool CanDropHeld
        {
            get
            {
                if (!allowBlockDrop || !IsHolding || IsPlacing || view == null || session == null ||
                    !session.RoomInputActive || session.State.Age != LifeAge.Child ||
                    (gridPlacement != null && gridPlacement.IsActive) ||
                    HeldProp.kind != InteractionKind.Move || HeldProp.GetComponent<BookProjectionSource>() != null ||
                    session.projection == null || session.projection.blocks == null) return false;
                var block = HeldProp.GetComponent<CarryableBlock>();
                return block != null && block.isActiveAndEnabled && block.State == CarryableBlockState.Held &&
                    System.Array.IndexOf(session.projection.blocks, block) >= 0;
            }
        }
''')

replace_once('RoomInteractor',
    '            { ReturnHeld(); session.Tell("Block returned to its home position."); return; }\n',
    '''            { ReturnHeld(); session.Tell("Block returned to its home position."); return; }
            if (CanDropHeld && session.input.DropHeldPressed)
            {
                // Pause and resets win regardless of GameSession/RoomInteractor update order.
                if (!session.input.MenuPressed && !session.input.ResetPressed && !session.input.RestartPressed)
                    DropHeld();
                return;
            }
''')

replace_once('RoomInteractor',
    '            if (focus != null && session.input.InteractPressed) focus.Interact(this);\n',
    '''            if (CanDropHeld) Prompt += "\\nX / Drop nearby   C / Return home";
            if (focus != null && session.input.InteractPressed) focus.Interact(this);
''')

replace_once('RoomInteractor',
    '            session.Tell(gridPlacement!=null && gridPlacement.isActiveAndEnabled ? "Block held. Left click opens the mirror grid. WASD moves one cell; Q/Z rotates 90 degrees." :\n',
    '''            session.Tell(CanDropHeld ? "Block held. Left click places it in the mirror; X drops it nearby; C returns it home." :
                gridPlacement!=null && gridPlacement.isActiveAndEnabled ? "Block held. Left click opens the mirror grid. WASD moves one cell; Q/Z rotates 90 degrees." :
''')

drop_methods = '''        public bool DropHeld()
        {
            if (!CanDropHeld || (session.input != null && (session.input.CancelPressed || session.input.MenuPressed ||
                session.input.ResetPressed || session.input.RestartPressed))) return false;
            var prop = HeldProp;
            var block = prop.GetComponent<CarryableBlock>();
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f)
                forward = Vector3.ProjectOnPlane(session.room != null ? session.room.transform.forward : transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 releasePosition;
            if (!TryFindBlockDropPosition(block, forward, out releasePosition))
            {
                session.Tell("Not enough room to drop the block. Step back or face a clear space.");
                return false;
            }
            Quaternion releaseRotation = prop.transform.rotation;
            prop.transform.SetPositionAndRotation(releasePosition, releaseRotation);
            block.ReleaseToGravity();
            // Synchronize the newly dynamic body before interpolation or the next physics step.
            var body = block.Body;
            body.position = releasePosition; body.rotation = releaseRotation;
            body.linearVelocity = forward * Mathf.Max(0f, blockDropForwardSpeed);
            body.angularVelocity = Vector3.zero;
            prop.IsHeld = false; prop.Highlight(false);
            HeldProp = null; IsPlacing = false; bookPlacementLocked = false; ClearFocus();
            Prompt = "E / Pick up    WASD / Explore    Mouse / Look";
            Physics.SyncTransforms();
            // PickUp already removed this block's projection. Other confirmed blocks remain untouched.
            session.projection.UpdatePreview();
            session.Notify();
            session.Tell("Block dropped nearby. Aim at it and press E to pick it up again.");
            return true;
        }
        private bool IsBlockDropObstacle(Collider other, Transform block)
        {
            if (other == null || other.isTrigger || other.transform.IsChildOf(block)) return false;
            Transform actor = session.room != null ? session.room.transform : transform;
            return !other.transform.IsChildOf(actor);
        }
        private bool TryFindBlockDropPosition(CarryableBlock block, Vector3 forward, out Vector3 position)
        {
            position = Vector3.zero;
            Transform source = block.transform;
            Vector3 heldPosition = source.position;
            Quaternion heldRotation = source.rotation;
            float radius = .05f;
            // Held colliders are disabled; derive a conservative radius from the real world mesh.
            foreach (var filter in block.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    foreach (var vertex in filter.sharedMesh.vertices)
                        radius = Mathf.Max(radius, Vector3.Distance(heldPosition, filter.transform.TransformPoint(vertex)));
            var actor = session.room != null ? session.room.GetComponent<CharacterController>() : GetComponent<CharacterController>();
            float actorRadius = actor != null ? actor.radius * Mathf.Max(Mathf.Abs(actor.transform.lossyScale.x),
                Mathf.Abs(actor.transform.lossyScale.z)) : .3f;
            float nearest = actorRadius + radius + .04f;
            float farthest = Mathf.Max(.1f, blockDropDistance);
            if (farthest < nearest) return false;
            Vector3 eye = view.transform.position;
            float queryRadius = radius + .015f;
            try
            {
                Physics.SyncTransforms();
                // SphereCast ignores initial overlaps, so reject external obstacles at its origin first.
                foreach (var other in Physics.OverlapSphere(eye, queryRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    if (IsBlockDropObstacle(other, source)) return false;
                for (int sample = 0; sample < 4; sample++)
                {
                    float distance = Mathf.Lerp(farthest, nearest, sample / 3f);
                    Vector3 candidate = eye + forward * distance - Vector3.up * Mathf.Max(0f, blockDropBelowEye);
                    Vector3 delta = candidate - eye;
                    bool blocked = false;
                    foreach (var hit in Physics.SphereCastAll(eye, queryRadius, delta.normalized, delta.magnitude,
                        Physics.AllLayers, QueryTriggerInteraction.Ignore))
                        if (IsBlockDropObstacle(hit.collider, source)) { blocked = true; break; }
                    if (blocked) continue;
                    source.SetPositionAndRotation(candidate, heldRotation);
                    if (!block.CanOccupyCurrentPose()) continue;
                    position = candidate;
                    return true;
                }
                return false;
            }
            finally
            {
                // A rejected candidate must leave the held pose, parent, colliders and state unchanged.
                source.SetPositionAndRotation(heldPosition, heldRotation);
                Physics.SyncTransforms();
            }
        }
'''
replace_once('RoomInteractor', '        public bool RotateHeld(Vector3 axisDegrees)\n',
             drop_methods + '        public bool RotateHeld(Vector3 axisDegrees)\n')

replace_once('LabHud',
    '            controls.text=grid ? ',
    '            bool roomDrop=interactor!=null && interactor.allowBlockDrop && session.State.Age==LifeAge.Child;\n'
    '            controls.text=grid ? ')
old_hud = r'\nC Return held block\nESC Pause / Release cursor'
new_hud = r'\n"+(roomDrop ? "X Drop nearby / C Return home" : "C Return held block")+"\nESC Pause / Release cursor'
assert sources['LabHud'].count(old_hud) == 2
sources['LabHud'] = sources['LabHud'].replace(old_hud, new_hud)

new_labels = '''            { "X Drop nearby / C Return home", "X 就近丢下 / C 放回原位" },
            { "X / Drop nearby   C / Return home", "X 就近丢下   C 放回原位" },
            { "Block held. Left click places it in the mirror; X drops it nearby; C returns it home.", "已拿起积木。左键放入镜中，X 就近丢下，C 放回原位。" },
            { "Not enough room to drop the block. Step back or face a clear space.", "空间不足，无法丢下积木。请退后或朝向空旷处。" },
            { "Block dropped nearby. Aim at it and press E to pick it up again.", "积木已丢在附近。对准积木按 E 可再次拾取。" },
'''
replace_once('ChildhoodRoomChinese',
    '            { "C Return held block", "C 放回手中的积木" },',
    new_labels + '            { "C Return held block", "C 放回手中的积木" },')

for name, text in sources.items():
    entry = manifest[name]
    encoded = text.replace('\n', '\r\n').encode('utf-8') if entry['source_newline'] == 'CRLF' else text.encode('utf-8')
    (out / entry['pending']).write_bytes(encoded)
    entry['pending_sha256'] = hashlib.sha256(encoded).hexdigest().upper()
    entry['pending_bytes'] = len(encoded)

(out / 'SourceHashes.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
patches = []
for name, entry in manifest.items():
    assert hashlib.sha256((root / entry['source']).read_bytes()).hexdigest().upper() == entry['source_sha256'], name + ' source changed while preparing'
    before = (root / entry['source']).read_text(encoding='utf-8-sig')
    after = (out / entry['pending']).read_text(encoding='utf-8')
    patches.extend(difflib.unified_diff(before.splitlines(keepends=True), after.splitlines(keepends=True),
                   fromfile=entry['source'], tofile=entry['pending']))
(out / 'ProposedChanges.diff.txt').write_text(''.join(patches), encoding='utf-8')
print(json.dumps(manifest, ensure_ascii=False, indent=2))
