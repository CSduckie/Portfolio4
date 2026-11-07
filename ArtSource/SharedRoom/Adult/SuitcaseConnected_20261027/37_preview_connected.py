import bpy,json,math
from pathlib import Path
from mathutils import Matrix,Vector

def run():
    p=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
    s=bpy.context.scene;cfg=json.loads((p/'Rig_Config.json').read_text())
    root=s.objects[cfg['pickupRoot']];pose=s.objects[cfg['packingPose']]
    lid=s.objects[cfg['lidPivot']];slide=s.objects['Suitcase_HandleSlide'];cam=s.objects['Preview_Reading']
    transforms={o:o.matrix_basis.copy() for o in [root,pose,lid,slide,cam]}
    tracks=[(t,t.mute) for o in [lid,slide] if o.animation_data for t in o.animation_data.nla_tracks]
    old=(s.camera,cam.data.lens,s.render.resolution_x,s.render.resolution_y,s.render.resolution_percentage,s.render.filepath,s.cycles.samples)
    try:
        for track,mute in tracks:track.mute=True
        root.matrix_world=Matrix.Translation((0,0,.465));pose.matrix_basis=Matrix(cfg['flatPoseMatrixBlender'])
        lid.rotation_euler=(0,0,math.radians(-110));slide.location=cfg['handleRetractedLocalRaw']
        pos=Vector((1.15,-1.35,1.4));target=Vector((-.12,.04,.28))
        cam.matrix_world=Matrix.Translation(pos)@(target-pos).to_track_quat('-Z','Y').to_matrix().to_4x4()
        cam.data.lens=49;s.camera=cam
        s.render.resolution_x=1200;s.render.resolution_y=900;s.render.resolution_percentage=100;s.cycles.samples=40
        s.render.filepath=str(p/'Previews/Suitcase_Connected_Open.png')
        bpy.context.view_layer.update()
        bpy.ops.render.render(write_still=True)
    finally:
        for o,m in transforms.items():o.matrix_basis=m
        for track,mute in tracks:track.mute=mute
        s.camera,cam.data.lens,s.render.resolution_x,s.render.resolution_y,s.render.resolution_percentage,s.render.filepath,s.cycles.samples=old
        s.frame_set(1);bpy.context.view_layer.update()
    print('Rendered '+str(p/'Previews/Suitcase_Connected_Open.png'))
