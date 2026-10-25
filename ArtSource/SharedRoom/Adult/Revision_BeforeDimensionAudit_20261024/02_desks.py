"""Adult office desk furniture and dressing.

Only builds its own subtree. Metres, Blender X / depth Y / height Z.
Functional mouse, work documents, projection books and chairs are external.
"""
import math
import random
from adult_common import empty, box, cyl, rod, text, book, motion


def _paper_stack(name, pos, parent, count=5, width=.29, depth=.22, yaw=0):
    root = empty(name, pos, parent)
    root.rotation_euler.z = yaw
    rng = random.Random(name)
    for i in range(count):
        box(name + '_Sheet_%02d' % i,
            (rng.uniform(-.008, .008), rng.uniform(-.007, .007), .002 + i*.004),
            (width, depth, .0035), 'Paper' if i % 3 else 'PaperEdge',
            root, bevel=.0007, rot=(0, 0, rng.uniform(-.022, .022)))
    top = count * .004 + .0005
    for j, length in enumerate((.16, .20, .18, .20, .13)):
        box(name + '_Print_%02d' % j, (-.014, .055-j*.022, top),
            (min(length, width*.7), .003, .0008), 'Ink', root, bevel=0)
    return root


def _drawer(name, center, parent, height=.35, color='Sage'):
    # Drawer front faces -Y. Everything below is LOCAL to the motion root.
    root = empty(name, center, parent)
    motion(root, 'translate', 'Y', -.4)
    root['motion_label_zh'] = '办公桌上抽屉' if 'Upper' in name else '办公桌下抽屉'
    root['closed_front_y'] = center[1] - .69
    root['suggested_interaction'] = 'E toggles this drawer only'
    box(name+'_Front', (0, -.69, 0), (.704, .043, height), color,
        root, bevel=.007, collider=True)
    box(name+'_FrontInset', (0, -.714, -.002), (.64, .007, height-.065),
        color, root, bevel=.003)
    bottom_z = -height/2 + .025
    box(name+'_Bottom', (0, -.005, bottom_z), (.652, 1.32, .025),
        'OakLight', root, bevel=.003, collider=True)
    for side in (-1, 1):
        box(name+'_Side_'+str(side), (side*.322, .004, .001),
            (.028, 1.32, height-.04), 'OakLight', root, bevel=.003,
            collider=True)
    box(name+'_Back', (0, .651, .001), (.652, .025, height-.04),
        'OakLight', root, bevel=.003, collider=True)
    for side in (-1, 1):
        rod(name+'_PullFoot_'+str(side), (side*.11, -.718, .075),
            (side*.11, -.748, .075), .009, 'Brass', root)
    rod(name+'_Pull', (-.11, -.748, .075), (.11, -.748, .075),
        .012, 'Brass', root, vertices=8)
    # Labels travel with the front, never with the static shell.
    box(name+'_LabelBacking', (0, -.716, -.062), (.16, .006, .043),
        'Paper', root, bevel=.002)
    text(name+'_Label', '文具' if 'Upper' in name else '归档',
         (0, -.721, -.074), .023, 'Ink', root)
    floor = bottom_z + .015
    if 'Upper' in name:
        box(name+'_Organizer', (-.15, -.30, floor+.025), (.25, .42, .04),
            'Graphite', root, bevel=.004)
        for i, tint in enumerate(('Navy', 'Ink', 'Red')):
            rod(name+'_Pen_%02d' % i, (-.225+i*.065, -.45, floor+.052),
                (-.225+i*.065, -.17, floor+.052), .009, tint, root)
        box(name+'_Notepad', (.16, -.10, floor+.025), (.23, .30, .046),
            'Paper', root, bevel=.003)
        box(name+'_NotepadBand', (.16, -.21, floor+.049), (.23, .025, .002),
            'Mustard', root, bevel=.0005)
        box(name+'_ClipBox', (.12, .35, floor+.04), (.26, .24, .075),
            'Terracotta', root, bevel=.005)
    else:
        for i, tint in enumerate(('Navy', 'PaperEdge', 'Terracotta')):
            box(name+'_ArchiveFolder_%02d' % i, (0, -.24+i*.34, floor+.027+i*.004),
                (.52, .30, .045), tint, root, bevel=.004)
            box(name+'_ArchiveTag_%02d' % i, (.16, -.345+i*.34, floor+.051+i*.004),
                (.13, .045, .002), 'Paper', root, bevel=.0005)
    return root


