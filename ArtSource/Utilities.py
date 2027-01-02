waterPaths = (((.44, 1.08), (.44, .26), (1.70, .26), (1.70, 0)),
              ((.59, 1.08), (.59, .41), (1.86, .41), (1.86, 0)))
boxCenter = (1.14, .81)
bore = (1.63, 1.54)


def conduitPath(offset):
    radius = .14 - offset
    return [(boxCenter[0] + offset, boxCenter[1])] + [
        (boxCenter[0] + .14 - radius * math.cos(step * math.pi / 24),
         bore[1] - .14 + radius * math.sin(step * math.pi / 24)) for step in range(13)
    ] + [bore]


def wallPoint(point, depth=1.995):
    return Vector((point[0], depth, point[1]))


def circleMark(point, radius, paint, depth=1.994):
    line('Scribed outline', [(point[0] + radius * math.cos(step * math.pi / 16), depth,
                              point[1] + radius * math.sin(step * math.pi / 16)) for step in range(33)], .002, paint)


def fragments(name, pieces, material=grout):
    vertices, faces = [], []
    for center, size in pieces:
        base = len(vertices)
        rotation = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))).to_track_quat('Z', 'Y')
        for offset in ((-.7, -.5, -.23), (.7, -.34, -.26), (.24, .64, -.17), (-.35, .35, .26), (.41, -.26, .4)):
            vertices.append(Vector(center) + size * random.uniform(.58, 1.36) * (rotation @ Vector(offset)))
        for face in ((2, 1, 0), (0, 1, 4), (0, 4, 3), (3, 2, 0), (1, 2, 4), (2, 3, 4)):
            faces.append(tuple(base + index for index in face))
    debris = body(name, (0, 0, 0), vertices, faces, material)
    debris.data.materials.append(grout if material != grout else concrete)
    debris.data.materials.append(slab)
    for face in debris.data.polygons:
        face.material_index = random.choice((0, 0, 0, 1, 2))


def excavate(cutter):
    cutter.hide_render = True
    cutter.display_type = 'WIRE'
    for obj in bpy.context.scene.objects:
        if obj.name.split('.')[0] in ('North', 'Form joint', 'Datum') and obj.location.y > 1.99:
            cut = obj.modifiers.new('Exposed substrate', 'BOOLEAN')
            cut.operation = 'DIFFERENCE'
            cut.material_mode = 'TRANSFER'
            cut.object = cutter


def chase(route, halfWidth, substrate):
    samples = []
    for start, end in zip(route, route[1:]):
        margin = 1 if end == route[-1] else 8
        start, end = Vector(start), Vector(end)
        count = math.ceil((end - start).length / .008)
        samples.extend(start.lerp(end, step / count) for step in range(count)
                       if count <= 3 or step == 0 or 8 <= step <= count-margin)
    samples.append(Vector(route[-1]))
    chips, rings, faces = [], [], []
    for index, point in enumerate(samples):
        before = (point - samples[index-1]).normalized() if index else Vector((0, 0))
        after = (samples[index+1] - point).normalized() if index+1 < len(samples) else Vector((0, 0))
        tangent = (before+after).normalized()
        normal = Vector((-tangent.y, tangent.x))
        width = (halfWidth + random.uniform(-.002, .005)) / max(tangent.dot(before), tangent.dot(after))
        for side in (1, -1):
            back = random.uniform(2.039, 2.044)
            lip = point + normal * side * (width + random.uniform(.001, .015))
            edge = point + normal * side * width
            section = [wallPoint(lip, 1.98), wallPoint(lip, 1.999), wallPoint(edge, 2.009),
                       wallPoint(edge - normal * side * .004, back),
                       wallPoint(point + normal * side * width*.31, back+random.uniform(-.003, .003))]
            rings.extend(section if side == 1 else reversed(section))
            chips.append((wallPoint(lip, 2.001), random.uniform(.002, .008)))
            for step in range(3):
                spot = point + normal * side * random.uniform(0, width) + tangent * random.uniform(-.004, .004)
                chips.append((wallPoint(spot, back), random.uniform(.002, .011)))
    for base in range(0, len(rings)-10, 10):
        faces.extend((base+step, base+(step+1)%10, base+10+(step+1)%10, base+10+step) for step in range(10))
    faces.extend([tuple(reversed(range(10))), tuple(range(len(rings)-10, len(rings)))])
    excavate(body('Broken channel', (0, 0, 0), rings, [face[::-1] for face in faces], substrate))
    fragments('Chipped edges and aggregate', chips, substrate)


