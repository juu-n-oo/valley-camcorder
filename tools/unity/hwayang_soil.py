"""Bake seamless earth in Blender. Optional -- directory for preview bakes."""
import sys
from pathlib import Path
import bpy
import numpy as np

out = (Path(sys.argv[sys.argv.index('--') + 1]) if '--' in sys.argv
       else Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Source/Textures')
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
N = 512
rng = np.random.default_rng(29035)
freq = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.rfftfreq(N))


def layer(scale):
    wave = np.fft.rfft2(rng.normal(size=(N, N)))
    field = np.fft.irfft2(wave * np.exp(-((freq * scale) ** 2)))
    return (field - field.mean()) / field.std()


def bake(name, base, count):
    # Periodic granular substrate and clumps. All offsets wrap across all edges.
    dust = layer(1)
    clods = layer(7)
    moisture = layer(51)
    level = dust * 13 + layer(3) * 9 + clods * 7 + layer(18) * 6 + moisture * 4
    rgb = np.array(base) + level[:, :, None] * [1.0, .96, .88]
    rgb += layer(22)[:, :, None] * [3., .6, -2.]
    for _ in range(count):
        y, x = rng.integers(N, size=2)
        if moisture[y, x] + clods[y, x] < -1.4:
            continue
        radius = 1 + 7 * rng.random() ** 4
        k = int(radius + 3)
        j, i = np.mgrid[-k:k+1, -k:k+1]
        angle = rng.uniform(0, 6.283)
        c, s = np.cos(angle), np.sin(angle)
        u = (i*c + j*s) / radius
        v = (j*c - i*s) / (radius * rng.uniform(.34, .95))
        idx = (y+j) % N, (x+i) % N
        rough = dust[idx]
        dist = np.hypot(u, v) + .12 * np.sin(4*u + 2*v + angle) + .06 * rough
        edge = np.clip((1.06-dist) * radius, 0, 1)
        shadow = np.exp(-3 * (dist-1)**2)
        grain = rng.uniform(-25, 47) + 9 * rough + 13 * v - 8 * u
        rock = np.array(base) * [.98, 1., 1.08] + grain[:, :, None]
        rgb[idx] = rgb[idx] * ((1-edge)*(1-.32*shadow))[:, :, None] + rock * edge[:, :, None]
    tex = bpy.data.images.new(name, width=N, height=N, alpha=False)
    rgba = np.ones((N, N, 4), dtype=np.float32)
    rgba[:, :, :3] = np.clip(rgb / 255., 0., 1.)
    tex.pixels.foreach_set(rgba.ravel())
    tex.filepath_raw = str(out / (name+'.png'))
    tex.file_format = 'PNG'
    tex.save()


bake('Gravel', [122, 105, 84], 3400)
bake('ForestFloor', [87, 75, 58], 2100)
