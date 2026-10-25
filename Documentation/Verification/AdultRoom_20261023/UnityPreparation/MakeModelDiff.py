from pathlib import Path
import difflib, hashlib, json
root = Path('E:/Portfolio4')
target = root / 'Assets/_MirrorOfLife/Scripts/Editor/Rooms/Adult/AdultRoomModelIntegration.cs'
draft = root / 'Documentation/Verification/AdultRoom_20261023/Pending/Integration/AdultRoomModelIntegration.cs.txt'
old = target.read_text(encoding='utf-8').replace('\r\n','\n')
new = draft.read_text(encoding='utf-8').replace('\r\n','\n')
a, b = old.splitlines(keepends=True), new.splitlines(keepends=True)
edits = []
for op, i, j, x, y in difflib.SequenceMatcher(None, a, b, autojunk=False).get_opcodes():
    if op == 'equal': continue
    if j < len(a): end_line, end_col = j + 1, 1
    else: end_line, end_col = len(old.split('\n')), len(old.split('\n')[-1]) + 1
    edits.append(dict(startLine=i+1, startCol=1, endLine=end_line, endCol=end_col, newText=''.join(b[x:y])))
out = root / 'Documentation/Verification/AdultRoom_20261023/UnityPreparation/TemplateModelSmallEdits.args.json'
out.write_text(json.dumps(dict(uri=target.relative_to(root).as_posix(), precondition_sha256=hashlib.sha256(target.read_bytes()).hexdigest(), strict=True, edits=edits), ensure_ascii=False), encoding='utf-8')
print(json.dumps(dict(edits=len(edits), insertedChars=sum(len(e['newText']) for e in edits), file=str(out))))
