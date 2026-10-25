"""Adult template revision 3 ONLY: binary FBX file audit, no Blender/Unity.

Independent copy of the v2 parser; prior auditor/evidence are not imported or changed.
Run only after the owner freezes all exports. An explicit export directory is required.
"""
from pathlib import Path
import array
import hashlib
import json
import math
import struct
import zlib
import numpy as np

BASE = None  # Set only by explicit run(export_dir); never silently audit an old delivery.
OUT = Path(__file__).resolve().parent
TICKS = 46186158000


class Node:
    def __init__(self, name, values, children):
        self.name, self.values, self.children = name, values, children

    def child(self, name):
        return next((n for n in self.children if n.name == name), None)

    def props(self):
        p = self.child('Properties70')
        return {n.values[0]: n.values[4:] for n in p.children if n.name == 'P'} if p else {}


class Fbx:
    def __init__(self, path):
        self.path = path
        self.data = path.read_bytes()
        self.hash = hashlib.sha256(self.data).hexdigest()
        assert self.data.startswith(b'Kaydara FBX Binary'), path
        self.version = struct.unpack_from('<I', self.data, 23)[0]
        self.header = 25 if self.version >= 7500 else 13
        self.nodes = self.parse(27, len(self.data))
        self.top = {n.name: n for n in self.nodes}
        self.objects = {n.values[0]: n for n in self.top['Objects'].children}
        self.connections = [n.values for n in self.top['Connections'].children if n.name == 'C']
        self.models = {i: n for i, n in self.objects.items() if n.name == 'Model'}
        self.parent = {c[1]: c[2] for c in self.connections if c[0] == 'OO' and c[1] in self.models and c[2] in self.models}
        self.paths = {self.path_of(i): i for i in self.models}
        assert len(self.paths) == len(self.models), 'Duplicate FBX paths'
        self.geometry = {}
        self.materials = {}
        for i in self.models:
            self.geometry[i] = [self.objects[c[1]] for c in self.connections if c[0] == 'OO' and c[2] == i and c[1] in self.objects and self.objects[c[1]].name == 'Geometry']
            self.materials[i] = [self.name(self.objects[c[1]]) for c in self.connections if c[0] == 'OO' and c[2] == i and c[1] in self.objects and self.objects[c[1]].name == 'Material']
        self.matrices = {}

    @staticmethod
    def name(n):
        return n.values[1].split('\x00')[0]

    def read_props(self, pos, count):
        values = []
        for _ in range(count):
            typ = chr(self.data[pos]); pos += 1
            if typ in 'YCFDIL':
                fmt = {'Y':'h','C':'?','F':'f','D':'d','I':'i','L':'q'}[typ]
                values.append(struct.unpack_from('<' + fmt, self.data, pos)[0]); pos += struct.calcsize(fmt)
            elif typ in 'SR':
                n = struct.unpack_from('<I', self.data, pos)[0]; pos += 4
                v = self.data[pos:pos+n]; pos += n
                values.append(v.decode('utf-8') if typ == 'S' else v)
            else:
                n, encoding, size = struct.unpack_from('<III', self.data, pos); pos += 12
                v = self.data[pos:pos+size]; pos += size
                if encoding: v = zlib.decompress(v)
                ar = array.array({'f':'f','d':'d','i':'i','l':'q','b':'b','c':'b'}[typ]); ar.frombytes(v)
                assert len(ar) == n
                values.append(ar)
        return values

    def parse(self, pos, limit):
        nodes = []
        while pos + self.header <= limit:
            end, count, plen, nlen = struct.unpack_from('<QQQB' if self.header == 25 else '<IIIB', self.data, pos)
            if not end: break
            assert end > pos and end <= len(self.data)
            name = self.data[pos+self.header:pos+self.header+nlen].decode()
            ps = pos + self.header + nlen
            nodes.append(Node(name, self.read_props(ps, count), self.parse(ps+plen, end)))
            pos = end
        return nodes

    def path_of(self, model):
        return (self.path_of(self.parent[model]) + '/' if model in self.parent else '') + self.name(self.models[model])

    def matrix(self, model, overrides=None):
        if not overrides and model in self.matrices: return self.matrices[model]
        p = self.models[model].props()
        if overrides:
            for (target, property_name), value in overrides.items():
                if target == model: p[property_name] = value
        for k in ['PreRotation', 'PostRotation', 'RotationPivot', 'RotationOffset', 'ScalingPivot', 'ScalingOffset', 'GeometricTranslation', 'GeometricRotation']:
            assert all(abs(float(v)) < 1e-6 for v in p.get(k, [0,0,0])), (self.path, self.path_of(model), k)
        assert p.get('RotationOrder', [0])[0] == 0
        tx = np.eye(4); tx[:3, 3] = p.get('Lcl Translation', [0,0,0])
        scale = np.eye(4); scale[0,0], scale[1,1], scale[2,2] = p.get('Lcl Scaling', [1,1,1])
        x,y,z = [math.radians(v) for v in p.get('Lcl Rotation', [0,0,0])]
        rx = np.array([[1,0,0,0],[0,math.cos(x),-math.sin(x),0],[0,math.sin(x),math.cos(x),0],[0,0,0,1]])
        ry = np.array([[math.cos(y),0,math.sin(y),0],[0,1,0,0],[-math.sin(y),0,math.cos(y),0],[0,0,0,1]])
        rz = np.array([[math.cos(z),-math.sin(z),0,0],[math.sin(z),math.cos(z),0,0],[0,0,1,0],[0,0,0,1]])
        matrix = tx @ rz @ ry @ rx @ scale
        if model in self.parent: matrix = self.matrix(self.parent[model], overrides) @ matrix
        if not overrides: self.matrices[model] = matrix
        return matrix

    def model_points_unity(self, model):
        points = []
        for geometry in self.geometry[model]:
            vertices = np.asarray(geometry.child('Vertices').values[0]).reshape((-1,3))
            matrix = self.matrix(model)
            world = vertices @ matrix[:3,:3].T + matrix[:3,3]
            world[:,2] *= -1  # FBX right-handed to Unity left-handed; baked AssetRoot -90 X is retained.
            points.append(world)
        return np.concatenate(points) if points else np.zeros((0,3))

    def bounds(self, model_ids=None):
        p = self.all_points_unity(model_ids)
        return make_bounds(p.min(axis=0), p.max(axis=0))

    def all_points_unity(self, model_ids=None):
        points = [self.model_points_unity(i) for i in (model_ids if model_ids is not None else self.models) if self.geometry[i]]
        return np.concatenate(points)

    def animations(self):
        stacks = []
        for sid, stack in self.objects.items():
            if stack.name != 'AnimationStack': continue
            layers = [c[1] for c in self.connections if c[0]=='OO' and c[2]==sid]
            curve_nodes = [c[1] for c in self.connections if c[0]=='OO' and c[2] in layers and self.objects[c[1]].name=='AnimationCurveNode']
            curves=[]
            for node_id in curve_nodes:
                target=next(c for c in self.connections if c[0]=='OP' and c[1]==node_id and c[2] in self.models)
                for c in self.connections:
                    if c[0]!='OP' or c[2]!=node_id or self.objects[c[1]].name!='AnimationCurve': continue
                    curve=self.objects[c[1]]; times=list(curve.child('KeyTime').values[0]); values=list(curve.child('KeyValueFloat').values[0])
                    assert len(times)==len(values) and all(math.isfinite(v) for v in values)
                    curves.append({'modelPath':self.path_of(target[2]),'property':target[3],'axis':c[3], 'keyCount':len(values),
                                   'firstFrameZeroBased':times[0]/TICKS*24,'lastFrameZeroBased':times[-1]/TICKS*24,
                                   'first':values[0],'last':values[-1],'minimum':min(values),'maximum':max(values),
                                   'varying':max(values)-min(values)>1e-5})
            p=stack.props(); start=p.get('LocalStart',[0])[0]; end=p.get('LocalStop',[0])[0]
            stacks.append({'name':self.name(stack),'startSeconds':start/TICKS,'stopSeconds':end/TICKS,'durationSeconds':(end-start)/TICKS,
                           'firstFrameZeroBased':start/TICKS*24,'lastFrameZeroBased':end/TICKS*24,'curveCount':len(curves),
                           'varyingCurves':[c for c in curves if c['varying']],
                           'allCurvesHaveDeclaredRange':all(abs(c['firstFrameZeroBased']-start/TICKS*24)<1e-5 and abs(c['lastFrameZeroBased']-end/TICKS*24)<1e-5 for c in curves)})
        return stacks


