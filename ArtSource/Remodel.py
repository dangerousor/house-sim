from mathutils import Matrix


RETURN_LENGTH = .32
RETURN_DEPTH = .10
OLD_AXIS = 1.065
NEW_AXIS = 1.20


def drawing(camera):
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = 8
    bpy.context.scene.view_settings.exposure = -1.19
    fonts = Path('C:/Windows/Fonts')
    regular, heavy, figures = [bpy.data.fonts.load(str(fonts / name), check_existing=True)
                               for name in ('msyh.ttc', 'msyhbd.ttc', 'segoeuib.ttf')]

    def swatch(name, color):
        paint = bpy.data.materials.new(name)
        paint.cycles.emission_sampling = 'NONE'
        nodes = paint.node_tree.nodes
        emission = nodes.new('ShaderNodeEmission')
        emission.inputs[0].default_value = (*color, 1)
        paint.node_tree.links.new(emission.outputs[0], nodes.get('Material Output').inputs[0])
        return paint

    white = swatch('Stock', (5.2, 5.1, 4.8))
    paper = swatch('Tracing paper', (3.28, 3.6, 3.62))
    grid = swatch('Squared ruling', (2.47, 2.84, 2.87))
    rule = swatch('Hairline', (1.3, 1.62, 1.64))
    grey = swatch('Notes', (.14, .25, .30))
    dark = swatch('Section', (.031, .086, .128))
    green = swatch('Proposed', (.005, .57, .45))
    mint = swatch('Selection', (1.36, 4.21, 3.53))
    red = swatch('Demolition', (2.1, .205, .06))
    peach = swatch('Old footprint', (4.6, 2.05, 1.42))
    layer = 4

    def vertex(east, south):
        return (east * .005, -south * .005, layer)

    def polygon(points, paint):
        nonlocal layer
        layer += .0002
        body('Draft', (0, 0, 0), [vertex(*point) for point in points], [tuple(reversed(range(len(points))))], paint)

    def rect(left, top, width, height, paint):
        polygon([(left, top), (left + width, top), (left + width, top + height), (left, top + height)], paint)

    def stroke(start, stop, paint, weight=2):
        east, south = start
        right, bottom = stop
        factor = weight / (2 * math.dist(start, stop))
        across, down = (south - bottom) * factor, (right - east) * factor
        polygon([(east-across, south-down), (right-across, bottom-down),
                 (right+across, bottom+down), (east+across, south+down)], paint)

    def disc(east, south, radius, paint):
        polygon([(east + radius * math.cos(index * math.pi / 20), south + radius * math.sin(index * math.pi / 20))
                 for index in range(40)], paint)

    def label(text, east, south, size, paint=dark, font=heavy, align='CENTER', vertical=False):
        nonlocal layer
        layer += .0002
        data = bpy.data.curves.new('Annotation', 'FONT')
        data.body = text
        data.font = font
        data.align_x = align
        data.align_y = 'CENTER'
        data.size = size * .005 * (1.22 if font == figures else 1.10)
        data.materials.append(paint)
        link('Annotation', data, vertex(east, south)).rotation_euler.z = math.pi / 2 if vertical else 0

    def dimension(left, right, baseline, witness, value, vertical=False):
        def point(along, offset):
            return (offset, along) if vertical else (along, offset)
        side = 1 if baseline > witness else -1
        stroke(point(left-10, baseline), point(right+10, baseline), grey, 2.2)
        for edge in (left, right):
            stroke(point(edge, witness), point(edge, baseline + 12*side), grey, 2)
            stroke(point(edge-7, baseline+7), point(edge+7, baseline-7), dark, 3.6)
        label(str(value), *point((left+right)/2, baseline + (25 if vertical else -24)), 31, dark, figures, vertical=vertical)

    def hatch(left, top, width, height, spacing, paint, weight):
        for offset in range(spacing, round(width + height), spacing):
            begin, end = max(0, offset-height), min(width, offset)
            stroke((left+begin, top+offset-begin), (left+end, top+offset-end), paint, weight)

    def footprints(left, origin, scale):
        width = scale * RETURN_LENGTH
        depth = scale * RETURN_DEPTH
        before, after = [origin - scale * axis for axis in (OLD_AXIS, NEW_AXIS)]
        rect(left, before-depth/2, width, depth, red)
        rect(left+3, before-depth/2+3, width-6, depth-6, peach)
        hatch(left+3, before-depth/2+3, width-6, depth-6, 14, red, 4)
        rect(left, after-depth/2, width, depth, green)
        rect(left+3, after-1, width-6, 2, mint)
        for offset in range(1, 4):
            rect(left+width*offset/4-1, after-depth/2+3 if offset % 2 else after, 2, depth/2-3, mint)
        return before, after

    rect(-10, -10, 1620, 920, white)
    rect(0, 109, 1030, 792, paper)
    for offset in range(14, 1030, 54):
        rect(offset, 109, 1.2, 792, grid)
    for offset in range(110, 900, 54):
        rect(0, offset, 1030, 1.2, grid)
    rect(1029, 109, 2, 792, rule)
    rect(0, 106, 1600, 3, dark)
    rect(57, 30, 48, 48, dark)
    rect(64, 37, 34, 34, white)
    rect(64, 52, 16, 6, dark)
    rect(73, 68, 11, 10, white)
    rect(87, 37, 11, 11, green)
    label('户型拆改图', 126, 51, 54, dark, heavy, 'LEFT')
    rect(393, 34, 2, 39, rule)
    label('卫生间', 424, 53, 34, grey, heavy, 'LEFT')
    label('尺寸单位', 1181, 54, 27, grey)
    label('mm', 1280, 54, 33, dark, figures)
    rect(1342, 36, 2, 35, rule)
    label('图号', 1400, 54, 27, grey)
    label('A-07', 1501, 52, 40, dark, figures)

    label('北', 87, 166, 30)
    disc(87, 218, 30, grey)
    disc(87, 218, 28, paper)
    polygon([(87, 181), (104, 240), (87, 229), (70, 240)], dark)
    polygon([(87, 195), (99, 233), (87, 225)], paper)
    west, south, scale = 230, 758, 270
    rect(203, 191, 702, 594, dark)
    rect(west, 218, 648, 540, white)
    for offset in range(1, 12):
        rect(west + offset*54, 218, 1.4, 540, paper)
    for offset in range(1, 10):
        rect(west, south - offset*54, 648, 1.4, paper)
    dimension(west, 878, 163, 184, 2400)
    dimension(218, south, 946, 914, 2000, True)
    for start, stop, length in ((230, 284, 200), (284, 500, 800), (500, 878, 1400)):
        dimension(start, stop, 848, 793, length)
    rect(284, 757, 216, 29, paper)
    rect(284, 542, 9, 216, dark)
    def swing(step):
        angle = step * math.pi / 46
        return 284 + 216 * math.sin(angle), 758 - 216 * math.cos(angle)

    for index in range(23):
        stroke(swing(index), swing(index+.63), grey, 2.8)
    rect(781, 218, 97, 103, dark)
    hatch(784, 221, 91, 97, 13, grey, 3)
    disc(829, 269, 26, dark)
    disc(829, 265, 10, white)
    disc(829, 265, 6, dark)
    rect(816, 265, 26, 18, white)
    disc(829, 273, 3, dark)
    rect(827, 273, 4, 6, dark)
    rect(723, 268, 78, 2, dark)
    label('固定管井', 708, 268, 29, dark, heavy, 'RIGHT')
    for column, row, radius in ((.5, 1.72, 12), (1.62, 1.68, 15), (2.21, .71, 8)):
        center, level = west + column*scale, south - row*scale
        disc(center, level, radius, grey)
        disc(center, level, radius-3, white)
        rect(center-1, level-radius-6, 2, radius*2+12, grey)
        rect(center-radius-6, level-1, radius*2+12, 2, grey)
    for column in (.44, .59, 1.86):
        rect(west+column*scale-5, 218, 10, 26, grey)
        rect(west+column*scale-9, 240, 18, 5, grey)
    for row in (.6, .8):
        rect(836, south-row*scale-5, 42, 10, grey)
        rect(835, south-row*scale-9, 5, 18, grey)
    label('卫生间', 559, 479, 42)
    label('净高 2600', 559, 528, 28, grey)
    before, after = footprints(west, south, scale)
    for level, offset, text, paint in ((before, 530, '01  拆除', red), (after, 372, '02  新砌', green)):
        stroke((144, offset), (174, offset), paint, 3)
        stroke((174, offset), (216, level), paint, 3)
        stroke((216, level), (247, level), paint, 3)
        disc(248, level, 6, white)
        disc(248, level, 4, paint)
        rect(31, offset-23, 119, 46, paint)
        label(text, 91, offset-1, 30, white, regular)

    label('西北隔墙', 1092, 170, 43, dark, heavy, 'LEFT')
    rect(1406, 147, 132, 47, mint)
    disc(1427, 170, 6, green)
    label('已选中', 1484, 169, 28, green)
    rect(1092, 223, 446, 293, paper)
    rect(1119, 292, 43, 204, dark)
    hatch(1121, 294, 39, 200, 11, grey, 2)
    before, after = footprints(1162, 1260, 775)
    dimension(1162, 1410, 275, 287, 320)
    dimension(after, before, 1462, 1419, round((NEW_AXIS-OLD_AXIS)*1000), True)
    for column, note, value in ((1092, '墙厚', '100'), (1340, '墙高', '2000')):
        label(note, column, 562, 29, grey, heavy, 'LEFT')
        label(value, column+82, 561, 36, dark, figures, 'LEFT')
    rect(1092, 605, 446, 2, rule)
    for level, number, action, axis, paint in ((657, '01', '拆除原墙', OLD_AXIS, red), (729, '02', '砌筑新墙', NEW_AXIS, green)):
        disc(1116, level, 23, paint)
        label(number, 1116, level, 27, white, figures)
        label(action, 1161, level-1, 32, dark, heavy, 'LEFT')
        label('距南墙', 1424, level, 26, grey, heavy, 'RIGHT')
        label(str(round(axis*1000)), 1538, level, 32, dark, figures, 'RIGHT')
    rect(1092, 786, 446, 2, rule)
    label('按墙体中心线定位', 1092, 833, 26, grey, heavy, 'LEFT')
    label('北移 135', 1538, 832, 34, green, heavy, 'RIGHT')
    return (4, -2.25, 8), (4, -2.25, 4), 50


