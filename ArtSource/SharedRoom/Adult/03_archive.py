"""Adult office archive furnishings. build(parent); metres, Blender XYZ.

Only the two named door roots move. The carcase and all archive contents stay
under Adult_Archive_Root. Rotations are Z angles in Blender and are deliberately
independent so the exporter can provide one Open/Close pair for each door.
"""
import math

from adult_common import empty, box, cyl, rod, text, mesh, book, motion


def _binder(name, x, y, floor_z, width, height, color, parent, label=True):
    """A closed upright ring binder, with its labelled spine facing -Y."""
    depth = .32
    box(name + '_Paper', (x, y + .010, floor_z + height / 2),
        (width - .012, depth - .022, height - .014), 'PaperEdge', parent,
        bevel=.002)
    for side in (-1, 1):
        box(name + '_Board_' + str(side),
            (x + side * (width - .006) / 2, y, floor_z + height / 2),
            (.006, depth, height), color, parent, bevel=.001)
    box(name + '_Spine', (x, y - depth / 2, floor_z + height / 2),
        (width, .012, height), color, parent, bevel=.003)
    if label:
        box(name + '_Label', (x, y - depth / 2 - .007, floor_z + height * .67),
            (width * .66, .003, height * .23), 'Paper', parent, bevel=.001)
        box(name + '_LabelRule',
            (x, y - depth / 2 - .009, floor_z + height * .68),
            (width * .42, .0015, .008), 'Ink', parent, bevel=0)
        cyl(name + '_FingerRing',
            (x, y - depth / 2 - .008, floor_z + height * .17),
            min(width * .14, .013), .004, 'Metal', parent,
            vertices=8, rot=(math.pi / 2, 0, 0))


def _file_box(name, x, y, floor_z, width, depth, height, parent,
              color='OakLight', label=True):
    # The small lid overhang and recessed handle remain simple closed meshes.
    box(name + '_Body', (x, y, floor_z + height / 2),
        (width, depth, height), color, parent, bevel=.007)
    box(name + '_Lid', (x, y, floor_z + height + .008),
        (width + .018, depth + .016, .026), color, parent, bevel=.004)
    box(name + '_PullSlot', (x, y - depth / 2 - .003, floor_z + height * .68),
        (min(.115, width * .3), .004, .022), 'Walnut', parent, bevel=.006)
    if label:
        box(name + '_Label', (x, y - depth / 2 - .004, floor_z + height * .35),
            (min(.21, width * .52), .003, .065), 'Paper', parent, bevel=.002)
        box(name + '_LabelRule',
            (x, y - depth / 2 - .006, floor_z + height * .35),
            (min(.13, width * .34), .002, .007), 'Ink', parent, bevel=0)


def _upright_book(name, x, y, floor_z, width, height, color, parent):
    # These are purely decorative and never parented under functional books.
    box(name + '_Pages', (x, y + .006, floor_z + height / 2),
        (width - .012, .23, height - .012), 'PaperEdge', parent, bevel=.002)
    box(name + '_Spine', (x, y - .12, floor_z + height / 2),
        (width, .012, height), color, parent, bevel=.002)
    for side in (-1, 1):
        box(name + '_Cover_' + str(side),
            (x + side * (width - .006) / 2, y, floor_z + height / 2),
            (.006, .25, height), color, parent, bevel=.001)


