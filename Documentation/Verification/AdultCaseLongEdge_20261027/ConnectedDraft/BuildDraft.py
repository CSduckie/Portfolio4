"""Docs-only exact-source draft generator. Never writes Assets."""
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parents[4]
source = root / 'Assets/_MirrorOfLife/Scripts/Runtime/Items/AdultSuitcasePickup.cs'
out = Path(__file__).resolve().parent
raw = source.read_bytes()
expected = '6476184E72974B93472D833288E9F7DAD16A3592111A6A2E719C81021A20FEED'
assert hashlib.sha256(raw).hexdigest().upper() == expected, 'Production source changed; review before regenerating.'
text = raw.decode('utf-8-sig').replace('\r\n', '\n')
edits = []

def edit(old, new, count=1):
    global text
    assert text.count(old) == count, (old[:100], text.count(old), count)
    edits.append({'oldText': old, 'newText': new, 'expectedCount': count})
    text = text.replace(old, new)

edit('''        public Transform lidPivot;
''', '''        public Transform lidPivot;
        [Tooltip("Optional connected-model telescoping handle. A separate branch from the lid; authored in its extended pose.")]
        public Transform handleSlide;
        [Tooltip("Retraction offset in handleSlide.parent local coordinates; derive from the actual Unity import.")]
        public Vector3 retractedLocalOffset = Vector3.zero;
''')
edit('''            phaseTime >= Mathf.Max(.05f, closeSeconds) && HasDocuments && user != null; } }''', '''            phaseTime >= Mathf.Max(.05f, closeSeconds) + HandleSlideDuration && HasDocuments && user != null; } }''')
edit('''        private Bounds openingBounds;
''', '''        private const float HandleSlideSeconds = .25f;
        private float HandleSlideDuration { get { return handleSlide != null ? HandleSlideSeconds : 0f; } }
        private Vector3 handleExtendedLocalPosition;
        private Bounds openingBounds;
''')
edit('''            if (reason == null && documentsVisual != null)
''', '''            if (reason == null && handleSlide != null &&
                (handleSlide == caseVisual || !handleSlide.IsChildOf(caseVisual) ||
                 handleSlide.IsChildOf(lidPivot) || lidPivot.IsChildOf(handleSlide) ||
                 handleSlide.GetComponentsInChildren<MeshFilter>(true).Length == 0 ||
                 !Finite(retractedLocalOffset) || retractedLocalOffset.sqrMagnitude < .00000001f))
                reason = "公文箱拉杆须是独立于箱盖的可移动视觉分支，并配置有效的收杆位移";
            if (reason == null && documentsVisual != null)
''')
edit('''            lidClosedRotation = lidPivot.localRotation;
            openingBounds = CalculateOpeningBounds();''', '''            lidClosedRotation = lidPivot.localRotation;
            if (handleSlide != null) handleExtendedLocalPosition = handleSlide.localPosition;
            openingBounds = CalculateOpeningBounds();''')
edit('''                SetLid(0); session.Tell(Prompt); session.Notify(); return true;''', '''                SetLid(0); SetHandle(0); session.Tell(Prompt); session.Notify(); return true;''')
edit('''            interactable.IsHeld = false; solid.enabled = true; SetLid(0);''', '''            interactable.IsHeld = false; solid.enabled = true; SetLid(0); SetHandle(0);''')
edit('''        private Bounds CalculateOpeningBounds()
        {
            var result = new Bounds(solid.center, solid.size);''', '''        private static bool Finite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
                !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
        }
        private Bounds CalculateOpeningBounds()
        {
            var result = new Bounds(solid.center, solid.size);''')
edit('''                bool moves = filter.transform.IsChildOf(lidPivot);
                for (int sample = 0; sample <= (moves ? 24 : 0); sample++)''', '''                bool moves = filter.transform.IsChildOf(lidPivot);
                bool movesHandle = handleSlide != null && filter.transform.IsChildOf(handleSlide);
                for (int sample = 0; sample <= (moves ? 24 : movesHandle ? 1 : 0); sample++)''')