def lettering(text, center, rotation, size, material):
    data = bpy.data.curves.new('Imprint', 'FONT')
    data.body = text
    data.align_x = data.align_y = 'CENTER'
    data.size = size
    data.materials.append(material)
    link('Imprint', data, center).rotation_euler = rotation


def work_glove(grip, axis, wrist, arm):
    radial = (wrist - axis * wrist.dot(axis)).normalized()
    back = radial * .6 + axis.cross(radial) * .8
    forward = axis.cross(back)

    def point(across, reach, level):
        return grip + (back * across + forward * reach + axis * level) * .001

    def fabric(name, sections, material, aspect=1, dip=None):
        path = [center for center, radius in sections]
        rings = []
        sides = 16
        for index, (center, radius) in enumerate(sections):
            tangent = (path[min(index+1, len(path)-1)] - path[max(index-1, 0)]).normalized()
            across = axis.cross(tangent).normalized()
            normal = tangent.cross(across)
            for step in range(sides):
                angle = math.tau * step / sides
                rings.append(center + radius * .001 * (across * math.cos(angle) + normal * aspect * math.sin(angle)))
        faces = [(base+step, base+(step+1)%sides, base+(step+1)%sides+sides, base+step+sides)
                 for base in range(0, len(rings)-sides, sides) for step in range(sides)]
        faces.extend([tuple(reversed(range(sides))), tuple(range(len(rings)-sides, len(rings)))])
        piece = body(name, (0, 0, 0), rings, faces, material)
        if dip:
            piece.data.materials.append(rubber)
        for face in piece.data.polygons:
            face.use_smooth = True
            if dip and face.index >= dip * sides:
                face.material_index = 1
        piece.modifiers.new('Soft seams', 'SUBSURF').levels = 2
        return piece

    joint = point(59, -74, -46)
    for name, material, sections in (
        ('Canvas sleeve', linen, [(38, 49), (52, 65), (66, 58), (109, 60), (125, 68), (140, 61), (460, 81)]),
        ('Stretch cuff', rubber, [(-20, 35), (0, 39), (23, 42), (46, 51), (58, 49)]),
        ('High visibility binding', orange, [(5, 41), (10, 43), (15, 42)]),
        ('Cuff piping', kraft, [(19, 43), (21, 44), (23, 43)])):
        fabric(name, [(joint + arm * (position * .001), radius) for position, radius in sections], material)

    def knit(name, sections, aspect=1, dip=None):
        return fabric(name, [(point(*section[:3]), section[3]) for section in sections], linen, aspect, dip)

    glove = knit('Knitted glove', [(66,-81,-50,26), (57,-63,-33,33), (46,-41,-14,34), (36,-19,-3,30),
                                  (34,5,0,25), (26,22,1,18)], 1.48)
    for height, radius, reach in ((34,12,19), (11,12.5,22), (-11,11.5,19), (-31,10,13)):
        knit('Wrapped finger', [(35,-5,height,radius), (34,17,height+1,radius), (15,32,height+1,radius),
                                (-12,32,height,radius), (-30,14,height-1,radius), (-30,-6,height-2,radius),
                                (-22,-reach,height-3,radius*.92), (-13,-reach-2,height-3,5)], 1.04, 3)
    knit('Thumb', [(43,-42,-8,21), (24,-39,9,20), (1,-35,27,16), (-18,-34,40,14),
                   (-31,-21,46,13), (-31,-4,44,12), (-28,2,42,6)], 1, 3)
    line('Thumb seam', [point(48,-61,-8), point(24,-57,12), point(4,-49,27), point(-14,-47,38)], .0011, kraft)
    fitted = glove.evaluated_get(bpy.context.evaluated_depsgraph_get())

    def stitch(reach, level, lift):
        hit, position, normal, face = fitted.ray_cast(point(110, reach, level+reach*.29), -back)
        if not hit:
            raise ValueError('Glove seam outside palm')
        return position + normal * lift

    for level in (-22, 22):
        line('Reinforced stitching', [stitch(reach, level, .0002) for reach in range(-49, 12, 6)], .00085, teal)
    for offset in (-8, 0, 8):
        points = [stitch(-28+step, offset+side+step*.4, .00055) for step in range(-8, 9, 2) for side in (-2.3, 2.3)]
        body('Grip mark', (0, 0, 0), points, [(step, step+2, step+3, step+1) for step in range(0, 16, 2)], rubber)