def _archive_bank(parent):
    root = empty('Adult_Archive_Root', parent=parent)
    # Width 3.60 m; carcase from x=4.20 to 7.80, depth .72 m.
    x0, x1 = 4.20, 7.80
    front, back = 8.75, 9.47
    depth = back - front
    center_y = (front + back) / 2
    left_divider = 5.68
    for name, x in [('LeftSide', x0 + .035), ('Divider', left_divider),
                    ('RightSide', x1 - .035)]:
        box('Adult_Archive_' + name, (x, center_y, 1.405),
            (.07, depth, 2.35), 'OakLight', root, bevel=.012, collider=True)
    box('Adult_Archive_Back', (6.0, back - .022, 1.405),
        (3.46, .044, 2.35), 'Sage', root, bevel=.004, collider=True)
    box('Adult_Archive_Platform', (6.0, center_y, .23),
        (3.60, depth, .09), 'OakLight', root, bevel=.012, collider=True)
    box('Adult_Archive_Crown', (6.0, center_y, 2.605),
        (3.64, depth + .016, .09), 'OakLight', root, bevel=.012,
        collider=True)
    box('Adult_Archive_RecessedPlinth', (6.0, center_y + .035, .105),
        (3.40, depth - .12, .21), 'Walnut', root, bevel=.009, collider=True)
    shelf_z = [.275, .825, 1.375, 1.925]
    for i, z in enumerate(shelf_z[1:]):
        box('Adult_Archive_OpenShelf_%02d' % i,
            ((x0 + .07 + left_divider - .035) / 2, center_y, z - .025),
            (left_divider - .035 - x0 - .07, depth - .04, .05),
            'OakLight', root, bevel=.006, collider=True)
        box('Adult_Archive_InnerShelf_%02d' % i,
            ((left_divider + .035 + x1 - .07) / 2, center_y, z - .025),
            (x1 - .07 - left_divider - .035, depth - .04, .05),
            'OakLight', root, bevel=.006, collider=True)

    # Open shelves alternate binders and cardboard archive boxes, allowing gaps
    # instead of presenting a solid tiled wall of files.
    tones = ['Sage', 'Navy', 'Graphite', 'Terracotta', 'SageLight', 'Mustard']
    for row, count in [(0, 7), (2, 8), (3, 5)]:
        for i in range(count):
            width = .105 if row != 3 else .12
            x = 4.41 + i * (width + .020)
            _binder('Adult_Archive_OpenFile_%d_%02d' % (row, i), x, 9.06,
                    shelf_z[row] + .004, width, .36 + .02 * ((i + row) % 3),
                    tones[(i + row * 2) % len(tones)], root)
    _file_box('Adult_Archive_OpenBox_A', 4.66, 9.075, shelf_z[1] + .006,
              .57, .45, .35, root, 'OakLight')
    _file_box('Adult_Archive_OpenBox_B', 5.30, 9.075, shelf_z[1] + .006,
              .48, .45, .30, root, 'PaperEdge')
    _file_box('Adult_Archive_OpenBox_C', 5.39, 9.075, shelf_z[3] + .006,
              .32, .40, .26, root, 'PaperEdge')

    # Content behind both doors is modelled and remains static when they open.
    for row in (1, 2):
        for i in range(9):
            _binder('Adult_Archive_InnerFile_%d_%02d' % (row, i),
                    5.88 + i * .15, 9.10, shelf_z[row] + .006,
                    .12, .39 - .025 * (i % 2), tones[(i + row) % len(tones)],
                    root, label=(i % 2 == 0))
    for row in (0, 3):
        for i in range(3):
            _file_box('Adult_Archive_InnerBox_%d_%d' % (row, i),
                      6.065 + i * .57, 9.13, shelf_z[row] + .007,
                      .49, .43, .32 if row == 0 else .35, root,
                      'OakLight' if i != 1 else 'PaperEdge')

    hinge_left, hinge_right, hinge_y = 5.726, 7.753, 8.713
    door_width = (hinge_right - hinge_left) / 2 - .008
    for side, hinge_x, sign, amount in [
            ('Left', hinge_left, 1, -math.radians(105)),
            ('Right', hinge_right, -1, math.radians(105))]:
        door = empty('Adult_Archive_Door_' + side,
                     (hinge_x, hinge_y, .278), root)
        motion(door, 'rotation', 2, amount,
               pair_id='Adult_ArchivePair', side=side.lower())
        cx = sign * door_width / 2
        box('Adult_Archive_Door_' + side + '_Panel', (cx, 0, 1.127),
            (door_width, .048, 2.254), 'Sage', door,
            bevel=.009, collider=True)
        box('Adult_Archive_Door_' + side + '_Inset', (cx, -.027, 1.127),
            (door_width - .12, .012, 2.13), 'SageLight', door,
            bevel=.006)
        # One consistent vertical slim brass pull on each centre-facing edge.
        pull_x = sign * (door_width - .080)
        rod('Adult_Archive_Door_' + side + '_Pull',
            (pull_x, -.067, .99), (pull_x, -.067, 1.25), .012,
            'Brass', door, vertices=8)
        for j, h in enumerate((.99, 1.25)):
            rod('Adult_Archive_Door_' + side + '_PullFoot_%d' % j,
                (pull_x, -.067, h), (pull_x, -.023, h), .009,
                'Brass', door, vertices=8)
        for j, h in enumerate((.19, 2.06)):
            cyl('Adult_Archive_Door_' + side + '_Hinge_%d' % j,
                (0, .001, h), .018, .095, 'Metal', door, vertices=8)
    # Two tiny labels are legible only on approach, not giant environmental UI.
    text('Adult_Archive_Header_Label', '已归档', (4.92, 8.735, 2.583),
         .054, 'Ink', root)
    return root


