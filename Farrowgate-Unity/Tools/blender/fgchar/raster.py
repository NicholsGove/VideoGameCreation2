"""Turns posed 3D geometry into pixel art.

This is the "render" step, written for sprites rather than for pictures:

  * the model is drawn many times larger than the sprite and each sprite
    pixel takes the material most of its samples agree on, so edges come out
    clean instead of speckled;
  * light is counted in steps (the shades of a colour ramp), never blended;
  * every part gets the one pixel dark edge of hand-drawn pixel art: around
    the silhouette, and wherever a nearer part crosses a farther one;
  * each pixel remembers how near it was, so separately drawn layers (body,
    shirt, hair) stack correctly in the game.

Only numpy is needed, so it runs the same inside Blender and outside it."""
import math
import numpy as np

EMPTY = 255
BANDS = 16
BAND_NEAR, BAND_FAR = 10.0, -10.0     # horizontal distance toward the camera mapped onto the bands


class View:
    """An orthographic camera circling the character.

    yaw 0 looks at a character facing the camera ("down" in the game), 90
    shows it facing screen right ("side"), 180 from behind ("up"). pitch tilts
    the camera down, the top-down angle of the game."""

    def __init__(self, yaw, pitch, w=32, h=48, ox=16.0, oy=44.0):
        a, p = math.radians(yaw), math.radians(pitch)
        f = np.array([math.sin(a), math.cos(a), 0.0])
        self.flat = f
        self.right = np.array([math.cos(a), -math.sin(a), 0.0])
        self.up = f * math.sin(p) + np.array([0.0, 0.0, math.cos(p)])
        self.fwd = f * math.cos(p) - np.array([0.0, 0.0, math.sin(p)])
        self.w, self.h, self.ox, self.oy = w, h, ox, oy
        self.yaw, self.pitch = yaw, pitch
        # light from the upper left, a little toward the viewer: the same in every view
        l = -0.55 * self.right + 0.72 * self.up - 0.42 * self.fwd
        self.light = l / np.linalg.norm(l)

    def project(self, v):
        """World points to (sprite x, sprite y, nearness)."""
        return self.ox + v @ self.right, self.oy - v @ self.up, -(v @ self.flat)

    def point(self, p):
        p = np.asarray(p, float)
        return float(self.ox + p @ self.right), float(self.oy - p @ self.up)


def vertex_normals(verts, tris):
    n = np.cross(verts[tris[:, 1]] - verts[tris[:, 0]], verts[tris[:, 2]] - verts[tris[:, 0]])
    vn = np.zeros_like(verts)
    for k in range(3):
        np.add.at(vn, tris[:, k], n)
    ln = np.linalg.norm(vn, axis=1)
    ln[ln < 1e-9] = 1.0
    return vn / ln[:, None], n


def _fill(px, py, pz, tris, facing, w, h):
    """Z-buffer the front-facing triangles. Returns per sample: triangle
    index (-1 = nothing), depth, and two barycentric weights."""
    tri_buf = np.full((h, w), -1, np.int32)
    z_buf = np.full((h, w), -1e9, np.float32)
    b1 = np.zeros((h, w), np.float32)
    b2 = np.zeros((h, w), np.float32)
    for ti in np.nonzero(facing)[0]:
        i0, i1, i2 = tris[ti]
        x0, y0, x1, y1, x2, y2 = px[i0], py[i0], px[i1], py[i1], px[i2], py[i2]
        xa = max(0, int(math.floor(min(x0, x1, x2))))
        xb = min(w - 1, int(math.ceil(max(x0, x1, x2))))
        ya = max(0, int(math.floor(min(y0, y1, y2))))
        yb = min(h - 1, int(math.ceil(max(y0, y1, y2))))
        if xb < xa or yb < ya:
            continue
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-9:
            continue
        xs = np.arange(xa, xb + 1) + 0.5
        ys = np.arange(ya, yb + 1) + 0.5
        gx, gy = np.meshgrid(xs, ys)
        w0 = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) / den
        w1 = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) / den
        w2 = 1.0 - w0 - w1
        z = w0 * pz[i0] + w1 * pz[i1] + w2 * pz[i2]
        sub = (slice(ya, yb + 1), slice(xa, xb + 1))
        m = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (z > z_buf[sub])
        if not m.any():
            continue
        z_buf[sub][m] = z[m]
        tri_buf[sub][m] = ti
        b1[sub][m] = w1[m]
        b2[sub][m] = w2[m]
    return tri_buf, z_buf, b1, b2


