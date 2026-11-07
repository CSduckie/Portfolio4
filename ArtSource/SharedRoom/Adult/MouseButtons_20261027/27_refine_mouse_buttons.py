"""Reuse the two existing mouse button meshes; never move gameplay nodes."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
ROOT=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/MouseButtons_20261027')

def run():
    s=bpy.context.scene
    assert 'MouseButtons_20261027' in bpy.data.filepath
    assert not bpy.app.is_job_running('RENDER')
    palm=s.objects['Adult_Mouse_PalmShell'];records=[]
    for side,name in [(-1,'Adult_Mouse_Button_0'),(1,'Adult_Mouse_Button_1')]:
        o=s.objects[name];assert o.data.users==1
        # Work in the palm's design coordinates, but write into the existing
        # button mesh's coordinates so its serialized transform is unchanged.
        to_button=o.matrix_world.inverted()@palm.matrix_world
        previous=json.loads((ROOT/'Changes.json').read_text(encoding='utf-8')) if (ROOT/'Changes.json').exists() else None
        old=next(r['oldMeshVertices'] for r in previous['records'] if r['sourceName']==name) if previous else [list(v.co) for v in o.data.vertices]
        corners=[];vertices=[];faces=[];nx,ny=4,6;count=nx*ny
        # Sample a small grid onto the original faceted shell so no broad quad
        # cuts through the dome between its four corners.
        for top in (False,True):
            for row in range(ny):
                t=row/(ny-1);outer=.054-.007*t;y=.037+.065*t
                for col in range(nx):
                    x=side*(.010+(outer-.010)*col/(nx-1))
                    hit,p,normal,face=palm.ray_cast(Vector((x,y,.3)),Vector((0,0,-1)),distance=1)
                    assert hit,(x,y)
                    z=p.z+(.003 if top else -.002)
                    vertices.append(to_button@Vector((x,y,z)))
                    corners.append({'x':x,'y':y,'shellZ':p.z,'newZ':z,'top':top})
        for row in range(ny-1):
            for col in range(nx-1):
                a=row*nx+col;q=[a,a+1,a+1+nx,a+nx]
                if side<0:q.reverse()
                faces.append(tuple(reversed(q)));faces.append(tuple(v+count for v in q))
        boundary=list(range(nx))+[row*nx+nx-1 for row in range(1,ny)]+list(range((ny-1)*nx+nx-2,(ny-1)*nx-1,-1))+[row*nx for row in range(ny-2,0,-1)]
        if side<0:boundary.reverse()
        for a,b in zip(boundary,boundary[1:]+boundary[:1]):faces.append((a+count,a,b,b+count))
        o.data.clear_geometry();o.data.from_pydata(vertices,[],faces);o.data.update()
        for m in o.modifiers:
            if m.type=='BEVEL':m.width=.0008;m.segments=1
        records.append({'sourceName':name,'oldMeshVertices':old,'newMeshVertices':[list(v.co) for v in o.data.vertices],'bodySpaceSamples':corners,'footprintBefore':{'width':.073,'length':.098,'thickness':.017},'footprintAfter':{'rearWidth':.044,'frontWidth':.037,'length':.065,'thickness':.005,'heightAboveShell':.003,'edgeBevel':.0008}})
    s['adult_mouse_geometry_revision']='buttons-compact-conformal-20261027'
    bpy.context.view_layer.update()
    d={'baseRoomRevision':8,'changedObjects':[r['sourceName'] for r in records],'records':records,'policy':'Only two existing button meshes and their bevel settings change; every object TRS, name, hierarchy, material, shell/base/scroll and pickup interface retained.'}
    (ROOT/'Changes.json').write_text(json.dumps(d,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MirrorOfLife_Adult_MouseButtons.blend'))
    s.render.filepath=str(ROOT/'Previews/Mouse_After.png')
    bpy.ops.render.render('INVOKE_DEFAULT',write_still=True)
    print(json.dumps({'modified':d['changedObjects'],'buttonLength':.065,'rearWidth':.044,'frontWidth':.037,'thickness':.005,'projectionAboveShell':.003}))

if __name__=='__main__':run()