def layout(shot, blue, red):
    substrate = surface('Broken cement', (.244, .207, .171), grain=96, depth=.008)
    for index, route in enumerate(waterPaths):
        for start, end in zip(route, route[1:]):
            first, last = wallPoint(start), wallPoint(end)
            axis = (last - first).normalized()
            across = Vector((axis.z, 0, -axis.x))
            for side in (-1, 1):
                offset = across * .045 * side
                rod('Snap line', first + offset - axis*.05, last + offset + axis*.05, .0018, blue, 0, 8)
        circleMark(route[0], .059, blue)
        if index == 1 and shot == 10:
            chase([*route[:2], (1.01, .41)], .027, substrate)
            for start, end in (((1.01, .41), route[2]), (route[2], route[3])):
                first, last = wallPoint(start), wallPoint(end)
                count = round((last-first).length / .072)
                for step in range(count):
                    rod('Uncut run', first.lerp(last, step/count), first.lerp(last, (step+.6)/count), .004, blue)
        else:
            chase(route, .027, substrate)
    electricalRoute = conduitPath(0)
    electricalRoute[0] = (boxCenter[0], boxCenter[1]+.053)
    electricalRoute[-1] = (bore[0] - (.07 if shot <= 11 else .032), bore[1])
    chase(electricalRoute, .052, substrate)
    for side in (-1, 1):
        outline = [wallPoint(point, 1.999) for point in conduitPath(side * .078)[:-1]]
        outline[0].z = boxCenter[1]+.06
        outline.append(Vector((bore[0]+.081, 1.999, bore[1]-side*.078)))
        line('Electrical layout', outline, .0021, red)
    circleMark(bore, .069, red, 1.999)
    for axis in (Vector((1, 0, 0)), Vector((0, 0, 1))):
        for side in (-1, 1):
            if shot >= 12 and axis.x and side < 0:
                continue
            length = .067 if axis.x and side < 0 else .105
            rod('Bore center', wallPoint(bore, 1.999)+axis*side*(.054 if shot >= 11 else 0),
                wallPoint(bore, 1.999)+axis*side*length, .0018, red)
    if shot >= 11:
        excavate(rod('Core opening', wallPoint(bore, 1.98), wallPoint(bore, 2.055 if shot == 11 else 2.12),
                     .048, substrate, 0, 64))
    for side in (-1, 1):
        box('Box register', wallPoint(boxCenter, 1.999) + Vector((.115*side, 0, 0)), (.003, .0024, .197), red)
        for corner in (-1, 1):
            box('Box register', wallPoint(boxCenter, 1.999) + Vector((corner*.11, 0, .066*side)), (.07, .0024, .003), red)
    excavate(box('Box pocket', wallPoint(boxCenter, 2.018), (.208, .084, .109), substrate, .008))


def fastening(column, level, horizontal=False):
    center = Vector((column, 1.982, level))
    along = Vector((1, 0, 0)) if horizontal else Vector((0, 0, 1))
    across = Vector((along.z, 0, -along.x))
    box('Saddle', center, (.018, .007, .128) if horizontal else (.128, .007, .018), nickel, .002)
    for side in (-1, 1):
        foot = center + across*.055*side
        box('Saddle foot', foot + Vector((0, .008, 0)), (.018, .018, .018), steel, .002)
        screw(foot + Vector((0, -.006, 0)), .0055)


def screw(head, radius):
    rod('Fastener', head, head + Vector((0, .004, 0)), radius, steel, .0004)
    for angle in (.4, .4 + math.pi/2):
        box('Cross recess', head, (radius*1.45, .0006, radius*.28), ink, angle=(0, angle, 0))


