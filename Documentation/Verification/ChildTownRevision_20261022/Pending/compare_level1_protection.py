"""Read-only Unity YAML document protection audit; writes reports only under Documentation.

stdlib only. PrefabInstance groups and source Transform IDs are handled explicitly;
raw GameObject names alone are not sufficient for stripped/nested prefab documents.
"""
from pathlib import Path
import argparse
import difflib
import hashlib
import json
import re
from collections import defaultdict

HEADER=re.compile(r'^--- !u!(\d+) &(-?\d+)(?: stripped)?\s*$',re.M)
COLLIDERS={58,60,61,64,65,66,68,70,135,136,143,146,154}
TRANSFORMS={4,224}
REF=re.compile(r'fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-f]{32}))?')
LEVEL_GUID='df1e424a54b86994b87ce2cc7bd09b46'
CHECKPOINT_GUID='6a57c53447d86b647a79cd3e361a95eb'
ALLOWED_NAMES={'SchoolPlatform','RightBoundary','SchoolNPC'}
APPROVED_LEVEL_TRANSFORM_PROPERTIES={
    1876606854051783236:{'m_LocalPosition.x'}, # RightBoundary: end extends right.
    2123508143580089140:{'m_LocalPosition.x','m_LocalScale.x'}, # SchoolPlatform: same left edge, wider right.
    8437833287233666433:{'m_LocalPosition.x'}, # SchoolNPC: requested +6.
    6915831910427441078:{'m_LocalPosition.x'}, # SchoolHint: follows SchoolNPC +6.
}
APPROVED_DOOR_RENDERER_ARRAYS={1455322126839343229,5441866167524671965}

def digest(value):
    if isinstance(value,str): value=value.encode('utf-8')
    return hashlib.sha256(value).hexdigest().upper()

def ref(value):
    match=REF.search(value or '')
    return (int(match[1]),match[2] or '') if match else (0,'')

def field(text,name,indent=2):
    match=re.search(r'^'+(' '*indent)+re.escape(name)+r':[ \t]*(.*)$',text,re.M)
    return match[1].strip() if match else ''

def section(text,name,indent=2):
    match=re.search(r'^'+(' '*indent)+re.escape(name)+r':[^\n]*\n',text,re.M)
    if not match: return ''
    end=re.search(r'^ {0,'+str(indent)+r'}\w[^\n]*:',text[match.end():],re.M)
    return text[match.start():match.end()+(end.start() if end else len(text)-match.end())]

class Doc:
    def __init__(self,kind,ident,text):
        self.kind=kind;self.id=ident;self.text=text.rstrip()+'\n'
        self.name=field(text,'m_Name').strip('"')
        self.go=ref(field(text,'m_GameObject'))[0]
        self.pi=ref(field(text,'m_PrefabInstance'))[0]
        self.source=ref(field(text,'m_CorrespondingSourceObject'))
        self.script=ref(field(text,'m_Script'))[1]
        self.parent=ref(field(text,'m_Father'))[0]
        self.children=[ref(line)[0] for line in section(text,'m_Children').splitlines()[1:]]
        self.children=[ident for ident in self.children if ident]
        self.components=[int(v) for v in re.findall(r'^  - component: \{fileID: (-?\d+)\}',text,re.M)]
        self.prefab=ref(field(text,'m_SourcePrefab'))
        self.prefab_parent=ref(field(text,'m_TransformParent',4))[0]
        self.mods=[]
        if kind==1001:
            for block in re.findall(r'^    - target: .*?(?=^    - target:|^    m_\w+:|^  m_SourcePrefab:|\Z)',text,re.M|re.S):
                self.mods.append({'raw':block,'target':ref(block.splitlines()[0]),
                                  'property':field(block,'propertyPath',6).strip("'\""),'value':field(block,'value',6)})