def aggregate(name, tone, roughness=.82, contrast=.32):
    finish = surface(name, tone, roughness, grain=65, depth=.0016, stretch=(1, 1, 1.4))
    nodes = finish.node_tree.nodes
    connect = finish.node_tree.links.new
    shader = nodes.get('Principled BSDF')
    specks = nodes.new('ShaderNodeTexNoise')
    specks.inputs['Scale'].default_value = 310
    specks.inputs['Detail'].default_value = 2.2
    connect(nodes.new('ShaderNodeTexCoord').outputs['Object'], specks.inputs['Vector'])
    grains = nodes.new('ShaderNodeValToRGB')
    for stop, position, factor in zip(grains.color_ramp.elements, (.35, .65), (.24, 1.76)):
        stop.position = position
        stop.color = (factor, factor, factor, 1)
    connect(specks.outputs[0], grains.inputs[0])
    blend = nodes.new('ShaderNodeMixRGB')
    blend.blend_type = 'MULTIPLY'
    blend.inputs[0].default_value = contrast
    connect(shader.inputs['Base Color'].links[0].from_socket, blend.inputs[1])
    connect(grains.outputs[0], blend.inputs[2])
    connect(blend.outputs[0], shader.inputs['Base Color'])
    relief = nodes.new('ShaderNodeBump')
    relief.inputs['Distance'].default_value = .00052
    connect(shader.inputs['Normal'].links[0].from_socket, relief.inputs['Normal'])
    connect(specks.outputs[0], relief.inputs['Height'])
    connect(relief.outputs[0], shader.inputs['Normal'])
    return finish


