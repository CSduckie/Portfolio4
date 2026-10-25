"""Traditional wooden rocking chair for the Elder room.

Call build(C, root) with elder_common and an identity room root. Coordinates
are Blender (x, depth, height). This helper only creates its own subtree;
it never loads, deletes, saves, exports, or changes existing scene objects.
The chair faces -Y and has no footrest or new gameplay.
"""
import math


def build(C, root):
    made = []

    def keep(obj):
        made.append(obj)
        return obj

    chair = keep(C.empty('Elder_RockingChair_Root', (4.35, 7.15, 0), root))
    chair['unity_collider'] = 'none'
    chair['front_blender'] = '-Y'
    chair['purpose'] = 'traditional wooden rocking chair; static furniture'

    def box(name, pos, size, material='Oak', bevel=.008, collider=True,
            rot=(0, 0, 0)):
        return keep(C.box('Elder_RockingChair_' + name, pos, size, material,
                          chair, bevel=bevel, collider=collider, rot=rot))

    def rod(name, a, b, radius=.028, material='Oak', collider=True):
        obj = keep(C.rod('Elder_RockingChair_' + name, a, b, radius,
                         material, chair, vertices=8))
        obj['unity_collider'] = 'mesh' if collider else 'none'
        return obj

    # Two closed, low-poly curved beams. The lower edge is a circular arc
    # tangent to the ground at y=0, with both tips raised by 0.1563 m.
    # Each end cap and quad is wound outward. Width stays in X, arc in YZ.
    radius, half_length, beam_width, beam_height = 2.0, .775, .080, .070

    def runner_floor(y):
        return radius - math.sqrt(radius * radius - y * y)

    for side in (-1, 1):
        vertices, faces = [], []
        segments = 16
        for i in range(segments + 1):
            y = -half_length + 2 * half_length * i / segments
            z = runner_floor(y)
            x = side * .425
            vertices.extend([(x - beam_width / 2, y, z),
                             (x + beam_width / 2, y, z),
                             (x + beam_width / 2, y, z + beam_height),
                             (x - beam_width / 2, y, z + beam_height)])
        faces.append((0, 1, 2, 3))
        for i in range(segments):
            a, b = 4 * i, 4 * (i + 1)
            for j in range(4):
                k = (j + 1) % 4
                faces.append((a + j, b + j, b + k, a + k))
        a = 4 * segments
        faces.append((a + 3, a + 2, a + 1, a))
        runner = keep(C.mesh('Elder_RockingChair_CurvedRunner_%s' % side,
                             vertices, faces, 'Walnut', parent=chair, collider=True))
        runner['rocking_rail'] = True

        # Visible legs connect the curved runners, seat and wooden arms.
        rod('FrontLeg_%s' % side,
            (side * .425, -.28, runner_floor(-.28) + .055),
            (side * .405, -.22, .684), .033)
        rod('RearLeg_%s' % side,
            (side * .425, .28, runner_floor(.28) + .055),
            (side * .390, .20, .430), .033)
        rod('BackPost_%s' % side,
            (side * .390, .20, .410),
            (side * .390, .425, 1.170), .034)
        box('Armrest_%s' % side, (side * .430, -.020, .704),
            (.140, .760, .055), 'OakLight', bevel=.018)
        box('SeatSideApron_%s' % side, (side * .365, -.020, .389),
            (.055, .600, .100), 'Oak', bevel=.007)

    # Cross-stretchers visually tie the frame together above the rockers.
    for index, y in enumerate((-.235, .225)):
        rod('LowerCrossStretcher_%d' % index,
            (-.414, y, .230), (.414, y, .230), .024, 'Walnut')

    box('SeatFrontApron', (0, -.310, .389), (.730, .055, .100), 'Oak')
    box('WoodSeat', (0, -.020, .447), (.820, .680, .066),
        'OakLight', bevel=.020)
    box('ThinSageCushion', (0, -.040, .493), (.740, .600, .038),
        'SageLight', bevel=.012)
    box('CushionFrontSeam', (0, -.341, .492), (.650, .002, .004),
        'Sage', bevel=0, collider=False)

    # High open slatted back, modestly reclined toward +Y. The gaps are kept
    # open; the separate slat colliders do not introduce an invisible panel.
    back_angle = -math.radians(14)
    box('BackLowerRail', (0, .250, .505), (.820, .060, .070),
        'Oak', rot=(back_angle, 0, 0))
    for index in range(7):
        x = (index - 3) * .100
        box('BackSlat_%02d' % index, (x, .326, .811), (.052, .040, .630),
            'OakLight' if index % 2 == 0 else 'Oak', bevel=.006,
            rot=(back_angle, 0, 0))
    box('HighBackCrest', (0, .414, 1.152), (.870, .065, .090),
        'OakLight', bevel=.015, rot=(back_angle, 0, 0))

    # Small wooden joinery plugs on the outside of each arm are decoration.
    for side in (-1, 1):
        for index, y in enumerate((-.220, .245)):
            keep(C.cyl('Elder_RockingChair_JoineryPlug_%s_%d' % (side, index),
                       (side * .501, y, .704), .009, .002, 'Walnut',
                       chair, vertices=8, rot=(0, math.pi / 2, 0), collider=False))

    assert len(made) < 60, 'Rocking-chair object budget exceeded'
    return {'roots': [chair], 'rockingChairRoot': chair, 'objects': made,
            'objectCount': len(made), 'coordinateSpace': 'Blender XYZ=(x,depth,height)',
            'front': '-Y', 'newGameplay': False,
            'nominalBoundsBlender': {'min': [3.848, 6.375, 0],
                                     'max': [4.852, 7.925, 1.204]}}
