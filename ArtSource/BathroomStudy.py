import argparse
import math
import random
import runpy
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def surface(name, color, rough=.6, metal=0, grain=0, depth=.001, stretch=(1, 1, 1), glow=0):
    material = bpy.data.materials.new(name)
    nodes = material.node_tree.nodes
    connect = material.node_tree.links.new
    shader = nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*color, 1)
    shader.inputs['Roughness'].default_value = rough
    shader.inputs['Metallic'].default_value = metal
    if glow:
        shader.inputs['Emission Color'].default_value = (*color, 1)
        shader.inputs['Emission Strength'].default_value = glow
    if grain:
        coords = nodes.new('ShaderNodeTexCoord')
        scale = nodes.new('ShaderNodeVectorMath')
        scale.operation = 'MULTIPLY'
        scale.inputs[1].default_value = stretch
        connect(coords.outputs['Object'], scale.inputs[0])
        texture = nodes.new('ShaderNodeTexNoise')
        texture.inputs['Scale'].default_value = grain
        texture.inputs['Detail'].default_value = 7
        texture.inputs['Roughness'].default_value = .68
        connect(scale.outputs[0], texture.inputs['Vector'])
        tones = nodes.new('ShaderNodeValToRGB')
        contrast = (.68, 1.15) if name in ('Milk glaze', 'Pearl terrazzo', 'Membrane', 'Sea green linen') else (.44, 1.3)
        for stop, position, factor in zip(tones.color_ramp.elements, (.29, .72), contrast):
            stop.position = position
            stop.color = (*(part * factor for part in color), 1)
        relief = texture.outputs[0]
        if name in ('Board formed concrete', 'Screed'):
            fine = nodes.new('ShaderNodeTexNoise')
            fine.inputs['Scale'].default_value = 145
            fine.inputs['Detail'].default_value = 3
            connect(coords.outputs['Object'], fine.inputs[0])
            mix = nodes.new('ShaderNodeMixRGB')
            mix.inputs[0].default_value = .49
            connect(relief, mix.inputs[1])
            connect(fine.outputs[0], mix.inputs[2])
            relief = mix.outputs[0]
        connect(relief, tones.inputs[0])
        connect(tones.outputs[0], shader.inputs['Base Color'])
        bump = nodes.new('ShaderNodeBump')
        bump.inputs['Distance'].default_value = depth
        bump.inputs['Strength'].default_value = .65
        connect(relief, bump.inputs['Height'])
        connect(bump.outputs[0], shader.inputs['Normal'])
    return material


def palette():
    global concrete, slab, grout, tile, stone, oak, steel, nickel, ink, shell, rubber, orange, teal, kraft, linen, warm, ceramic, mirror, amber
    concrete = surface('Board formed concrete', (.37, .359, .34), grain=4.8, depth=.0022, stretch=(1, 1, .55))
    slab = surface('Screed', (.24, .24, .225), grain=7, depth=.003)
    grout = surface('Grout', (.38, .354, .31), grain=18)
    tile = surface('Ivory glaze', (.815, .755, .656), .32, grain=1.4, depth=.00024)
    stone = surface('Honed limestone', (.47, .45, .415), .48, grain=4, depth=.0008)
    oak = surface('White oak', (.61, .365, .175), .4, grain=5.8, depth=.00032, stretch=(2, .42, 14))
    steel = surface('Brushed steel', (.35, .36, .37), .22, .92)
    nickel = surface('Satin nickel', (.4, .36, .296), .32, .78)
    ink = surface('Charcoal', (.025, .031, .034), .48)
    shell = surface('PVC', (.79, .786, .75), .32)
    rubber = surface('Grip', (.036, .052, .058), grain=78, depth=.0008)
    orange = surface('Site orange', (.95, .153, .017), .43)
    teal = surface('Membrane', (.064, .285, .278), grain=6, depth=.002)
    kraft = surface('Kraft', (.53, .314, .146), grain=18)
    linen = surface('Sea green linen', (.15, .31, .281), grain=156, depth=.0014)
    warm = surface('Opal diffuser', (1, .68, .39), glow=6)
    ceramic = surface('Porcelain', (.91, .9, .85), .18)
    mirror = surface('Mirror', (.86, .9, .93), .024, 1)
    amber = surface('Amber glass', (.22, .065, .018), .17, .08)


def link(name, data, location):
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = location
    return obj


def body(name, location, vertices, faces, material, bevel=0):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(material)
    obj = link(name, mesh, location)
    if bevel:
        rounding = obj.modifiers.new('Round edges', 'BEVEL')
        rounding.width = bevel
        rounding.segments = 5 if bevel < .01 else 12
        rounding.harden_normals = True
        obj.modifiers.new('Face normals', 'WEIGHTED_NORMAL')
    return obj