def _main_desk(parent):
    root = empty('Adult_WorkDesk_Root', parent=parent)
    # Main top and a same-height side return form an actual L plan.
    box('Adult_WorkDesk_Top', (5.975, 2.025, .925), (3.75, 1.65, .07),
        'OakLight', root, bevel=.016, collider=True)
    # Slightly wider return covers the recessed drawer pedestal completely.
    box('Adult_WorkDesk_ReturnTop', (7.40, .475, .925), (.90, 1.45, .07),
        'OakLight', root, bevel=.016, collider=True)
    # Thin front fascia, dark underframe and recessed leg sockets.
    box('Adult_WorkDesk_FrontApron', (5.55, 1.24, .862), (2.83, .045, .058),
        'Walnut', root, bevel=.006)
    box('Adult_WorkDesk_BackRail', (5.59, 2.705, .83), (2.74, .055, .07),
        'Graphite', root, bevel=.005)
    box('Adult_WorkDesk_LeftRail', (4.25, 2.00, .83), (.055, 1.40, .07),
        'Graphite', root, bevel=.005)
    # The floor-standing pedestal supports the return. A separate leg at
    # (7.70,-.09) would pierce its drawer trays, so support the main rear corner.
    for i, (x, y) in enumerate(((4.25, 1.35), (4.25, 2.68), (7.70, 2.68))):
        box('Adult_WorkDesk_Leg_%d' % i, (x, y, .455), (.07, .07, .87),
            'Graphite', root, bevel=.006, collider=True)
        box('Adult_WorkDesk_Foot_%d' % i, (x, y, .023), (.09, .095, .046),
            'Dark', root, bevel=.007)
        box('Adult_WorkDesk_LegCollar_%d' % i, (x, y, .80), (.082, .082, .08),
            'Metal', root, bevel=.004)
    box('Adult_WorkDesk_ModestyPanel', (5.54, 2.68, .61), (2.58, .045, .36),
        'Sage', root, bevel=.008, collider=True)
    box('Adult_WorkDesk_CableTray', (5.60, 2.49, .80), (1.55, .23, .035),
        'Graphite', root, bevel=.004)
    # The return now projects toward -Y, into the room after the parent layout
    # rotates this desk against the east wall. Its drawers open farther inward.
    # Keep roots unrotated and their translation explicit for Unity export.
    pedestal_offset = -1.50
    for s in (-1, 1):
        box('Adult_WorkPedestal_Side_'+str(s), (7.39+s*.382, 2.00+pedestal_offset, .485),
            (.04, 1.50, .79), 'Sage', root, bevel=.006, collider=True)
    box('Adult_WorkPedestal_Back', (7.39, 2.731+pedestal_offset, .485), (.725, .038, .79),
        'Sage', root, bevel=.004, collider=True)
    box('Adult_WorkPedestal_Plinth', (7.39, 2.04+pedestal_offset, .070), (.70, 1.36, .100),
        'Graphite', root, bevel=.006, collider=True)
    for i, z in enumerate((.114, .494, .875)):
        box('Adult_WorkPedestal_CrossRail_%d' % i, (7.39, 1.276+pedestal_offset, z),
            (.725, .06, .024), 'Sage', root, bevel=.003)
    # Separate inner rails: no solid shelf crosses either drawer tray.
    for level, z in enumerate((.22, .59)):
        for s in (-1, 1):
            box('Adult_WorkPedestal_Slide_%d_%s' % (level, s),
                (7.39+s*.346, 2.00+pedestal_offset, z), (.015, 1.30, .024), 'Metal',
                root, bevel=.002)
    lower = _drawer('Adult_WorkDesk_Drawer_Lower', (7.39, 1.91+pedestal_offset, .305), root)
    upper = _drawer('Adult_WorkDesk_Drawer_Upper', (7.39, 1.91+pedestal_offset, .675), root)
    return root, [lower, upper]


