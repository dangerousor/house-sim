import argparse
from pathlib import Path
from struct import pack
from zlib import compress, crc32

import numpy as np


PROJECT = Path(__file__).resolve().parents[1] / 'HouseSim'
SIZE = 1024
ROW, COLUMN = np.indices((SIZE, SIZE), dtype=np.float32)
FREQ_ROW = np.fft.fftfreq(SIZE).astype(np.float32)[:, None]
FREQ_COLUMN = np.fft.rfftfreq(SIZE).astype(np.float32)


def smooth(start, end, value):
    fraction = np.clip((value - start) / (end - start), 0, 1)
    return fraction * fraction * (3 - 2 * fraction)


def periodic_delta(coordinate, center):
    return (coordinate - center + SIZE / 2) % SIZE - SIZE / 2


def warp_rows(field, rows):
    lower = np.floor(rows).astype(np.int32)
    fraction = rows - lower
    columns = np.arange(SIZE)
    return field[lower % SIZE, columns] * (1 - fraction) + field[(lower + 1) % SIZE, columns] * fraction


class Fields:
    def __init__(self, seed):
        self.random = np.random.default_rng(seed)

    def noise(self, width, height=None):
        if height is None:
            height = width
        spectrum = np.fft.rfft2(self.random.standard_normal(ROW.shape, dtype=np.float32))
        distance = (width * FREQ_COLUMN) ** 2 + (height * FREQ_ROW) ** 2
        spectrum *= np.exp(-2 * np.pi ** 2 * distance)
        spectrum[0, 0] = 0
        field = np.fft.irfft2(spectrum)
        return field / field.std()

    def flecks(self, count, width, height):
        def scatter(span):
            extent = int(np.ceil(span + 0.5))
            centers = self.random.integers(SIZE, size=(count, 1, 1))
            offsets = np.arange(-extent, extent + 1)
            radii = self.random.uniform(0.45, 1, centers.shape) * span
            distances = (offsets + self.random.uniform(-0.5, 0.5, centers.shape)) / radii
            return (centers + offsets) % SIZE, distances

        columns, across = scatter(width)
        rows, down = scatter(height)
        radial = across ** 2 + down.transpose(0, 2, 1) ** 2
        opacity = self.random.uniform(0.45, 1, (count, 1, 1))
        marks = np.zeros_like(ROW)
        np.maximum.at(marks, (rows.transpose(0, 2, 1), columns), opacity * smooth(1.4, 0.15, radial))
        return marks


def mineral_color(palette, lightness, warmth):
    return np.stack((palette[0] + lightness + warmth,
                     palette[1] + lightness + 0.3 * warmth,
                     palette[2] + lightness - 0.85 * warmth), axis=-1)


def concrete():
    fields = Fields(4629)
    noise = fields.noise
    sand = noise(0.48)
    grit = noise(1.15)
    paste = noise(4) + 0.44 * grit + 0.7 * noise(13)
    casting = noise(22, 85) + 0.55 * noise(6, 45) + 0.25 * noise(1.1, 16)
    bleed = noise(54, 117) + 0.32 * casting + 0.11 * paste
    residue = smooth(0.86, 1.34, bleed)
    salts = np.exp(-((bleed - 1.08) / 0.19) ** 2)
    density = smooth(-1.6, 1.6, noise(32) + 0.35 * paste)
    bubbles = fields.flecks(3400, 2.2, 2.2) + fields.flecks(195, 5.3, 4.6)
    pinholes = smooth(1.85, 3.25, grit + 0.52 * sand + 0.6 * density)
    pits = np.clip(bubbles * (0.44 + density + 0.17 * grit + 0.12 * sand) + 0.54 * pinholes, 0, 1)
    lime = fields.flecks(2400, 1.8, 1.6) + smooth(1.7, 2.6, paste) * 0.4
    runs = smooth(1.05, 2.35, noise(1.9, 65) + 0.28 * noise(0.8, 13)) * (0.42 + residue)

    tone = 2.4 * casting + 1.8 * paste + 2.2 * sand + 1.6 * grit
    tone += 2 * noise(68) - 5 * residue + 4 * salts - 41 * pits + 14 * lime - 6.5 * runs
    base = mineral_color((163, 168, 171), tone, 1.2 * noise(29) + 1.7 * residue)
    height_mm = 0.32 * casting + 0.17 * paste + 0.092 * sand + 0.12 * grit - 1.85 * pits
    smoothness = 0.235 + 0.023 * casting + 0.035 * residue - 0.15 * pits - 0.018 * paste + 0.012 * sand
    smoothness += 0.028 * runs
    return base, height_mm, smoothness