def _retired_controller(parent):
    # A faceted generic old gamepad lying in an open cardboard tray.
    root = empty('Adult_Hobby_RetiredController', (-5.13, 9.025, .319), parent)
    root.rotation_euler.z = math.radians(-8)
    outline = [(-.16, -.075), (-.115, -.105), (-.066, -.035),
               (.066, -.035), (.115, -.105), (.16, -.075),
               (.145, .065), (.095, .085), (-.095, .085), (-.145, .065)]
    verts = [(x, y, z) for z in (-.019, .019) for x, y in outline]
    n = len(outline)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    mesh('Adult_Hobby_ControllerBody', verts, faces, 'Graphite', root)
    box('Adult_Hobby_ControllerCross_H', (-.086, .006, .026),
        (.060, .018, .014), 'Dark', root, bevel=.002)
    box('Adult_Hobby_ControllerCross_V', (-.086, .006, .027),
        (.018, .060, .014), 'Dark', root, bevel=.002)
    for i, (x, y) in enumerate(((.080, .030), (.109, .006),
                               (.080, -.018), (.051, .006))):
        cyl('Adult_Hobby_ControllerButton_%d' % i, (x, y, .027),
            .011, .013, 'SageLight' if i < 2 else 'Terracotta', root,
            vertices=8)
    return root