def plumbing(water, brass):
    for route, tint in zip(waterPaths, water):
        points = [wallPoint(point, 2.005) for point in route]
        for first, last in zip(points, points[1:]):
            axis = (last - first).normalized()
            rod('Water main', first, last, .017, tint)
            rod('Pipe stripe', first - Vector((0, .0169, 0)), last - Vector((0, .0169, 0)), .001, shell)
            for origin, direction in ((first, axis), (last, -axis)):
                rod('Shoulder', origin, origin + direction*.048, .022, tint, .002)
                for distance in (.032, .041):
                    start = origin + direction*distance
                    rod('Joint rib', start, start + direction*.004, .023, tint)
        for point in points[1:-1]:
            oval('Moulded bend', point, (.022, .022, .022), tint)
        for column in (.81, 1.215, 1.56):
            fastening(column, route[1][1], True)
        for level in (.57, .91):
            fastening(route[0][0], level)
        outlets = [points[0]]
        if route == waterPaths[1]:
            outlets.append(wallPoint((1.86, .26), 2.005))
        for center in outlets:
            for depth, end, radius, finish in ((2.005, 1.972, .027, tint), (1.974, 1.963, .025, brass),
                                               (1.962, 1.95, .022, brass), (1.941, 1.93, .019, nickel)):
                rod('Tap fitting', (center.x, depth, center.z), (center.x, end, center.z), radius, finish,
                    sides=8 if finish == brass else 32)


def electrical(coral, brass):
    rod('Bore liner', wallPoint(bore, 2.026), wallPoint(bore, 1.994), .051, rubber, .002, 64)
    rod('Bore shadow', wallPoint(bore, 1.994), wallPoint(bore, 1.993), .044, ink, 0, 64)
    for side in (-1, 1):
        path = [wallPoint(point, 2.004) for point in conduitPath(.024*side)[:-1]]
        path[0].x += side*.013
        path[0].z += .036
        path.insert(1, Vector((path[0].x, 2.004, .95)))
        path.insert(2, Vector((path[0].x-side*.013, 2.004, 1.12)))
        tail = path[-1].z
        path.extend([(1.50, 2.004, tail), (1.57, 1.975, tail), (1.605, 1.965, tail),
                     (bore[0], 1.978, tail), (bore[0], 2.07, tail)])
        line('Empty conduit', path, .014, coral)
        for level in (.88, 1.245):
            center = (path[0].x if level < 1 else path[2].x, 2.004)
            post('Conduit socket', center, level-.025, level+.025, .017, coral)
            for distance in (-.021, .021):
                post('Raised bead', center, level+distance, level+distance+.003, .018, coral)
        center = boxCenter[0] + side*.048
        level = boxCenter[1]
        box('Back of box', (center, 2.034, level), (.093, .012, .094), rubber, .006)
        for offset in (-1, 1):
            box('Housing', (center+.044*offset, 2.002, level), (.007, .065, .094), coral, .002)
            box('Housing', (center, 2.002, level+.044*offset), (.091, .066, .007), coral, .002)
            box('Mounting lug', (center+.0345*offset, 1.985, level), (.016, .022, .024), coral, .003)
            rod('Threaded insert', (center+.0345*offset, 1.971, level), (center+.0345*offset, 1.978, level), .006, brass)
            rod('Insert bore', (center+.0345*offset, 1.9705, level), (center+.0345*offset, 1.972, level), .0031, ink)
            for height in (-.025, .025):
                box('Gusset', (center+.039*offset, 2.006, level+height), (.006, .034, .004), orange, .001)
        circleMark((center, level), .023, ink, 2.027)
        screw(Vector((center, 2.023, level)), .005)
        post('Feed gland', (path[0].x, 2.004), level+.029, level+.042, .017, rubber)
        post('Open feed', (path[0].x, 2.004), level+.028, level+.029, .012, ink)
    for level in (1.058, 1.34):
        fastening(boxCenter[0], level)
    fastening(1.416, bore[1], True)