def trowel_passes(fields):
    strokes = np.zeros_like(ROW)
    drag = np.zeros_like(ROW)
    jitter = fields.noise(2) * 0.31 + fields.noise(11) * 0.65
    for index in range(14):
        center_u, center_v = fields.random.uniform(0, SIZE, 2)
        angle = fields.random.uniform(-np.pi, np.pi)
        offset_u = periodic_delta(COLUMN, center_u)
        offset_v = periodic_delta(ROW, center_v)
        along = offset_u * np.cos(angle) + offset_v * np.sin(angle)
        across = offset_v * np.cos(angle) - offset_u * np.sin(angle)
        arc = across + along ** 2 / fields.random.uniform(590, 1550) + jitter
        pressure = smooth(280, 45, np.abs(along)) * smooth(65, 18, np.abs(arc))
        tracks = np.interp(arc, np.arange(-66, 67, 2), fields.random.normal(size=67))
        strokes += pressure * (tracks + 1.4 * np.exp(-((arc - 21) / 1.65) ** 2))
        drag += pressure
    return strokes, np.clip(drag, 0, 1)


def screed():
    fields = Fields(7423)
    noise = fields.noise
    sand = noise(0.48)
    grit = noise(1.25)
    mortar = noise(3.5) + 0.65 * noise(9) + 0.4 * grit
    strokes, wear = trowel_passes(fields)
    water = noise(75) + 0.32 * noise(28) + 0.12 * noise(6) + 0.055 * mortar
    stain = smooth(0.76, 1.18, water)
    edge = np.exp(-((water - 0.94) / 0.16) ** 2)
    exposed = smooth(-1, 1.4, noise(18) + 0.5 * mortar + 0.4 * wear)
    chips = fields.flecks(8400, 3.2, 2.7) + fields.flecks(530, 5.1, 4.3)
    aggregate = np.clip(chips * (0.58 + 0.62 * exposed + 0.16 * grit), 0, 1)
    quartz = np.minimum(1, fields.flecks(22000, 1.7, 1.5) + smooth(1.2, 2.7, sand) * exposed)
    pores = smooth(1.6, 3.1, -grit - 0.67 * sand + 0.28 * mortar) * (1 - 0.52 * wear)

    tone = 2.3 * sand + 1.8 * grit + 2.2 * mortar + 2.2 * noise(27)
    tone += 4.3 * strokes + 3.5 * wear - 8 * stain + 5 * edge
    tone += 18 * quartz - 25 * pores + 30 * aggregate * np.tanh(noise(2.1) - 0.32)
    base = mineral_color((138, 139, 137), tone, 1.45 * noise(16) + 7 * aggregate + 1.6 * stain)
    height_mm = (0.17 * sand + 0.19 * grit + 0.24 * mortar) * (1 - 0.33 * wear)
    height_mm += 0.23 * strokes + 0.74 * aggregate + 0.38 * quartz - 0.98 * pores
    smoothness = 0.16 + 0.065 * wear + 0.026 * stain + 0.115 * aggregate - 0.1 * pores + 0.023 * grit
    return base, height_mm, smoothness