class UnityFile:
    def __init__(self,path):
        self.path=Path(path);raw=self.path.read_bytes();self.sha=digest(raw)
        self.text=raw.decode('utf-8-sig').replace('\r\n','\n')
        matches=list(HEADER.finditer(self.text));self.docs={}
        for i,match in enumerate(matches):
            end=matches[i+1].start() if i+1<len(matches) else len(self.text)
            doc=Doc(int(match[1]),int(match[2]),self.text[match.end()+1:end])
            if doc.id in self.docs: raise ValueError('Duplicate Unity document ID '+str(doc.id))
            self.docs[doc.id]=doc
        self.owner_docs=defaultdict(set);self.pi_docs=defaultdict(set);self.go_tf={}
        self.tf_children=defaultdict(set)
        for doc in self.docs.values():
            if doc.go:self.owner_docs[doc.go].add(doc.id)
            if doc.pi:self.pi_docs[doc.pi].add(doc.id)
            if doc.kind in TRANSFORMS:
                if doc.go:self.go_tf[doc.go]=doc.id
                if doc.parent:self.tf_children[doc.parent].add(doc.id)
                for child in doc.children:self.tf_children[doc.id].add(child)
        for pi in [d for d in self.docs.values() if d.kind==1001]:
            for ident in self.pi_docs[pi.id]:
                member=self.docs[ident]
                if member.kind in TRANSFORMS and not member.parent:
                    self.tf_children[pi.prefab_parent].add(member.id)

    def subtree(self,transforms):
        todo=list(transforms);result=set(todo)
        while todo:
            for child in self.tf_children.get(todo.pop(),()):
                if child not in result:result.add(child);todo.append(child)
        return result

    def group(self,seed):
        """Owned docs + descendants + entire local PrefabInstance groups (including stripped members)."""
        docs=set(seed);changed=True
        while changed:
            previous=set(docs)
            tfs=self.subtree(i for i in docs if i in self.docs and self.docs[i].kind in TRANSFORMS)
            docs.update(tfs)
            gos={self.docs[i].go for i in docs if i in self.docs and self.docs[i].go}
            gos.update(i for i in docs if i in self.docs and self.docs[i].kind==1)
            docs.update(gos)
            for go in gos:
                docs.update(self.owner_docs.get(go,()))
                if go in self.docs:docs.update(self.docs[go].components)
            pis={self.docs[i].pi for i in docs if i in self.docs and self.docs[i].pi}
            pis.update(i for i in docs if i in self.docs and self.docs[i].kind==1001)
            for pi in pis:docs.add(pi);docs.update(self.pi_docs.get(pi,()))
            for pi in [d for d in self.docs.values() if d.kind==1001]:
                if pi.prefab_parent in tfs:docs.add(pi.id);docs.update(self.pi_docs.get(pi.id,()))
            changed=docs!=previous
        return {i for i in docs if i in self.docs}

