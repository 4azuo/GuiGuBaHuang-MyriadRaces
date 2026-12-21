"""Textures of the ink-wash theme of the video (public/ink, not in git; run by scripts/prepare-assets.mjs once), as Taoist's 6.6.7 video.

- paper.jpg: rice paper (fibres, faint blotches);
- mist-a.png, mist-b.png: drifting mist, white, tileable left to right (noise made with the FFT: periodic);
- edge.png: the alpha of a picture painted on the paper (rough brushed edges);
- stroke.png: a horizontal stroke of a dry brush (black, alpha), splash.png: a splash of ink;
- t-<kind>-<nn>.png (mask, alpha: the new scene) and r-<kind>-<nn>.png (rim, black ink at the front), FRAMES frames
  of each transition: "ink" (drops of ink spreading), "brush" (great brush strokes painting across, the scene in
  them), "mist" (clouds rolling over from the left), "smoke" (the old scene blown away as ink smoke).

Usage: python make-ink.py <public/ink>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "public/ink"
W, H = 960, 540  # transition masks: half size (scaled up by the mask)
FRAMES = 48
rng = np.random.default_rng(667)


def noise(h, w, beta, seed):
    """Periodic fractal noise 0..1 (spectrum 1/f^beta)."""
    r = np.random.default_rng(seed)
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    amp = f ** (-beta)
    amp[0, 0] = 0
    z = (r.normal(size=(h, w)) + 1j * r.normal(size=(h, w))) * amp
    img = np.real(np.fft.ifft2(z))
    lo, hi = np.percentile(img, 1), np.percentile(img, 99)
    return np.clip((img - lo) / (hi - lo), 0, 1)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def save_alpha(path, a, rgb=(0, 0, 0)):
    a = np.clip(a, 0, 1)
    img = np.zeros(a.shape + (4,), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = rgb
    img[..., 3] = (a * 255).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(path, optimize=True)


def paper():
    h, w = 1080, 1920
    base = np.array([236, 228, 210], np.float32)
    blot = noise(h, w, 2.2, 1) - 0.5
    grain = noise(h, w, 0.6, 2) - 0.5
    img = base[None, None, :] + blot[..., None] * np.array([18, 20, 24]) + grain[..., None] * 10
    # fibres: short faint strokes
    fib = np.zeros((h, w), np.float32)
    for _ in range(2600):
        x, y = rng.integers(0, w), rng.integers(0, h)
        L = rng.integers(8, 40)
        a = rng.uniform(0, np.pi)
        for k in range(L):
            xx, yy = int(x + np.cos(a) * k), int(y + np.sin(a) * k)
            if 0 <= xx < w and 0 <= yy < h:
                fib[yy, xx] = 1
    fib = np.array(Image.fromarray((fib * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255
    img -= fib[..., None] * 16
    # darker towards the edges (an old sheet)
    yy, xx = np.mgrid[0:h, 0:w]
    v = ((xx / w - 0.5) ** 2 + (yy / h - 0.5) ** 2) ** 0.5
    img *= (1 - 0.22 * smooth(0.35, 0.75, v))[..., None]
    Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "paper.jpg"), quality=90)


def mist(name, seed, band):
    h, w = 540, 1920  # shown at 1080 x 3840, tiled left to right
    n = np.array(Image.fromarray((noise(h // 2, w, 1.5, seed) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
    yy = np.mgrid[0:h, 0:w][0] / h
    lo, hi = band
    env = smooth(lo - 0.25, lo, yy) * (1 - smooth(hi, hi + 0.3, yy))
    a = smooth(0.4, 0.9, n) * env
    save_alpha(os.path.join(OUT, name), a * 0.95, (255, 255, 255))


def edge():
    h, w = 450, 800
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(xx, w - 1 - xx) / w, np.minimum(yy, h - 1 - yy) / h * (h / w))
    n = noise(h, w, 1.2, 5)
    a = smooth(0.004, 0.03, d + (n - 0.5) * 0.03)
    save_alpha(os.path.join(OUT, "edge.png"), a)


def streaks(n, seed, fine=0.6):
    """1D bristle noise 0..1 over n samples (the hairs of a brush across a stroke)."""
    return noise(8, n, fine, seed)[3]


def brush_band(u, v, seed, dry=0.5):
    """Alpha of a stroke of a loaded brush at (u along it 0..1, v across it -1..1): solid, the hairs drying out
    towards its end and its edges."""
    h, w = u.shape
    line = streaks(1024, seed)
    line2 = streaks(1024, seed + 100, 0.9)
    vi = np.clip(((v + 1.5) / 3) * 1023, 0, 1023).astype(int)
    s1 = line[vi]
    s2 = line2[vi] * 0.75 + noise(h, w, 1.4, seed + 200) * 0.25
    width = 0.8 + 0.2 * np.sin(np.clip(u, 0, 1) * np.pi * 0.9 + 0.3)
    width *= 1 - 0.3 * smooth(0.75, 1.05, u)
    body = smooth(width + 0.03, width - 0.03, np.abs(v) + (s1 - 0.5) * 0.18)
    d = (smooth(0.55, 1.05, u) * 0.8 + smooth(0.55, 1.0, np.abs(v)) * 0.6) * dry
    keep = smooth(d - 0.06, d + 0.06, s2)
    return body * keep


def stroke():
    h, w = 220, 1400
    yy, xx = np.mgrid[0:h, 0:w]
    u = xx / w
    v = (yy / h - 0.5) * 2.1
    a = brush_band(u, v, 7) * smooth(0.0, 0.04, u) * (1 - smooth(0.93, 1.0, u + (noise(h, w, 1.0, 8) - 0.5) * 0.05))
    save_alpha(os.path.join(OUT, "stroke.png"), a)


def splash():
    h, w = 800, 800
    yy, xx = np.mgrid[0:h, 0:w]
    cx, cy = w / 2, h / 2
    ang = np.arctan2(yy - cy, xx - cx)
    r = np.hypot(xx - cx, yy - cy) / (w / 2)
    n = noise(h, w, 1.6, 9)
    # spikes around the blot
    spikes = sum(np.exp(-((np.angle(np.exp(1j * (ang - a0)))) / 0.05) ** 2) * l for a0, l in
                 zip(rng.uniform(-np.pi, np.pi, 18), rng.uniform(0.15, 0.55, 18)))
    a = smooth(0.42 + spikes * 0.9 + (n - 0.5) * 0.25, 0.38 + spikes * 0.9 + (n - 0.5) * 0.25, r)
    for _ in range(70):  # drops flung out
        t = rng.uniform(-np.pi, np.pi)
        rr = rng.uniform(0.45, 0.95)
        s = rng.uniform(0.006, 0.03)
        a = np.maximum(a, smooth(s, s * 0.6, np.hypot(xx / (w / 2) - 1 - np.cos(t) * rr, yy / (h / 2) - 1 - np.sin(t) * rr)))
    # wet: a little lighter in the middle, darker at the rim
    tone = 0.82 + 0.18 * smooth(0.1, 0.4, r)
    save_alpha(os.path.join(OUT, "splash.png"), a * tone)


def transitions():
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    n1 = noise(H, W, 1.7, 11) - 0.5
    n2 = noise(H, W, 0.9, 12)
    n3 = noise(H, W, 2.4, 13)
    diag = np.hypot(W, H)

    # --- ink: drops landing one after another and spreading
    drops = [(0.5, 0.46, 0.0, 1.25), (0.2, 0.28, 0.12, 0.6), (0.82, 0.72, 0.2, 0.65), (0.78, 0.2, 0.3, 0.5), (0.22, 0.78, 0.36, 0.55)]
    dist = [(np.hypot(xx - x * W, yy - y * H) / diag + n1 * 0.09 + (n3 - 0.5) * 0.02) for x, y, _, _ in drops]
    for i in range(FRAMES):
        p = i / (FRAMES - 1)
        m = np.zeros((H, W), np.float32)
        rim = np.zeros((H, W), np.float32)
        for d, (_, _, t0, rmax) in zip(dist, drops):
            q = np.clip((p - t0) / (1 - t0), 0, 1)
            if q <= 0:
                continue
            r = rmax * (q ** 1.35) * (1.15 - 0.15 * q)
            m = np.maximum(m, smooth(r + 0.004, r - 0.004, d))
            rim = np.maximum(rim, np.exp(-((d - r + 0.006) / 0.016) ** 2) * (0.75 + 0.25 * n2))
        rim *= (1 - m) * (1 - smooth(0.8, 1.0, p))
        if p >= 1:
            m[:] = 1
        save_alpha(os.path.join(OUT, f"t-ink-{i:02d}.png"), m)
        save_alpha(os.path.join(OUT, f"r-ink-{i:02d}.png"), rim * 0.92)

    # --- brush: four strokes across, the ink first, the new scene inside it just behind
    strokes = []
    for k, (cy, ang, t0) in enumerate([(0.14, -0.06, 0.0), (0.4, 0.04, 0.12), (0.64, -0.05, 0.24), (0.88, 0.05, 0.34)]):
        c, s = np.cos(ang), np.sin(ang)
        x0, y0 = -0.08 * W if k % 2 == 0 else 1.08 * W, cy * H
        dirx = c if k % 2 == 0 else -c
        u = ((xx - x0) * dirx + (yy - y0) * s) / (1.16 * W)
        v = (-(xx - x0) * s * (1 if k % 2 == 0 else -1) + (yy - y0) * c) / (0.2 * H)
        strokes.append((u, v, t0, brush_band(u, v, 20 + k, dry=0.6)))
    head_n = noise(H, W, 1.2, 30) - 0.5
    for i in range(FRAMES):
        p = i / (FRAMES - 1)
        ink = np.zeros((H, W), np.float32)
        scene = np.zeros((H, W), np.float32)
        for u, v, t0, band in strokes:
            for lag, tgt in ((0.0, "ink"), (0.16, "scene")):
                q = np.clip((p - t0 - lag) / 0.5, 0, 1)
                head = (1 - (1 - q) ** 2) * 1.15
                a = band * smooth(head + 0.02, head - 0.02, u + 0.05 * v * v + head_n * 0.05 * (1 + np.abs(v)))
                if tgt == "ink":
                    ink = np.maximum(ink, a)
                else:
                    scene = np.maximum(scene, a)
        fill = smooth(0.78, 1.0, p)
        scene = np.maximum(scene, fill)
        rim = np.clip(ink - scene, 0, 1)
        save_alpha(os.path.join(OUT, f"t-brush-{i:02d}.png"), scene)
        save_alpha(os.path.join(OUT, f"r-brush-{i:02d}.png"), rim * 0.95)

    # --- mist: clouds rolling over from the left, the scene where they have passed
    f_mist = (xx / W) * 0.62 + noise(H, W, 2.0, 40) * 0.38
    for i in range(FRAMES):
        p = i / (FRAMES - 1)
        t = -0.05 + p * 1.15
        m = smooth(t, t - 0.08, f_mist)
        rim = np.exp(-((f_mist - t + 0.02) / 0.09) ** 2) * (0.6 + 0.4 * n2) * (1 - smooth(0.8, 1.0, p))
        if p >= 1:
            m[:] = 1
        save_alpha(os.path.join(OUT, f"t-mist-{i:02d}.png"), m)
        save_alpha(os.path.join(OUT, f"r-mist-{i:02d}.png"), rim)

    # --- smoke: the old scene blown into ink smoke from the middle out
    r0 = np.hypot((xx - W / 2) / W, (yy - H / 2) / H) / 0.71
    f_smoke = r0 * 0.45 + noise(H, W, 1.3, 50) * 0.55
    fine = noise(H, W, 0.5, 51)
    for i in range(FRAMES):
        p = i / (FRAMES - 1)
        t = -0.02 + p * 1.08
        m = smooth(t, t - 0.03, f_smoke)
        rim = np.exp(-((f_smoke - t - 0.025) / 0.03) ** 2) * smooth(0.25, 0.6, fine + 0.2) * (1 - smooth(0.82, 1.0, p))
        if p >= 1:
            m[:] = 1
        save_alpha(os.path.join(OUT, f"t-smoke-{i:02d}.png"), m)
        save_alpha(os.path.join(OUT, f"r-smoke-{i:02d}.png"), rim * 0.95)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    paper()
    mist("mist-a.png", 21, (0.35, 0.75))
    mist("mist-b.png", 22, (0.55, 1.0))
    edge()
    stroke()
    splash()
    transitions()
    print(f"ink textures -> {OUT}")