def staging(installed, water, coral, yellow):
    stones = []
    for index in range(620 if not installed else 180):
        column = random.choice((.44, .59, 1.14, bore[0], random.uniform(.45, 1.86)))
        size = random.uniform(.003, .037) * random.random()**.5
        stones.append(((random.gauss(column, .12), 1.994-abs(random.gauss(0, .143)), size*.19), size))
    fragments('Spoil', stones)
    base = Vector((.102, 1.735, .008))
    incline = .138
    axis = Vector((0, math.sin(incline), math.cos(incline)))
    for start, stop, finish in ((0, .052, rubber), (.045, 1.51, yellow), (1.504, 1.553, rubber)):
        box('Spirit level', base + axis*(start+stop)/2, (.076, .033, stop-start), finish, .005, (-incline, 0, 0))
    fluid = surface('Vial liquid', (.65, .92, .013), .22)
    for distance in (.158, .762, 1.39):
        center = base + axis * distance
        box('Vial guard', center, (.079, .045, .108), ink, .008, (-incline, 0, 0))
        middle = center - Vector((0, .022, 0))
        reach = axis if distance == .762 else Vector((1, 0, 0))
        rod('Vial', middle-reach*.027, middle+reach*.027, .009, fluid)
        for offset in (-.022, -.008, .008, .022):
            rod('Vial band', middle+reach*offset, middle+reach*(offset+.002), .01, rubber)
    for distance in (.425, 1.10):
        box('Handhold', base + axis*distance, (.054, .041, .185), rubber, .012, (-incline, 0, 0))
        box('Handle inset', base + axis*distance, (.036, .043, .158), ink, .01, (-incline, 0, 0))
    for side in (-1, 1):
        offset = Vector((side*.032, -.015, 0))
        rod('Straight edge', base+axis*.054+offset, base+axis*1.505+offset, .003, nickel)
    for column, back in ((.5, 1.72), (1.62, 1.68)):
        post('Fluted cap', (column, back), .147, .163, .014, rubber)
    if installed:
        for index, tint in enumerate((*water, coral, coral)):
            first = Vector((.648, 1.57+index*.044, .021))
            last = first + Vector((.34 + index*.036, -.085, 0))
            rod('Offcut', first, last, .019, tint)
            rod('Hollow end', last, last + Vector((.001, -.0004, 0)), .015, ink)
    else:
        box('Club hammer', (.773, 1.64, .035), (.063, .143, .064), steel, .006, (0, 0, -.35))
        for start, stop, radius, finish in ((0, .29, .018, oak), (.175, .32, .023, rubber), (.296, .317, .024, orange)):
            axis = Vector((.94, -.343, -.027))
            origin = Vector((.773, 1.64, .034))
            rod('Hammer handle', origin+axis*start, origin+axis*stop, radius, finish, .002)
        for start, end, finish in ((.012, .177, coral), (.177, .189, oak), (.189, .193, ink)):
            origin = Vector((1.03, 1.676, .007))
            axis = Vector((.51, -.86, 0))
            rod('Marking pencil', origin+axis*start, origin+axis*end, .006, finish, sides=6)
    box('Tool case', (2.04, 1.451, .14), (.428, .31, .28), rubber, .021)
    box('Lid', (2.04, 1.451, .282), (.432, .318, .056), ink, .012)
    for column in (1.886, 2.194):
        box('Case latch', (column, 1.288, .252), (.054, .018, .062), orange, .005)
        for offset in (-.024, 0, .024):
            box('Ribbed lid', (column+offset, 1.451, .309), (.013, .264, .012), rubber, .005)
    box('Tape measure', (1.992, 1.485, .363), (.108, .06, .105), yellow, .021, (0, 0, -.23))
    rod('Tape spool', (1.984, 1.449, .366), (2.002, 1.524, .366), .038, ink)
    rod('Spool hub', (1.982, 1.445, .366), (1.984, 1.45, .366), .027, nickel)
    box('Tape lock', (1.992, 1.485, .417), (.043, .033, .011), rubber, .004, (0, 0, -.23))


