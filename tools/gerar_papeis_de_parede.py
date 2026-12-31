#!/usr/bin/env python3
"""Gera os papéis de parede originais do Nexo Themes (3840 x 2160) por fórmulas, sem imagens de terceiros.

Uso: python3 tools/gerar_papeis_de_parede.py assets/wallpapers [nome ...]
Requer numpy e Pillow.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 3840, 2160


def hexc(s):
    return np.array([int(s[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255


def grid():
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    return x / W, y / H


def smooth(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(seed, cells, octaves=4, gain=0.5):
    """Ruído suave por interpolação bicúbica de grades aleatórias, normalizado em 0..1."""
    rng = np.random.default_rng(seed)
    out, amp = np.zeros((H, W), np.float32), 1.0
    cx, cy = cells
    for _ in range(octaves):
        g = Image.fromarray(rng.random((max(2, int(cy)), max(2, int(cx)))).astype(np.float32))
        out += amp * np.asarray(g.resize((W, H), Image.BICUBIC))
        amp *= gain
        cx, cy = cx * 2, cy * 2
    out -= out.min()
    return out / out.max()


def ramp(v, stops):
    pos = [s[0] for s in stops]
    cols = np.stack([hexc(s[1]) for s in stops])
    return np.stack([np.interp(v, pos, cols[:, c]) for c in range(3)], -1).astype(np.float32)


def mix(img, color, a):
    c = hexc(color) if isinstance(color, str) else color
    return img + (c - img) * a[..., None]


def add(img, color, a):
    return img + hexc(color) * a[..., None]


def finish(img, seed, grain=0.012):
    """Granulação leve: evita faixas visíveis nos degradês escuros."""
    rng = np.random.default_rng(seed)
    img = img + (rng.random((H, W, 1), np.float32) - 0.5) * grain * 2
    return Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8))


def layer(draw_fn, blur=0, scale=1):
    im = Image.new("L", (W // scale, H // scale), 0)
    draw_fn(ImageDraw.Draw(im), 1 / scale)
    if blur:
        im = im.filter(ImageFilter.GaussianBlur(blur / scale))
    if scale != 1:
        im = im.resize((W, H), Image.BICUBIC)
    return np.asarray(im, np.float32) / 255


def dunes(x, y, seed, layers, base, step, amp, colors, rim, rim_a, soft=0.10):
    """Camadas sobrepostas de relevo com luz na crista."""
    rng = np.random.default_rng(seed)
    img = None
    for i in range(layers):
        f1, f2, p1, p2 = rng.uniform(0.6, 1.4), rng.uniform(1.6, 3.0), rng.uniform(0, 6.3), rng.uniform(0, 6.3)
        crest = base + i * step + amp * (np.sin(x * 6.283 * f1 + p1) * 0.7 + np.sin(x * 6.283 * f2 + p2) * 0.3)
        yield crest, colors[min(i, len(colors) - 1)], rim, rim_a, soft


def paint_dunes(img, x, y, **k):
    for crest, col, rim, rim_a, soft in dunes(x, y, **k):
        d = y - crest
        m = smooth(0, 0.0008, d)
        body = np.clip(1 - d / 0.55, 0.45, 1)[..., None]
        img = img * (1 - m[..., None]) + hexc(col) * body * m[..., None]
        img = add(img, rim, m * np.exp(-np.maximum(d, 0) / soft) * rim_a)
        img = add(img, rim, m * np.exp(-np.maximum(d, 0) / 0.0022) * rim_a * 1.6)
    return img


def midnight():
    x, y = grid()
    img = ramp(np.clip(y * 1.1, 0, 1), [(0, "#04070e"), (0.55, "#0a1428"), (1, "#101f3d")])
    img = add(img, "#2f62c4", np.exp(-(((x - 0.72) / 0.36) ** 2 + ((y - 0.46) / 0.24) ** 2)) * 0.28)
    rng = np.random.default_rng(7)

    def stars(d, k):
        for _ in range(520):
            sx, sy, r = rng.random() * W, (rng.random() ** 1.5) * H * 0.6, rng.choice([1.2, 1.7, 2.6], p=[.6, .3, .1])
            d.ellipse([sx - r, sy - r, sx + r, sy + r], fill=int(rng.uniform(50, 210)))
    img = add(img, "#bcd4ff", layer(stars) * 0.8)
    return paint_dunes(img, x, y, seed=5, layers=6, base=0.50, step=0.085, amp=0.055,
                       colors=["#12264c", "#0f2042", "#0c1a37", "#09142b", "#070f20", "#050a16"], rim="#4f86e8", rim_a=0.16)


def carbon():
    x, y = grid()
    px, py = x * W, y * H
    t = 60.0
    u, v = (px + py) / t, (px - py) / t
    cell = (np.floor(u) + np.floor(v)) % 2
    fu, fv = u % 1, v % 1
    thread = np.where(cell == 0, 0.5 + 0.5 * np.cos((fu - 0.5) * 3.1416 * 1.0) * (0.75 + 0.25 * np.cos(fv * 25.1)),
                      0.38 + 0.42 * np.cos((fv - 0.5) * 3.1416) * (0.75 + 0.25 * np.cos(fu * 25.1)))
    light = np.exp(-(((x - 0.28) / 0.55) ** 2 + ((y - 0.12) / 0.62) ** 2)) * 1.0 + 0.16
    img = ramp(np.clip(thread * light * 0.55, 0, 1), [(0, "#0b0c0e"), (0.35, "#2a2d32"), (1, "#8d949e")])
    band = (y - (0.96 - x * 0.62))
    m = smooth(0, 0.001, band)
    brushed = noise(3, (3, 700), 2, 0.6)
    metal = ramp(np.clip(0.30 + 0.25 * brushed + 0.35 * np.exp(-((band - 0.12) / 0.12) ** 2), 0, 1), [(0, "#17191c"), (0.5, "#43484f"), (1, "#aeb5be")])
    img = img * (1 - m[..., None]) + metal * 0.82 * m[..., None]
    img = add(img, "#e6eaf0", np.exp(-(band / 0.0014) ** 2) * 0.75)
    img = img * (1 - np.exp(-np.clip(-band, 0, 1) / 0.03) * (1 - m) * 0.6)[..., None]
    return img


def cyber():
    x, y = grid()
    img = ramp(y, [(0, "#020503"), (0.55, "#04110a"), (1, "#010302")])
    rng = np.random.default_rng(21)
    step = 60

    def traces(width, val):
        r = np.random.default_rng(21)

        def f(d, k):
            for _ in range(150):
                px, py = int(r.integers(0, W // step)) * step, int(r.integers(0, H // step)) * step
                pts, direction = [(px, py)], int(r.integers(0, 8))
                for _ in range(int(r.integers(2, 6))):
                    n = int(r.integers(1, 7)) * step
                    dx, dy = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)][direction]
                    px, py = px + dx * n, py + dy * n
                    pts.append((px, py))
                    direction = (direction + int(r.choice([-1, 1]))) % 8
                d.line([(a * k, b * k) for a, b in pts], fill=val, width=max(1, int(width * k)), joint="curve")
                for (a, b) in (pts[0], pts[-1]):
                    q = 13
                    d.ellipse([(a - q) * k, (b - q) * k, (a + q) * k, (b + q) * k], outline=val, width=max(1, int(5 * k)))
        return f
    core, halo = layer(traces(5, 255)), layer(traces(9, 255), 34, 2)
    focus = np.exp(-(((x - 0.68) / 0.30) ** 2 + ((y - 0.52) / 0.42) ** 2))
    img = add(img, "#39ff88", core * (0.10 + 0.78 * focus))
    img = add(img, "#12d060", halo * (0.10 + 1.05 * focus))
    img = add(img, "#0b7a3c", focus * 0.10)
    scan = 0.94 + 0.06 * np.cos(y * H * 6.283 / 8)
    return img * scan[..., None]


def aurora():
    x, y = grid()
    img = ramp(y, [(0, "#070a24"), (0.6, "#101a4a"), (1, "#0a2540")])
    warp = noise(11, (5, 2), 4)
    for i, (col, base, amp, h, a, ph) in enumerate([("#6c4bd8", .30, .10, .26, .85, 0.2), ("#2ba8a4", .44, .12, .30, .80, 1.9),
                                                    ("#4fe0a0", .55, .09, .24, .85, 3.3), ("#3f7bff", .24, .07, .20, .45, 4.6)]):
        crest = base + amp * np.sin(x * 6.283 * (0.8 + i * 0.13) + ph) + (warp - 0.5) * 0.22
        d = crest - y
        curtain = 0.55 + 0.45 * noise(40 + i, (90, 2), 3, 0.6)
        img = add(img, col, np.where(d > 0, np.exp(-np.maximum(d, 0) / h * 2.2), np.exp(d / 0.018)) * curtain * a * 0.8)
    rng = np.random.default_rng(9)

    def stars(d, k):
        for _ in range(420):
            sx, sy, r = rng.random() * W, rng.random() * H * 0.7, rng.choice([1.1, 1.6, 2.3], p=[.6, .3, .1])
            d.ellipse([sx - r, sy - r, sx + r, sy + r], fill=int(rng.uniform(60, 220)))
    img = add(img, "#ffffff", layer(stars) * 0.6)
    return paint_dunes(img, x, y, seed=8, layers=3, base=0.80, step=0.06, amp=0.045, colors=["#0c1c3c", "#081430", "#050c20"], rim="#4fe0a0", rim_a=0.07)


def minimal():
    x, y = grid()
    img = ramp(np.clip((x * 0.35 + y * 0.65), 0, 1), [(0, "#f7f8fa"), (1, "#e3e6eb")])
    asp = W / H
    for cx, cy, r, tone, dark in [(0.80, 0.98, 0.78, 0.965, 0.10), (0.80, 0.98, 0.56, 0.985, 0.10), (0.80, 0.98, 0.34, 1.01, 0.10)]:
        d = np.sqrt(((x - cx) * asp) ** 2 + (y - cy) ** 2) - r
        img = img * (1 - (np.exp(-np.clip(d, 0, 9) / 0.05) * (d > 0) * dark))[..., None]
        m = smooth(0.0006, -0.0006, d)
        img = img * (1 - m[..., None]) + np.clip(ramp(np.clip(-d / r, 0, 1), [(0, "#ffffff"), (1, "#eceff3")]) * tone, 0, 1) * m[..., None]
    return img


def ocean():
    x, y = grid()
    img = ramp(y, [(0, "#bfeaf2"), (0.30, "#5cc3d8"), (0.42, "#1f9ab9"), (1, "#052a44")])
    asp = W / H
    sun = np.sqrt(((x - 0.30) * asp) ** 2 + (y - 0.25) ** 2)
    img = add(img, "#ffffff", np.exp(-(sun / 0.22) ** 2) * 0.35)
    img = mix(img, "#ffffff", smooth(0.0705, 0.0690, sun) * 0.92)
    cols = ["#3fb6cf", "#1f9dbc", "#0e86a8", "#0b6d92", "#09577b", "#074364", "#05314d", "#04233a"]
    rng = np.random.default_rng(4)
    for i, c in enumerate(cols):
        f, p = 1.3 + i * 0.16, rng.uniform(0, 6.3)
        ph = x * 6.283 * f + p
        crest = 0.38 + i * 0.082 + 0.030 * (np.sin(ph) + 0.35 * np.sin(2 * ph + 0.8)) + 0.010 * np.sin(x * 6.283 * 5.1 + p * 2)
        d = y - crest
        m = smooth(0, 0.0008, d)
        img = img * (1 - m[..., None]) + hexc(c) * m[..., None]
        img = add(img, "#e8fbff", m * np.exp(-np.maximum(d, 0) / 0.035) * 0.16)
        img = add(img, "#ffffff", m * np.exp(-np.maximum(d, 0) / 0.0025) * 0.30)
    return img


def forest():
    x, y = grid()
    img = ramp(y, [(0, "#f1e6c8"), (0.45, "#cfd3a6"), (1, "#8fae86")])
    asp = W / H
    sun = np.sqrt(((x - 0.66) * asp) ** 2 + (y - 0.30) ** 2)
    img = add(img, "#ffe9b0", np.exp(-(sun / 0.30) ** 2) * 0.10)
    img = mix(img, "#fff7e0", smooth(0.0985, 0.0965, sun) * 0.9)
    cols = ["#a9bf97", "#86a67c", "#658c61", "#47704a", "#2f5438", "#1d3a28", "#12261b"]
    for i, c in enumerate(cols):
        rng = np.random.default_rng(60 + i)
        base = 0.44 + i * 0.082
        ridge = base + 0.05 * np.sin(x[0] * 6.283 * rng.uniform(.6, 1.3) + rng.uniform(0, 6)) + 0.022 * np.sin(x[0] * 6.283 * rng.uniform(2, 3.4) + rng.uniform(0, 6))
        size = (0.028 + 0.030 * i) * H

        def trees(d, k, ridge=ridge, size=size, rng=rng, i=i):
            pts = [(q * k * 8, ridge[min(W - 1, q * 8)] * H * k) for q in range(W // 8 + 1)]
            d.polygon(pts + [(W * k, H * k), (0, H * k)], fill=255)
            px = -size
            while px < W + size:
                h, w = size * rng.uniform(.7, 1.25), size * rng.uniform(.17, .23)
                b = ridge[int(np.clip(px, 0, W - 1))] * H + size * 0.1
                poly = [(px, b - h)]
                n = 5
                for side in (1, -1):
                    seg = []
                    for j in range(1, n + 1):
                        q = j / n
                        seg += [(px + side * w * q, b - h * (1 - q)), (px + side * w * q * 0.62, b - h * (1 - q) - h * 0.015)]
                    poly = poly + seg if side == 1 else poly + seg[::-1]
                d.polygon([(a * k, c2 * k) for a, c2 in poly], fill=255)
                px += w * rng.uniform(1.1, 2.6)
        m = np.asarray(layer(trees))
        d = y - base
        body = hexc(c) + (hexc("#f1e6c8") - hexc(c)) * (np.clip(d / 0.12, 0, 1) * 0.16 * (1 - i / 7))[..., None]
        img = img * (1 - m[..., None]) + body * m[..., None]
    return img


def crystal():
    x, y = grid()
    rng = np.random.default_rng(33)
    asp = W / H
    n = 46
    px, py = rng.random(n) * (asp + .3) - .15, rng.random(n) * 1.3 - .15
    X = x * asp
    best = np.full((H, W), 9, np.float32); second = best.copy(); idx = np.zeros((H, W), np.int16)
    for i in range(n):  # distância "facetada": mistura de euclidiana e Manhattan
        dx, dy = np.abs(X - px[i]), np.abs(y - py[i])
        d = 0.6 * np.sqrt(dx * dx + dy * dy) + 0.28 * (dx + dy)
        closer = d < best
        second = np.where(closer, best, np.minimum(second, d))
        idx = np.where(closer, i, idx)
        best = np.where(closer, d, best)
    pal = np.stack([hexc(c) for c in ["#dceafa", "#cfe6f7", "#e4e0fa", "#d5dcf8", "#eef5fd", "#c8e4f3", "#e9e3f9"]])
    tone = pal[rng.integers(0, len(pal), n)]
    ang = rng.random(n) * 6.283
    shade = (X - px[idx]) * np.cos(ang[idx]) + (y - py[idx]) * np.sin(ang[idx])
    img = tone[idx] + (shade * 0.85)[..., None] * np.array([.55, .5, .35], np.float32)
    edge = second - best
    img = mix(img, "#ffffff", np.exp(-(edge / 0.0045) ** 2) * 0.9)
    img = mix(img, "#ffffff", np.exp(-edge / 0.05) * 0.22)
    return mix(img, "#ffffff", np.exp(-(((x - .3) / .4) ** 2 + ((y - .2) / .5) ** 2)) * 0.25)


def retro():
    k = 15
    w, h = W // k, H // k
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    bands = ["#fbf0d9", "#f8e2b8", "#f5cf8a", "#f2c14e", "#e89a45", "#d97842", "#c8553d"]
    bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16
    v = y / h / 0.70 * (len(bands) - 1) + bayer[y.astype(int) % 4, x.astype(int) % 4] - 0.5
    img = np.stack([hexc(c) for c in bands])[np.clip(np.round(v), 0, len(bands) - 1).astype(int)]
    cx, cy, r = w * 0.64, h * 0.50, h * 0.27
    disk = (x - cx) ** 2 + (y - cy) ** 2 < r * r
    gap = ((y - cy) > 2) & ((y - cy).astype(int) % 8 < ((y - cy) / r * 5))
    img[disk & ~gap] = hexc("#fff8e6")
    rng = np.random.default_rng(2)
    for base, amp, c, top, s in [(0.63, 13, "#a8433a", "#c8553d", 1), (0.73, 11, "#2a6f73", "#3d8f90", 2), (0.86, 9, "#1c4a52", "#2a6f73", 3)]:
        r2 = np.random.default_rng(s * 11)
        steps = np.repeat(np.cumsum(r2.integers(-1, 2, w // 4 + 1)), 4)[:w]
        steps = steps - steps.mean()
        line = np.round(h * base + np.clip(steps * 2, -amp, amp))
        img[y >= line[None, :]] = hexc(c)
        img[(y >= line[None, :]) & (y < line[None, :] + 2)] = hexc(top)
    return np.asarray(Image.fromarray((img * 255).astype(np.uint8)).resize((w * k, h * k), Image.NEAREST).resize((W, H), Image.NEAREST), np.float32) / 255


def neon():
    x, y = grid()
    img = ramp(y, [(0, "#08041a"), (0.62, "#1b0b3a"), (0.625, "#0a0518"), (1, "#05020d")])

    def rings(sel, width):
        def f(d, k):
            for i, (cx, cy, s, rot) in enumerate([(2250, 940, 640, 0.35), (2250, 940, 480, 0.75), (1500, 1010, 300, -0.2)]):
                if sel != i % 2:
                    continue
                n = 3 if i < 2 else 60
                pts = [((cx + s * np.cos(rot + 6.283 * j / n)) * k, (cy + s * np.sin(rot + 6.283 * j / n)) * k) for j in range(n + 1)]
                pts.append(pts[1])
                d.line(pts, fill=255, width=max(1, int(width * k)), joint="curve")
        return f
    hz = int(0.622 * H)
    for sel, col, hot in [(0, "#ff2f95", "#ffd0ea"), (1, "#18c8ff", "#d6f8ff")]:
        core, glow, wide = layer(rings(sel, 12)), layer(rings(sel, 26), 30, 2), layer(rings(sel, 60), 130, 4)
        for a, c, g in [(wide, col, .85), (glow, col, 1.0), (core, hot, 1.0)]:
            top = a.copy(); top[hz:] = 0
            refl = np.zeros_like(a)
            n = min(H - hz, hz)
            fade = np.linspace(0.55, 0, H - hz)[:, None]
            src = a[hz - n:hz][::-1]
            refl[hz:hz + n] = src * fade[:n]
            shift = (np.sin(np.arange(H) * 0.09) * np.linspace(0, 1, H) * 16).astype(int)
            for r0 in range(hz, H):
                refl[r0] = np.roll(refl[r0], shift[r0])
            img = add(img, c, top * g + refl * g)
    return img


def pastel():
    x, y = grid()
    img = ramp(np.clip(x * 0.4 + y * 0.6, 0, 1), [(0, "#fdeee8"), (0.5, "#f6e4ee"), (1, "#e4dcf4")])
    asp = W / H
    X = x * asp
    for cx, cy, r, amp, k, ph, c in [(0.15, 1.02, 0.62, .07, 3, .4, "#ffd2c2"), (1.55, 1.05, 0.72, .06, 4, 1.4, "#c9b8e8"), (1.70, 0.02, 0.44, .05, 3, 2.2, "#ffe1b8"),
                                     (0.88, 1.12, 0.42, .05, 5, 0, "#bfe3d6"), (0.02, 0.05, 0.30, .04, 4, 1, "#d8cdf2")]:
        th = np.arctan2(y - cy, X - cx)
        d = np.sqrt((X - cx) ** 2 + (y - cy) ** 2) - r - amp * np.sin(k * th + ph)
        img = img * (1 - np.exp(-np.clip(d, 0, 9) / 0.035) * (d > 0) * 0.07)[..., None]
        m = smooth(0.0008, -0.0008, d)
        col = hexc(c) + (1 - hexc(c)) * (np.clip(0.42 + d * 1.1, 0, .42))[..., None]
        img = img * (1 - m[..., None]) + col * m[..., None]
    return img


def graphite():
    x, y = grid()
    img = ramp(np.clip(x * 0.5 + y * 0.5, 0, 1), [(0, "#2d323a"), (1, "#191c21")])
    asp = W / H
    u = x * asp * 0.8 + y * 0.6
    for i, (pos, tone) in enumerate([(0.62, 1.10), (0.94, 0.92), (1.22, 1.12), (1.46, 0.86), (1.66, 1.05)]):
        d = u - pos
        m = smooth(0, 0.001, d)
        img = img * (1 - np.exp(-np.clip(-d, 0, 9) / 0.05) * (d < 0) * 0.30)[..., None]
        plane = ramp(np.clip(d / 0.5, 0, 1), [(0, "#3a414b"), (1, "#22262c")]) * tone
        img = img * (1 - m[..., None]) + plane * m[..., None]
        img = add(img, "#ffffff", np.exp(-((d - 0.0012) / 0.0011) ** 2) * 0.09)
    d = u - 1.22
    return mix(img, "#e08a2b", smooth(0.0002, 0.0012, d) * smooth(0.0112, 0.0102, d) * 0.95)


ALL = dict(midnight=midnight, carbon=carbon, cyber=cyber, aurora=aurora, minimal=minimal, ocean=ocean,
           forest=forest, crystal=crystal, retro=retro, neon=neon, pastel=pastel, graphite=graphite)

if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    for i, name in enumerate(ALL):
        if len(sys.argv) > 2 and name not in sys.argv[2:]:
            continue
        im = finish(ALL[name](), 100 + i, 0 if name == "retro" else 0.007)
        im.save(out / f"{name}.jpg", quality=90, optimize=True, subsampling=0)
        print(name, (out / f"{name}.jpg").stat().st_size // 1024, "KB", flush=True)
