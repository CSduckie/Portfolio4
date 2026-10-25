"""Six original, mesh-only Chinese primary-school certificates on the entry's right wall.

Run once in the live MOL_ChildhoodBedroom scene. This script does not save or render.
Visual references only; no downloaded artwork or template assets are used:
https://www.canva.cn/learn/award-design-template/
https://lzw.me/x/certificate/
https://www.nipic.cn/show/39947581.html
"""
import bpy
import math
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom')
H = {}
exec(compile((BASE / 'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],
             'room_helpers', 'exec'), H)
s = bpy.context.scene
assert s.name == 'MOL_ChildhoodBedroom', s.name
root = s.objects['MOL_SharedRoom_Root']
H.update(scene=s, root=root)
assert 'Child_Award_01' not in s.objects, 'Certificates already exist; do not duplicate.'
col = H['collection']('20_Childhood_AwardCertificates')

# Validate enum identifiers from the live RNA rather than relying on version-specific names.
curve_types = [v.identifier for v in bpy.data.curves.bl_rna.functions['new'].parameters['type'].enum_items]
assert 'FONT' in curve_types, curve_types
font_title = bpy.data.fonts.load('C:/Windows/Fonts/simkai.ttf', check_existing=True)
font_body = bpy.data.fonts.load('C:/Windows/Fonts/simsun.ttc', check_existing=True)

def linear(h):
    values = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in values)

def mat(name, hex_color):
    return bpy.data.materials.get(name) or H['material'](name, linear(hex_color), .92)

materials = [mat('CHILD_Award_Paper', 'E9DDB6'),
             mat('CHILD_Award_Vermilion', 'B64E3C'),
             mat('CHILD_Award_Gold', 'C8A152'),
             mat('CHILD_Award_Ink', '554C40'),
             mat('CHILD_Award_Tape', 'DED5B6')]
sources = 'https://www.canva.cn/learn/award-design-template/ ; https://lzw.me/x/certificate/ ; https://www.nipic.cn/show/39947581.html'
titles = ['三好学生', '学习标兵', '优秀少先队员', '阅读之星', '进步之星', '劳动小能手']
# Local X -> world -X, local Y -> world +Z, local Z -> world +Y.
wall_rotation = Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0)))
tilts = [-.6, .5, .35, -.7, .7, -.4]
created = []

