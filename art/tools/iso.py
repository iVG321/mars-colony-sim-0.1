"""Tiny isometric renderer for concept sketches: faceted solids, painter's sort, Lambert shading."""
import math
from PIL import Image, ImageDraw, ImageFilter, ImageFont

COS30, SIN30 = math.cos(math.radians(30)), math.sin(math.radians(30))
VIEW = (1 / math.sqrt(3),) * 3
LIGHT = (0.35, 0.75, 0.95)
_l = math.sqrt(sum(c * c for c in LIGHT)); LIGHT = tuple(c / _l for c in LIGHT)
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def norm(a):
    l = math.sqrt(dot(a, a)) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


class Scene:
    def __init__(self, w, h, scale, origin, ss=3, sky=True):
        self.w, self.h, self.s, self.ss = w, h, scale, ss
        self.ox, self.oy = origin
        self.faces = []      # (depth, pts3d, color, shade?)
        self.overlays = []   # labels
        self.sky = sky

    def proj(self, p):
        x, y, z = p
        sx = (x - y) * COS30 * self.s + self.ox
        sy = ((x + y) * SIN30 - z) * self.s + self.oy
        return (sx * self.ss, sy * self.ss)

    def face(self, pts, color, shade=True, cull=True, bias=0.0):
        n = norm(cross(sub(pts[1], pts[0]), sub(pts[2], pts[0])))
        if cull and dot(n, VIEW) <= 0:
            return
        depth = sum(p[0] + p[1] + p[2] for p in pts) / len(pts) + bias
        if shade:
            k = 0.45 + 0.55 * max(0.0, dot(n, LIGHT))
            color = tuple(min(255, int(c * k)) for c in color)
        self.faces.append((depth, pts, color))

    # ---- primitives -------------------------------------------------------
    def box(self, x, y, z, dx, dy, dz, color, bias=0.0):
        P = lambda i, j, k: (x + i * dx, y + j * dy, z + k * dz)
        quads = [
            [P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1)],  # top
            [P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0)],  # bottom
            [P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1)],  # +x
            [P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0)],  # -x
            [P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0)],  # +y
            [P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1)],  # -y
        ]
        for q in quads:
            self.face(q, color, bias=bias)

    def _frame(self, axis):
        if axis == 'z': return (1, 0, 0), (0, 1, 0), (0, 0, 1)
        if axis == 'x': return (0, 1, 0), (0, 0, 1), (1, 0, 0)
        return (0, 0, 1), (1, 0, 0), (0, 1, 0)

    def cyl(self, c, axis, r0, length, color, n=40, r1=None, caps=True, bias=0.0, seg_len=1.0):
        """Cylinder or frustum from centre c along +axis. r1 = top radius (frustum/cone)."""
        r1 = r0 if r1 is None else r1
        u, v, a = self._frame(axis)
        def pt(r, ang, t):
            return tuple(c[i] + r * (math.cos(ang) * u[i] + math.sin(ang) * v[i]) + t * a[i] for i in range(3))
        angs = [2 * math.pi * k / n for k in range(n + 1)]
        segs = max(1, int(abs(length) / seg_len))
        for j in range(segs):
            t0, t1 = length * j / segs, length * (j + 1) / segs
            ra, rb = r0 + (r1 - r0) * j / segs, r0 + (r1 - r0) * (j + 1) / segs
            for k in range(n):
                q = [pt(ra, angs[k], t0), pt(ra, angs[k + 1], t0), pt(rb, angs[k + 1], t1), pt(rb, angs[k], t1)]
                if rb == 0:
                    q = q[:3]
                self.face(q, color, bias=bias)
        if caps:
            self.face([pt(r0, ang, 0) for ang in reversed(angs[:-1])], color, bias=bias)
            if r1 > 0:
                self.face([pt(r1, ang, length) for ang in angs[:-1]], color, bias=bias)

    def beam(self, p1, p2, w, color, bias=0.0):
        d = norm(sub(p2, p1))
        ref = (0, 0, 1) if abs(d[2]) < 0.9 else (1, 0, 0)
        u = norm(cross(d, ref)); v = norm(cross(d, u))
        h = w / 2
        corners = [(-h, -h), (h, -h), (h, h), (-h, h)]
        A = [tuple(p1[i] + cu * u[i] + cv * v[i] for i in range(3)) for cu, cv in corners]
        B = [tuple(p2[i] + cu * u[i] + cv * v[i] for i in range(3)) for cu, cv in corners]
        for k in range(4):
            j = (k + 1) % 4
            self.face([A[k], A[j], B[j], B[k]], color, bias=bias)
            self.face([A[k], B[k], B[j], A[j]], color, bias=bias)

    def panel(self, pts, color, bias=0.0):
        self.face(pts, color, cull=False, bias=bias)

    def human(self, x, y, color=(235, 235, 230)):
        sh = [(x + 0.35 * math.cos(a) + 0.25, y + 0.35 * math.sin(a) - 0.25, 0.005) for a in [2 * math.pi * k / 16 for k in range(16)]]
        self.face(sh, (120, 70, 45), shade=False, cull=False, bias=-50)
        self.cyl((x, y, 0), 'z', 0.12, 0.85, color, n=12)       # legs
        self.cyl((x, y, 0.85), 'z', 0.24, 0.7, color, n=16)     # torso / suit
        self.box(x - 0.42, y - 0.12, 1.0, 0.18, 0.3, 0.45, (200, 200, 195))  # backpack
        self.cyl((x, y, 1.55), 'z', 0.17, 0.27, (210, 200, 160), n=16)  # helmet
        self.cyl((x, y, 1.82), 'z', 0.17, 0.0, (210, 200, 160), n=16, r1=0.05)

    def label(self, p3, text, dx=40, dy=-30, bold=False):
        self.overlays.append((p3, text, dx, dy, bold))

    # ---- output -----------------------------------------------------------
    def render(self, path, title=None, subtitle=None, ground=True):
        W, H, ss = self.w * ss_(self), self.h * ss_(self), self.ss
        img = Image.new("RGB", (W, H), (0, 0, 0))
        d = ImageDraw.Draw(img)
        # sky gradient
        for yy in range(H):
            t = yy / H
            c = (int(222 - 60 * t), int(170 - 60 * t), int(130 - 50 * t))
            d.line([(0, yy), (W, yy)], fill=c)
        if ground:
            g = [(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)]
            d.polygon([self.proj(p) for p in g], fill=(176, 104, 66))
            # soft regolith texture
            import random
            rnd = random.Random(7)
            for _ in range(900):
                x, y = rnd.uniform(-60, 60), rnd.uniform(-60, 60)
                r = rnd.uniform(0.05, 0.35)
                cx, cy = self.proj((x, y, 0))
                if 0 <= cx < W and 0 <= cy < H:
                    shade = rnd.choice([(150, 86, 54), (190, 118, 76), (140, 80, 50)])
                    d.ellipse([cx - r * self.s * ss, cy - r * self.s * ss * 0.5, cx + r * self.s * ss, cy + r * self.s * ss * 0.5], fill=shade)
        for depth, pts, color in sorted(self.faces, key=lambda f: f[0]):
            poly = [self.proj(p) for p in pts]
            d.polygon(poly, fill=color, outline=tuple(max(0, c - 35) for c in color))
        img = img.resize((self.w, self.h), Image.LANCZOS)
        d = ImageDraw.Draw(img)
        f, fb = _font(FONT, 17), _font(FONT_B, 17)
        for p3, text, dx, dy, bold in self.overlays:
            x, y = self.proj(p3); x /= ss; y /= ss
            tx, ty = x + dx, y + dy
            d.line([(x, y), (tx, ty)], fill=(30, 30, 35), width=2)
            d.ellipse([x - 3, y - 3, x + 3, y + 3], fill=(30, 30, 35))
            font = fb if bold else f
            bbox = d.textbbox((tx, ty), text, font=font)
            pad = 5
            anchor_left = dx >= 0
            ox = 0 if anchor_left else -(bbox[2] - bbox[0])
            d.rectangle([bbox[0] + ox - pad, bbox[1] - pad - 9, bbox[2] + ox + pad, bbox[3] + pad - 9], fill=(250, 248, 242), outline=(30, 30, 35))
            d.text((tx + ox, ty - 9), text, font=font, fill=(25, 25, 30))
        if title:
            ft, fs = _font(FONT_B, 30), _font(FONT, 18)
            d.rectangle([0, 0, self.w, 78 if subtitle else 50], fill=(28, 26, 30))
            d.text((20, 10), title, font=ft, fill=(245, 240, 230))
            if subtitle:
                d.text((22, 48), subtitle, font=fs, fill=(200, 195, 185))
        img.save(path)
        return path


def _font(path, size):
    """DejaVu on Linux; falls back to Arial on Windows, then Pillow's default."""
    for p in (path, "arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(p, size)
        except OSError:
            continue
    return ImageFont.load_default()


def ss_(scene):
    return scene.ss