class Catalog:
    def __init__(self,root):
        self.root=root;self.paths={};self.files={};self.name_cache={};self.class_cache={}
        for meta in (root/'Assets').rglob('*.meta'):
            try:
                with meta.open(encoding='utf-8-sig',errors='replace') as handle:text=handle.read(512)
                match=re.search(r'^guid:\s*([0-9a-f]{32})',text,re.M)
                if match:self.paths[match[1]]=Path(str(meta)[:-5])
            except OSError:pass

    def load(self,guid):
        if guid not in self.files:
            path=self.paths.get(guid)
            self.files[guid]=UnityFile(path) if path and path.suffix in {'.prefab','.asset','.unity'} and path.exists() else None
        return self.files[guid]

    def name(self,file,ident,depth=0):
        key=(str(file.path),ident)
        if key in self.name_cache:return self.name_cache[key]
        if depth>12 or ident not in file.docs:return ''
        doc=file.docs[ident]
        if doc.name:result=doc.name
        elif doc.go and doc.go!=ident:result=self.name(file,doc.go,depth+1)
        else:
            result='';source_id,guid=doc.source;source=self.load(guid) if guid else None
            if source and source_id in source.docs:
                result=self.name(source,source_id,depth+1)
                source_doc=source.docs[source_id]
                source_go=source_id if source_doc.kind==1 else source_doc.go
                pi=file.docs.get(doc.pi)
                if pi:
                    for mod in pi.mods:
                        if mod['property']=='m_Name' and mod['target']==(source_go,guid):result=mod['value']
            if not result and doc.kind==1001:
                names=[m['value'] for m in doc.mods if m['property']=='m_Name']
                if names:result=names[0]
                elif doc.prefab[1] in self.paths:result=self.paths[doc.prefab[1]].stem
        self.name_cache[key]=result
        return result

    def contains(self,guid,kinds,seen=None):
        seen=set() if seen is None else seen
        if guid in seen:return False
        seen.add(guid);file=self.load(guid)
        if file:
            if any(d.kind in kinds for d in file.docs.values()):return True
            return any(self.contains(d.prefab[1],kinds,seen) for d in file.docs.values() if d.kind==1001 and d.prefab[1])
        path=self.paths.get(guid)
        if path and path.suffix.lower()=='.fbx' and COLLIDERS.intersection(kinds):
            meta=Path(str(path)+'.meta')
            return meta.exists() and bool(re.search(r'^\s*addCollider:\s*1\s*$',meta.read_text(errors='replace'),re.M))
        return False

    def scalar(self,file,ident,property_path,depth=0):
        if depth>12 or ident not in file.docs:return None
        doc=file.docs[ident]
        bits=property_path.split('.')
        raw=field(doc.text,bits[0]);value=None
        if len(bits)==1 and raw!='':value=raw
        elif len(bits)==2 and bits[1] in {'x','y','z','w'}:
            match=re.search(r'(?:\{|,)[ \t]*'+bits[1]+r':[ \t]*([^,}]+)',raw)
            if match:value=match[1].strip()
        if value is None and doc.source[1]:
            source=self.load(doc.source[1])
            if source:value=self.scalar(source,doc.source[0],property_path,depth+1)
        pi=file.docs.get(doc.pi)
        if pi:
            for mod in pi.mods:
                if mod['target']==doc.source and mod['property']==property_path:value=mod['value']
        return value

def pose_text(doc):
    # Adding a checkpoint child changes m_Children but does not change an existing collider's world pose.
    return re.sub(r'^  m_Children:.*?(?=^  \w[^\n]*:|\Z)','',doc.text,flags=re.M|re.S)

def checkpoints(file,go):
    todo=[go];seen=set()
    while todo:
        current=todo.pop()
        if current in seen:continue
        seen.add(current)
        if any(file.docs[i].script==CHECKPOINT_GUID for i in file.owner_docs.get(current,())):return True
        tf=file.docs.get(file.go_tf.get(current))
        parent=file.docs.get(tf.parent) if tf else None
        if parent and parent.go:todo.append(parent.go)
    return False

def new_tree_allowed(file,ident,before_ids):
    group=file.group({ident})
    if group.intersection(before_ids):return False
    for i in group:
        doc=file.docs[i]
        if doc.kind in {20,108}:return False
        if doc.kind in COLLIDERS and (field(doc.text,'m_IsTrigger')!='1' or not checkpoints(file,doc.go)):return False
    return True

def approved_mod(mod):
    target=mod['target'];prop=mod['property']
    if target[1]!=LEVEL_GUID:return False
    if prop in APPROVED_LEVEL_TRANSFORM_PROPERTIES.get(target[0],set()):return True
    if prop in {'cameraMaxX','levelMaxX'}:return True
    return target[0] in APPROVED_DOOR_RENDERER_ARRAYS and prop.startswith('closedVisuals.Array.')