def _monitor_and_keyboard(parent):
    # Front of the screen faces -Y; muted document editor, no game imagery.
    root = empty('Adult_Workstation_Root', parent=parent)
    box('Adult_Monitor_Base', (5.70, 2.48, .976), (.43, .29, .032),
        'Graphite', root, bevel=.009)
    box('Adult_Monitor_Stem', (5.70, 2.56, 1.14), (.074, .068, .30),
        'Graphite', root, bevel=.008)
    box('Adult_Monitor_Bezel', (5.70, 2.48, 1.50), (1.09, .064, .64),
        'Graphite', root, bevel=.016)
    box('Adult_Monitor_Screen', (5.70, 2.445, 1.512), (1.025, .006, .555),
        'Screen', root, bevel=.004)
    box('Adult_Monitor_Power', (6.188, 2.443, 1.204), (.014, .004, .006),
        'Lamp', root, bevel=.001)
    # Unlit-looking, restrained paper document and sidebar shapes.
    box('Adult_Screen_TopBar', (5.70, 2.440, 1.758), (1.01, .003, .048),
        'Sage', root, bevel=0)
    box('Adult_Screen_Sidebar', (5.278, 2.440, 1.49), (.16, .003, .474),
        'Graphite', root, bevel=0)
    box('Adult_Screen_Document', (5.72, 2.438, 1.505), (.60, .003, .45),
        'Paper', root, bevel=0)
    text('Adult_Screen_Title', '项目周报', (5.72, 2.435, 1.675),
         .044, 'Ink', root)
    for i, length in enumerate((.40, .43, .34, .42, .39, .27)):
        box('Adult_Screen_TextLine_%02d' % i, (5.70, 2.434, 1.602-i*.039),
            (length, .0015, .006), 'Ink', root, bevel=0)
    for i in range(4):
        box('Adult_Screen_SidebarLine_%d' % i, (5.278, 2.434, 1.665-i*.072),
            (.10, .0015, .009), 'PaperEdge', root, bevel=0)
    box('Adult_Keyboard_Base', (5.70, 1.70, .98), (.68, .255, .037),
        'Graphite', root, bevel=.009)
    for row in range(4):
        for col in range(13):
            box('Adult_Keyboard_Key_%d_%02d' % (row, col),
                (5.408+col*.047, 1.78-row*.047, 1.004), (.038, .035, .013),
                'Metal' if (col+row)%7 == 0 else 'PaperEdge', root, bevel=.002)
    box('Adult_Keyboard_Spacebar', (5.70, 1.592, 1.004), (.24, .029, .013),
        'PaperEdge', root, bevel=.002)
    # The functional mouse is external; this route stays behind its footprint.
    rod('Adult_Keyboard_Cord_A', (5.82, 1.83, .973), (5.96, 2.13, .973),
        .006, 'Dark', root)
    rod('Adult_Keyboard_Cord_B', (5.96, 2.13, .973), (5.96, 2.67, .973),
        .006, 'Dark', root)
    cyl('Adult_Desk_CableGrommet', (5.96, 2.70, .965), .045, .008,
        'Graphite', root, vertices=12)
    return root


