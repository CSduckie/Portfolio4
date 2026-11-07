"""Read-only saved-scene audit after first Elder import; no Unity or Assets write."""
from pathlib import Path
import hashlib,json,re

ROOT=Path('E:/Portfolio4')
W=ROOT/'ArtSource/SharedRoom/Elder/Refinement_20261028/Working'
OLD=W/'Level04_BeforeFirstElderImport.unity.txt'
NEW=ROOT/'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity'
LAYOUT=json.loads((W.parent/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))

def parse(path):
    text=path.read_text(encoding='utf-8-sig')
    blocks={int(m.group(2)):{'class':int(m.group(1)),'body':m.group(3)}
            for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)[^\n]*\n(.*?)(?=^--- !u!|\Z)',text,re.M|re.S)}
    for d in blocks.values():
        d['fields']={m.group(1):m.group(2).rstrip() for m in re.finditer(r'^  ([A-Za-z_][A-Za-z_0-9]*):(.*?)(?=^  [A-Za-z_][A-Za-z_0-9]*:|\Z)',d['body'],re.M|re.S)}
    ref=lambda v:int(re.search(r'fileID:\s*(-?\d+)',v).group(1)) if v else 0
    gos={i:d['fields']['m_Name'].strip() for i,d in blocks.items() if d['class']==1}
    trans={i:(ref(d['fields'].get('m_GameObject')),ref(d['fields'].get('m_Father'))) for i,d in blocks.items() if d['class'] in (4,224) and 'm_GameObject' in d['fields']}
    def path(i):
        go,parent=trans[i]
        return (path(parent)+'/' if parent in trans else '')+gos.get(go,'<?>')
    go_paths={go:path(i) for i,(go,p) in trans.items()}
    for i,d in blocks.items():
        go=i if d['class']==1 else ref(d['fields'].get('m_GameObject'))
        d['path']=go_paths.get(go,'<scene settings / prefab link>')
    return blocks

a,b=parse(OLD),parse(NEW)
allow={}
def allowfields(path,classes,fields):
    for i,d in a.items():
        if d['path']==path and d['class'] in classes:allow.setdefault(i,set()).update(fields)

allowfields('_Room3D',(4,),('m_Children',))
for path in ('_Room3D/FloorMirror','_Room3D/Explorer_Room'):
    allowfields(path,(4,),('m_LocalPosition','m_LocalRotation','m_LocalEulerAnglesHint'))
allowfields('_Room3D/Floor',(4,),('m_LocalPosition',))
for row in LAYOUT['relocations']:
    path=row['rootPath']
    allowfields(path,(4,),('m_LocalPosition','m_LocalRotation','m_LocalEulerAnglesHint'))
    if row['updateHomePosition']:allowfields(path,(114,),('homePosition',))
    allowfields(path+'/Body',(23,),('m_Materials',))
    if not row['materialOnly']:allowfields(path+'/Body',(33,),('m_Mesh',))
for path in LAYOUT['retireRendererAndColliderPaths']:allowfields(path,(23,64,65,135,136),('m_Enabled',))
for path in LAYOUT['retireRendererOnlyPaths']:allowfields(path,(23,),('m_Enabled',))

# These fields did not exist in the old YAML. The current scripts already define
# these exact defaults; save serialized them without changing prior scene values.
default_rules={
 'LockedDoor':{'hingeMotion':('{fileID: 0}','World/LockedDoor.cs','public LockedDoorHinge hingeMotion;')},
 'BookProjectionSource':{'projectionShape':('{fileID: 0}','Projection/BookProjectionSource.cs','public MeshFilter projectionShape;')},
 'RoomInteractor':{
     'allowBlockDrop':('0','Interaction/RoomInteractor.cs','public bool allowBlockDrop;'),
     'blockDropDistance':('0.9','Interaction/RoomInteractor.cs','public float blockDropDistance = .9f;'),
     'blockDropBelowEye':('0.55','Interaction/RoomInteractor.cs','public float blockDropBelowEye = .55f;'),
     'blockDropForwardSpeed':('0.6','Interaction/RoomInteractor.cs','public float blockDropForwardSpeed = .6f;')},
 'MirrorTransition':{'groundAlignedView':('0','Presentation/MirrorTransition.cs','public bool groundAlignedView;')},
 'RoomMotor':{'pushLowBlocksBeforeStep':('0','Player/RoomMotor.cs','public bool pushLowBlocksBeforeStep;')},
 'AdultSuitcaseController':{'roomPickup':('{fileID: 0}','Items/AdultSuitcaseController.cs','public AdultSuitcasePickup roomPickup;')},
 'MirrorProjection':{'blockGeometryScale':('1','Projection/MirrorProjection.cs','public float blockGeometryScale = 1f;')},
}
defaults=[];planned=[];unexpected=[];missing=[]
raw_changed=[]
for i,old in a.items():
    if i not in b:missing.append(i);continue
    new=b[i]
    if old['class']!=new['class']:unexpected.append({'id':i,'reason':'class changed'})
    if old['body']!=new['body']:raw_changed.append(i)
    for field in set(old['fields'])|set(new['fields']):
        prev,now=old['fields'].get(field),new['fields'].get(field)
        if prev==now:continue
        row={'id':i,'path':old['path'],'class':old['class'],'field':field,'before':prev,'after':now}
        if field in allow.get(i,()):planned.append(row);continue
        klass=new['fields'].get('m_EditorClassIdentifier','').strip().split('.')[-1]
        rule=default_rules.get(klass,{}).get(field)
        if prev is None and rule and now.strip()==rule[0]:
            src=ROOT/'Assets/_MirrorOfLife/Scripts/Runtime'/rule[1]
            if rule[2] in src.read_text(encoding='utf-8-sig'):
                row['sourceDeclaration']=rule[2];row['sourceFile']=str(src);defaults.append(row);continue
        unexpected.append(row)