def prefab_text(doc,file,before_ids,allowed_refs):
    result=doc.text
    for mod in doc.mods:
        target=mod['target'];prop=mod['property']
        if approved_mod(mod):
            result=result.replace(mod['raw'],'')
    # Preserve every original added-object/component entry. Ignore only validated newly added subtrees.
    for key in ('m_AddedGameObjects','m_AddedComponents'):
        block=section(result,key,4)
        if not block:continue
        changed=block
        entries=re.findall(r'^    - targetCorrespondingSourceObject:.*?(?=^    - targetCorrespondingSourceObject:|\Z)',block,re.M|re.S)
        for entry in entries:
            added=ref(field(entry,'addedObject',6))[0]
            if added and added not in before_ids and new_tree_allowed(file,added,before_ids):changed=changed.replace(entry,'')
        # Unity writes [] for empty lists; use one canonical spelling after removing permitted additions.
        if not re.search(r'^    - ',changed,re.M):changed='    '+key+': []\n'
        result=result.replace(block,changed)
    return result

def checkpoint_prefab_only(catalog,guid,seen=None):
    seen=set() if seen is None else seen
    if guid in seen:return True
    seen.add(guid);file=catalog.load(guid)
    if not file:return not catalog.contains(guid,COLLIDERS)
    for doc in file.docs.values():
        if doc.kind in COLLIDERS and (field(doc.text,'m_IsTrigger')!='1' or not checkpoints(file,doc.go)):return False
        if doc.kind==1001 and not checkpoint_prefab_only(catalog,doc.prefab[1],seen):return False
    return True