def _work_dressing(parent):
    root = empty('Adult_WorkDesk_Dressing', parent=parent)
    # Reserved object rectangles: mouse [4.725,5.075]x[1.66,2.14],
    # documents [6.675,7.325]x[1.66,2.14]. Keep them entirely uncovered.
    for i, z in enumerate((1.00, 1.105)):
        box('Adult_InTray_Base_%d' % i, (6.66, 2.48, z), (.49, .39, .018),
            'Metal', root, bevel=.004)
        for side in (-1, 1):
            box('Adult_InTray_Side_%d_%s' % (i, side),
                (6.66+side*.237, 2.48, z+.032), (.015, .39, .075),
                'Graphite', root, bevel=.002)
        box('Adult_InTray_Back_%d' % i, (6.66, 2.667, z+.032),
            (.49, .015, .075), 'Graphite', root, bevel=.002)
        _paper_stack('Adult_InTray_Papers_%d' % i, (6.66, 2.48, z+.014),
                     root, count=7 if i == 0 else 4, width=.39, depth=.30)
    for x in (6.43, 6.89):
        for y in (2.31, 2.65):
            rod('Adult_InTray_Post_%s_%s' % (x, y), (x, y, .972),
                (x, y, 1.16), .009, 'Graphite', root)
    box('Adult_InTray_Tag', (6.66, 2.278, 1.106), (.18, .008, .041),
        'Paper', root, bevel=.002)
    text('Adult_InTray_TagText', '待处理', (6.66, 2.272, 1.095), .024,
         'Ink', root)
    for i, tint in enumerate(('Terracotta', 'Sage', 'Navy')):
        book('Adult_OfficeBinder_%02d' % i, (7.46, 2.48, .99+i*.057),
             (.43, .32, .053), tint, root, rot=(-.035, .02, -.015)[i])
    text('Adult_OfficeBinder_TopLabel', '年度计划', (7.46, 2.47, 1.134),
         .048, 'Paper', root, rot=(0, 0, -.015))
    # Ceramic pen pot with a hollow lip (no opaque lid over the pens).
    cyl('Adult_PenPot_Base', (4.36, 2.49, .973), .074, .018,
        'Terracotta', root, vertices=10)
    for i in range(10):
        angle = i*math.tau/10
        box('Adult_PenPot_Wall_%02d' % i,
            (4.36+.067*math.cos(angle), 2.49+.067*math.sin(angle), 1.043),
            (.013, .044, .13), 'Terracotta', root, bevel=.001,
            rot=(0, 0, angle))
    for i, tint in enumerate(('Ink', 'Navy', 'Mustard', 'Red')):
        px, py = 4.33+(i%2)*.039, 2.465+(i//2)*.04
        rod('Adult_Pen_%d' % i, (px, py, .99), (px+(i-1.5)*.009, py-.016, 1.19+i*.008),
            .007, tint, root, vertices=6)
    box('Adult_StickyNotes', (4.40, 1.48, .977), (.20, .18, .032),
        'Mustard', root, bevel=.003, rot=(0, 0, .045))
    text('Adult_StickyNoteText', '周五 交稿', (4.40, 1.48, .995),
         .024, 'Ink', root, rot=(0, 0, .045))
    # Side return is a separate, busier archive work surface.
    _paper_stack('Adult_Return_Documents_A', (7.47, .25, .963), root,
                 count=13, width=.45, depth=.33, yaw=.045)
    _paper_stack('Adult_Return_Documents_B', (7.45, .80, .963), root,
                 count=8, width=.44, depth=.32, yaw=-.06)
    box('Adult_Return_ArchiveBox', (7.48, .81, 1.088), (.50, .37, .18),
        'PaperEdge', root, bevel=.007)
    box('Adult_Return_ArchiveLid', (7.48, .81, 1.190), (.515, .385, .024),
        'Paper', root, bevel=.004)
    box('Adult_Return_ArchiveLabel', (7.48, .618, 1.075), (.31, .005, .075),
        'Paper', root, bevel=.001)
    text('Adult_Return_ArchiveText', '季度资料', (7.48, .613, 1.056),
         .038, 'Ink', root)
    return root


def _reading_desk(parent):
    root = empty('Adult_ReadingDesk_Root', parent=parent)
    box('Adult_ReadingDesk_Top', (-5.15, 1.975, .925), (3.50, 1.55, .07),
        'OakLight', root, bevel=.016, collider=True)
    for side in (-1, 1):
        x = -5.15 + side*1.54
        for rear in (-1, 1):
            y = 1.975 + rear*.59
            box('Adult_ReadingDesk_Leg_%s_%s' % (side, rear),
                (x, y, .46), (.085, .085, .88), 'Walnut', root,
                bevel=.008, collider=True)
            box('Adult_ReadingDesk_Foot_%s_%s' % (side, rear),
                (x, y, .04), (.093, .093, .065), 'Graphite', root, bevel=.005)
        box('Adult_ReadingDesk_SideRail_'+str(side), (x, 1.975, .84),
            (.06, 1.26, .105), 'Walnut', root, bevel=.005)
    for side in (-1, 1):
        box('Adult_ReadingDesk_Apron_'+str(side), (-5.15, 1.975+side*.63, .84),
            (3.15, .055, .105), 'Walnut', root, bevel=.005)
    # Small open lower shelf at the far left, leaving the chair knee bay clear.
    box('Adult_ReadingDesk_LowShelf', (-6.39, 2.08, .29), (.62, 1.10, .035),
        'Walnut', root, bevel=.006, collider=True)
    for i, tint in enumerate(('Graphite', 'Navy')):
        book('Adult_Reading_StoredMagazine_%d' % i, (-6.39, 2.08, .33+i*.046),
             (.48, .35, .041), tint, root, rot=.012*i)
    # A spare, dormant interest corner: no extra projection-book child meshes.
    book('Adult_Reading_Reference', (-6.14, 1.73, .998), (.43, .32, .075),
         'Navy', root, rot=-.035)
    text('Adult_Reading_ReferenceTitle', '设计参考', (-6.14, 1.73, 1.038),
         .048, 'Paper', root, rot=(0, 0, -.035))
    book('Adult_Reading_Magazine', (-5.81, 2.45, .976), (.46, .31, .027),
         'Terracotta', root, rot=.04)
    text('Adult_Reading_MagazineTitle', '旅行笔记', (-5.81, 2.45, .992),
         .048, 'Paper', root, rot=(0, 0, .04))
    box('Adult_Reading_Bookmark', (-5.80, 2.305, .995), (.026, .07, .002),
        'Mustard', root, bevel=.0005, rot=(0, 0, .04))
    # Articulated desk lamp, its base sits outside all reserved book rectangles.
    cyl('Adult_ReadingLamp_Base', (-6.56, 2.39, .982), .17, .04,
        'Graphite', root, vertices=12)
    rod('Adult_ReadingLamp_LowerArm', (-6.56, 2.39, 1.01),
        (-6.60, 2.49, 1.47), .022, 'Brass', root)
    rod('Adult_ReadingLamp_UpperArm', (-6.60, 2.49, 1.47),
        (-6.29, 2.36, 1.62), .021, 'Graphite', root)
    cyl('Adult_ReadingLamp_Joint', (-6.60, 2.49, 1.47), .045, .06,
        'Graphite', root, vertices=10, rot=(math.pi/2, 0, 0))
    cyl('Adult_ReadingLamp_Shade', (-6.27, 2.34, 1.57), .14, .16,
        'Sage', root, vertices=12, radius_top=.07,
        rot=(0, -.23, 0))
    cyl('Adult_ReadingLamp_Diffuser', (-6.252, 2.34, 1.494), .122, .009,
        'Lamp', root, vertices=12, rot=(0, -.23, 0))
    return root


def build(parent):
    root = empty('Adult_Desks_Root', parent=parent)
    main, moving = _main_desk(root)
    _monitor_and_keyboard(main)
    _work_dressing(main)
    reading = _reading_desk(root)
    root['reserved_functional_footprints'] = (
        'Mouse (4.9,1.9) .35x.48; Documents (7,1.9) .65x.48; '
        'BookClimb (-5.4,1.8) .525x.385; Islands visible (-4.122,1.8), '
        'Islands collider (-3.9,1.8), both .525x.385')
    return {'root': root, 'main_desk': main, 'reading_desk': reading,
            'motion_roots': moving,
            'desk_top_height': .96,
            'footprint': {'main': [4.1, 7.85, -.25, 2.85],
                          'reading': [-6.9, -3.4, 1.2, 2.75]}}
