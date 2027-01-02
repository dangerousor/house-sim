import argparse
import sys
from math import cos, pi, radians, sin, tau
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector


PROJECT = Path(__file__).resolve().parents[1] / 'HouseSim'
FINISHES = {
    'Oak': ((0.64, 0.425, 0.238), 0.41, 0.0),
    'Ceramic': ((0.91, 0.874, 0.794), 0.18, 0.0),
    'Steel': ((0.71, 0.735, 0.75), 0.215, 0.96),
    'Graphite': ((0.034, 0.039, 0.044), 0.36, 0.24),
    'Pipe': ((0.63, 0.645, 0.62), 0.33, 0.0),
    'Copper': ((0.78, 0.365, 0.168), 0.285, 0.88),
}
UP = Vector((0, 0, 1))
BACK = Vector((1, 0, 0))
ACROSS = Vector((0, 1, 0))


def make_materials():
    for name, (color, roughness, metal) in FINISHES.items():
        material = bpy.data.materials.new(name)
        material.diffuse_color = (*color, 1)
        material.roughness = roughness
        material.metallic = metal
        shader = material.node_tree.nodes.get('Principled BSDF')
        shader.inputs['Base Color'].default_value = (*color, 1)
        shader.inputs['Roughness'].default_value = roughness
        shader.inputs['Metallic'].default_value = metal


class Assembly:
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.surfaces = []
        self.normals = {}

    def face(self, indices, finish, smooth=True, grain=0):
        self.faces.append(tuple(indices))
        self.surfaces.append((finish, smooth, grain))

    def loft(self, finish, rings, closed=False, smooth=True):
        count = len(rings[0])
        rows = []
        for ring in rings:
            assert len(ring) == count
            start = len(self.vertices)
            self.vertices.extend(ring)
            rows.append(list(range(start, start + count)))
        if closed:
            rows.append(rows[0])
        else:
            self.face(reversed(rows[0]), finish, False)
            self.face(rows[-1], finish, False)
        for lower, upper in zip(rows, rows[1:]):
            for index in range(count):
                self.face((lower[index - 1], lower[index], upper[index], upper[index - 1]), finish, smooth)

    def turn(self, finish, origin, profile, axis=UP, sides=16, closed=False):
        center = Vector(origin)
        radial = axis.orthogonal().normalized()
        tangent = axis.cross(radial)
        directions = [radial * cos(angle) + tangent * sin(angle)
                      for angle in (tau * index / sides for index in range(sides))]
        self.loft(finish, [[center + axis * distance + direction * radius for direction in directions]
                           for distance, radius in profile], closed, sides > 8)

    def tube(self, finish, path, radius, reference, sides=16):
        points = [Vector(point) for point in path]
        tangents = [(end - start).normalized() for start, end in zip(points, points[1:])]
        rings = []
        for index, point in enumerate(points):
            axis = (tangents[max(index - 1, 0)] + tangents[min(index, len(tangents) - 1)]).normalized()
            tangent = axis.cross(reference).normalized()
            rings.append([point + radius * (reference * cos(angle) + tangent * sin(angle))
                          for angle in (tau * step / sides for step in range(sides))])
        self.loft(finish, rings)

    def board(self, low, high, radius=1.4, grain=0, finish='Oak', segments=2):
        minimum, maximum = Vector(low), Vector(high)
        size = maximum - minimum
        assert min(size) > 2 * radius
        shape = bmesh.new()
        bmesh.ops.create_cube(shape, size=1)
        for vertex in shape.verts:
            vertex.co = (minimum + maximum) * 0.5 + vertex.co * size
        if radius:
            bmesh.ops.bevel(shape, geom=list(shape.edges), offset=radius, segments=segments, profile=0.5)
        shape.verts.index_update()
        start = len(self.vertices)
        for vertex in shape.verts:
            self.vertices.append(vertex.co.copy())
            if segments > 1 and radius:
                nearest = Vector([min(upper - radius, max(lower + radius, value))
                                  for lower, upper, value in zip(minimum, maximum, vertex.co)])
                self.normals[start + vertex.index] = (vertex.co - nearest).normalized()
        for face in shape.faces:
            self.face((start + vertex.index for vertex in face.verts), finish, segments > 1 and radius > 0, grain)
        shape.free()

    def build(self, name, pivot_mm=(0, 0, 0), parent=None):
        pivot = Vector(pivot_mm)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([(Vector(point) - pivot) * 0.001 for point in self.vertices], [], self.faces)
        assert not mesh.validate(verbose=True)
        slots = [finish for finish in FINISHES if any(surface[0] == finish for surface in self.surfaces)]
        for finish in slots:
            mesh.materials.append(bpy.data.materials[finish])
        mapping = mesh.uv_layers.new(name='UVMap', do_init=False)
        normals = []
        for face, (finish, smooth, grain) in zip(mesh.polygons, self.surfaces):
            face.material_index = slots.index(finish)
            face.use_smooth = smooth
            major = max(range(3), key=lambda dimension: abs(face.normal[dimension]))
            along = grain if grain != major else 1 - grain
            across = 3 - major - along
            for loop in face.loop_indices:
                index = mesh.loops[loop].vertex_index
                point = self.vertices[index]
                mapping.uv[loop].vector = (0.5 + point[along] / 1000, point[across] / 1000)
                normals.append(self.normals.get(index, (0, 0, 0)))
        mesh.set_sharp_from_angle(angle=radians(52))
        mesh.normals_split_custom_set(normals)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.parent = parent
        obj.location = pivot * 0.001
        return obj