def masonry(axis, courses, bricks, mortar, inset=0):
    width = RETURN_LENGTH - inset
    depth = RETURN_DEPTH - 2 * inset
    for course in range(courses):
        base = course * .08
        joint = .104 if course % 2 else .216
        box('Bed joint', (width/2-.001, axis, base+.005), (width-.003, depth-.004, .012), mortar, .001)
        box('Head joint', (joint, axis, base+.045), (.012, depth-.004, .071), mortar, .001)
        for left, right in ((0, joint-.005), (joint+.005, width)):
            box('Clay brick', ((left+right)/2, axis, base+.045), (right-left, depth, .07),
                random.choice(bricks), random.uniform(.0013, .0028))


def scar(bottom):
    stain = surface('Old pointing', (.18, .147, .114), grain=39, depth=.005)
    levels = round((2-bottom)*100)
    points = []
    for row in range(levels+1):
        for offset in (-.05, -.03, 0, .03, .05):
            points.append((random.uniform(.0001,.004), OLD_AXIS+offset+random.uniform(-.008,.008),
                           bottom + row*.01 + random.uniform(-.003,.003)))
    faces = [(start, start+1, start+6, start+5) for start in range(levels*5) if start % 5 != 4]
    strip = body('Stripped mortar', (0, 0, 0), points, faces, stain)
    for face in strip.data.polygons:
        face.use_smooth = True
    for index in range(levels*2):
        level = random.uniform(bottom, 1.984)
        offset = random.uniform(-.05, .05)
        radius = random.uniform(.002, .012)
        chip((.001-radius*.32, OLD_AXIS+offset, level), radius, random.choice([stain, slab, grout]))