def make_bounds(lo, hi):
    return {key:{a:float(v) for a,v in zip('xyz',values)} for key,values in [
        ('minimumUnity',lo),('maximumUnity',hi),('centerUnity',(np.array(lo)+hi)/2),('sizeUnity',np.array(hi)-lo)]}


def bounds_error(actual, expected):
    return max(abs(actual[k][a]-expected[k][a]) for k in ['minimumUnity','maximumUnity'] for a in 'xyz')


def unity_pose_matrix(spec):
    """Manifest wrapper TRS, independent of the FBX AssetRoot axis conversion."""
    q = np.array([spec['rotationUnity'][a] for a in 'xyzw'],dtype=float)
    assert np.all(np.isfinite(q)) and abs(np.dot(q,q)-1)<1e-4, 'Invalid manifest quaternion'
    q /= np.linalg.norm(q)
    x,y,z,w=q
    rotation=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                       [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
                       [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    scale=np.array([spec.get('scaleUnity',dict(x=1,y=1,z=1))[a] for a in 'xyz'],dtype=float)
    assert np.all(np.isfinite(scale)) and np.all(scale>0), 'Invalid manifest scale'
    matrix=np.eye(4);matrix[:3,:3]=rotation@np.diag(scale)
    matrix[:3,3]=[spec['positionUnity'][a] for a in 'xyz']
    assert np.all(np.isfinite(matrix))
    return matrix


def transform_points(points, matrix):
    return points @ matrix[:3,:3].T + matrix[:3,3]


def motion_endpoint_check(fbx, part, take):
    """Decode the real local FBX channels before applying the rotated world wrapper."""
    motion=fbx.paths[part['motionPath']]
    first_overrides={};last_overrides={}
    for curve in take['varyingCurves']:
        target=fbx.paths[curve['modelPath']];prop=curve['property'];axis='XYZ'.index(curve['axis'][-1])
        key=(target,prop)
        default=fbx.models[target].props().get(prop,[1,1,1] if prop=='Lcl Scaling' else [0,0,0])
        first_overrides.setdefault(key,list(default))[axis]=curve['first']
        last_overrides.setdefault(key,list(default))[axis]=curve['last']
    handedness=np.diag([1,1,-1,1])
    raw_closed=handedness@fbx.matrix(motion,first_overrides)
    raw_open=handedness@fbx.matrix(motion,last_overrides)
    local_delta=raw_open@np.linalg.inv(raw_closed)
    closed=unity_pose_matrix(part['closedTransformUnity'])
    actual_opened=closed@local_delta
    expected_opened=unity_pose_matrix(part['openedTransformUnity'])
    travel=actual_opened[:3,3]-closed[:3,3]
    expected_travel=np.array([part['travelUnity'][a] for a in 'xyz'])
    return {'worldOpenedMatrixMaximumError':float(np.max(np.abs(actual_opened-expected_opened))),
            'worldTravelUnity':dict(zip('xyz',map(float,travel))),
            'worldTravelMaximumError':float(np.max(np.abs(travel-expected_travel))),
            'openFirstFrameMatchesClosedModelMatrix':bool(np.max(np.abs(raw_closed-handedness@fbx.matrix(motion)))<1e-5)}


def run(export_dir, output_name='Export_QA_TemplateRev3_Data.json'):
    global BASE
    BASE = Path(export_dir).resolve()
    assert Path(output_name).name == output_name and output_name.startswith('Export_QA_TemplateRev3_'), 'Revision3 evidence name required'
    revision_guard = json.loads((BASE/'Room_Layout.json').read_text(encoding='utf-8'))
    assert revision_guard.get('revision') == 3, 'Refusing non-revision3 export'
    input_paths=sorted([BASE/'Room_Layout.json', BASE/'Furniture_Animations.json', BASE/'Materials.json', *(BASE/'Models').glob('*.fbx')])
    before_hashes={str(p.relative_to(BASE)):hashlib.sha256(p.read_bytes()).hexdigest() for p in input_paths}
    layout=json.loads((BASE/'Room_Layout.json').read_text(encoding='utf-8'))
    animation=json.loads((BASE/'Furniture_Animations.json').read_text(encoding='utf-8'))
    materials=json.loads((BASE/'Materials.json').read_text(encoding='utf-8'))['materials']
    mat_names={m['name'] for m in materials}; assert len(mat_names)==len(materials)
    assert all(all(math.isfinite(v) for v in m['baseColorLinear']) for m in materials)
    files={p.name:Fbx(p) for p in sorted((BASE/'Models').glob('*.fbx'))}
    reports=[];issues=[]
    for name,fbx in files.items():
        mesh_ids=[i for i,n in fbx.models.items() if n.values[2]=='Mesh']
        material_names={fbx.name(n) for n in fbx.objects.values() if n.name=='Material'}
        bad_materials=[];mesh_rows=[];nonunit=[]
        for i,n in fbx.models.items():
            p=n.props();scale=p.get('Lcl Scaling',[1,1,1])
            if any(not math.isfinite(v) or v<=0 for v in scale):issues.append(name+': nonpositive/nonfinite scale '+fbx.path_of(i))
            if max(abs(v-1) for v in scale)>1e-5:nonunit.append({'path':fbx.path_of(i),'scale':scale})
            if n.values[2]!='Mesh':continue
            assert len(fbx.geometry[i])==1
            g=fbx.geometry[i][0];verts=g.child('Vertices').values[0];poly=g.child('PolygonVertexIndex').values[0]
            assert len(verts)%3==0 and all(math.isfinite(v) for v in verts)
            assert all(0 <= (v if v>=0 else -v-1) < len(verts)//3 for v in poly)
            layer=g.child('LayerElementMaterial');indices=list(layer.child('Materials').values[0]) if layer else []
            if not fbx.materials[i] or any(v<0 or v>=len(fbx.materials[i]) for v in indices):bad_materials.append(fbx.path_of(i))
            pts=fbx.model_points_unity(i)
            mesh_rows.append({'path':fbx.path_of(i),'vertices':len(verts)//3,'polygons':sum(v<0 for v in poly),
                              'materialSlots':fbx.materials[i],'boundsUnity':make_bounds(pts.min(axis=0),pts.max(axis=0))})
        if material_names-mat_names:issues.append(name+': materials missing from manifest '+str(sorted(material_names-mat_names)))
        if bad_materials:issues.append(name+': invalid mesh material assignments '+str(bad_materials))
        reports.append({'file':name,'sha256':fbx.hash,'fbxVersion':fbx.version,'modelCount':len(fbx.models),'meshCount':len(mesh_ids),
                        'materialCount':len(material_names),'materialNames':sorted(material_names),'materialCoverageComplete':not(material_names-mat_names),
                        'allMeshMaterialIndicesValid':not bad_materials,'nonUnitModelScales':nonunit,'animations':fbx.animations(),'meshes':mesh_rows,
                        'boundsUnity':fbx.bounds()})
    static=files['AdultRoom_Static.fbx'];static_report=next(r for r in reports if r['file']=='AdultRoom_Static.fbx')
    manifest_paths={o['exportPath'] for o in layout['objects']}
    actual_paths=set(static.paths)-{'AssetRoot'}
    missing=sorted(manifest_paths-actual_paths);unlisted=sorted(actual_paths-manifest_paths)
    if missing or unlisted:issues.append('Static manifest paths mismatch')
    static_errors=[]
    for obj in layout['objects']:
        if obj['exportPath'] not in static.paths:continue
        i=static.paths[obj['exportPath']]
        assert (obj['type']=='MESH')==(static.models[i].values[2]=='Mesh')
        if obj['type']=='MESH':
            actual=static.bounds([i]);err=bounds_error(actual,obj['boundsUnity'])
            if err>1e-4:static_errors.append({'sourceName':obj['sourceName'],'error':err,'actual':actual,'manifest':obj['boundsUnity']})
    if static_errors:issues.append('Static mesh bounds mismatch: '+str(len(static_errors)))
    forbidden=set(layout['previewOnlySourceNames'])|{p['sourceObject'] for p in layout['pickups']}|{p['sourceObject'] for p in animation['parts']}
    # Source-name hierarchy membership, plus source names from each motion manifest.
    forbidden |= {o['sourceName'] for p in animation['parts'] for o in p['objects']}
    leaks=[o['sourceName'] for o in layout['objects'] if o['sourceName'] in forbidden or o['sourceName'].startswith('Preview_')]
    actual_leaks=[p for p in actual_paths if any(v.startswith('Preview_') for v in p.split('/'))]
    if leaks or actual_leaks:issues.append('Excluded moving/pickup/preview object leaked into static export')
    animated=[]
    for part in animation['parts']:
        fbx=files[Path(part['model']).name];report=next(r for r in reports if r['file']==Path(part['model']).name)
        paths={o['exportPath'] for o in part['objects']};expected=paths|{'AssetRoot',part['motionPath']}
        missing=sorted(expected-set(fbx.paths));extra=sorted(set(fbx.paths)-expected)
        world_points=transform_points(fbx.all_points_unity(),unity_pose_matrix(part['closedTransformUnity']))
        world=make_bounds(world_points.min(axis=0),world_points.max(axis=0))
        err=bounds_error(world,part['closedBoundsUnity'])
        takes=report['animations'];names={t['name'] for t in takes}
        expected_names={part['openTake'],part['closeTake']}
        source_range_ok=True;actual_range_ok=True;motion_values_ok=True
        declared_export_frames=part.get('exportedClipFramesZeroBased',animation.get('exportedClipFramesZeroBased'))
        explicit_split_ranges=part.get('openFrames')==[0,15] and part.get('closeFrames')==[0,15] and part.get('sourceNlaOpenFrames')==[1,16] and part.get('sourceNlaCloseFrames')==[33,48]
        for take in takes:
            frames=part.get('sourceNlaOpenFrames',part['openFrames']) if take['name']==part['openTake'] else part.get('sourceNlaCloseFrames',part['closeFrames'])
            source_range_ok &= abs(take['firstFrameZeroBased']-(frames[0]-1))<1e-5 and abs(take['lastFrameZeroBased']-(frames[1]-1))<1e-5
            actual_range_ok &= abs(take['firstFrameZeroBased'])<1e-5 and abs(take['lastFrameZeroBased']-15)<1e-5
            actual_range_ok &= abs(take['durationSeconds']-part['durationSeconds'])<1e-8
            actual_range_ok &= take['allCurvesHaveDeclaredRange']
            changing=take['varyingCurves'];expected_amount=part['motionAmountBlender']*(180/math.pi if part['kind']=='rotation' else 1)
            first,last=(0,expected_amount) if take['name']==part['openTake'] else (expected_amount,0)
            motion_values_ok &= len(changing)==1 and changing[0]['axis']=='d|'+part['motionAxisBlender'] and changing[0]['property']==('Lcl Rotation' if part['kind']=='rotation' else 'Lcl Translation')
            motion_values_ok &= len(changing)==1 and abs(changing[0]['first']-first)<1e-4 and abs(changing[0]['last']-last)<1e-4
        varying=[c for take in takes for c in take['varyingCurves']]
        correct_motion_only=all(c['modelPath']==part['motionPath'] for c in varying)
        open_take=next((t for t in takes if t['name']==part['openTake']),None)
        world_motion=motion_endpoint_check(fbx,part,open_take) if open_take else None
        world_motion_ok=bool(world_motion and world_motion['worldOpenedMatrixMaximumError']<1e-4 and
                             world_motion['worldTravelMaximumError']<1e-4 and world_motion['openFirstFrameMatchesClosedModelMatrix'])
        frame_metadata_clear=bool(source_range_ok or declared_export_frames==[0,15] or explicit_split_ranges)
        if missing or extra or err>1e-4 or names!=expected_names or not actual_range_ok or not correct_motion_only or not motion_values_ok or not world_motion_ok:issues.append('Motion export mismatch: '+part['id'])
        if not frame_metadata_clear:issues.append('Animation metadata needs explicit exported take range 0..15: '+part['id'])
        animated.append({'id':part['id'],'missingPaths':missing,'unexpectedPaths':extra,'closedBoundsMaximumError':err,
                         'exactTakeNames':names==expected_names,'sourceOneBasedFramesMatchActualFbxZeroBasedFrames':bool(source_range_ok),
                         'actualTakeRangesAndDurationsValid':bool(actual_range_ok),'frameMetadataUnambiguous':frame_metadata_clear,
                         'motionEndpointsMatchManifest':bool(motion_values_ok),'onlyMotionCurvesVary':correct_motion_only,
                         'worldMotionMatchesPlacementManifest':world_motion_ok,'worldMotion':world_motion,'takes':takes})
    pickup_rows=[]
    boxes={'mouse':([-.175,-.08,-.24],[.175,.08,.24]),'work_documents':([-.325,-.04,-.24],[.325,.04,.24]),'suitcase':([-.6,-.4,-.35],[.6,.4,.35])}
    for spec in layout['pickups']:
        fbx=files[Path(spec['model']).name];actual=fbx.bounds();err=bounds_error(actual,spec['localBoundsUnity'])
        if err>1e-4:issues.append('Pickup FBX local bounds mismatch: '+spec['itemId'])
        world_points=transform_points(fbx.all_points_unity(),unity_pose_matrix(spec))
        world=make_bounds(world_points.min(axis=0),world_points.max(axis=0))
        lo,hi=boxes[spec['itemId']]
        under={a:max(0,lo[i]-actual['minimumUnity'][a]) for i,a in enumerate('xyz')};over={a:max(0,actual['maximumUnity'][a]-hi[i]) for i,a in enumerate('xyz')}
        pickup_rows.append({'itemId':spec['itemId'],'actualLocalBoundsUnity':actual,'maximumManifestError':err,'worldBoundsUnity':world,
                            'extendsBelowOriginalCollider':under,'extendsAboveOriginalCollider':over,'rootPath':spec['rootPath']})
    after_hashes={str(p.relative_to(BASE)):hashlib.sha256(p.read_bytes()).hexdigest() for p in input_paths}
    if before_hashes!=after_hashes:issues.append('Inputs changed during audit; rerun after complete export is fixed')
    result={'auditType':'Binary FBX file-only; no Unity import or live Blender/Unity calls','inputFilesStableDuringAudit':before_hashes==after_hashes,'allInputHashes':after_hashes,'coordinateMethod':'Evaluate original FBX local TRS hierarchy including baked AssetRoot -90X, then reflect FBX world Z to Unity handedness. Metre UnitScaleFactor=100 is not an additional x100 multiplier. Validate against exported Blender evaluated bounds, epsilon0.0001m.',
            'inputManifestHashes':{n:hashlib.sha256((BASE/n).read_bytes()).hexdigest() for n in ['Room_Layout.json','Furniture_Animations.json','Materials.json']},
            'issueCount':len(issues),'issues':issues,'materialsManifestCount':len(materials),'bookMaterialCoverage':all(m in mat_names for m in layout['bookMaterials'].values()),
            'staticManifest':{'objectCount':len(layout['objects']),'meshCount':sum(o['type']=='MESH' for o in layout['objects']),
                              'missingPaths':sorted(manifest_paths-actual_paths),'unlistedPaths':unlisted,
                              'boundsFailures':static_errors,'excludedSourceLeaks':leaks,'previewFbxLeaks':actual_leaks},
            'animated':animated,'pickups':pickup_rows,'files':reports}
    (OUT/output_name).write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'issueCount':len(issues),'issues':issues,'staticMeshes':static_report['meshCount'],
                      'animations':[{k:v for k,v in a.items() if k!='takes'} for a in animated],'pickups':pickup_rows,
                      'fileSummary':[{'file':r['file'],'meshes':r['meshCount'],'materials':r['materialCount'],'nonunit':len(r['nonUnitModelScales']),'takes':[(t['name'],t['firstFrameZeroBased'],t['lastFrameZeroBased'],t['durationSeconds']) for t in r['animations']]} for r in reports]},ensure_ascii=False))
    return result


if __name__=='__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--export-dir', required=True, type=Path)
    args = parser.parse_args()
    result = run(args.export_dir)
    raise SystemExit(1 if result['issues'] else 0)