def rounded(half_depth, half_width, radius, steps=6, spans=1):
    points = []
    for index, (depth_sign, width_sign) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        center = Vector(((half_depth - radius) * depth_sign, (half_width - radius) * width_sign))
        for step in range(steps + 1):
            angle = (index + step / steps) * pi / 2
            points.append(center + radius * Vector((cos(angle), sin(angle))))
        end = points[-1]
        for step in range(1, spans):
            points.append(end - 2 * (step / spans) * Vector((center.x, 0) if index % 2 == 0 else (0, center.y)))
    return points


def basin(body):
    rings = []

    def ellipse(depth, width, height):
        rings.append([(215 + depth * cos(angle), width * sin(angle), height)
                      for angle in (tau * (index + 3) / 48 for index in range(48))])

    def section(center, depth, width, radius, height):
        rings.append([(center + point.x, point.y, height) for point in rounded(depth, width, radius, 6, 6)])

    ellipse(22, 22, 696)
    ellipse(54, 54, 696)
    ellipse(108, 213, 704)
    section(221, 134, 262, 110, 715)
    section(225, 153, 296, 88, 740)
    section(230, 163, 319, 70, 795)
    section(231, 165, 322, 69, 801)
    section(231, 171, 328, 68, 805)
    section(250, 245, 395, 19, 805)
    section(250, 248.5, 398.5, 22.5, 806.5)
    section(250, 250, 400, 24, 810)
    section(250, 250, 400, 24, 844)
    section(250, 249.54, 399.54, 23.54, 846.3)
    section(250, 248.24, 398.24, 22.24, 848.24)
    section(250, 246.3, 396.3, 20.3, 849.54)
    section(250, 244, 394, 18, 850)
    section(222, 173, 332, 70, 850)
    section(222, 168, 327, 65, 849.3)
    section(222, 163, 322, 60, 846.5)
    section(222, 160, 319, 57, 842)
    section(222.5, 157.5, 317, 55, 837)
    section(227.5, 138.5, 303, 56, 781)
    section(227, 135, 299, 60, 769)
    section(226, 129, 290, 70, 757)
    section(224, 120, 275, 85, 747)
    section(220.5, 108.5, 253, 103, 739)
    ellipse(91, 220, 733)
    ellipse(80, 174, 729)
    ellipse(55, 96, 723)
    ellipse(37, 37, 719)
    ellipse(34, 34, 718)
    ellipse(31, 31, 715)
    ellipse(22, 22, 715)
    body.loft('Ceramic', rings, closed=True)

    drain = (215, 0, 0)
    body.turn('Steel', drain, [(690, 21), (714, 21), (715, 30), (718, 34), (719, 33.5),
                               (719, 31), (718, 27), (714, 18), (690, 18)], sides=32, closed=True)
    body.turn('Graphite', drain, [(705, 18.5), (715, 18.5), (717, 24)], sides=20)
    body.turn('Steel', drain, [(714, 6), (720, 6), (720, 26), (721, 27.5), (723, 27.5),
                               (724, 27), (725, 25), (726, 17), (726.4, 6)], sides=32)

    wall_normal = Vector((-1, 0, 0.25)).normalized()
    wall_up = ACROSS.cross(wall_normal)
    overflow = Vector((373, 0, 809))
    for finish, profile in [('Steel', [(-0.6, 22, 6), (0.9, 22, 6), (1.7, 21, 5), (1.7, 19, 3), (0.2, 19, 3)]),
                            ('Graphite', [(-0.5, 19.5, 3.5), (0.6, 19.5, 3.5)])]:
        body.loft(finish, [[overflow + wall_normal * offset - ACROSS * point.x + wall_up * point.y
                            for point in rounded(width, height, height - 0.1, 4)]
                           for offset, width, height in profile], closed=finish == 'Steel')


