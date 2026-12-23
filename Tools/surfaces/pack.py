"""Pack CC0 Poly Haven maps into one detail texture per surface for Jobsite/Surface.
R = brightness variation around 0.5, G = roughness, BA = tangent normal xy. Also synthesises galvanised zinc, moulded
plastic and woven cloth. Usage: python -I pack.py <folder with *_diff/_nor/_rough.jpg> <out folder>"""
import os, sys
import numpy as np
from PIL import Image, ImageFilter

SRC, OUT = sys.argv[1], sys.argv[2]
N = 1024

def load(name, kind, mode):
    return np.asarray(Image.open(os.path.join(SRC, f"{name}_{kind}.jpg")).convert(mode).resize((N, N), Image.LANCZOS), np.float32) / 255

def blur(a, r):                       # wraps, so tiles stay seamless
    f = np.fft.fft2(a); k = np.exp(-2 * (np.pi * r) ** 2 * (np.fft.fftfreq(N)[:, None] ** 2 + np.fft.fftfreq(N)[None] ** 2))
    return np.fft.ifft2(f * k).real

def save(name, var, rough, nx, ny):
    px = np.stack([var, rough, nx * .5 + .5, ny * .5 + .5], -1)
    Image.fromarray((np.clip(px, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"T_Surf_{name}.png"), optimize=True)
    print(name, "var", round(float(var.mean()), 3), round(float(var.std()), 3), "rough", round(float(rough.mean()), 3))

def pack(name, src, gain=1.0, keep=0.5):
    lum = load(src, "diff", "L"); wide = blur(lum, 90)
    flat = lum - wide * (1 - keep) - lum.mean() * keep          # drop part of the large blotches: they reveal tiling
    var = .5 + flat * gain / max(.06, 2 * lum.mean())
    n = load(src, "nor", "RGB") * 2 - 1
    save(name, var, load(src, "rough", "L"), n[..., 0], n[..., 1])

def relief(h, strength):
    return (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * strength, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength

def noise(rng, r):
    a = blur(rng.standard_normal((N, N)).astype(np.float32), r); return (a - a.mean()) / a.std()

pack("Paint", "green_metal_rust", 1.1); pack("Plate", "blue_metal_plate", .9); pack("Rust", "rusty_metal_02", .9)
pack("Concrete", "brushed_concrete", 1.15); pack("ConcreteWall", "concrete_wall_008", 1.1); pack("Corrugated", "corrugated_iron_03", 1.1)
pack("Tread", "metal_plate", .8); pack("Timber", "rough_wood", .9); pack("Planks", "wood_planks_grey", .9); pack("Plywood", "plywood", 1.1); pack("Soil", "excavated_soil_wall", 1.2)

rng = np.random.default_rng(7)
# Zinc spangle: nearest-seed cells (on a torus), each with its own tone and gloss.
pts = rng.random((420, 2)) * N; tone = rng.random(420); yy, xx = np.mgrid[0:N, 0:N].astype(np.float32); best = np.full((N, N), 1e9, np.float32); idx = np.zeros((N, N), np.int32)
for i, (px, py) in enumerate(pts):
    dx = np.abs(xx - px); dx = np.minimum(dx, N - dx); dy = np.abs(yy - py); dy = np.minimum(dy, N - dy); d = dx * dx * .7 + dy * dy
    m = d < best; best[m] = d[m]; idx[m] = i
cell = blur(tone[idx].astype(np.float32), 1.2); g = noise(rng, 1.0); nx, ny = relief(noise(rng, 5) * .5 + g * .12, .10)
save("Galvanized", .5 + (cell - .5) * .16 + noise(rng, 40) * .03, .42 + (cell - .5) * .22 + g * .02, nx, ny)
# Moulded plastic: fine orange peel with scuffs.
h = noise(rng, 3.2); s = np.zeros((N, N), np.float32)
for _ in range(260):
    x, y, a, l = rng.random() * N, rng.random() * N, rng.random() * np.pi, rng.integers(20, 150); t = np.arange(l)
    s[(y + np.sin(a) * t).astype(int) % N, (x + np.cos(a) * t).astype(int) % N] = 1
s = blur(s, .8); nx, ny = relief(h * .3 - s * 2, .09)
save("Plastic", .5 + noise(rng, 60) * .025 + s * .25, .46 + s * .5 + noise(rng, 30) * .035, nx, ny)
# Woven cloth.
u, v = xx * 2 * np.pi * 96 / N, yy * 2 * np.pi * 96 / N; w = np.maximum(np.sin(u) * (np.sin(v / 2) > 0), np.sin(v) * (np.sin(u / 2) > 0)); nx, ny = relief(w * .5 + noise(rng, 14) * .9, .16)
save("Cloth", .5 + w * .07 + noise(rng, 25) * .05, .88 + w * .05, nx, ny)
