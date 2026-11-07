"""Connected long-edge suitcase hinge. Import only; call apply_hinge(scene) explicitly."""


def apply_hinge(scene):
    """Replace only the static hinge and create its matching LidPivot child mesh.

    Input geometry is the frozen SideHinge revision in its closed pose. Coordinates
    below are original Assembly raw metres, before its inherited 0.83478 scale.
    Three proper hinges use a fixed pin, body-end sleeves and a rotating middle
    sleeve. Thin mounting leaves extend into each case bevel by 3 mm raw.
    """
    import math
    import bpy
    from mathutils import Matrix, Vector

    assembly = scene.objects.get('Suitcase_Assembly')
    pivot = scene.objects.get('Suitcase_LidPivot')
    body_object = scene.objects.get('Suitcase_Hinge')
    pickup = scene.objects.get('Adult_Pickup_suitcase')
    if not all((assembly, pivot, body_object, pickup)):
        raise ValueError('Expected SideHinge Assembly, LidPivot, Hinge and pickup root.')
    if body_object.type != 'MESH' or body_object.parent != assembly or pivot.parent != assembly:
        raise ValueError('Unexpected existing hinge hierarchy.')
    if max(abs(v) for v in pivot.rotation_euler) > 1e-6:
        raise ValueError('Set the suitcase to its closed pose before applying geometry.')
    if not (-.281 <= pivot.location.x <= -.253) or \
            abs(pivot.location.y - .006313620135188103) > 2e-6 or \
            abs(pivot.location.z - .48736427) > 2e-6:
        raise ValueError('Expected the raw Z long-edge hinge with its approved Y/Z seam position.')
    identity = Matrix.Identity(4)
    if max(abs(body_object.matrix_local[r][c] - identity[r][c])
           for r in range(4) for c in range(4)) > 1e-6:
        raise ValueError('Static hinge must use Assembly raw mesh coordinates.')

    lid_object = scene.objects.get('Suitcase_LidHinge')
    if lid_object is not None and not lid_object.get('connected_suitcase_hinge'):
        raise ValueError('Refusing to replace an unrelated Suitcase_LidHinge object.')

    def material(suffix):
        exact = bpy.data.materials.get('ADULT_Reuse_STUDENT_Revision_' + suffix)
        if exact is None:
            raise ValueError('Missing original hinge material: ' + suffix)
        return exact

    materials = [material('WarmMetal.001'), material('DarkSteel.001')]
    h = pivot.location.copy()
    def nearest_bevel_point(y0, y1):
        # Project onto the actual case-shell bevel, not its bounding box. This
        # also shortens the leaves when the pivot is moved inward to X=-.26.
        a = Vector((-.2375609576702118, y0, h.z))
        b = Vector((-.27073168754577637, y1, h.z))
        edge = b - a
        t = max(0.0, min(1.0, (h - a).dot(edge) / edge.length_squared))
        return a + t * edge

    body_attach = nearest_bevel_point(.014264103956520557, .046066030859947205)
    lid_attach = nearest_bevel_point(-.001636863686144352, -.033438790589571)
    body_u = (body_attach - h).normalized()
    lid_u = (lid_attach - h).normalized()
    attachment_radius = (body_attach - h).length
    if attachment_radius <= .010:
        raise ValueError('The inward pivot leaves insufficient room for these mounting leaves.')
    leaf_embed = .003
    leaf_thickness = .002
    barrel_radius = .005
    bore_radius = .0025
    pin_radius = .0022
    middle_half = .014
    outer_start = .0155
    outer_end = .049
    groups = [h.z - .22, h.z, h.z + .22]
    meshes = {'body': {'vertices': [], 'faces': [], 'materials': []},
              'lid': {'vertices': [], 'faces': [], 'materials': []}}

    def poly(part, points, mat):
        data = meshes[part]
        start = len(data['vertices'])
        data['vertices'].extend(Vector(p) for p in points)
        data['faces'].append(tuple(range(start, start + len(points))))
        data['materials'].append(mat)

    def tube(part, z0, z1, outer, inner, mat):
        # Separate sleeves have a real axial bore. Surface winding is outward.
        circles = []
        for z, radius in ((z0, outer), (z1, outer), (z0, inner), (z1, inner)):
            circles.append([Vector((h.x + radius * math.cos(i * math.tau / 12),
                                    h.y + radius * math.sin(i * math.tau / 12), z))
                            for i in range(12)])
        low, high, low_in, high_in = circles
        for i in range(12):
            j = (i + 1) % 12
            poly(part, (low[i], low[j], high[j], high[i]), mat)
            if inner > 0:
                poly(part, (low_in[i], high_in[i], high_in[j], low_in[j]), mat)
                poly(part, (low[i], low_in[i], low_in[j], low[j]), mat)
                poly(part, (high[i], high[j], high_in[j], high_in[i]), mat)
        if inner == 0:
            poly(part, list(reversed(low)), mat)
            poly(part, high, mat)

    def plate(part, u, radial_start, radial_end, z0, z1, thickness, mat):
        tangent = Vector((-u.y, u.x, 0))
        points = []
        for z in (z0, z1):
            for r, side in ((radial_start, -1), (radial_end, -1),
                            (radial_end, 1), (radial_start, 1)):
                p = h + u * r + tangent * (side * thickness / 2)
                p.z = z
                points.append(p)
        for face in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
                     (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            poly(part, [points[i] for i in face], mat)

    for center in groups:
        # Fixed pin; rotation occurs between concentric sleeves and this pin.
        tube('body', center - .05, center + .05, pin_radius, 0, 1)
        for z0, z1 in ((center - outer_end, center - outer_start),
                       (center + outer_start, center + outer_end)):
            tube('body', z0, z1, barrel_radius, bore_radius, 1)
            # Finger intersects its own sleeve and the mounting strip, so there
            # is no unsupported visual edge between the pin and the case shell.
            plate('body', body_u, .003, .012, z0, z1, leaf_thickness, 0)
        tube('lid', center - middle_half, center + middle_half,
             barrel_radius, bore_radius, 1)
        plate('lid', lid_u, .003, .012, center - middle_half,
              center + middle_half, leaf_thickness, 0)
        # Full-width mounting strips visually read as matching hinge leaves.
        # Their far edge penetrates the real shell bevel rather than stopping
        # at its bounding rectangle, which was the cause of the floating gap.
        for part, direction in (('body', body_u), ('lid', lid_u)):
            plate(part, direction, .010, attachment_radius + leaf_embed,
                  center - .049, center + .049, leaf_thickness, 0)

    def raw_bounds(points):
        return {'min': [min(p[i] for p in points) for i in range(3)],
                'max': [max(p[i] for p in points) for i in range(3)]}

    # Validate closed pickup bounds before making scene mutations. All generated
    # vertices use one shared raw-space basis; the lid offset is applied later.
    root_inverse = pickup.matrix_world.inverted()
    raw_to_root = root_inverse @ assembly.matrix_world
    old_points = [root_inverse @ obj.matrix_world @ v.co
                  for obj in pickup.children_recursive if obj.type == 'MESH'
                  for v in obj.data.vertices]
    old_bounds = raw_bounds(old_points)
    generated = [raw_to_root @ p for data in meshes.values() for p in data['vertices']]
    added_bounds = raw_bounds(generated)
    excess = max([old_bounds['min'][i] - added_bounds['min'][i] for i in range(3)] +
                 [added_bounds['max'][i] - old_bounds['max'][i] for i in range(3)] + [0])
    if excess > .0005:
        raise ValueError('Connected hinge would expand the closed pickup bounds by ' + str(excess))

    def install_mesh(obj, part, offset):
        data = meshes[part]
        mesh = bpy.data.meshes.new(obj.name + '_ConnectedMesh')
        mesh.from_pydata([p - offset for p in data['vertices']], [], data['faces'])
        mesh.update(calc_edges=True)
        if mesh.validate(verbose=False):
            bpy.data.meshes.remove(mesh)
            raise ValueError('Generated hinge required unexpected mesh repair.')
        for mat in materials:
            mesh.materials.append(mat)
        for face, index in zip(mesh.polygons, data['materials']):
            face.material_index = index
            face.use_smooth = False
        previous = obj.data
        obj.data = mesh
        if previous is not None and previous.users == 0:
            bpy.data.meshes.remove(previous)
        obj['connected_suitcase_hinge'] = True
        obj['unity_collider'] = 'none'
        obj['adult_pickup_part'] = 'suitcase'

    if lid_object is None:
        lid_object = bpy.data.objects.new('Suitcase_LidHinge', bpy.data.meshes.new('Suitcase_LidHinge_Empty'))
        scene.collection.objects.link(lid_object)
    lid_object.parent = pivot
    lid_object.matrix_parent_inverse = Matrix.Identity(4)
    lid_object.matrix_basis = Matrix.Identity(4)
    install_mesh(body_object, 'body', Vector((0, 0, 0)))
    install_mesh(lid_object, 'lid', h)
    body_object['hinge_role'] = 'Fixed pins, outer sleeves and body mounting leaves'
    lid_object['hinge_role'] = 'Middle sleeves and lid mounting leaves, rotate with LidPivot'
    return {
        'hingeRaw': list(h), 'axisRaw': 'Z', 'openDegrees': -110,
        'bodyAttachmentRaw': list(body_attach), 'lidAttachmentRaw': list(lid_attach),
        'groupCentersRawZ': groups, 'axisToShellRaw': attachment_radius,
        'previousBarrelToShellGapRaw': attachment_radius - barrel_radius,
        'leafEmbedRaw': leaf_embed, 'leafThicknessRaw': leaf_thickness,
        'outerRadiusRaw': barrel_radius, 'boreRadiusRaw': bore_radius,
        'pinRadiusRaw': pin_radius, 'axialSleeveGapRaw': outer_start - middle_half,
        'geometry': {k: {'vertices': len(v['vertices']), 'polygons': len(v['faces'])}
                     for k, v in meshes.items()},
        'closedPickupBoundsBeforeBlender': old_bounds,
        'generatedClosedBoundsPickupBlender': added_bounds,
        'closedBoundsExpansionMeters': excess,
        'modifiedObjects': [body_object.name, lid_object.name],
        'collisionScope': 'Sleeves intentionally surround their own pin and leaves embed into their own case. Check moving hinge leaves against the opposite case separately.'
    }