def mixer(body):
    foot = (438, 0, 850)
    body.turn('Graphite', foot, [(-1, 29), (1.6, 29)], sides=28)
    body.turn('Steel', foot, [(1, 29), (1.6, 30), (3.8, 30), (5, 29.4), (6, 27.5), (6, 25),
                              (6.6, 24.5), (8, 24), (143, 24), (145, 23.8), (146, 23)], sides=32)
    body.turn('Graphite', foot, [(145, 22.6), (148, 22.6)], sides=28)
    body.turn('Steel', foot, [(147, 23), (148, 23.8), (150, 23.6), (154, 22.4),
                              (159, 19.5), (163, 16), (164, 14)], sides=32)
    body.turn('Graphite', foot, [(160, 17.6), (165, 17.6)], sides=24)
    body.turn('Steel', foot, [(162, 21), (163, 22), (178, 22), (180, 21.6),
                              (181, 20.5), (181.5, 18)], sides=32)

    def blade(sections):
        body.loft('Steel', [[(depth, point.x, level + point.y) for point in rounded(width, height, edge, 4)]
                            for depth, level, width, height, edge in sections])

    blade([(252, 984, 11, 6, 4), (252.6, 984, 14, 7.4, 5), (254, 983.9, 16, 8.3, 5.5),
           (256, 983.7, 17.5, 8.8, 6), (260, 983.4, 18.5, 9, 6.2), (274, 982.4, 18.5, 9, 6.2),
           (391, 972, 18, 10.5, 7), (405, 970, 18.5, 11.4, 7), (414, 968, 19.2, 13, 8),
           (422, 965, 20, 15.5, 9), (432, 958, 22, 22, 11)])
    outlet = (273, 0, 974)
    flow = Vector((-0.08, 0, -1)).normalized()
    body.turn('Graphite', outlet, [(-2, 12), (1.9, 12)], flow)
    body.turn('Steel', outlet, [(1.4, 12.1), (2, 12.6), (6.4, 12.6), (7.2, 12),
                                (7.2, 10.8), (6.8, 10.3), (2, 10.3)], flow, 20, True)
    body.turn('Graphite', outlet, [(0, 10.5), (5.6, 10.5)], flow)
    for radius in (3, 6, 9):
        body.turn('Steel', outlet, [(5.4, radius), (5.9, radius), (5.9, radius - 0.5),
                                    (5.4, radius - 0.5)], flow, 16, True)
    blade([(330, 1038, 10, 2, 1.8), (330.7, 1038, 12.6, 3.1, 2.5), (333, 1037.9, 14, 3.9, 3.2),
           (338, 1037.5, 14.5, 4, 3.5), (397, 1030, 13, 4.5, 3.6), (414, 1027.5, 14, 5.5, 4),
           (424, 1025, 16, 6.5, 4.5), (438, 1023.5, 17, 7.5, 5)])
    for sign, finish in ((-1, 'Graphite'), (1, 'Copper')):
        body.turn(finish, (343, sign * 5, 1040.9), [(-0.8, 1.65), (0.15, 1.65), (0.3, 1.45)],
                  Vector((0.12, 0, 1)).normalized(), 12)


def fastener(part, center, axis):
    part.turn('Steel', center, [(-0.5, 4.4), (1, 4.4), (1.9, 3.3)], axis, 10)
    part.turn('Graphite', center, [(1.5, 1.8), (2, 1.8)], axis, 6)