def glove(origin, side, pinch=False):
    knit = surface('Interlock knit', (.104, .256, .219), .8, grain=352, depth=.0012, stretch=(.53, 1, 1))

    def local(across, depth, height):
        return origin + Vector((across*side, depth, height))*.001

    def fabric(name, sections, material, aspect=1, dip=None, sleeve=False):
        path = [local(*section[:3]) for section in sections]
        if sleeve:
            path = [point + wristOffset for point in path]
        vertices, faces = [], []
        for index, center in enumerate(path):
            tangent = (path[min(index+1, len(path)-1)] - path[max(index-1, 0)]).normalized()
            lateral = Vector((-tangent.y, tangent.x, 0)).normalized()
            vertical = tangent.cross(lateral)
            for step in range(12):
                phase = step * math.pi/6
                vertices.append(center + sections[index][3]*.001*(lateral*math.cos(phase) + vertical*aspect*math.sin(phase)))
        for base in range(0, len(vertices)-12, 12):
            faces.extend((base+step, base+(step+1)%12, base+12+(step+1)%12, base+12+step) for step in range(12))
        faces.extend((tuple(reversed(range(12))), tuple(range(len(vertices)-12, len(vertices)))))
        panel = body(name, (0, 0, 0), vertices, faces, material)
        panel.data.materials.append(rubber)
        panel.data.materials.append(orange)
        panel.data.materials.append(ink)
        for face in panel.data.polygons:
            face.use_smooth = True
            row = face.index // 12
            if dip is not None and row >= dip:
                face.material_index = 1
            if sleeve and material == rubber:
                face.material_index = 2 if row == 7 else 3 if row in (2, 4, 6) else 0
        panel.modifiers.new('Tailored', 'SUBSURF').levels = 2

    wristOffset = local(100, -46, -70) - origin if pinch else local(63, -68, -46) - origin
    fabric('Twill sleeve', [(206,-330,-276,77), (102,-148,-132,60), (58,-82,-76,54),
                           (49,-67,-66,65), (32,-54,-45,51), (32,-42,-36,58), (20,-31,-27,49)], linen, sleeve=True)
    fabric('Knitted cuff', [(35,-51,-47,49), (21,-27,-25,46), (17,-23,-21,42), (15,-21,-19,44),
                           (13,-18,-16,41), (11,-15,-13,43), (8,-11,-10,40), (6,-8,-7,43),
                           (3,-4,-3,43), (0,0,0,38), (-12,12,12,36)], rubber, sleeve=True)
    if pinch:
        fabric('Palm', [(110,-57,-77,24), (91,-36,-56,31), (76,-22,-34,30),
                        (65,1,-24,27), (61,16,-20,21), (53,29,-15,12)], knit, 1.54)
        for index, radius in enumerate((12, 11.5, 10)):
            height = -12-index*20
            shift = 5*index
            gap = 12 if side == 1 else 0
            fabric('Folded finger', [(71,-6,height,radius), (61,25,height+5,radius), (39+shift,32,height+1,radius),
                                     (23+shift,22+gap,height-6,radius), (22+shift,8+gap,height-11,radius),
                                     (35+shift,1+gap,height-13,radius), (43+shift,gap,height-11,5)], knit, 1, 2)
        indexPad = [(5,11,16,12), (-5,3,13,11), (-8,-2,12,6)] if side < 0 else [(6,19,11,12), (-5,16,4,12), (-11,14,1,6)]
        thumbPad = [(15,-13,-15,15), (1,-7,-12,13), (-5,-5,-11,7)] if side < 0 else [(15,-20,-12,15), (1,-17,-6,14), (-6,-15,-3,7)]
        fabric('Guiding index', [(77,-6,0,15), (62,18,11,14), (39,22,21,13), (20,19,23,12),
                                 *indexPad], knit, 1, 3)
        fabric('Pinching thumb', [(94,-32,-59,24), (68,-34,-42,23), (42,-29,-29,19),
                                 (28,-21,-20,16), *thumbPad], knit, 1, 3)
    else:
        fabric('Glove back', [(71,-77,-54,23), (57,-56,-32,32), (43,-35,-9,32),
                              (34,-9,0,30), (33,14,2,27), (25,23,3,16)], knit, 1.52)
        for level, radius, reach in ((33,12,22), (11,12.5,21), (-11,11.5,18), (-31,10,14)):
            fabric('Wrapped finger', [(37,-11,level,radius), (36,17,level+2,radius), (15,32,level+2,radius),
                                      (-12,31,level,radius), (-28,14,level-1,radius), (-28,-7,level-2,radius),
                                      (-19,-reach,level-3,radius), (-10,-reach-2,level-3,5)], knit, 1.03, 3)
        fabric('Opposing thumb', [(43,-38,-9,22), (22,-37,9,20), (1,-34,26,16), (-20,-33,37,14),
                                  (-31,-19,42,13), (-31,-4,40,12), (-27,2,38,6)], knit, 1, 3)


