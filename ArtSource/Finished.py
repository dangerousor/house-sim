def furnish(close):
    chalk = surface('Milk glaze', (.83, .79, .715), .54, grain=32, depth=.00011)
    grey = surface('Pearl terrazzo', (.52, .515, .495), .56, grain=57, depth=.00032)
    cotton = surface('Oat terry', (.83, .71, .54), .89, grain=185, depth=.0015)
    sage = surface('Sage', (.12, .265, .128), .42)
    honey = (1, .815, .62)

    def clad(fixed, cuts, across=True, top=2.6):
        for left, right in zip(cuts, cuts[1:]):
            for course in range(math.ceil(top / .3)):
                bottom = course * .3
                height = min(.3, top - bottom)
                center = ((left + right) / 2, fixed)
                size = (right - left - .002, .012)
                if not across:
                    center, size = center[::-1], size[::-1]
                box('Satin wall tile', (*center, bottom + height / 2), (*size, height - .002), chalk, .00085)

    clad(1.994, [0, .45, .75, 1.05, 1.35, 1.65, 2.028])
    clad(.006, [0, .5, 1.015, 1.115, 1.55, 1.988], False)
    clad(2.394, [0, .54, 1.08, 1.608], False)
    clad(.006, [0, .2])
    clad(.006, [1, 1.45, 1.95, 2.388])
    clad(1.614, [2.028, 2.388])
    clad(2.034, [1.62, 1.988], False)
    for face in (1.009, 1.121):
        clad(face, [.012, .332], top=2)
    clad(.326, [1.015, 1.115], False, 2)
    box('Return cap', (.17, 1.065, 2.009), (.34, .14, .018), stone, .003)
    box('Joint bed', (1.2, 1, .012), (2.4, 2, .024), grout)
    for column in range(4):
        for row in range(4):
            box('Floor tile', (.3 + .6 * column, .25 + .5 * row, .03), (.597, .497, .012), grey, .001)
    box('Drain', (.5, 1.72, .037), (.13, .13, .002), steel, .0008)
    for slot in range(8):
        box('Drain slot', (.451 + slot * .014, 1.72, .038), (.006, .095, .001), ink)

    def porcelain(name, center, rings, exponent):
        def rounded(value):
            return math.copysign(abs(value) ** exponent, value)
        angles = [math.tau * index / 96 for index in range(96)]
        points = [(width * rounded(math.cos(angle)), depth * rounded(math.sin(angle)), level)
                  for width, depth, level in rings for angle in angles]
        faces = [(index, nextIndex, nextIndex + 96, index + 96) for index in range(len(points) - 96)
                 for nextIndex in [index + 1 if index % 96 != 95 else index - 95]]
        faces.extend([tuple(reversed(range(96))), tuple(range(len(points) - 96, len(points)))])
        piece = body(name, (*center, 0), points, faces, ceramic)
        for face in list(piece.data.polygons)[:-2]:
            face.use_smooth = True

    for side in (.378, 1.142):
        box('Cabinet cheek', (2.16, side, .504), (.45, .024, .56), oak, .003)
    box('Base shelf', (2.06, .76, .235), (.25, .75, .022), oak, .003)
    box('Lower front', (1.922, .76, .343), (.024, .788, .235), oak, .004)
    front = 1.922 - (.34 if close else 0)
    box('Upper front', (front, .76, .616), (.024, .788, .298), oak, .004)
    for edge, level in ((front, .726), (1.922, .425)):
        for side in (.64, .88):
            rod('Pull spacer', (edge - .039, side, level), (edge, side, level), .006, nickel)
        rod('Pull', (edge - .039, .615, level), (edge - .039, .905, level), .007, nickel, .002)
    if close:
        box('Tray bridge', (front + .074, .76, .505), (.124, .254, .014), oak, .002)
        box('Trap cutout', (front + .13, .76, .542), (.012, .254, .06), oak, .002)
        for direction in (-1, 1):
            side = .76 + direction * .337
            middle = .76 + direction * .236
            box('Drawer base', (front + .202, middle, .505), (.38, .218, .014), oak, .002)
            box('Tray lip', (front + .264, .76 + direction * .133, .542), (.256, .012, .06), oak, .002)
            box('Drawer side', (front + .202, side, .574), (.38, .016, .145), oak, .003)
            box('Back stop', (front + .386, middle, .564), (.012, .208, .114), oak, .002)
            box('Runner', (front + .213, side + direction * .015, .547), (.39, .014, .046), steel, .002)
            for level in (.531, .563):
                box('Bearing channel', (front + .213, side + direction * .022, level), (.38, .002, .004), nickel, .0006)
            for offset in (.052, .177, .296):
                head = (front + offset, side + direction * .026, .547)
                rod('Screw', (head[0], side, .547), head, .006, steel)
                for angle in (.25, 1.821):
                    box('Cross slot', head, (.008, .001, .0016), ink, angle=(0, angle, 0))
            for layer, fabric in enumerate((cotton, linen) if direction < 0 else (linen, cotton, cotton)):
                level = .54 + layer * .053
                box('Folded towel', (front + .19, middle, level), (.305, .182, .057), fabric, .026, (0, 0, .021 * layer))
                for offset in (.086, .097):
                    box('Woven border', (front + offset, middle, level + .0285), (.004, .144, .001), cotton if fabric == linen else linen)
    post('Waste pipe', (2.21, .71), .036, .54, .025, shell)
    post('Drain tail', (2.13, .76), .568, .748, .019, steel)
    line('Waste bend', [(2.13, .76, .602), (2.13, .76, .531), (2.17, .734, .503), (2.21, .71, .54)], .022, shell)
    for level in (.566, .684):
        post('Compression nut', (2.13, .76), level, level + .024, .03, nickel)
    for side in (.6, .8):
        post('Water supply', (2.345, side), .036, .49, .013, steel)
        line('Braided hose', [(2.345, side, .49), (2.28, side, .53), (2.318, .76, .8)], .007, nickel)
    porcelain('Integral basin', (2.13, .76), [(.17, .29, .72), (.224, .39, .78), (.23, .4, .79),
              (.23, .4, .849), (.225, .395, .856), (.162, .294, .856), (.155, .284, .848),
              (.142, .264, .781), (.119, .232, .756), (.03, .03, .742)], .29)
    post('Pop up waste', (2.13, .76), .74, .749, .031, steel)
    post('Mixer', (2.32, .76), .85, 1.003, .023, steel)
    rod('Spout', (2.32, .76, .975), (2.164, .76, .975), .014, steel)
    post('Aerator', (2.17, .76), .953, .975, .012, nickel)
    box('Lever', (2.28, .76, 1.01), (.12, .035, .014), steel, .006)
    for depth, radius, finish in ((2.368, .363, nickel), (2.359, .354, warm), (2.356, .338, mirror)):
        rod('Halo mirror', (depth, .76, 1.538), (2.389, .76, 1.538), radius, finish, .002, 128)

    def pump(east, north, base, height, finish):
        neck = base + height
        rod('Soap', (east, north, base), (east, north, neck), .032, finish, .009)
        post('Paper wrap', (east, north), base + .03, base + .083, .0324, shell)
        post('Pump collar', (east, north), neck, neck + .028, .013, ink)
        rod('Pump head', (east, north, neck + .028), (east - .038, north, neck + .028), .005, ink)

    pump(2.255, .423, .856, .129, amber)
    post('Brush cup', (2.214, 1.099), .856, .949, .038, linen)
    for direction, finish in ((-1, shell), (1, oak)):
        rod('Toothbrush', (2.214, 1.099, .925), (2.214 + .037 * direction, 1.099, 1.045), .006, finish)
        box('Bristles', (2.214 + .036 * direction, 1.103, 1.035), (.012, .016, .025), shell, .004)
    porcelain('WC', (1.62, 1.66), [(.133, .198, .036), (.137, .2, .078), (.129, .196, .22),
              (.18, .294, .34), (.184, .3, .413), (.178, .295, .423)], .79)
    box('Cistern', (1.62, 1.902, .595), (.366, .166, .396), ceramic, .044)
    box('Tank cover', (1.62, 1.902, .795), (.373, .174, .034), ceramic, .015)
    post('Flush', (1.62, 1.902), .812, .816, .029, steel)
    for level in (.437, .466):
        porcelain('Seat', (1.62, 1.59), [(.172, .223, level - .011), (.181, .232, level), (.175, .226, level + .012)], .82)
    box('Plant shelf', (2.209, 1.524, 1.213), (.346, .17, .027), oak, .005)
    post('Planter', (2.19, 1.526), 1.226, 1.343, .067, ceramic)
    post('Earth', (2.19, 1.526), 1.343, 1.344, .06, ink)
    for index in range(13):
        angle = index * 2.4
        tilt = .35 + index * .096
        reach = .087 * math.sin(tilt)
        oval('Leaf', (2.19 + reach * math.cos(angle), 1.526 + reach * math.sin(angle), 1.34 + .087 * math.cos(tilt)),
             (.009, .031, .099), sage, (0, tilt, angle))
    for side in (.44, .59):
        rod('Shower union', (side, 1.99, 1.08), (side, 1.914, 1.08), .023, steel)
    rod('Thermostat', (.363, 1.914, 1.08), (.667, 1.914, 1.08), .03, steel, .004)
    post('Shower rail', (.515, 1.914), 1.08, 2.191, .013, steel)
    rod('Rain arm', (.515, 1.914, 2.18), (.515, 1.563, 2.18), .012, steel)
    post('Rain head', (.515, 1.563), 2.124, 2.18, .123, steel)
    post('Spray plate', (.515, 1.563), 2.12, 2.125, .114, nickel)
    line('Shower hose', [(.59, 1.914, 1.08), (.55, 1.83, .561), (.765, 1.848, .52), (.698, 1.833, 1.525)], .009, nickel)
    rod('Bracket', (.515, 1.914, 1.575), (.698, 1.833, 1.575), .015, steel)
    post('Hand shower', (.698, 1.833), 1.51, 1.76, .017, steel)
    rod('Hand spray', (.698, 1.84, 1.75), (.698, 1.798, 1.73), .052, steel, .006)
    box('Shower caddy', (.958, 1.916, 1.251), (.33, .145, .025), nickel, .005)
    for offset, finish, height in ((.86, amber, .17), (.955, sage, .138), (1.044, ceramic, .155)):
        pump(offset, 1.91, 1.264, height, finish)
    for side in (1.176, 1.513):
        rod('Towel mount', (side, 1.99, 1.39), (side, 1.909, 1.39), .012, nickel)
    rod('Towel rail', (1.165, 1.909, 1.39), (1.524, 1.909, 1.39), .009, nickel)
    box('Hand towel', (1.33, 1.906, 1.18), (.253, .044, .454), linen, .019)
    for level in (.988, 1.002):
        box('Towel stripe', (1.33, 1.884, level), (.226, .002, .006), cotton, .001)
    box('Ceiling panel', (1.15, 1, 2.581), (.61, .61, .038), shell, .009)
    box('Diffuser', (1.15, 1, 2.56), (.565, .565, .005), warm, .002)
    light('Ceiling softbox', (1.15, 1, 2.547), (1.15, 1, 0), 67, (1, .9, .78), .58)
    light('Shower wash', (.89, 1.82, 2.52), (.92, 1.98, 1.22), 7, (1, .74, .45), .69, .06)
    light('Vanity glow', (2.34, .76, 1.54), (1.45, .76, .92), 19, honey, .57, .61)
    box('Toe light', (2.05, .76, .221), (.016, .69, .006), warm, .002)
    light('Cabinet wash', (2.05, .76, .213), (2.05, .76, 0), 2.2, honey, .06, .69)