def oak():
    fields = Fields(9158)
    noise = fields.noise
    grain = ROW + 6 * noise(131, 78) + 1.3 * noise(48, 23) + 0.38 * noise(11, 6)
    knots = np.zeros_like(ROW)
    branches = [(183, 312, 6, 3.6, -0.16), (688, 727, 5, 2.4, 0.24),
                (741, 745, 3, 3.2, 0.12), (534, 91, 4, 4.3, -0.25)]
    for center_u, center_v, radius, aspect, slant in branches:
        along = periodic_delta(COLUMN, center_u) / (aspect * radius)
        across = periodic_delta(grain, center_v) / radius + slant * along
        distance = np.hypot(along, across)
        grain -= radius * 1.24 * across * np.exp(-0.16 * distance ** 2)
        rim = distance + 0.34 * np.abs(along * across) + slant * along
        core = smooth(0.23, 0, np.abs(across + slant * along)) * smooth(1.6, 0.1, np.abs(along))
        knots += 0.76 * smooth(1.07, 0.06, rim) + 0.38 * core + 0.16 * np.exp(-((rim - 1.18) / 0.19) ** 2)

    earlywood = np.zeros_like(ROW)
    variation = np.zeros_like(ROW)
    fiber_path = grain.copy()
    drift = 1.7 * noise(65, 23) + 0.34 * noise(16, 6)
    for axis, depth, taper in [(163, 74, 16), (498, 30, 8), (848, 68, 12)]:
        offset = periodic_delta(grain, axis)
        thickness = depth + taper * noise(166, 125)
        radial = np.hypot(offset, thickness) + drift
        direction = offset / np.hypot(offset, depth * 0.58)
        fiber_path += direction * smooth(185, 100, np.abs(offset)) * (radial - np.hypot(offset, depth))
        radii = np.cumsum(fields.random.uniform(5.2, 12.8, 96))
        phase = np.interp(radial, radii, np.arange(len(radii)))
        weight = smooth(184, 146, np.abs(offset)) * (0.23 + 0.77 * np.abs(direction))
        earlywood += weight * np.exp(-((phase % 1 - 0.43) / 0.165) ** 2)
        variation += weight * np.interp(radial, radii, fields.random.normal(size=len(radii)))

    fibers = warp_rows(noise(18, 0.43) + 0.65 * noise(4, 0.36), fiber_path)
    streaks = warp_rows(noise(89, 2.4) + 0.58 * noise(40, 0.84), fiber_path)
    pores = smooth(0.54, 2.25, fibers) * (0.32 + 0.95 * earlywood)
    rays = warp_rows(fields.flecks(1100, 12, 1.85), fiber_path)
    fine_grain = noise(0.54)
    tone = 3.7 * variation + 3 * streaks + 3.8 * noise(138, 20) + 1.5 * fine_grain
    tone -= 14.5 * earlywood + 2.5 * fibers + 26 * pores + 66 * knots
    tone += 17 * rays
    warmth = 2.8 * noise(132, 21) + 1.25 * streaks - 5 * rays
    base = np.stack((217 + 0.82 * tone + warmth, 183 + tone, 141 + 1.06 * tone - warmth), axis=-1)
    height_mm = 0.028 * streaks - 0.035 * fibers - 0.072 * earlywood - 0.16 * pores - 0.17 * knots
    height_mm += 0.012 * fine_grain + 0.026 * rays
    smoothness = 0.415 - 0.06 * earlywood - 0.124 * pores + 0.021 * streaks + 0.022 * rays + 0.011 * fine_grain
    return base, height_mm, smoothness


def tangent_normal(height_mm, width_mm):
    spacing_mm = width_mm / SIZE
    slope_u = (np.roll(height_mm, -1, axis=1) - np.roll(height_mm, 1, axis=1)) / (2 * spacing_mm)
    slope_down = (np.roll(height_mm, -1, axis=0) - np.roll(height_mm, 1, axis=0)) / (2 * spacing_mm)
    normal = np.stack((-slope_u, slope_down, np.ones_like(height_mm)), axis=-1)
    return normal / np.linalg.norm(normal, axis=-1, keepdims=True)


def png_chunk(label, data):
    return pack('>I', len(data)) + label + data + pack('>I', crc32(label + data))


def write_png(path, values, srgb=False):
    pixels = np.clip(np.rint(values), 0, 255).astype(np.uint8)
    height, width, channels = pixels.shape
    header = pack('>IIBBBBB', width, height, 8, {3: 2, 4: 6}[channels], 0, 0, 0)
    data = b'\x89PNG\r\n\x1a\n' + png_chunk(b'IHDR', header)
    if srgb:
        data += png_chunk(b'sRGB', b'\x00')
    rows = np.ones((height, 1 + width * channels), dtype=np.uint8)
    filtered = rows[:, 1:].reshape(pixels.shape)
    filtered[:, 0] = pixels[:, 0]
    filtered[:, 1:] = pixels[:, 1:] - pixels[:, :-1]
    data += png_chunk(b'IDAT', compress(rows.tobytes())) + png_chunk(b'IEND', b'')
    with path.open('xb') as stream:
        stream.write(data)


def generate(folder, stem, material, width_mm):
    base, height_mm, smoothness = material()
    normal = tangent_normal(height_mm, width_mm)
    metal = np.zeros((SIZE, SIZE, 4), dtype=np.float32)
    metal[:, :, 3] = np.clip(smoothness, 0.04, 1)
    write_png(folder / f'{stem}_Base.png', base, srgb=True)
    write_png(folder / f'{stem}_Normal.png', (normal + 1) * 127.5)
    write_png(folder / f'{stem}_Metal.png', metal * 255)
    print(f'{stem}: {SIZE} x {SIZE}, {width_mm} mm')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=Path, default=PROJECT / 'Assets/HouseSim/Art/Apartment/Textures')
    folder = parser.parse_args().output.resolve()
    if PROJECT in folder.parents and (PROJECT / 'Temp/UnityLockfile').exists():
        raise RuntimeError('Close HouseSim before generating textures into the project.')
    if any(folder.glob('*.png')):
        raise FileExistsError('Choose an empty output folder for a fresh texture set.')
    folder.mkdir(parents=True, exist_ok=True)
    generate(folder, 'Concrete', concrete, 2000)
    generate(folder, 'Screed', screed, 2000)
    generate(folder, 'Oak', oak, 1000)