edit('''                    Bounds b = filter.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                        result.Encapsulate(matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                            new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1))));''', '''                    else if (movesHandle)
                    {
                        // Linear translation is enclosed by its two endpoints, in the imported parent basis.
                        matrix = transform.worldToLocalMatrix * handleSlide.parent.localToWorldMatrix *
                            Matrix4x4.TRS(handleExtendedLocalPosition + retractedLocalOffset * sample,
                                handleSlide.localRotation, handleSlide.localScale) *
                            handleSlide.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    }
                    Bounds b = filter.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                            new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                        result.Encapsulate(point);
                    }''')
edit('''                float t = Mathf.Clamp01(phaseTime / Mathf.Max(.05f, openSeconds)); SetLid(Smooth(t));
                if (t >= 1) { phase = PackingPhase.Open; phaseTime = 0; session.Tell(Prompt); }''', '''                float lead = HandleSlideDuration;
                SetHandle(lead > 0 ? Smooth(Mathf.Clamp01(phaseTime / lead)) : 1f);
                float t = Mathf.Clamp01((phaseTime - lead) / Mathf.Max(.05f, openSeconds)); SetLid(Smooth(t));
                if (t >= 1) { phase = PackingPhase.Open; phaseTime = 0; session.Tell(Prompt); }''')
edit('''                float t = Mathf.Clamp01(phaseTime / Mathf.Max(.05f, closeSeconds)); SetLid(1f - Smooth(t));
                if (t < 1) return;''', '''                float lidDuration = Mathf.Max(.05f, closeSeconds), tail = HandleSlideDuration;
                float t = Mathf.Clamp01(phaseTime / lidDuration); SetLid(1f - Smooth(t));
                float handleT = tail > 0 ? Mathf.Clamp01((phaseTime - lidDuration) / tail) : 1f;
                SetHandle(1f - Smooth(handleT));
                if (t < 1 || handleT < 1) return;''')
edit('''        private void CreateFlyingDocuments(Transform view)
''', '''        private void SetHandle(float retractedFraction)
        {
            if (handleSlide != null) handleSlide.localPosition = handleExtendedLocalPosition +
                retractedLocalOffset * Mathf.Clamp01(retractedFraction);
        }
        private void CreateFlyingDocuments(Transform view)
''')
edit('''            transform.SetPositionAndRotation(position, homeRotation); SetLid(0);''', '''            transform.SetPositionAndRotation(position, homeRotation); SetLid(0); SetHandle(0);''')
edit('''                    transform.SetPositionAndRotation(homePosition, homeRotation); SetLid(0);''', '''                    transform.SetPositionAndRotation(homePosition, homeRotation); SetLid(0); SetHandle(0);''')
edit('''            else { phase = PackingPhase.Open; SetLid(1); }''', '''            else { phase = PackingPhase.Open; SetLid(1); SetHandle(1); }''')

draft = out / 'AdultSuitcasePickup.cs.txt'
draft.write_text(text, encoding='utf-8', newline='\n')
receipt = {
    'status': 'Docs-only candidate; not compiled or installed; final imported hierarchy/offset pending',
    'source': source.relative_to(root).as_posix(),
    'sourceSha256': expected,
    'draftSha256': hashlib.sha256(draft.read_bytes()).hexdigest().upper(),
    'edits': edits,
    'serializedAdditions': ['handleSlide (null by default)', 'retractedLocalOffset (zero by default)'],
    'runtimeFilesChangedByProposal': ['AdultSuitcasePickup.cs'],
    'otherRuntimeFiles': 'Unchanged, including AdultSuitcaseController and LabInteractable',
}
(out / 'HandleSlide_Delta.json').write_text(json.dumps(receipt, ensure_ascii=False, indent=2), encoding='utf-8', newline='\n')
assert hashlib.sha256(source.read_bytes()).hexdigest().upper() == expected
print(json.dumps({'edits': len(edits), 'draftSha256': receipt['draftSha256'], 'sourceUnchanged': True}, ensure_ascii=False))