def audit(root,before_path,after_path,output):
    before=UnityFile(before_path);after=UnityFile(after_path);catalog=Catalog(root)
    room_roots={i for i,d in before.docs.items() if d.kind==1 and d.name=='_Room3D'}
    if len(room_roots)!=1:raise ValueError('Expected one exact _Room3D root')
    room_tfs={before.go_tf[i] for i in room_roots};room_docs=before.group(room_roots|room_tfs)
    camera_seeds={i for i,d in before.docs.items() if d.kind in {20,108} or
        (d.kind==114 and (re.search(r'^  m_EditorClassIdentifier:[^\n]*(CinemachineCamera|CinemachineBrain|UniversalAdditionalCameraData|UniversalAdditionalLightData)',d.text,re.M) or
                         re.search(r'^  (m_Lens|Lens):',d.text,re.M)))}
    camera_gos={before.docs[i].go for i in camera_seeds if before.docs[i].go}
    camera_docs=before.group(camera_seeds|camera_gos)
    render_docs={i for i,d in before.docs.items() if d.kind in {104,157,29}}
    native_counts={str(kind):sum(d.kind==kind for d in before.docs.values()) for kind in (20,108)}
    allowed_refs=set()
    source_level=catalog.load(LEVEL_GUID)
    if source_level:
        for i,d in source_level.docs.items():
            if d.kind in TRANSFORMS and catalog.name(source_level,i) in ALLOWED_NAMES:allowed_refs.add((i,LEVEL_GUID))
    # These two nested prefab Transform IDs are explicit, stable logical collider owners in the baseline.
    allowed_refs.update({(2123508143580089140,LEVEL_GUID),(1876606854051783236,LEVEL_GUID)})
    collider_docs={i for i,d in before.docs.items() if d.kind in COLLIDERS}
    collider_instances={i for i,d in before.docs.items() if d.kind==1001 and catalog.contains(d.prefab[1],COLLIDERS)}
    pose_docs=set();active_docs=set();allowed_local=set()
    for i in collider_docs:
        doc=before.docs[i];name=catalog.name(before,i)
        if name in ALLOWED_NAMES:allowed_local.add(i);continue
        go=doc.go
        if go:active_docs.add(go)
        tfid=before.go_tf.get(go)
        visited=set()
        while tfid and tfid not in visited:
            visited.add(tfid);tf=before.docs.get(tfid)
            if not tf:break
            if catalog.name(before,tfid) not in ALLOWED_NAMES:pose_docs.add(tfid)
            if tf.go:active_docs.add(tf.go)
            tfid=tf.parent or (before.docs.get(tf.pi).prefab_parent if tf.pi and before.docs.get(tf.pi) else 0)
    # A stable lens document is insufficient if a camera/light ancestor moves or becomes inactive.
    for i in camera_docs:
        doc=before.docs[i]
        if doc.kind not in TRANSFORMS:continue
        tfid=doc.id;visited=set()
        while tfid and tfid not in visited:
            visited.add(tfid);tf=before.docs.get(tfid)
            if not tf:break
            pose_docs.add(tfid)
            if tf.go:active_docs.add(tf.go)
            tfid=tf.parent or (before.docs.get(tf.pi).prefab_parent if tf.pi and before.docs.get(tf.pi) else 0)
    strict=(room_docs|camera_docs|render_docs|(collider_docs-allowed_local))
    violations=[];accepted=[];diffs=[]
    def compare(ident,mode,old,new):
        if old!=new:
            violations.append({'id':ident,'name':catalog.name(before,ident),'mode':mode,
                'before_sha256':digest(old),'after_sha256':digest(new) if new is not None else None})
            diffs.extend(difflib.unified_diff((old or '').splitlines(keepends=True),(new or '').splitlines(keepends=True),
                fromfile='before/'+str(ident)+'/'+mode,tofile='after/'+str(ident)+'/'+mode))
    for i in sorted(strict):
        compare(i,'full-document',before.docs[i].text,after.docs[i].text if i in after.docs else None)
    for i in sorted(pose_docs-strict):
        if i in allowed_local:continue
        compare(i,'transform-without-children',pose_text(before.docs[i]),pose_text(after.docs[i]) if i in after.docs else None)
    for i in sorted(active_docs-strict):
        old=before.docs.get(i);new=after.docs.get(i)
        if not old:continue
        for key in ('m_IsActive','m_Layer'):
            compare(i,'ancestor-'+key,field(old.text,key),field(new.text,key) if new else None)
    for i in sorted(collider_instances-strict):
        compare(i,'collider-prefab-overrides-except-explicit-allowances',
            prefab_text(before.docs[i],before,set(before.docs),allowed_refs),
            prefab_text(after.docs[i],after,set(before.docs),allowed_refs) if i in after.docs else None)
    approved_deltas=[]
    for i in sorted(collider_instances):
        if i not in after.docs:continue
        old_mods={(m['target'],m['property']):m for m in before.docs[i].mods}
        new_mods={(m['target'],m['property']):m for m in after.docs[i].mods}
        for key in sorted(old_mods.keys()|new_mods.keys()):
            old=old_mods.get(key);new=new_mods.get(key)
            if not approved_mod(new or old):continue
            old_value=(old['value'],field(old['raw'],'objectReference',6)) if old else None
            new_value=(new['value'],field(new['raw'],'objectReference',6)) if new else None
            if old_value!=new_value:
                source=catalog.load(key[0][1])
                inherited=catalog.scalar(source,key[0][0],key[1]) if source else None
                effective_before=old['value'] if old else inherited
                effective_after=new['value'] if new else inherited
                numeric_delta=None
                try:numeric_delta=float(effective_after)-float(effective_before)
                except (TypeError,ValueError):pass
                approved_deltas.append({'instance_id':i,'target_file_id':key[0][0],'guid':key[0][1],
                    'property':key[1],'before':old_value,'after':new_value,'effective_before':effective_before,
                    'effective_after':effective_after,'numeric_delta':numeric_delta,
                    'inherited_value_resolved_from_current_source_prefab':old is None or new is None})
                expected={
                    (1876606854051783236,'m_LocalPosition.x'):8.,
                    (2123508143580089140,'m_LocalPosition.x'):4.,
                    (2123508143580089140,'m_LocalScale.x'):8.,
                    (8437833287233666433,'m_LocalPosition.x'):6.,
                    (6915831910427441078,'m_LocalPosition.x'):6.,
                    (4749609164369763838,'cameraMaxX'):8.,
                }.get((key[0][0],key[1]))
                if expected is not None and (numeric_delta is None or abs(numeric_delta-expected)>.00001):
                    violations.append({'mode':'approved-field-unexpected-delta','target':key[0][0],
                        'property':key[1],'expected_delta':expected,'actual_delta':numeric_delta})
    for kind in (20,108):
        old={i for i,d in before.docs.items() if d.kind==kind};new={i for i,d in after.docs.items() if d.kind==kind}
        if old!=new:violations.append({'mode':'native-light-camera-id-set','class_id':kind,'added':sorted(new-old),'removed':sorted(old-new)})
    new_colliders=[]
    new_collider_prefabs=[]
    for i in sorted(set(after.docs)-set(before.docs)):
        doc=after.docs[i]
        if doc.kind in COLLIDERS:
            allowed=field(doc.text,'m_IsTrigger')=='1' and checkpoints(after,doc.go)
            row={'id':i,'name':catalog.name(after,i),'kind':doc.kind,'checkpoint_trigger':allowed}
            new_colliders.append(row)
            if not allowed:violations.append({'mode':'unexpected-new-collider',**row})
        if doc.kind==1001 and catalog.contains(doc.prefab[1],COLLIDERS):
            source=catalog.load(doc.prefab[1])
            has_checkpoint=source and any(d.script==CHECKPOINT_GUID for d in source.docs.values())
            allowed=bool(has_checkpoint and checkpoint_prefab_only(catalog,doc.prefab[1]))
            if any(m['property']=='m_IsTrigger' and m['value']!='1' for m in doc.mods):allowed=False
            if section(doc.text,'m_RemovedComponents',4).splitlines()[0].strip()!='m_RemovedComponents: []':allowed=False
            row={'instance_id':i,'name':catalog.name(after,i),'source_guid':doc.prefab[1],'checkpoint_trigger_only':allowed}
            new_collider_prefabs.append(row)
            if not allowed:violations.append({'mode':'unexpected-new-collider-prefab',**row})
    removed_art=[]
    for i in sorted(set(before.docs)-set(after.docs)):
        doc=before.docs[i]
        if doc.kind!=1:continue
        group=before.group({i,before.go_tf.get(i,0)})
        has_collider=any(before.docs[j].kind in COLLIDERS for j in group)
        if not has_collider and not group.intersection(room_docs|camera_docs):
            removed_art.append({'go_id':i,'name':catalog.name(before,i),'baseline_has_collider':False})
    changed=[i for i in before.docs.keys()&after.docs.keys() if before.docs[i].text!=after.docs[i].text]
    gate_art=[]
    for i,doc in before.docs.items():
        if doc.kind!=1 or doc.name not in {'Gate_A','Gate_B'}:continue
        tf=before.docs.get(before.go_tf.get(i));new_tf=after.docs.get(tf.id) if tf else None
        group=before.group({i,tf.id} if tf else {i})
        native=any(before.docs[j].kind in COLLIDERS for j in group)
        implicit=any(catalog.contains(before.docs[j].prefab[1],COLLIDERS) for j in group if before.docs[j].kind==1001)
        after_group=after.group({i,new_tf.id} if new_tf else {i}) if i in after.docs else set()
        after_collider=any(after.docs[j].kind in COLLIDERS or (after.docs[j].kind==1001 and
            catalog.contains(after.docs[j].prefab[1],COLLIDERS)) for j in after_group)
        parent=before.docs.get(tf.parent) if tf else None
        new_parent=after.docs.get(new_tf.parent) if new_tf else None
        gate_art.append({'root_go_id':i,'name':doc.name,'baseline_subtree_has_collider':native or implicit,
                         'after_subtree_has_collider':after_collider,
                         'root_and_name_preserved':i in after.docs and after.docs[i].name==doc.name,
                         'parent_preserved':bool(tf and new_tf and tf.parent==new_tf.parent),
                         'sibling_index_before':parent.children.index(tf.id) if parent and tf.id in parent.children else None,
                         'sibling_index_after':new_parent.children.index(new_tf.id) if new_parent and new_tf.id in new_parent.children else None})
    protected=strict|pose_docs|active_docs|collider_instances
    inventory={
        'baseline_scene_sha256':before.sha,'baseline_document_count':len(before.docs),
        'room_root_gameobject_ids':sorted(room_roots),'room_root_transform_ids':sorted(room_tfs),
        'room_full_document_ids':sorted(room_docs),'camera_light_full_document_ids':sorted(camera_docs),
        'render_settings_document_ids':sorted(render_docs),'existing_collider_document_ids':sorted(collider_docs),
        'collider_prefab_instance_ids':sorted(collider_instances),'collider_pose_ancestor_ids':sorted(pose_docs),
        'allowed_prefab_transform_targets':[{'fileID':i,'guid':guid,'name':catalog.name(source_level,i) if source_level else ''} for i,guid in sorted(allowed_refs)],
        'camera_light_objects':[{'id':i,'kind':before.docs[i].kind,'name':catalog.name(before,i)} for i in sorted(camera_seeds)],
        'room_prefab_instances':[{'id':i,'name':catalog.name(before,i),'source':before.docs[i].prefab[1]} for i in sorted(room_docs) if before.docs[i].kind==1001],
        'scope_note':'Scene YAML local documents, ownership, ancestor poses and prefab override records. External source asset contents are not reconstructed from a scene-only historical snapshot.'}
    report={
        'passed':not violations,'before':str(before.path),'after':str(after.path),
        'baseline_sha256':before.sha,'after_sha256':after.sha,'before_documents':len(before.docs),'after_documents':len(after.docs),
        'protected_counts':{'room_full_docs':len(room_docs),'camera_light_full_docs':len(camera_docs),'native_light_camera':native_counts,
                            'existing_colliders':len(collider_docs),'collider_prefab_instances':len(collider_instances),'pose_ancestors':len(pose_docs)},
        'violations':violations,'new_colliders':new_colliders,'new_collider_prefabs':new_collider_prefabs,
        'approved_override_deltas':approved_deltas,'gate_art':gate_art,'removed_pure_art_gameobjects':removed_art,
        'changed_document_ids':sorted(changed),'changed_unprotected_ids':sorted(set(changed)-protected),
        'added_document_ids':sorted(set(after.docs)-set(before.docs)),'removed_document_ids':sorted(set(before.docs)-set(after.docs)),
        'allowed_changes':'Exact approved x/scale-x fields for SchoolPlatform/RightBoundary/SchoolNPC/SchoolHint, Level1 cameraMaxX/levelMaxX, the two exact Door.closedVisuals arrays, and validated new added-object records. Every changed masked value is listed; Room/camera/light groups remain fully strict.'}
    output.mkdir(parents=True,exist_ok=True)
    (output/'SceneProtection_Inventory.json').write_text(json.dumps(inventory,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    (output/'SceneProtection_Comparison.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    (output/'SceneProtection_Violations.diff.txt').write_text(''.join(diffs),encoding='utf-8')
    print(json.dumps({'passed':report['passed'],'protected_counts':report['protected_counts'],
                      'violations':violations[:25],'new_colliders':new_colliders,'changed_documents':len(changed)},ensure_ascii=False,indent=2))
    return 0 if not violations else 2

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--root',default=r'E:\Portfolio4')
    parser.add_argument('--before',default='Documentation/Verification/ChildTownRevision_20261022/Before_CurrentSaved_Level1.unity.txt')
    parser.add_argument('--after',default='Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity')
    parser.add_argument('--output',default='Documentation/Verification/ChildTownRevision_20261022')
    args=parser.parse_args();root=Path(args.root).resolve();output=(root/args.output).resolve()
    # Never allow report output to point into Assets or another arbitrary location.
    if not output.is_relative_to(root/'Documentation'):raise SystemExit('Output must stay inside workspace Documentation')
    raise SystemExit(audit(root,root/args.before,root/args.after,output))