def cabinet(body):
    for sign in (-1, 1):
        side = sign * 383.5
        body.board((64, side - 9.5, 270), (500, side + 9.5, 805), 2.1, segments=3)
        support = sign * 309
        body.board((372, support - 17, 265), (499, support + 17, 270), 1, finish='Steel', segments=1)
        body.board((494, support - 17, 192), (500, support + 17, 265), 1, finish='Steel', segments=1)
        fastener(body, (394, support, 265), -UP)
        for height in (209, 245):
            fastener(body, (494, support, height), -BACK)
    body.board((65, -374, 516), (87, 374, 533), 1.5, grain=1)
    body.board((479, -374, 714), (495, 374, 803), grain=1)
    shelf = [[(237 + point.x, point.y, height) for point in rounded(depth, width, 3, 3, 3)]
             for depth, width, height in [(171, 372, 270), (173, 374, 272), (173, 374, 286), (171, 372, 288)]]
    for height in (288, 270):
        shelf.append([(215 + 28 * cos(angle), 28 * sin(angle), height)
                      for angle in (tau * (index + 1.5) / 24 for index in range(24))])
    body.loft('Oak', shelf, closed=True, smooth=False)
    body.turn('Graphite', (215, 0, 0), [(265, 33), (268, 36), (270.5, 36), (270.5, 21), (265, 21)], closed=True)


def pull(tray, height):
    for side in (-108, 108):
        mount = (0, side, height)
        tray.turn('Graphite', mount, [(38.4, 9), (40.2, 9)], BACK, 12)
        tray.turn('Steel', mount, [(8, 5.8), (14, 5.8), (16, 5.2), (34, 5.2), (36, 6),
                                   (36.5, 8.2), (37.2, 8.9), (39, 8.9)], BACK, 12)
    end = [(133, 7.5), (133.5, 7.2), (134.2, 7.2), (134.7, 7.5), (137, 7.5), (137.7, 7.2), (138, 6.5)]
    tray.turn('Steel', (7.5, 0, height), [(-depth, radius) for depth, radius in reversed(end)] + end, ACROSS, 16)


def drawer(body, bottom, top, floor, rim):
    tray = Assembly()
    tray.board((40, -391, bottom), (61, 391, top), 2.6, grain=1, segments=3)
    pull(tray, top - 58)
    tray.board((61, -333, floor), (153, 333, floor + 12), grain=1)
    tray.board((141, -72, floor + 12), (153, 72, rim - 18), grain=1)
    for sign in (-1, 1):
        def strip(part, near, far, inside, outside, low, high, finish='Oak', bevel=1.1, grain=0):
            center = sign * (outside + inside) * 0.5
            half = (outside - inside) * 0.5
            part.board((near, center - half, low), (far, center + half, high), bevel, grain, finish,
                       2 if finish == 'Oak' else 1)

        strip(tray, 153, 411, 60, 333, floor, floor + 12)
        strip(tray, 153, 411, 60, 72, floor + 12, rim - 18)
        strip(tray, 61, 411, 333, 349, floor, rim)
        strip(tray, 397, 411, 72, 333, floor + 12, rim - 9, grain=1)
        strip(body, 69, 433, 365, 374, floor + 5, floor + 51, 'Graphite')
        strip(tray, 67, 407, 349, 362, floor + 7, floor + 49, 'Steel')
        for offset in (11, 42):
            strip(tray, 71, 403, 362, 363, floor + offset, floor + offset + 3, 'Graphite', 0.35)
        for depth in (90, 207, 368):
            fastener(tray, (depth, 362 * sign, floor + 28), ACROSS * sign)
    return tray


def escutcheon(body, side, height, radius):
    center = (500, side, height)
    body.turn('Graphite', center, [(0, radius), (2, radius)], -BACK)
    body.turn('Steel', center, [(1.5, radius), (3, radius), (5, radius - 1), (8, radius - 6),
                                (9, radius - 10), (9, radius - 13), (10, radius - 14),
                                (13, radius - 14), (14, radius - 15)], -BACK, 24)


def waste(body):
    riser = (215, 0, 0)
    body.turn('Graphite', riser, [(688, 31), (693, 34), (696, 34)])
    body.turn('Steel', riser, [(666, 21), (683, 21), (685, 30), (689, 30), (690, 28)])
    body.turn('Steel', riser, [(668, 26), (671, 29), (681, 29), (684, 26)], sides=8)
    body.turn('Pipe', riser, [(214, 20), (631, 20), (636, 23), (658, 23), (662, 19), (678, 19)])
    for level in (216, 642):
        body.turn('Graphite', (215, 0, level), [(-2, 22), (3, 22)])
        body.turn('Pipe', (215, 0, level), [(0, 24), (2, 27), (16, 27), (18, 24)], sides=12)
        body.turn('Steel', (215, 0, level), [(17, 23), (18, 24), (21, 24), (22, 22)])
    path = [(215, 0, 218)]
    path.extend((269 - 54 * cos(angle), 0, 170 - 54 * sin(angle))
                for angle in (pi * step / 16 for step in range(17)))
    path.extend((362 - 39 * cos(angle), 0, 176 + 39 * sin(angle))
                for angle in (pi * step / 16 for step in range(9)))
    path.append((491, 0, 215))
    body.tube('Pipe', path, 20.5, ACROSS)
    outlet = (0, 0, 215)
    body.turn('Pipe', outlet, [(369, 20), (376, 24), (408, 24), (412, 21), (488, 21)], BACK)
    body.turn('Pipe', outlet, [(382, 24), (385, 28), (401, 28), (404, 24)], BACK, 12)
    body.turn('Graphite', outlet, [(404, 24.5), (407, 24.5)], BACK)
    escutcheon(body, 0, 215, 41)


