from pathlib import Path
import hashlib
import json
import difflib

root=Path(r'E:\Portfolio4')
out=root/'Documentation/Verification/ChildTownRevision_20261022/Pending'
out.mkdir(parents=True,exist_ok=True)
files={
    'Age_Child_Level01.asset.txt':'Assets/_MirrorOfLife/Data/AgeProfiles/Age_Child_Level01.asset',
    'LevelOneGridBuilder.cs.txt':'Assets/_MirrorOfLife/Scripts/Editor/LevelOneGridBuilder.cs',
}
manifest={}
diff=[]
for pending,relative in files.items():
    before=(root/relative).read_bytes()
    if pending.endswith('.asset.txt'):
        assert before.count(b'  limitHighFalls: 1')==1
        after=before.replace(b'  limitHighFalls: 1',b'  limitHighFalls: 0',1)
    else:
        old=b'child.maxSlope=45f; tuning.ages[0]=child; session.tuning=tuning;'
        new=b'child.maxSlope=45f; child.limitHighFalls=false; tuning.ages[0]=child; session.tuning=tuning;'
        assert before.count(old)==1
        after=before.replace(old,new,1)
    (out/pending).write_bytes(after)
    (out/(pending+'.original')).write_bytes(before)
    manifest[pending]={'source':relative,'source_sha256':hashlib.sha256(before).hexdigest().upper(),
                       'pending_sha256':hashlib.sha256(after).hexdigest().upper()}
    diff.extend(difflib.unified_diff(before.decode('utf-8-sig').splitlines(keepends=True),
                after.decode('utf-8-sig').splitlines(keepends=True),fromfile=relative,tofile=pending))

check_files=[
    'Assets/_MirrorOfLife/Data/AgeProfiles/Age_Child.asset',
    'Assets/_MirrorOfLife/Data/AgeProfiles/Age_Student.asset',
    'Assets/_MirrorOfLife/Data/AgeProfiles/Age_Adult.asset',
    'Assets/_MirrorOfLife/Data/AgeProfiles/Age_Elder.asset',
    'Assets/_MirrorOfLife/Data/Settings/GameTuning_Level01.asset',
    'Assets/_MirrorOfLife/Data/Settings/GameTuning_Prototype.asset',
    'Assets/_MirrorOfLife/Scripts/Runtime/Core/AgeProfile.cs',
    'Assets/_MirrorOfLife/Scripts/Runtime/Player/SideMotor.cs',
    'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/LabHud.cs',
    'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/ChildhoodRoomChinese.cs',
]
manifest['unchanged_reference_files']={path:hashlib.sha256((root/path).read_bytes()).hexdigest().upper() for path in check_files}
(out/'NoHighFall_SourceHashes.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
(out/'NoHighFall_Changes.diff.txt').write_text(''.join(diff),encoding='utf-8')
for pending,relative in files.items():
    assert hashlib.sha256((root/relative).read_bytes()).hexdigest().upper()==manifest[pending]['source_sha256']
print(json.dumps({key:value for key,value in manifest.items() if key!='unchanged_reference_files'},ensure_ascii=False,indent=2))