def chip(center, radius, material):
    sides = random.randrange(4, 8)
    points = []
    for level in (-.38, .38):
        for step in range(sides):
            angle = step * math.tau / sides
            reach = radius * random.uniform(.53, 1.2)
            points.append((math.cos(angle)*reach, math.sin(angle)*reach, radius*(level+random.uniform(-.15, .15))))
    faces = [(step, (step+1)%sides, (step+1)%sides+sides, step+sides) for step in range(sides)]
    faces.extend([tuple(reversed(range(sides))), tuple(range(sides, sides*2))])
    obj = body('Fragment', center, points, faces, material)
    obj.rotation_euler = [random.uniform(0, math.tau) for index in range(3)]


def breach(bricks):
    mortar = surface('Dry mortar', (.275, .253, .212), grain=92, depth=.002)
    masonry(OLD_AXIS, 15, bricks, mortar, .009)
    front = OLD_AXIS - RETURN_DEPTH/2

    def split(name, profile, start, end, material, bevel):
        count = len(profile)
        vertices = []
        for reach in (start, end):
            for index, (column, level) in enumerate(profile):
                change = .014 if reach == end and index > 2 else 0
                vertices.append((column, reach, level + random.uniform(-change, change)))
        faces = [tuple(range(count)), tuple(reversed(range(count, count*2)))]
        for index in range(count):
            following = (index+1) % count
            faces.append((index, index+count, following+count))
            faces.append((index, following+count, following))
        body(name, (0, 0, 0), vertices, faces, material, bevel)

    box('Broken head joint', (.1, OLD_AXIS, 1.245), (.011, .079, .071), mortar, .001)
    for base, width in ((1.2, .31), (1.28, .192), (1.36, .082)):
        box('Fractured bed', (width/2, OLD_AXIS, base+.005), (width, .079, .012), mortar, .001)
    for index, profile in enumerate((
        [(0,1.21), (.095,1.21), (.095,1.28), (0,1.28)],
        [(.105,1.21), (.311,1.21), (.311,1.225), (.295,1.239), (.282,1.234), (.271,1.25),
         (.261,1.247), (.249,1.267), (.232,1.27), (.218,1.28), (.105,1.28)],
        [(0,1.29), (.199,1.29), (.192,1.304), (.165,1.308), (.159,1.324),
         (.124,1.333), (.11,1.353), (.089,1.36), (0,1.36)],
        [(0,1.37), (.079,1.37), (.068,1.399), (.044,1.39), (.018,1.408), (0,1.407)])):
        split('Torn clay core', profile, front+.009, front+.091, bricks[index % len(bricks)], .001)
    edge = [(0,0), (.32,0), (.32,1.062), (.305,1.087), (.277,1.076), (.259,1.096), (.261,1.113),
            (.23,1.129), (.227,1.155), (.191,1.164), (.183,1.184), (.16,1.177), (.155,1.21),
            (.132,1.232), (.115,1.221), (.105,1.241), (.061,1.239), (.049,1.265), (.02,1.277), (0,1.307)]
    split('Broken render', edge, front, front+.0095, concrete, .0008)
    split('Back render', edge, front+.09, front+.1, concrete, .0008)
    box('Corner render', (.315, OLD_AXIS, .531), (.01, .098, 1.062), concrete, .001)
    oxide = surface('Demolition paint', (.68, .036, .009), grain=66, depth=.0004)
    for tilt in (-.8, .72):
        box('Strike out', (.136, front-.0005+tilt*.00022, 1.044), (.015, .001, .176), oxide, .0003, (0, tilt, 0))
        for index in range(90):
            distance = random.uniform(-.093, .093)
            center = (.136+distance*math.sin(tilt)+random.gauss(0, .009), front-.0006, 1.044+distance*math.cos(tilt))
            box('Spray', center, (.0014, .0005, .0024), oxide)
    for path in (((.228,1.139), (.19,1.123), (.161,1.081), (.159,1.06), (.126,1.02), (.12,.99)),
                 ((.161,1.081), (.138,1.073), (.122,1.08), (.099,1.055)),
                 ((.154,1.191), (.102,1.15), (.072,1.145), (.014,1.105)),
                 ((.28,1.081), (.257,1.022), (.248,1.01), (.249,.98), (.216,.932))):
        for index, (start, end) in enumerate(zip(path, path[1:])):
            rod('Hairline fracture', (start[0], front-.0005, start[1]), (end[0], front-.0005, end[1]),
                .001 * (1-index/len(path)), ink, 0, 6)
    for column, level in edge[3:]:
        for index in range(4):
            chip((column+random.uniform(-.01,.01), front+.005, level+random.uniform(-.008,.008)),
                 random.uniform(.002, .009), random.choice([grout, concrete, slab]))
    scar(1.36)