def box(name, center, size, material, bevel=0, angle=(0, 0, 0)):
    corners = [(side * size[0] / 2, end * size[1] / 2, level * size[2] / 2)
               for level in (-1, 1) for side, end in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    faces = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    obj = body(name, center, corners, faces, material, bevel)
    obj.rotation_euler = angle
    return obj


def rod(name, start, end, radius, material, bevel=.0008, sides=32):
    axis = Vector(end) - Vector(start)
    ring = [(radius * math.cos(math.tau * index / sides), radius * math.sin(math.tau * index / sides)) for index in range(sides)]
    points = [(left, back, height) for height in (-axis.length / 2, axis.length / 2) for left, back in ring]
    faces = [(index, (index+1) % sides, (index+1) % sides + sides, index+sides) for index in range(sides)]
    faces.extend([tuple(reversed(range(sides))), tuple(range(sides, 2*sides))])
    obj = body(name, Vector(start) + axis/2, points, faces, material, bevel)
    for polygon in list(obj.data.polygons)[:sides]:
        polygon.use_smooth = True
    obj.rotation_euler = axis.to_track_quat('Z', 'Y').to_euler()
    return obj


def post(name, center, bottom, top, radius, material):
    return rod(name, (*center, bottom), (*center, top), radius, material)


def line(name, path, radius, material):
    data = bpy.data.curves.new(name, 'CURVE')
    data.dimensions = '3D'
    data.bevel_depth = radius
    data.bevel_resolution = 3
    data.use_fill_caps = True
    spline = data.splines.new('BEZIER')
    spline.bezier_points.add(len(path) - 1)
    for point, location in zip(spline.bezier_points, path):
        point.co = location
        point.handle_left_type = 'AUTO'
        point.handle_right_type = 'AUTO'
    data.materials.append(material)
    link(name, data, (0, 0, 0))


def oval(name, location, radii, material, angle=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = radii
    obj.rotation_euler = angle
    obj.data.materials.append(material)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return obj


def look(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat('-Z', 'Y').to_euler()


def light(name, location, target, power, color, width, height=None, cone=None):
    data = bpy.data.lights.new(name, 'SPOT' if cone else 'AREA')
    data.energy = power
    data.color = color
    if cone:
        data.spot_size = cone
        data.spot_blend = .58
        data.shadow_soft_size = width
    else:
        data.shape = 'RECTANGLE'
        data.size = width
        data.size_y = height or width
    look(link(name, data, location), target)


def shell_room(finished):
    base = grout if finished else concrete
    box('Screed', (1.2, 1, -.06), (2.4, 2, .12), slab)
    box('Ceiling', (1.2, 1, 2.65), (2.4, 2, .1), shell if finished else concrete)
    box('North', (1.2, 2.05, 1.3), (2.6, .1, 2.6), base)
    for side in (-.05, 2.45):
        box('Return', (side, 1, 1.3), (.1, 2, 2.6), base)
    for center, width, bottom in ((.1, .2, 0), (1.7, 1.4, 0), (.6, .8, 2.12)):
        box('Entry reveal', (center, -.05, 1.3 + bottom/2), (width, .1, 2.6-bottom), base)
    box('Riser', (2.22, 1.81, 1.3), (.36, .38, 2.6), base, .004)
    box('Shower return', (.16, 1.065, 1), (.32, .1, 2), base, .004)
    box('Hall', (1.2, -.75, -.06), (3, 1.5, .12), slab)
    light('Borrowed daylight', (.58, -.28, 1.45), (1.45, 1.65, .46), 18, (.65, .8, 1), .78, 1.9)
    if finished:
        return
    for column in (.35, .94, 1.54, 2.0):
        for level in (.33, 1.06, 1.82, 2.39):
            rod('Tie recess', (column, 1.996, level), (column, 2, level), .015, slab)
            rod('Tie hole', (column, 1.995, level), (column, 1.996, level), .008, ink)
    for column in (.05, .65, 1.25, 1.85):
        box('Form joint', (column, 1.999, 1.3), (.004, .003, 2.6), slab)
    for side in (.001, 2.399):
        for row in (.25, .85, 1.45):
            box('Form joint', (side, row, 1.3), (.003, .004, 2.6), slab)
    for level in (1.205, 2.403):
        box('Form joint', (1.2, 1.999, level), (2.4, .003, .005), slab)
    for column, back, radius in ((.5, 1.72, .044), (1.62, 1.68, .056), (2.21, .71, .026)):
        post('Waste stub', (column, back), 0, .138, radius, shell)
        post('Cap', (column, back), .122, .15, radius+.005, orange)
    for column, level in ((.44, 1.08), (.59, 1.08), (1.86, .26)):
        rod('Outlet', (column, 2, level), (column, 1.916, level), .017, steel)
        rod('Cap', (column, 1.93, level), (column, 1.895, level), .019, orange)
    for row, tint in ((.6, orange), (.8, teal)):
        post('Supply pipe', (2.345, row), .01, .49, .014, shell)
        rod('Elbow', (2.345, row, .49), (2.25, row, .49), .02, shell)
        rod('Stop end', (2.27, row, .49), (2.234, row, .49), .022, tint)
        for height in (.14, .4):
            box('Wall clip', (2.367, row, height), (.085, .037, .018), steel, .003)
        post('Sleeve', (2.345, row), 0, .062, .022, tint)
    for row in (.24, .33):
        box('Socket', (2.39, row, 1.23), (.026, .086, .086), orange, .006)
        box('Recess', (2.376, row, 1.23), (.01, .07, .07), ink)
    line('Ceiling lead', [(1.15, 1, 2.61), (1.15, 1, 2.38), (1.19, .98, 2.29)], .005, ink)
    post('Lamp holder', (1.19, .98), 2.245, 2.3, .021, ink)
    oval('Bare bulb', (1.19, .98, 2.215), (.035, .035, .05), shell)
    oxide = surface('Chalk', (.49, .07, .035), grain=72)
    box('Datum', (1, 1.996, 1), (2, .002, .0025), oxide)
    box('Datum', (2.397, .81, 1), (.002, 1.62, .0025), oxide)
    for column in (.215, 1.925):
        box('Level', (column, 1.993, 1), (.145, .001, .006), oxide)
        for side in (-1, 1):
            box('Level', (column+side*.016, 1.993, 1.016), (.006, .001, .045), oxide, angle=(0, side*.785, 0))
        text = bpy.data.curves.new('Benchmark', 'FONT')
        text.body = '+1.000'
        text.size = .044
        text.align_x = 'CENTER'
        text.materials.append(oxide)
        link('Benchmark', text, (column, 1.992, 1.053)).rotation_euler.x = math.pi / 2
    for index in range(80):
        size = random.uniform(.002, .016)
        box('Chip', (random.uniform(.1, 2.36), random.uniform(.32, 1.98), size/5), (size, size*.68, size*.42), random.choice([slab, grout, concrete]), angle=(.3, .1, index))
    for row in (.6, .8):
        for height in (.14, .4):
            rod('Screw', (2.318, row, height), (2.327, row, height), .005, nickel)
            box('Slot', (2.317, row, height), (.002, .008, .001), ink)
        for distance in (2.24, 2.25, 2.26):
            rod('Rib', (distance, row, .49), (distance+.003, row, .49), .023, orange if row == .6 else teal)
    light('Light from hall', (.94, -1.2, 2.26), (.58, 1.8, .62), 98, (1, .93, .79), .019, cone=1.15)
    for level in (1.47, 1.55, 1.94):
        box('Hall shadows', (.55, -.44, level), (1.46, .018, .024), ink, angle=(0, .21, 0))


def flashlight():
    origin = Vector((1.43, .33, .6))
    target = Vector((2.33, .7, .35))
    axis = (target-origin).normalized()
    for start, stop, radius, material in ((0, .23, .028, ink), (.21, .29, .04, rubber), (.286, .296, .041, orange), (.296, .31, .04, ink)):
        rod('Inspection torch', origin+axis*start, origin+axis*stop, radius, material)
    for index in range(12):
        start = .1 + index*.012
        rod('Grip', origin+axis*start, origin+axis*(start+.003), .03 if index < 9 else .042, steel if index==9 else rubber)
    light('Beam', origin+axis*.32, target, 34, (.88, .93, 1), .015, cone=.85)
    light('Spill', origin+axis*.32, target, 3.2, (.72, .81, 1), .026, cone=1.69)


def worksite():
    light('Portable flood', (1.68, .65, 1.88), (1.09, 1.86, 1.02), 42, (1, .82, .61), .41)
    light('Raking light', (.39, 1.67, 1.59), (1.34, 1.96, 1.17), 13, (1, .94, .84), .24)
    for column, width in ((.37, .74), (1.845, .39)):
        box('Membrane', (column, 1.998, .362), (width, .004, .724), teal)
    box('Membrane', (1.2, 1.998, .362), (.92, .004, .724), teal)
    box('Membrane', (2.025, 1.81, .362), (.03, .38, .724), teal)
    box('Membrane', (2.22, 1.616, .362), (.37, .008, .724), teal)
    box('Upturn', (2.396, .81, .362), (.008, 1.62, .724), teal)
    for index in range(70):
        box('Roller edge', (.016+index*.029, 1.998, .715), (.029, .003, random.uniform(.02, .095)), teal)
    for index in range(8):
        box('Stacked tile', (.676, 1.56, .007+index*.013), (.3, .3, .012), tile, .001, (0, 0, -.12+.016*index))
    for index in range(5):
        level = .057 + index*.115
        box('Packed tiles', (1.956, 1.045, level), (.31, .61, .114), kraft, .003)
        for side in (-1, 1):
            box('Packing tape', (1.956, 1.045+side*.21, level), (.312, .032, .116), shell, .001)
        box('Brand band', (1.799, 1.045, level), (.003, .31, .076), teal)
        for offset in range(6):
            box('Motif', (1.797, .942+offset*.015, level), (.001, .007, .045), shell, angle=(.4, 0, 0))
    for offset in range(3):
        box('Spare', (1.94+offset*.018, 1.51, .152), (.014, .3, .3), tile, .001, (0,.19,-.2))
    center = (.975, 1.235)
    post('Pail', center, 0, .316, .147, orange)
    for level in (.262, .287, .307):
        post('Rim', center, level, level+.01, .153, rubber)
    post('Mortar', center, .315, .318, .141, slab)
    post('Label', center, .05, .201, .148, shell)
    post('Label stripe', center, .056, .104, .149, teal)
    line('Pail wire', [(.822, 1.235, .256), (.856, 1.11, .17), (.98, 1.077, .14), (1.094, 1.11, .17), (1.127, 1.235, .256)], .003, steel)
    rod('Stirrer', (.975, 1.235, .26), (.9, 1.34, .63), .012, oak)
    rod('Level', (1.835, 1.916, .016), (1.975, 1.962, 1.74), .031, orange, sides=6)
    for height in (.03, .46, .91, 1.39, 1.72):
        box('Inspection window', (1.835+.081*height, 1.916+.026*height, height), (.061,.067,.046), rubber, .005, (0, .081, 0))
    for index in range(48):
        width = random.uniform(.008, .045)
        box('Tile shards', (random.uniform(.46, 1.75), random.uniform(.84, 1.89), .006), (width, width*random.uniform(.18,.65), .012), tile if index%4 else orange, .001, (0,0,index))


def render(shot, options):
    output = options.output / f'C{shot:02}.jpg'
    if output.exists():
        raise FileExistsError(output)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 8 if options.preview else 64
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 7
    scene.cycles.diffuse_bounces = 2
    scene.cycles.sample_clamp_indirect = 5
    preferences = bpy.context.preferences.addons['cycles'].preferences
    if any(device.type == 'OPTIX' for device in preferences.get_devices_for_type('OPTIX')):
        preferences.compute_device_type = 'OPTIX'
        for device in preferences.devices:
            device.use = device.type == 'OPTIX'
        scene.cycles.device = 'GPU'
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.render.resolution_percentage = 50 if options.preview else 100
    scene.render.image_settings.file_format = 'JPEG'
    scene.render.image_settings.quality = 94
    scene.render.filepath = str(output.resolve())
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = (.8, 0, -.26, -.45, -1.03, -.86)[shot-1] if shot <= 6 else 0
    scene.world = bpy.data.worlds.new('Overcast')
    scene.world.color = (.018, .021, .028)
    random.seed(317)
    palette()
    shell_room(shot in (5, 6))
    camera = link('Entry', bpy.data.cameras.new('Entry'), (.60, .025, 1.65))
    scene.camera = camera
    target = (1.35, 1.53, 1.05)
    lens = 15.9
    if shot <= 2:
        if shot == 2:
            camera.location, target, lens = (1.34, .49, .79), (2.31, .69, .325), 32
            flashlight()
    elif shot <= 4:
        worksite()
        detail = runpy.run_path(str(Path(__file__).with_name('Tiling.py')), globals())['tiling'](shot == 4)
        if shot == 4:
            camera.location, target, lens = detail
    elif shot <= 6:
        runpy.run_path(str(Path(__file__).with_name('Finished.py')), globals())['furnish'](shot == 6)
        if shot == 6:
            camera.location, target, lens = (1.14, 1.435, 1.04), (1.86, .76, .627), 29
    else:
        module = 'Remodel' if shot <= 9 else 'Utilities'
        stage = runpy.run_path(str(Path(__file__).with_name(module + '.py')), globals())
        camera.location, target, lens = stage[module.lower()](shot, camera)
    camera.data.lens = lens
    camera.data.clip_start = .012
    look(camera, target)
    bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--preview', action='store_true')
    parser.add_argument('--shots', nargs='+', type=int, choices=range(1, 14), default=range(1, 14))
    options = parser.parse_args(sys.argv[sys.argv.index('--') + 1:])
    options.output.mkdir(parents=True, exist_ok=True)
    for shot in options.shots:
        render(shot, options)


if __name__ == '__main__':
    main()