two_d=[i for i,d in a.items() if d['path']=='_MirrorWorld' or d['path'].startswith('_MirrorWorld/')]
two_d_raw=[i for i in two_d if i not in b or a[i]['body']!=b[i]['body']]
two_d_original_fields_same=all(i in b and all(b[i]['fields'].get(k)==v for k,v in a[i]['fields'].items()) for i in two_d)
surface=[i for i,d in a.items() if d['path']=='_Room3D/FloorMirror/Enter the mirror']
functional_roots=[r['rootPath'] for r in LAYOUT['relocations']]
body_trs=[i for i,d in a.items() if d['path'] in [x+'/Body' for x in functional_roots] and d['class']==4]
checks={
    'allOriginalYAMLBlocksPresent':not missing,
    'onlyReviewedArtEditsAndVerifiedDefaultSerialization':not unexpected,
    'allOriginal2DSerializedFieldsIdentical':two_d_original_fields_same,
    'actualMirrorSurfaceAllBlocksByteIdentical':all(a[i]['body']==b[i]['body'] for i in surface),
    'fourOriginalBodyTransformsByteIdentical':len(body_trs)==4 and all(a[i]['body']==b[i]['body'] for i in body_trs),
    'originalObjectNamesComponentIdentitiesAndLayersUnchanged':all(i in b and d['body']==b[i]['body'] for i,d in a.items() if d['class']==1),
    'onlyTwoNewSceneBlocksForPrefabInstance':len(set(b)-set(a))==2,
    'nullBookAndCaneHomesRemainZero':all(
        b[i]['fields'].get('homePosition')==d['fields'].get('homePosition')
        for i,d in a.items() if d['path'] in [functional_roots[2],functional_roots[3]] and 'homePosition' in d['fields']),
}
report={'status':'PASS_WITH_SERIALIZATION_DEFAULTS' if all(checks.values()) else 'FAIL',
        'checks':checks,'beforeSHA256':hashlib.sha256(OLD.read_bytes()).hexdigest(),
        'afterSHA256':hashlib.sha256(NEW.read_bytes()).hexdigest(),
        'originalYAMLBlocks':len(a),'newYAMLBlocks':len(b),'originalRawChangedBlocks':len(raw_changed),
        'reviewedArtChangedFields':planned,'verifiedNewDefaultFields':defaults,
        'unexpected':unexpected,'missing':missing,
        'twoDBlockCount':len(two_d),'twoDRawChangedBlocks':[{'id':i,'path':a[i]['path']} for i in two_d_raw],
        'twoDOriginalFieldsIdentical':two_d_original_fields_same,
        'rawYAMLByteIdenticalClaim':False,
        'explanation':'All pre-existing 2D values are identical. Unity save added the current LockedDoor.hingeMotion null default to its 2D component; other verified new defaults occur in original shared/3D scripts. No previous value changed outside explicit 3D art fields.',
        'scope':'Saved YAML and source declarations read only. This does not substitute for runtime gameplay tests.'}
(W/'Level04_Saved_Independent_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:report[k] for k in ('status','checks','originalYAMLBlocks','newYAMLBlocks','twoDBlockCount','twoDRawChangedBlocks','unexpected')},ensure_ascii=False))
print('Reviewed art fields:',len(planned),'Verified new default fields:',len(defaults))
assert all(checks.values()),report