def drilling(yellow):
    def tool(distance, across=0, height=0):
        return wallPoint(bore, 2-distance) + Vector((across, 0, height))

    alloy = surface('Sintered alloy', (.19, .21, .225), .39, .68, grain=410, depth=.00035)
    for start, end, radius, finish in ((-.009, .086, .045, steel), (.073, .085, .046, alloy), (.084, .093, .037, nickel),
                                       (.092, .148, .015, steel), (.095, .108, .023, alloy), (.134, .15, .025, rubber),
                                       (.15, .158, .031, steel), (.158, .199, .036, ink), (.194, .2, .037, yellow),
                                       (.199, .225, .041, rubber), (.221, .245, .045, alloy), (.242, .306, .049, ink)):
        rod('Core barrel and drive', tool(start), tool(end), radius, finish, .0018, 64)
    for step in range(18):
        angle = step * math.tau/18
        for depth, radius, size, finish in ((.002, .046, (.004, .015, .012), alloy), (.176, .036, (.004, .028, .006), rubber)):
            box('Crown and flutes', tool(depth, -radius*math.cos(angle), radius*math.sin(angle)), size, finish, .001, (0, angle, 0))
        if step%3 == 0:
            box('Cooling slot', tool(.042, -.0449*math.cos(angle), .0449*math.sin(angle)), (.001, .033, .008), ink,
                .00045, (0, angle, 0))
    box('Gear case', tool(.273), (.111, .084, .11), rubber, .021)
    box('Motor housing', tool(.353), (.108, .154, .118), yellow, .024)
    box('Impact bumper', tool(.424), (.11, .039, .116), ink, .016)
    box('Tail plate', tool(.444), (.078, .009, .081), rubber, .004)
    for step in range(6):
        box('Exhaust', tool(.449, 0, -.026+.0105*step), (.055, .004, .005), ink, .001)
        box('Intake', tool(.363+.0085*step, -.054, .009), (.004, .005, .04), ink, .002, (.22, 0, 0))
    for depth in (.243, .257, .271):
        box('Casting fin', tool(depth), (.114, .006, .112), alloy, .003)
    box('Side inlay', tool(.353, -.054, -.028), (.005, .121, .019), ink, .002)
    for step in range(3):
        box('Speed chevron', tool(.313+.012*step, -.057, -.028), (.002, .007, .014), yellow, .0009, (.42, 0, 0))
    for depth in (.309, .397):
        for height in (.043, -.042):
            rod('Bolt seat', tool(depth, -.0545, height), tool(depth, -.049, height), .006, ink)
            rod('Recessed bolt', tool(depth, -.055, height), tool(depth, -.05, height), .004, steel, sides=8)
            box('Bolt drive', tool(depth, -.055, height), (.001, .005, .0013), ink, angle=(.49, 0, 0))
    for height in (-.03, .03):
        for across in (-.032, .032):
            screw(tool(.451, across, height), .0038)
    post('Mode dial', tool(.325)[:2], bore[1]+.055, bore[1]+.07, .023, ink)
    box('Selector', tool(.325, 0, .072), (.013, .04, .009), orange, .004, (0, 0, -.49))
    rod('Support arm', tool(.213), tool(.213, -.083), .025, alloy)
    rod('Handle boss', tool(.213, -.064), tool(.213, -.098), .026, ink, .003)
    rod('Lock washer', tool(.213, -.098), tool(.213, -.101), .015, nickel)
    rod('Clamping nut', tool(.213, -.101), tool(.213, -.108), .011, alloy, sides=6)
    rod('Nut recess', tool(.213, -.108), tool(.213, -.109), .005, ink, sides=6)
    for distance, across in ((.213, -.083), (.376, 0)):
        grip = tool(distance, across, -.106)
        center = grip[:2]
        post('Soft grip', center, grip.z-.064, bore[1], .021, rubber)
        for height in (-.064, .054):
            post('Guard', center, grip.z+height, grip.z+height+.013, .029, yellow)
        glove(grip, -1 if across else 1)
    box('Trigger', tool(.348, 0, -.07), (.037, .027, .034), orange, .006)
    box('Battery boot', tool(.362, 0, -.177), (.092, .134, .039), yellow, .011)
    box('Power pack', tool(.362, 0, -.208), (.096, .148, .056), ink, .009)
    box('Release tab', tool(.312, -.048, -.198), (.009, .038, .023), orange, .004)
    for step in range(4):
        box('Pack ribs', tool(.351+step*.018, -.048, -.207), (.007, .01, .038), rubber, .003)
    grit = []
    for index in range(560):
        angle = random.uniform(-1.9, 1.9)
        distance = random.expovariate(18)
        point = tool(random.uniform(.004, .021)+distance*.23, (.046+distance*.43)*math.sin(angle),
                     -(.046+distance)*math.cos(angle) - distance*.88)
        grit.append((point, random.uniform(.001, .006) * (1.85 if index%11 == 0 else 1)))
    fragments('Falling dust', grit)
    light('Drill spot', tool(.176, -.073, .039), tool(0, -.052), 1.35, (.78, .91, 1), .012, cone=1.22)
    light('Tool rim', (1.93, 1.84, 1.85), tool(.25), 8, (1, .68, .4), .18)
    return (1.217, 1.37, 1.788), (1.591, 1.803, 1.462), 29.5