def club_hammer(strike):
    head = Vector((.63, -.11, .77)).normalized()
    away = head.cross(Vector((.685, -.38, -.61))).normalized()
    shaft = away.cross(head)
    center = strike + head * .073
    rotation = Matrix((head, away, -shaft)).transposed().to_euler()
    forged = surface('Forged steel', (.082, .094, .103), .39, .78, 122, .00031)
    face = surface('Strike face', (.43, .428, .395), .35, .83, 92, .00024)
    box('Hammer eye', center, (.105, .055, .058), forged, .007, rotation)
    for side in (-1, 1):
        box('Cheek', center + head * (.052*side), (.031, .05, .052), forged, .005, rotation)
        box('Polished face', center + head * (.067*side), (.012, .052, .054), face, .003, rotation)
    box('Wedge', center - shaft*.029, (.029, .015, .004), steel, .002, rotation)
    stamp = Matrix((head, -shaft, -away)).transposed().to_euler()
    mark = center - away*.0277
    lettering('1500 g', mark, stamp, .013, shell)
    for distance, length, width, thickness, finish in (
        (.045, .041, .046, .029, rubber), (.13, .142, .034, .024, orange), (.071, .01, .037, .027, ink),
        (.166, .016, .043, .032, rubber), (.243, .144, .039, .03, rubber), (.313, .021, .046, .036, orange),
        (.325, .009, .044, .034, ink)):
        box('Shock absorbing handle', center+shaft*distance, (width, thickness, length), finish, .004, rotation)
    for index in range(5):
        box('Impact collar', center+shaft*(.031+index*.007), (.048, .032, .003), ink, .0014, rotation)
    for distance in (.178, .185, .286, .294, .302):
        box('Grip rib', center+shaft*distance, (.041, .032, .003), ink, .001, rotation)
    box('Handle inlay', center + shaft*.112 - away*.012, (.009, .001, .052), rubber, .0005, rotation)
    work_glove(center + shaft*.236, -shaft, Vector((.60, -.84, -.2)), Vector((.86, -.49, -.19)).normalized())
    return mark


def dust_cloud():
    dust = bpy.data.materials.new('Airborne plaster')
    nodes = dust.node_tree.nodes
    connect = dust.node_tree.links.new
    nodes.remove(nodes.get('Principled BSDF'))
    coords = nodes.new('ShaderNodeTexCoord').outputs['Generated']
    distance = nodes.new('ShaderNodeVectorMath')
    distance.operation = 'DISTANCE'
    distance.inputs[1].default_value = (.5, .5, .5)
    connect(coords, distance.inputs[0])
    noise = nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = 3.7
    noise.inputs['Detail'].default_value = 5
    noise.inputs['Roughness'].default_value = .62
    noise.inputs['Distortion'].default_value = .55
    connect(coords, noise.inputs[0])
    wisps = nodes.new('ShaderNodeMath')
    wisps.operation = 'MULTIPLY_ADD'
    wisps.use_clamp = True
    connect(noise.outputs[0], wisps.inputs[0])
    wisps.inputs[1].default_value = 1.65
    wisps.inputs[2].default_value = -.4
    falloff = nodes.new('ShaderNodeMath')
    falloff.operation = 'SUBTRACT'
    falloff.use_clamp = True
    connect(wisps.outputs[0], falloff.inputs[0])
    connect(distance.outputs['Value'], falloff.inputs[1])
    density = nodes.new('ShaderNodeMath')
    density.operation = 'MULTIPLY'
    density.inputs[1].default_value = 13
    connect(falloff.outputs[0], density.inputs[0])
    volume = nodes.new('ShaderNodeVolumePrincipled')
    volume.inputs['Color'].default_value = (.86, .73, .58, 1)
    volume.inputs['Anisotropy'].default_value = .35
    connect(density.outputs[0], volume.inputs['Density'])
    connect(volume.outputs[0], nodes.get('Material Output').inputs['Volume'])
    oval('Plaster plume', (.346, 1.121, 1.286), (.226, .142, .171), dust)