for idx, title in enumerate(titles):
    number = idx + 1
    award = bpy.data.objects.new('Child_Award_%02d' % number, None)
    col.objects.link(award)
    award.parent = root
    award.location = ([2.17, 1.65, 1.13][idx % 3], -3.738, [2.28, 1.83][idx // 3])
    # Rotate within the paper plane, preserving its outward-facing normal.
    angle = math.radians(tilts[idx])
    local_tilt = Matrix(((math.cos(angle), -math.sin(angle), 0),
                         (math.sin(angle), math.cos(angle), 0), (0, 0, 1)))
    award.rotation_euler = (wall_rotation @ local_tilt).to_euler()
    award['award_title'] = title
    award['decorative_only'] = True
    award['description'] = 'Original stylized Chinese primary-school award certificate, taped to wall'
    award['visual_reference_urls'] = sources
    award['source_asset'] = 'Original geometric layout; Chinese lettering converted to mesh'
    award['paper_size_m'] = [.42, .30]
    verts, faces, material_indices = [], [], []

    def face(points, material_index):
        offset = len(verts)
        verts.extend(points)
        faces.append(tuple(range(offset, offset + len(points))))
        material_indices.append(material_index)

    def rect(x, y, w, h, z, material_index):
        face([(x-w/2, y-h/2, z), (x+w/2, y-h/2, z),
              (x+w/2, y+h/2, z), (x-w/2, y+h/2, z)], material_index)

    def stroke(a, b, width, z, material_index):
        a, b = Vector(a), Vector(b)
        d = b - a
        n = Vector((-d.y, d.x)).normalized() * width / 2
        face([(p.x, p.y, z) for p in [a-n, b-n, b+n, a+n]], material_index)

    def ring(x, y, radius, width, z, material_index, segments=32):
        for j in range(segments):
            a, b = math.tau*j/segments, math.tau*(j+1)/segments
            face([(x + r*math.cos(t), y + r*math.sin(t), z)
                  for r, t in [(radius-width, a), (radius, a),
                               (radius, b), (radius-width, b)]], material_index)

    def star(x, y, radius, z, material_index):
        pts = []
        for j in range(10):
            t = math.pi/2 + math.tau*j/10
            r = radius if j % 2 == 0 else radius*.42
            pts.append((x + r*math.cos(t), y + r*math.sin(t), z))
        # Fan triangles avoid ambiguous concave-polygon triangulation in game exports.
        for j in range(10):
            face([(x, y, z), pts[j], pts[(j+1) % 10]], material_index)

    def text(body, cx, cy, size, material_index, max_width, z=.0023, font=font_body):
        data = bpy.data.curves.new('AwardText_Temporary', type='FONT')
        data.body = body
        data.font = font
        data.size = size
        data.resolution_u = 1
        data.extrude = 0
        data.bevel_depth = 0
        temp = bpy.data.objects.new('AwardText_Temporary', data)
        col.objects.link(temp)
        bpy.context.view_layer.update()
        evaluated = temp.evaluated_get(bpy.context.evaluated_depsgraph_get())
        text_mesh = bpy.data.meshes.new_from_object(evaluated)
        if not text_mesh.vertices:
            bpy.data.objects.remove(temp, do_unlink=True)
            bpy.data.curves.remove(data)
            bpy.data.meshes.remove(text_mesh)
            raise RuntimeError('Chinese font generated no geometry: ' + body)
        lo = Vector((min(v.co.x for v in text_mesh.vertices), min(v.co.y for v in text_mesh.vertices), 0))
        hi = Vector((max(v.co.x for v in text_mesh.vertices), max(v.co.y for v in text_mesh.vertices), 0))
        center = (lo + hi) / 2
        scale = min(1, max_width / max(hi.x-lo.x, .0001))
        offset = len(verts)
        verts.extend((cx + (v.co.x-center.x)*scale,
                      cy + (v.co.y-center.y)*scale, z + v.co.z*scale) for v in text_mesh.vertices)
        for polygon in text_mesh.polygons:
            faces.append(tuple(offset + v for v in polygon.vertices))
            material_indices.append(material_index)
        bpy.data.objects.remove(temp, do_unlink=True)
        bpy.data.curves.remove(data)
        bpy.data.meshes.remove(text_mesh)

    # A thin sheet with actual paper-thickness sides, no picture frame.
    rect(0, 0, .42, .30, .001, 0)
    face([(-.21, .15, 0), (.21, .15, 0), (.21, -.15, 0), (-.21, -.15, 0)], 0)
    for a, b in [((-.21, -.15), (.21, -.15)), ((.21, -.15), (.21, .15)),
                 ((.21, .15), (-.21, .15)), ((-.21, .15), (-.21, -.15))]:
        face([(a[0], a[1], 0), (b[0], b[1], 0), (b[0], b[1], .001), (a[0], a[1], .001)], 0)

    # Double fine vermilion border, deliberately simplified for low-poly readability.
    for w, h, thickness in [(.403, .283, .0018), (.391, .271, .00075)]:
        for a, b in [((-w/2, -h/2), (w/2, -h/2)), ((w/2, -h/2), (w/2, h/2)),
                     ((w/2, h/2), (-w/2, h/2)), ((-w/2, h/2), (-w/2, -h/2))]:
            stroke(a, b, thickness, .0014, 1)

    # Geometric corner curls and gold diamonds suggest familiar printed ornamental borders.
    for sx in [-1, 1]:
        for sy in [-1, 1]:
            path = [(sx*.190, sy*.108), (sx*.190, sy*.130), (sx*.168, sy*.130),
                    (sx*.168, sy*.120), (sx*.181, sy*.120), (sx*.181, sy*.126)]
            for a, b in zip(path, path[1:]):
                stroke(a, b, .0015, .0015, 1)
            cx, cy = sx*.184, sy*.113
            face([(cx, cy+.004, .0016), (cx-.004, cy, .0016),
                  (cx, cy-.004, .0016), (cx+.004, cy, .0016)], 2)

    star(0, .123, .0105, .0018, 2)
    for side in [-1, 1]:
        points = [(side*.013, .126, .0017), (side*.047, .129, .0017),
                  (side*.040, .120, .0017), (side*.048, .114, .0017),
                  (side*.014, .117, .0017)]
        if side < 0:
            points.reverse()
        face(points, 1)
    text('奖 状', 0, .079, .055, 1, .165, font=font_title)
    text(title, 0, .026, .028, 3, .255, font=font_title)
    text('本学期表现优秀，荣获此项荣誉', 0, -.013, .013, 3, .29)
    text('特发此状，以资鼓励', -.020, -.042, .013, 3, .23)
    text('班级荣誉', .052, -.089, .010, 3, .085)
    text('学期纪念', .052, -.106, .009, 3, .085)
    # A decorative school-style stamp, without a real institution name or copied official seal.
    ring(.137, -.088, .024, .0014, .0025, 1)
    ring(.137, -.088, .021, .0007, .0025, 1)
    star(.137, -.084, .007, .0026, 1)
    text('荣誉', .137, -.098, .007, 1, .015, z=.0027, font=font_title)
    # Two small cream paper-tape tabs protrude slightly beyond the top sheet edge.
    for x, delta in [(-.139, -.002), (.139, .001)]:
        face([(x-.013, .137+delta, .003), (x+.011, .139+delta, .003),
              (x+.013, .161+delta, .003), (x-.011, .159+delta, .003)], 4)

    data = bpy.data.meshes.new('Child_Award_%02d_SurfaceMesh' % number)
    data.from_pydata(verts, [], faces)
    data.update()
    for m in materials:
        data.materials.append(m)
    for polygon, mi in zip(data.polygons, material_indices):
        polygon.material_index = mi
    sheet = bpy.data.objects.new('Child_Award_%02d_PaperAndPrint' % number, data)
    col.objects.link(sheet)
    sheet.parent = award
    sheet['decorative_only'] = True
    sheet['text_as_mesh'] = True
    sheet['award_title'] = title
    created.extend([award, sheet])

camera = s.objects.get('Camera_AwardsDetail')
if camera is None:
    camera_data = bpy.data.cameras.new('Camera_AwardsDetail')
    camera = bpy.data.objects.new('Camera_AwardsDetail', camera_data)
    camera_col = bpy.data.collections.get('99_Cameras') or col
    camera_col.objects.link(camera)
camera.location = (1.65, -1.40, 2.055)
camera.data.lens = 50
H['aim'](camera, (1.65, -3.738, 2.055))
bpy.context.view_layer.update()
print('Six Chinese award certificates created:', len(created), 'prop objects; scene total:', len(s.objects))
print('Titles:', ', '.join(titles))