def _low_bookcase(parent):
    root = empty('Adult_LowArchive_Root', parent=parent)
    x0, x1, front, back = -7.76, -4.56, 8.85, 9.47
    cx, cy = (x0 + x1) / 2, (front + back) / 2
    box('Adult_LowArchive_RecessedPlinth', (cx, cy + .03, .09),
        (3.04, .48, .18), 'Walnut', root, collider=True)
    for name, x in [('Left', x0 + .03), ('Middle', -6.17),
                    ('Right', x1 - .03)]:
        box('Adult_LowArchive_Side_' + name, (x, cy, .67),
            (.06, .62, 1.00), 'OakLight', root, collider=True)
    box('Adult_LowArchive_Back', (cx, back - .022, .67),
        (3.08, .044, 1.00), 'Sage', root, collider=True)
    for name, z, thickness in [('Bottom', .19, .06), ('Shelf', .68, .05),
                                ('Top', 1.20, .08)]:
        box('Adult_LowArchive_' + name, (cx, cy, z),
            (3.20, .62, thickness), 'OakLight', root,
            bevel=.009, collider=True)
    tones = ['Navy', 'Terracotta', 'Teal', 'Mustard', 'Sage']
    for i in range(9):
        _binder('Adult_LowArchive_WorkFile_%02d' % i,
                -7.52 + i * .132, 9.13, .708, .105,
                .34 + .016 * (i % 3), tones[i % len(tones)], root)
    _file_box('Adult_LowArchive_ProjectBox_1', -5.76, 9.15, .708,
              .52, .41, .31, root, 'PaperEdge')
    _file_box('Adult_LowArchive_ProjectBox_2', -5.09, 9.15, .708,
              .55, .41, .34, root, 'OakLight')
    for i in range(6):
        _upright_book('Adult_Hobby_OldBook_%02d' % i,
                      -7.48 + i * .115, 9.14, .224, .09,
                      .28 + .018 * (i % 4), tones[i % len(tones)], root)
    book('Adult_Hobby_BookFlat_0', (-6.54, 9.12, .25),
         (.31, .26, .055), 'Graphite', root, rot=.04)
    book('Adult_Hobby_BookFlat_1', (-6.55, 9.12, .307),
         (.30, .24, .053), 'Navy', root, rot=-.025)
    # One low open tray makes the old interest feel packed away, while letting
    # the controller be recognisable if the player deliberately looks down.
    tray_x, tray_y, tray_floor = -5.13, 9.075, .246
    box('Adult_Hobby_StorageTray_Base', (tray_x, tray_y, tray_floor),
        (.63, .39, .035), 'OakLight', root, bevel=.004)
    for label, x in [('Left', tray_x - .305), ('Right', tray_x + .305)]:
        box('Adult_Hobby_StorageTray_' + label, (x, tray_y, .295),
            (.02, .39, .10), 'OakLight', root, bevel=.003)
    for label, y in [('Front', tray_y - .185), ('Back', tray_y + .185)]:
        box('Adult_Hobby_StorageTray_' + label, (tray_x, y, .295),
            (.59, .02, .10), 'OakLight', root, bevel=.003)
    _retired_controller(root)

    # A short stack of files and a restrained old picture on the cabinet top.
    box('Adult_LowArchive_DocumentTray_Base', (-6.63, 9.10, 1.265),
        (.58, .35, .025), 'Metal', root, bevel=.006)
    for i in range(3):
        book('Adult_LowArchive_DocumentStack_%d' % i,
             (-6.63 + .012 * (i % 2), 9.10, 1.287 + .025 * i),
             (.50, .30, .024), 'PaperEdge' if i != 1 else 'Sage', root,
             rot=.015 * (i - 1))
    # The illustration consists of large abstract colour fields, no photograph.
    frame = empty('Adult_LowArchive_OldPicture', (-7.22, 9.12, 1.25), root)
    frame.rotation_euler.x = math.radians(7)
    box('Adult_LowArchive_PictureFrame', (0, 0, .20),
        (.32, .035, .40), 'Walnut', frame, bevel=.008)
    box('Adult_LowArchive_PictureMat', (0, -.022, .20),
        (.276, .008, .356), 'Paper', frame, bevel=.002)
    box('Adult_LowArchive_PictureSky', (0, -.027, .22),
        (.23, .003, .26), 'Sky', frame, bevel=0)
    box('Adult_LowArchive_PictureHills', (0, -.029, .135),
        (.23, .003, .09), 'Sage', frame, bevel=0)
    cyl('Adult_LowArchive_PictureSun', (.062, -.031, .285),
        .026, .002, 'Mustard', frame, vertices=10,
        rot=(math.pi / 2, 0, 0))
    rod('Adult_LowArchive_PictureStand', (0, .012, .22),
        (0, .15, .015), .009, 'Walnut', frame)
    return root


def _wall_clock(parent):
    root = empty('Adult_OfficeClock_Root', (8.265, 5.80, 2.97), parent)
    # Cylinder axis points toward the room (-X), and the face lies in YZ.
    rot = (0, -math.pi / 2, 0)
    cyl('Adult_OfficeClock_Rim', (0, 0, 0), .245, .055,
        'Graphite', root, vertices=16, rot=rot)
    cyl('Adult_OfficeClock_Face', (-.031, 0, 0), .219, .008,
        'Paper', root, vertices=16, rot=rot)
    for i in range(12):
        angle = i * math.tau / 12
        radius = .188
        box('Adult_OfficeClock_Tick_%02d' % i,
            (-.038, radius * math.sin(angle), radius * math.cos(angle)),
            (.004, .010, .026 if i % 3 == 0 else .015),
            'Ink', root, bevel=0, rot=(-angle, 0, 0))
    # The calm office clock reads roughly 16:10; no gameplay timer is implied.
    rod('Adult_OfficeClock_MinuteHand', (-.044, 0, 0),
        (-.044, .147 * math.sin(math.pi / 3),
         .147 * math.cos(math.pi / 3)), .006, 'Ink', root)
    hour_angle = math.radians(125)
    rod('Adult_OfficeClock_HourHand', (-.046, 0, 0),
        (-.046, .105 * math.sin(hour_angle), .105 * math.cos(hour_angle)),
        .008, 'Graphite', root)
    cyl('Adult_OfficeClock_Hub', (-.052, 0, 0), .014, .009,
        'Brass', root, vertices=8, rot=rot)
    return root


def build(parent):
    """Return collection roots; caller owns lighting, scene save and export."""
    return [_archive_bank(parent), _low_bookcase(parent), _wall_clock(parent)]

