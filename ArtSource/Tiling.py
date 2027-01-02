def tiling(close):
    camera = (1.105, 1.31, 1.51), (1.28, 1.96, 1.31), 29
    box('Thinset bed', (1.2, 1.997, 1.2), (.9, .006, .6), slab, .001)
    for center, level in ((.9, 1.05), (.9, 1.35), (1.2, 1.05)):
        box('Glazed field tile', (center, 1.988, level), (.297, .012, .297), tile, .0016)
    for column in (1.05, 1.35, 1.649):
        box('Plumb mark', (column, 1.9936, 1.2), (.0018, .001, .6), teal)
    for level in (.901, 1.2, 1.499):
        box('Course mark', (1.2, 1.9934, level), (.9, .001, .0018), teal)
    for column, level in ((1.05, 1.2), (1.35, 1.2), (1.05, .919), (.769, 1.2), (1.05, 1.48)):
        for width, depth, height in ((.025, .009, .0028), (.0028, .0092, .025)):
            box('Cross spacer', (column, 1.983, level), (width, depth, height), orange, .0006)
    for row in range(50):
        level = .906 + .012 * row
        wave = .002 * math.sin(row * 2.3)
        start = 1.357 if row < 25 else 1.057
        stop = 1.641 + wave
        if close and row >= 25 and abs(level - 1.35) < .132:
            stop = 1.384 - .14 * (level - 1.35)
            oval('Wet skim', ((stop + 1.638)/2, 1.994, level), ((1.643 - stop)/2 + wave, .003, .011), grout)
        for left, right in ((start + wave, min(stop, 1.345)), (1.356, stop)):
            if right > left:
                box('Combed adhesive', ((left + right)/2, 1.991, level), (right - left, .007, .0065), grout, .0016)
    if not close:
        return camera

    east = Vector((1, 0, .14)).normalized()
    upright = Vector((-east.z, 0, east.x))
    north = Vector((0, 1, 0))
    across = east * .866 - north * .5
    outward = -east * .5 - north * .866
    edge = Vector((1.38, 1.994, 1.35))
    profile = [(0, -.132), (.12, -.132), (.12, .132)]
    for index in range(10):
        offset = .117 - index * .012
        profile.extend([(offset, .132), (offset, .124), (offset-.006, .124), (offset-.006, .132)])
    profile.append((0, .132))
    for index in range(22):
        offset = .129 - index * .012
        profile.extend([(0, offset), (.008, offset), (.008, offset-.006), (0, offset-.006)])
    count = len(profile)
    vertices = [across * width + upright * height + outward * lift for lift in (0, .002) for width, height in profile]
    faces = [(step, (step+1)%count, (step+1)%count+count, step+count) for step in range(count)]
    faces.extend([tuple(reversed(range(count))), tuple(range(count, count*2))])
    body('Square notch float', edge, vertices, faces, steel, .00035)
    line('Excess mortar', [edge + upright * (step * .021) + across * (.01 + .002 * math.sin(step))
                            for step in range(-6, 7)], .004, grout)
    spine = edge + across * .072
    grip = spine + outward * .078
    rod('Blade rib', spine - upright * .107, spine + upright * .107, .008, nickel)
    for side in (-1, 1):
        end = upright * side * .073
        rod('Grip bracket', spine + end, grip + end, .01, steel)
        rod('Flared stop', grip + end * .84, grip + end * 1.12, .021, orange, .004)
        rod('End cap', grip + end * 1.1, grip + end * 1.15, .016, rubber)
    rod('Soft grip', grip - upright * .065, grip + upright * .065, .018, rubber)

    def glovePoint(right, depth, height):
        return grip + (east * right + north * depth + upright * height) / 1000

    def form(name, sections, material, aspect=1, dipped=None):
        path = [glovePoint(*section[:3]) for section in sections]
        rings = []
        for index, center in enumerate(path):
            tangent = (path[min(index+1, len(path)-1)] - path[max(index-1, 0)]).normalized()
            lateral = upright.cross(tangent).normalized()
            vertical = tangent.cross(lateral)
            for step in range(12):
                angle = math.tau * step / 12
                rings.append(center + sections[index][3] * .001 * (lateral * math.cos(angle) + vertical * aspect * math.sin(angle)))
        quads = [(base+step, base+(step+1)%12, base+12+(step+1)%12, base+12+step)
                 for base in range(0, len(rings)-12, 12) for step in range(12)]
        quads.extend([tuple(reversed(range(12))), tuple(range(len(rings)-12, len(rings)))])
        piece = body(name, (0, 0, 0), rings, quads, material)
        piece.data.materials.append(rubber)
        for face in piece.data.polygons:
            face.use_smooth = True
            face.material_index = int(dipped is not None and face.index >= dipped * 12)
        piece.modifiers.new('Tailored folds', 'SUBSURF').levels = 2

    form('Sleeve', [(295,-430,-338,73), (146,-215,-164,62), (104,-130,-94,53), (97,-116,-82,61), (86,-100,-69,44)], linen)
    form('Rib knit cuff', [(98,-118,-85,49), (86,-99,-68,52), (76,-85,-56,40), (65,-68,-39,38)], rubber)
    form('Safety binding', [(75,-84,-55,41), (72,-80,-51,42), (69,-76,-47,40)], orange)
    form('Glove back', [(84,-95,-62,30), (61,-60,-30,33), (45,-37,-10,33), (34,-9,0,31), (32,13,3,27), (24,24,3,16)], linen, 1.46)
    for level, radius, reach in ((34,12,20), (11,12.5,21), (-11,11.5,18), (-31,10,12)):
        form('Curled finger', [(35,-9,level,radius), (35,17,level+2,radius), (14,32,level+2,radius),
                               (-13,30,level,radius), (-29,14,level-1,radius), (-29,-7,level-2,radius),
                               (-20,-reach,level-3,radius*.92), (-13,-reach-2,level-3,5)], linen, 1.03, 3)
    form('Opposed thumb', [(42,-39,-8,21), (22,-37,9,20), (1,-34,26,16), (-20,-33,40,14),
                           (-31,-19,46,13), (-31,-4,44,12), (-28,2,42,6)], linen, 1, 3)
    line('Thumb welt', [glovePoint(47,-59,-9), glovePoint(24,-55,11), glovePoint(3,-48,27), glovePoint(-15,-46,38)], .0013, kraft)
    return camera