class ShadowMap:
    """Depth seen from the light, so parts can cast shadows on each other."""

    def __init__(self, view, verts, tris, res=3.0, size=48.0):
        l = view.light
        a = np.cross(l, [0.0, 0.0, 1.0])
        a /= np.linalg.norm(a)
        b = np.cross(l, a)
        self.a, self.b, self.l, self.res, self.size = a, b, l, res, size
        n = int(size * res)
        self.n = n
        if len(tris) == 0:
            self.z = np.full((n, n), -1e9, np.float32)
            return
        px = (verts @ a + size * 0.5) * res
        py = (verts @ b + size * 0.5) * res
        pz = verts @ l
        nrm = np.cross(verts[tris[:, 1]] - verts[tris[:, 0]], verts[tris[:, 2]] - verts[tris[:, 0]])
        facing = (nrm @ l) > 0
        _, self.z, _, _ = _fill(px, py, pz, tris, facing, n, n)

    def lit(self, pts, bias=0.75):
        x = np.clip(((pts @ self.a + self.size * 0.5) * self.res).astype(int), 0, self.n - 1)
        y = np.clip(((pts @ self.b + self.size * 0.5) * self.res).astype(int), 0, self.n - 1)
        return (pts @ self.l) >= self.z[y, x] - bias


class Layer:
    """One finished sprite layer for one frame: which colour ramp each pixel
    uses, which shade of it, and how near it is (the band)."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.ramp = np.full((h, w), EMPTY, np.uint8)
        self.shade = np.zeros((h, w), np.uint8)
        self.band = np.zeros((h, w), np.uint8)

    @property
    def filled(self):
        return self.ramp != EMPTY

    def put(self, x, y, ramp, shade, band):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.ramp[y, x], self.shade[y, x], self.band[y, x] = ramp, shade, band


def band_of(near):
    t = (np.asarray(near, float) - BAND_FAR) / (BAND_NEAR - BAND_FAR)
    return np.clip(np.floor(t * BANDS), 0, BANDS - 1).astype(np.uint8)


# light value -> shade of the ramp (0 is kept for outlines, 3 is the base colour)
SHADE_STEPS = (-0.28, 0.16, 0.62, 0.90)


def draw_layer(view, verts, tris, tri_mat, tri_group, materials, shadow=None, ss=5, outline=True, coverage=0.45, contour=1.1):
    """Draw one layer.

    tri_mat / tri_group: per triangle indices into `materials` and into the
    list of contour groups. materials: list of dicts with
        ramp     colour ramp id
        shade    None for lit, or a fixed shade
        bias     added to the light value (materials that should read lighter or darker)
        weight   how strongly small features hold on to a pixel (default 1)
        edge     False for parts that never get an outline
    Returns a Layer."""
    w, h = view.w, view.h
    out = Layer(w, h)
    if len(tris) == 0:
        return out
    sx, sy, near = view.project(verts)
    depth = -(verts @ view.fwd)
    vn, fn = vertex_normals(verts, tris)
    facing = (fn @ (-view.fwd)) > 0
    W, H = w * ss, h * ss
    tri_buf, z_buf, b1, b2 = _fill(sx * ss, sy * ss, depth, tris, facing, W, H)
    hit = tri_buf >= 0
    if not hit.any():
        return out
    t = np.where(hit, tri_buf, 0)
    i0, i1, i2 = tris[t, 0], tris[t, 1], tris[t, 2]
    b0 = 1.0 - b1 - b2
    nrm = vn[i0] * b0[..., None] + vn[i1] * b1[..., None] + vn[i2] * b2[..., None]
    ln = np.linalg.norm(nrm, axis=2)
    ln[ln < 1e-9] = 1.0
    nrm /= ln[..., None]
    pos = verts[i0] * b0[..., None] + verts[i1] * b1[..., None] + verts[i2] * b2[..., None]
    nearness = near[i0] * b0 + near[i1] * b1 + near[i2] * b2
    light = nrm @ view.light
    mat = np.asarray(tri_mat)[t]
    grp = np.asarray(tri_group)[t]
    bias = np.array([m.get('bias', 0.0) for m in materials])[mat]
    light = light + bias
    if shadow is not None:
        lit = shadow.lit(pos.reshape(-1, 3)).reshape(H, W)
        light = np.where(lit, light, np.minimum(light, 0.16) - 0.36)
    shade = np.full((H, W), 1, np.int16)
    for i, s in enumerate(SHADE_STEPS):
        shade[light > s] = i + 2
    fixed = np.array([-1 if m.get('shade') is None else m['shade'] for m in materials])[mat]
    shade = np.where(fixed >= 0, fixed, shade)

    # ---- one answer per sprite pixel
    def cells(a):
        return a.reshape(h, ss, w, ss).swapaxes(1, 2).reshape(h, w, ss * ss)

    c_hit, c_mat, c_shade, c_near, c_grp = cells(hit), cells(mat), cells(shade), cells(nearness), cells(grp)
    n_mat = len(materials)
    weights = np.array([m.get('weight', 1.0) for m in materials])
    votes = np.zeros((h, w, n_mat))
    for m in range(n_mat):
        votes[..., m] = (c_hit & (c_mat == m)).sum(-1) * weights[m]
    cover = c_hit.sum(-1) / float(ss * ss)
    win = votes.argmax(-1)
    strong = votes.max(-1) / float(ss * ss)
    filled = (cover >= coverage) | (strong >= coverage)
    mine = c_hit & (c_mat == win[..., None])
    cnt = np.maximum(1, mine.sum(-1))
    # the shade most samples agree on (ties go to the lighter one)
    best = np.zeros((h, w), np.int16)
    best_n = np.zeros((h, w), np.int32)
    for s in range(6):
        k = (mine & (c_shade == s)).sum(-1)
        take = k >= best_n
        best[take & (k > 0)] = s
        best_n = np.maximum(best_n, k)
    p_near = np.where(mine, c_near, -1e9).max(-1)
    # contour group of the winning material's samples
    p_grp = np.zeros((h, w), np.int32)
    g_n = np.zeros((h, w), np.int32)
    for g in np.unique(c_grp[c_hit]):
        k = (mine & (c_grp == g)).sum(-1)
        take = k > g_n
        p_grp[take] = g
        g_n = np.maximum(g_n, k)

    ramp_of = np.array([m['ramp'] for m in materials], np.uint8)
    edge_ok = np.array([m.get('edge', True) for m in materials])
    out.ramp[filled] = ramp_of[win][filled]
    out.shade[filled] = best[filled]
    out.band[filled] = band_of(p_near)[filled]
    if not outline:
        return out

    # ---- pixel art edges
    base_ramp, base_shade = out.ramp.copy(), out.shade.copy()
    near_px = np.where(filled, p_near, -1e9)
    can_edge = filled & edge_ok[win]
    new_ramp, new_shade, new_band = out.ramp.copy(), out.shade.copy(), out.band.copy()
    ring_near = np.full((h, w), -1e9)
    for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
        ys = slice(max(0, -dy), h - max(0, dy))
        yd = slice(max(0, dy), h - max(0, -dy))
        xs = slice(max(0, -dx), w - max(0, dx))
        xd = slice(max(0, dx), w - max(0, -dx))
        n_ok = np.zeros((h, w), bool)
        n_ramp = np.full((h, w), EMPTY, np.uint8)
        n_near = np.full((h, w), -1e9)
        n_grp = np.zeros((h, w), np.int32)
        n_ok[ys, xs] = can_edge[yd, xd]
        n_ramp[ys, xs] = base_ramp[yd, xd]
        n_near[ys, xs] = near_px[yd, xd]
        n_grp[ys, xs] = p_grp[yd, xd]
        # around the silhouette: empty pixels beside a filled one
        sil = (~filled) & n_ok & (n_near > ring_near)
        # inside it: a farther part beside a nearer part of another group
        inner = filled & n_ok & (n_grp != p_grp) & (n_near > near_px + contour) & (n_near > ring_near)
        take = sil | inner
        new_ramp[take] = n_ramp[take]
        new_shade[take] = 0
        new_band[take] = band_of(n_near)[take]
        ring_near[take] = n_near[take]
    out.ramp, out.shade, out.band = new_ramp, new_shade, new_band
    return out


def stamp(layer, x, y, rows, legend, band):
    """Put a small hand-placed pixel pattern on a layer. rows: strings, one
    character per pixel; legend: {char: (ramp, shade)}; '.' leaves the pixel."""
    for j, row in enumerate(rows):
        for i, ch in enumerate(row):
            if ch == '.' or ch == ' ':
                continue
            r, s = legend[ch]
            layer.put(x + i, y + j, r, s, band)


def compose(layers, palette):
    """Stack layers the way the game does (nearest band wins, later layers
    win ties) and colour them. Returns RGBA uint8 (h, w, 4)."""
    h, w = layers[0].h, layers[0].w
    rank = np.zeros((h, w), np.int32)
    rgba = np.zeros((h, w, 4), np.uint8)
    for li, l in enumerate(layers):
        r = 1 + l.band.astype(np.int32) * 32 + li
        take = l.filled & (r >= rank)
        rank[take] = r[take]
        rgba[take, :3] = palette[l.ramp[take], np.minimum(5, l.shade[take])]
        rgba[take, 3] = 255
    return rgba