def demolish():
    bricks = [aggregate('Fractured brick', tone) for tone in
              ((.48, .126, .057), (.38, .08, .035), (.54, .164, .073))]
    breach(bricks)
    strike = Vector((.267, 1.032, 1.248))
    viewpoint = (.63, .376, 1.62)
    sight = (club_hammer(strike) - Vector(viewpoint)).normalized()
    dust_cloud()
    for index in range(265):
        direction = Vector((random.uniform(-.45, 1), random.uniform(-1, .76), random.uniform(-.76, 1.1))).normalized()
        position = strike + direction * random.uniform(.03, .27)
        if (position - Vector(viewpoint)).cross(sight).length < .032:
            position.x += .073
        radius = random.uniform(.005, .017) if index < 27 else random.uniform(.0005, .0038)
        chip(position, radius, random.choice([*bricks, grout, slab, concrete]))
    light('Dust rim', (.42, 1.57, 1.72), strike, 46, (1, .69, .42), .15, cone=1.21)
    light('Work light', (.12, .52, 1.84), strike, 9, (1, .814, .58), .15, cone=1.04)
    light('Door bounce', (.89, .42, 1.66), strike, 7, (.52, .73, 1), .58)
    light('Tool edge', (.86, 1.15, 1.46), (.48, .89, 1.17), 6, (1, .76, .47), .12, .42)
    return viewpoint, (.334, 1.02, 1.191), 34


def mortar_bead(start, stop, breadth, height, material):
    axis = Vector(stop) - Vector(start)
    lateral = Vector((-axis.y, axis.x, 0)).normalized()
    vertical = axis.normalized().cross(lateral)
    count = max(8, round(axis.length/.004))
    sides = 14
    points = []
    for section in range(count+1):
        center = Vector(start) + axis * (section/count)
        taper = min(1, (min(section, count-section)+.2)/2.2)
        amplitude = random.uniform(.82, 1.18) * taper
        for index in range(sides):
            angle = index * math.tau / sides
            radius = amplitude * random.uniform(.78, 1.18)
            points.append(center + radius * (lateral * (breadth*math.cos(angle)) + vertical * (height*math.sin(angle))))
    faces = [(base+index, base+(index+1)%sides, base+(index+1)%sides+sides, base+index+sides)
             for base in range(0, count*sides, sides) for index in range(sides)]
    faces.extend([tuple(reversed(range(sides))), tuple(range(count*sides, (count+1)*sides))])
    bead = body('Fresh mortar', (0, 0, 0), points, faces, material)
    for face in bead.data.polygons:
        face.use_smooth = True


def trowel(base, mortar):
    tip = Vector((.123, NEW_AXIS+.025, base+.012))
    length = Vector((1, -.23, .123)).normalized()
    normal = length.cross(Vector((.23, 1, .29))).normalized()
    breadth = normal.cross(length)

    def place(reach, side=0, lift=0):
        return tip + length*reach + breadth*side + normal*lift

    outline = [(0,0), (.008,-.008), (.054,-.029), (.151,-.052), (.167,-.049), (.178,-.037),
               (.178,.037), (.167,.049), (.151,.052), (.054,.029), (.008,.008)]
    count = len(outline)
    vertices = [place(reach, side, lift) for lift in (0, .0018) for reach, side in outline]
    faces = [(index, (index+1)%count, (index+1)%count+count, index+count) for index in range(count)]
    faces.extend([tuple(reversed(range(count))), tuple(range(count, count*2))])
    blade = surface('Hardened blade', (.135, .182, .225), .31, .77, 115, .00006, (1, 7, 1))
    body('Pointing trowel', (0, 0, 0), vertices, faces, blade, .00055)
    for start, stop in zip(outline[:6], outline[1:7]):
        rod('Honed edge', place(*start, .0011), place(*stop, .0011), .00086, steel, 0, 8)
    for offset in (-.016, -.009, -.004, .002, .016):
        start = random.uniform(.026, .063)
        mortar_bead(place(start, offset, .0015), place(random.uniform(.065,.122), offset-.016, .0017),
                    random.uniform(.001,.005), .0009, mortar)
    line('Bent tang', [place(.087, 0, .002), place(.148, 0, .006), place(.16, 0, .018),
                       place(.169, 0, .064), place(.184, 0, .07), place(.223, 0, .07)], .008, steel)
    for start, stop, radius, finish in ((.192,.221,.019,orange), (.212,.229,.016,steel), (.225,.351,.018,rubber),
                                        (.331,.36,.021,orange), (.356,.368,.018,rubber)):
        rod('Trowel handle', place(start, 0, .07), place(stop, 0, .07), radius, finish, .003)
    for reach in (.232, .238, .322, .328):
        rod('Handle rib', place(reach, 0, .07), place(reach+.003, 0, .07), .019, ink)
    for reach in (.201, .346, .351):
        radius = .0194 if reach < .21 else .0214
        rod('Ferrule', place(reach, 0, .07), place(reach+.002, 0, .07), radius, ink)
    work_glove(place(.282, 0, .07), -length, Vector((.32, -.7, -.34)), Vector((.82, -.56, -.19)).normalized())


