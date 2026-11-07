import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree

def run():
    root=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
    cfg=json.loads((root/'Rig_Config.json').read_text());s=bpy.context.scene
    h=Vector(cfg['hingeRaw']);static=['Suitcase_Body','Suitcase_BodyInterior','Suitcase_ZipperRim','Suitcase_Hinge'];moving=['Suitcase_Lid','Suitcase_LidInterior','Suitcase_LidHinge']
    raw={}
    for name in static+moving:
        o=s.objects[name];off=h if name in moving else Vector((0,0,0))
        raw[name]={'v':[v.co+off for v in o.data.vertices],'f':[list(p.vertices) for p in o.data.polygons]}
    trees={n:BVHTree.FromPolygons(raw[n]['v'],raw[n]['f']) for n in static}
    contacts=[]
    for deg in range(1,111):
        rot=Matrix.Rotation(math.radians(-deg),3,'Z')
        for n in moving:
            d=raw[n];tree=BVHTree.FromPolygons([h+rot@(v-h) for v in d['v']],d['f'])
            for bn,bt in trees.items():
                hit=bt.overlap(tree)
                if hit:contacts.append({'degrees':deg,'static':bn,'moving':n,'pairs':len(hit),'staticFaces':sorted({x[0] for x in hit}),'movingFaces':sorted({x[1] for x in hit})})
    unexpected=[r for r in contacts if not (r['static']=='Suitcase_ZipperRim' and r['degrees']<=5 and r['moving'] in ('Suitcase_Lid','Suitcase_LidInterior'))]
    report={'pass':not unexpected,'sampledAngles':110,'rawPivot':list(h),'crossHalfContacts':contacts,'unexpectedContacts':unexpected,'expectedContactPolicy':'Original zipper interlocking lips can touch the lid at 1–5 degrees; own-case mounting-leaf embedding and own pin/sleeve concentric contact are not cross-half failures.'}
    (root/'QA/Connected_Motion_Geometry_QA.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    print(json.dumps({'motionGeometryPass':report['pass'],'unexpectedContactCount':len(unexpected),'unexpectedSamples':[{k:v for k,v in r.items() if not k.endswith('Faces')} for r in unexpected[:12]],'maxZipperContactAngle':max([r['degrees'] for r in contacts if r['static']=='Suitcase_ZipperRim']+[0])}))
    return report

if __name__=='__main__':run()