def valve(body, sign):
    side = 157 * sign
    center = (500, side, 172)
    escutcheon(body, side, 172, 32)
    body.turn('Copper', center, [(12, 12), (36, 12)], -BACK)
    body.turn('Steel', center, [(17, 14), (19, 16), (29, 16), (31, 14)], -BACK, 6)
    body.turn('Steel', center, [(32, 12), (37, 14), (66, 14), (70, 13), (72, 10), (78, 10)], -BACK)
    body.turn('Copper', center, [(73, 11), (75, 12), (82, 12), (84, 10)], -BACK, 8)
    body.turn('Graphite', center, [(80, 8), (85, 8), (86, 14), (88, 15.5), (98, 15.5),
                                  (100, 14), (100, 11), (99, 10)], -BACK)
    body.turn('Steel', center, [(99, 8), (100, 9), (101, 8)], -BACK, 16)
    body.board((398.4, side - 5, 171), (399.5, side + 5, 173), 0.25, finish='Graphite', segments=1)
    for direction in (-1, 1):
        lever = side + direction * 18
        body.board((402, lever - 9, 167.5), (414, lever + 9, 176.5), 2.6, finish='Graphite')
    stem = (447, side, 172)
    body.turn('Steel', stem, [(8, 11), (19, 11), (21, 13), (24, 13), (25, 10)])
    body.turn('Copper', stem, [(24, 11), (26, 14), (38, 14), (40, 11)], sides=6)
    body.turn('Copper', stem, [(38, 8), (159, 8)])
    body.turn('Steel', stem, [(41, 10), (42, 11), (45, 11), (46, 9), (49, 9)], sides=16)
    body.turn('Steel', stem, [(142, 10), (144, 13), (158, 13), (161, 10)], sides=6)
    body.turn('Graphite', stem, [(159, 9), (164, 9)], sides=16)
    body.tube('Steel', [(447, side, 335), (447, side, 431), (447, 151 * sign, 473),
                        (447, 126 * sign, 524), (447, 45 * sign, 635), (447, 18 * sign, 690),
                        (447, 10 * sign, 723), (447, 10 * sign, 800)], 6.5, BACK, 12)
    body.turn('Steel', (447, sign * 10, 0), [(780, 8), (783, 10), (801, 10), (805, 8)], sides=8)


def export(output):
    if not bpy.app.background or bpy.data.filepath:
        raise RuntimeError('Run with Blender --background --factory-startup --python ArtSource/ApartmentVanity.py')
    if PROJECT in output.parents and (PROJECT / 'Temp/UnityLockfile').exists():
        raise RuntimeError('Close HouseSim before exporting into the project.')
    if output.exists():
        raise FileExistsError(output)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    make_materials()
    body = Assembly()
    cabinet(body)
    basin(body)
    mixer(body)
    waste(body)
    for sign in (-1, 1):
        valve(body, sign)
    lower = drawer(body, 270, 522, 304, 476)
    upper = drawer(body, 527, 801, 550, 676)
    root = body.build('Vanity')
    lower.build('DrawerLower', (40, 0, 396), root)
    upper.build('DrawerUpper', (40, 0, 664), root)
    bpy.context.view_layer.update()
    output.parent.mkdir(parents=True, exist_ok=True)
    result = bpy.ops.export_scene.fbx(filepath=str(output), object_types={'MESH'},
                                      apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                                      axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF',
                                      use_triangles=True, bake_anim=False, embed_textures=False)
    if result != {'FINISHED'}:
        raise RuntimeError(result)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=Path, default=PROJECT / 'Assets/HouseSim/Art/Apartment/Models')
    options = parser.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
    export(options.output.resolve() / 'Vanity.fbx')