def plumb_line(base):
    center = (.066, NEW_AXIS-.059)
    brass = surface('Turned brass', (.72, .339, .07), .29, .76)
    twine = surface('Braided line', (.99, .34, .015), glow=.36)
    post('Plumb line', center, base+.06, 2.595, .00095, twine)
    for start, end, radius, finish in ((.036,.066,.018,brass), (.063,.072,.013,brass), (.07,.079,.007,steel),
                                       (.043,.046,.0182,ink), (.056,.058,.0182,ink)):
        post('Plumb weight', center, base+start, base+end, radius, finish)
    bpy.ops.mesh.primitive_cone_add(vertices=48, radius1=.0004, radius2=.018, depth=.038,
                                    location=(*center, base+.018))
    bob = bpy.context.object
    bob.name = 'Brass point'
    bob.data.materials.append(brass)
    for face in bob.data.polygons:
        face.use_smooth = len(face.vertices) == 4


def rebuild():
    bricks = [aggregate('Wire cut clay', tone) for tone in
              ((.44, .103, .039), (.53, .156, .065), (.39, .083, .038), (.51, .115, .05))]
    mortar = aggregate('Wet cement', (.238, .222, .19), .37, .48)
    scar(0)
    masonry(NEW_AXIS, 13, bricks, mortar)
    base = 13 * .08
    front = NEW_AXIS - RETURN_DEPTH/2
    box('Starter brick', (.051, NEW_AXIS, base+.045), (.102, RETURN_DEPTH, .07), bricks[1], .002)
    box('Mortar bed', (.158, NEW_AXIS, base+.005), (.316, .095, .01), mortar, .001)
    for course in range(8, 14):
        bottom = course * .08 + .005
        for index in range(3):
            start = random.uniform(0, .231)
            stop = start + random.uniform(.025, .083)
            mortar_bead((start, front+.001, bottom), (stop, front+.001, bottom), .004, .005, mortar)
        mortar_bead((.319, front+.006, bottom), (.319, front+.079, bottom), .004, .005, mortar)
    for index in range(6):
        row = front + .01 + index*.015
        mortar_bead((.098, row, base+.01), (.321, row, base+.01), .012, random.uniform(.006,.011), mortar)
    mortar_bead((.107, front+.019, base+.013), (.298, front+.001, base+.012), .015, .010, mortar)
    for index in range(62):
        chip((random.uniform(.118,.318), front+random.uniform(-.008,.015), base+random.uniform(.012,.025)),
             random.uniform(.001, .004), mortar)
    for index in range(21):
        chip((random.uniform(.008,.09), front+random.uniform(.005,.095), base+.08), random.uniform(.0007,.003), mortar)
    trowel(base, mortar)
    plumb_line(base+.111)
    chalk = surface('Course chalk', (.046, .31, .27), grain=67)
    box('Chalk line', (.001, front, 1), (.002, .003, 2), chalk)
    for course in range(14, 26):
        box('Course gauge', (.002, front, course*.08), (.002, .045, .0025), chalk)
    light('Window bounce', (.59, .82, 2.24), (.22, 1.21, 1.08), 10, (.62, .79, 1), .63)
    light('Portable lamp', (.23, 1.62, 1.55), (.29, 1.15, 1.06), 27, (1, .69, .42), .105, cone=1.36)
    light('Blade reflection', (.47, 1.54, 1.86), (.31, 1.2, 1.08), 5, (1, .87, .62), .45, .095)
    light('Joint wash', (.64, .58, 1.25), (.1, 1.15, .91), 6, (1, .87, .69), .38)
    return (.414, .65, 1.49), (.274, 1.2, 1.05), 35


def remodel(shot, camera):
    if shot == 7:
        return drawing(camera)
    if shot not in (8, 9):
        raise ValueError(shot)
    scene = bpy.context.scene
    bpy.data.objects.remove(scene.objects['Shower return'], do_unlink=True)
    scene.view_settings.exposure = -.4
    return demolish() if shot == 8 else rebuild()
