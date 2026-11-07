"""Compile the execute_code body with actual project references; no Unity execution."""
from pathlib import Path
import hashlib
import json
import subprocess

qa = Path(__file__).resolve().parent
folder = qa.parent
root = qa.parents[5]
body_path = folder / 'Unity_ApplyMove.cs.txt'
body = body_path.read_text(encoding='utf-8-sig')
(qa / 'Compile.cs').write_text('public static class ElderBookshelfMove { public static string Run() {\n' + body + '\n} }\n', encoding='utf-8')
old_rsp = folder.parent / 'TVDoors_Simple_20261031/QA/Compile.rsp'
refs = [s for s in old_rsp.read_text(encoding='utf-8-sig').splitlines() if s.startswith(('-r:', '-reference:', '-nostdlib'))]
rsp = qa / 'Compile.rsp'
rsp.write_text('\n'.join(['-nologo', '-target:library', '-langversion:6', '-out:"'+str(qa / 'Compile.dll')+'"'] + refs + ['"'+str(qa / 'Compile.cs')+'"']), encoding='utf-8')
result = subprocess.run(['dotnet', 'C:/Program Files/dotnet/sdk/8.0.303/Roslyn/bincore/csc.dll', '@'+str(rsp)], cwd=root, capture_output=True, text=True, encoding='utf-8', errors='replace')
report = {'passed': result.returncode == 0, 'exitCode': result.returncode, 'diagnostics': result.stdout + result.stderr, 'languageVersion': '6', 'actualProjectReferenceCount': len(refs), 'bodySHA256': hashlib.sha256(body_path.read_bytes()).hexdigest(), 'manifestPresent': (folder / 'Move_Manifest.json').exists(), 'liveExecuted': False, 'assetsOrSceneModified': False}
(qa / 'Offline_Compile_QA.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
raise SystemExit(result.returncode)