def threading(coral, yellow):
    feed = Vector((boxCenter[0]-.037, 2.004, boxCenter[1]+.035))
    left = Vector((feed.x-.007, 1.882, .789))
    right = Vector((1.269, 1.772, .781))
    cobalt = surface('Cobalt insulation', (.012, .22, .94), .31)
    for lane, tint in zip((-1, 0, 1), (cobalt, yellow, coral)):
        spread = lane*.007
        line('Insulated lead', [feed+Vector((spread, 0, 0)), (feed.x+spread, 1.997, .811),
                                (feed.x+spread, 1.965, .797), left+Vector((spread, 0, 0)),
                                (1.127+spread, 1.84, .801+spread), (1.194, 1.793, .831+spread*2.4),
                                right+Vector((spread*.7, 0, spread*.7)), (1.294+spread*2, 1.759, .691),
                                (1.286+spread*4, 1.71, .61), (1.191+spread*6, 1.68, .41)], .0035, tint)
    glove(left, -1, True)
    glove(right, 1, True)
    light('Fine work', (.94, 1.67, 1.14), left, 4.2, (1, .85, .69), .15)
    light('Wire highlight', (1.59, 1.815, 1.035), right, 3, (.66, .85, 1), .06, .28)
    return (1.135, 1.428, .99), (1.179, 1.89, .786), 30


def utilities(shot, camera):
    blue = surface('Water snap blue', (.016, .19, .45), grain=62)
    red = surface('Oxide pencil', (.66, .047, .018), grain=60)
    water = (surface('Ocean feed', (.009, .32, .63), .3), surface('Jade feed', (.012, .52, .41), .31))
    coral = surface('Ember conduit', (.94, .082, .018), .32)
    brass = surface('Machined brass', (.66, .37, .09), .27, .77)
    yellow = surface('Equipment yellow', (1, .46, .012), .37)
    layout(shot, blue, red)
    if shot >= 12:
        plumbing(water, brass)
        electrical(coral, brass)
    light('Task flood', (.3, 1.51, 1.91), (1.16, 2, 1.05), 37, (1, .785, .564), .24, .39)
    light('Soft return', (1.96, .64, 1.89), (1.14, 1.92, .81), 18, (.51, .724, 1), .86)
    bpy.context.scene.view_settings.exposure = -.92
    if shot in (11, 13):
        camera.data.dof.use_dof = True
        camera.data.dof.aperture_fstop = 9
        camera.data.dof.focus_distance = .63 if shot == 11 else .46
    if shot == 11:
        return drilling(yellow)
    if shot == 13:
        return threading(coral, yellow)
    staging(shot == 12, water, coral, yellow)
    light('Rake', (1.94, 1.67, .71), (.64, 1.822, .41), 6, (.58, .78, 1), .2)
    return (1.65, .225, 1.24), (1.067, 1.89, .83), 18.15
