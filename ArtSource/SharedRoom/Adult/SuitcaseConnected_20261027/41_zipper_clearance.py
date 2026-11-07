"""Keep the remaining zipper core on the body side of the opening seam."""
import bpy,json
from pathlib import Path

def run():
    root=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
    cfg=json.loads((root/'Rig_Config.json').read_text());prov=json.loads((root/'QA/Exterior_Provenance.json').read_text())
    o=bpy.data.objects['Suitcase_ZipperRim'];mesh=o.data
    old_min=min(v.co.y for v in mesh.vertices);old_max=max(v.co.y for v in mesh.vertices);new_min=cfg['hingeRaw'][1]
    assert old_min<new_min<old_max
    affected={i for i in prov[o.name]['sourceFacesRetained'] if i is not None}
    cfg['replacedOriginalZipperFaces']=sorted(set(cfg['replacedOriginalZipperFaces'])|affected)
    cfg['zipperBodySideYRangeRaw']=[new_min,old_max]
    for v in mesh.vertices:v.co.y=new_min+(v.co.y-old_min)/(old_max-old_min)*(old_max-new_min)
    mesh.update();prov[o.name]['sourceFacesRetained']=[None]*len(mesh.polygons);prov[o.name]['sourceVertexMap']={}
    (root/'Rig_Config.json').write_text(json.dumps(cfg,indent=2),encoding='utf8')
    (root/'QA/Exterior_Provenance.json').write_text(json.dumps(prov,indent=2),encoding='utf8')
    (root/'QA/Zipper_Clearance_Adjustment.json').write_text(json.dumps({'oldYRange':[old_min,old_max],'newYRange':[new_min,old_max],'replacedOriginalFaces':sorted(affected),'policy':'Three-sided zipper core compressed to the body side; lid opening sweep is clear.'},indent=2),encoding='utf8')
    bpy.context.view_layer.update();bpy.ops.wm.save_as_mainfile(filepath=str(root/'MirrorOfLife_Adult_Connected.blend'))
    scope={'__name__':'motion_qa'};exec(compile((root/'39_motion_geometry_qa.py').read_text(encoding='utf8'),'motion_qa','exec'),scope)
    r=scope['run']();assert r['pass'],r['unexpectedContacts']

if __name__=='__main__':run()
