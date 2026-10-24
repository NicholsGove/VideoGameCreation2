"""Small mesh builder. Characters are made of lofted tubes: a list of
cross-sections (rounded boxes to ellipses) joined into a skin. Everything is
measured in sprite pixels: one unit of the model is one pixel on screen.

The character stands on z = 0, faces -Y, and its own left is +X."""
import math
import numpy as np


def frame_from_axis(origin, z_axis, x_hint=(1.0, 0.0, 0.0)):
    """A 4x4 matrix whose local Z runs along z_axis and whose local X stays
    as close to x_hint as it can."""
    z = np.asarray(z_axis, float)
    z = z / np.linalg.norm(z)
    x = np.asarray(x_hint, float)
    x = x - z * np.dot(x, z)
    if np.linalg.norm(x) < 1e-6:
        x = np.array([0.0, 1.0, 0.0]) - z * z[1]
    x = x / np.linalg.norm(x)
    y = np.cross(z, x)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, y, z, origin
    return m


class Mesh:
    """Vertices, polygons, and per-polygon material and contour group, with
    bone weights per vertex."""

    def __init__(self, name):
        self.name = name
        self.verts = []          # (x, y, z)
        self.weights = []        # {bone: weight} per vertex
        self.faces = []          # tuples of vertex indices (3 or 4)
        self.face_mat = []       # material name per face
        self.face_group = []     # contour group name per face
        self.props = {}          # custom properties for the Blender object

    def _add(self, p, w):
        self.verts.append((float(p[0]), float(p[1]), float(p[2])))
        self.weights.append(dict(w))
        return len(self.verts) - 1

    def loft(self, sections, mat, group, n=12, matrix=None, cap_start=True, cap_end=True, mat_fn=None):
        """sections: dicts with
             z      position along the loft axis
             rx, ry half sizes across it
             e      roundness: 2 is an ellipse, larger is boxier (default 2.4)
             ox, oy offset of the centre (default 0)
             w      {bone: weight}
           mat_fn(section_index, ring_index, angle) may return a different
           material for a quad (used for stripes, plackets, soles)."""
        m = np.eye(4) if matrix is None else np.asarray(matrix, float)
        rings = []
        for s in sections:
            e = s.get('e', 2.4)
            ring = []
            for i in range(n):
                t = (i + 0.5) / n * math.tau
                c, sn = math.cos(t), math.sin(t)
                x = s.get('ox', 0.0) + s['rx'] * math.copysign(abs(c) ** (2.0 / e), c)
                y = s.get('oy', 0.0) + s['ry'] * math.copysign(abs(sn) ** (2.0 / e), sn)
                p = m @ np.array([x, y, s['z'], 1.0])
                ring.append(self._add(p[:3], s['w']))
            rings.append(ring)
        for si in range(len(rings) - 1):
            a, b = rings[si], rings[si + 1]
            for i in range(n):
                j = (i + 1) % n
                self.faces.append((a[i], a[j], b[j], b[i]))
                mm = mat
                if mat_fn is not None:
                    mm = mat_fn(si, i, (i + 1.0) / n * math.tau) or mat
                self.face_mat.append(mm)
                self.face_group.append(group)
        for ring, s, do, flip in ((rings[0], sections[0], cap_start, True), (rings[-1], sections[-1], cap_end, False)):
            if not do:
                continue
            c = m @ np.array([s.get('ox', 0.0), s.get('oy', 0.0), s['z'], 1.0])
            ci = self._add(c[:3], s['w'])
            for i in range(n):
                j = (i + 1) % n
                self.faces.append((ci, ring[j], ring[i]) if flip else (ci, ring[i], ring[j]))
                self.face_mat.append(mat)
                self.face_group.append(group)
        return rings

    def limb(self, a, b, ra, rb, mat, group, bone, n=10, e=2.2, round_start=True, round_end=True, x_hint=(1.0, 0.0, 0.0), flat=(1.0, 1.0), mat_fn=None):
        """A tapered tube from a to b with rounded ends, rigid on one bone."""
        a, b = np.asarray(a, float), np.asarray(b, float)
        L = float(np.linalg.norm(b - a))
        m = frame_from_axis(a, b - a, x_hint)
        w = {bone: 1.0}
        secs = []
        if round_start:
            for k in (0.38, 0.75):
                secs.append({'z': -ra * (1 - k) * 0.9, 'rx': ra * math.sin(k * math.pi / 2) * flat[0], 'ry': ra * math.sin(k * math.pi / 2) * flat[1], 'e': e, 'w': w})
        steps = max(2, int(L / 1.5) + 1)
        for i in range(steps + 1):
            t = i / steps
            r = ra + (rb - ra) * t
            secs.append({'z': L * t, 'rx': r * flat[0], 'ry': r * flat[1], 'e': e, 'w': w})
        if round_end:
            for k in (0.75, 0.38):
                secs.append({'z': L + rb * (1 - k) * 0.9, 'rx': rb * math.sin(k * math.pi / 2) * flat[0], 'ry': rb * math.sin(k * math.pi / 2) * flat[1], 'e': e, 'w': w})
        return self.loft(secs, mat, group, n=n, matrix=m, mat_fn=mat_fn)

    def blob(self, centre, radii, mat, group, bone, n=14, rings=7, e=2.6, ez=2.4, squash_bottom=1.0, weights=None):
        """A rounded box or ellipsoid (the head, a hand, a bun of hair)."""
        cx, cy, cz = centre
        rx, ry, rz = radii
        w = weights or {bone: 1.0}
        secs = []
        for i in range(rings):
            t = (i + 0.5) / rings          # 0 bottom .. 1 top
            a = (t - 0.5) * math.pi
            zz = math.copysign(abs(math.sin(a)) ** (2.0 / ez), math.sin(a))
            rr = abs(math.cos(a)) ** (2.0 / ez)
            k = squash_bottom if zz < 0 else 1.0
            secs.append({'z': cz + rz * zz * k, 'rx': rx * rr, 'ry': ry * rr, 'e': e, 'ox': cx, 'oy': cy, 'w': w})
        return self.loft(secs, mat, group, n=n)

    def quad(self, pts, mat, group, bone):
        idx = [self._add(p, {bone: 1.0}) for p in pts]
        self.faces.append(tuple(idx))
        self.face_mat.append(mat)
        self.face_group.append(group)

    def arrays(self):
        """Triangles as arrays, for drawing without Blender."""
        v = np.array(self.verts, float)
        tris, mats, groups = [], [], []
        for f, m, g in zip(self.faces, self.face_mat, self.face_group):
            for k in range(1, len(f) - 1):
                tris.append((f[0], f[k], f[k + 1]))
                mats.append(m)
                groups.append(g)
        return v, np.array(tris, int), mats, groups


def cut(mesh, keep):
    """Drop the polygons whose centre fails keep(x, y, z)."""
    v = np.array(mesh.verts, float)
    faces, mats, groups = [], [], []
    for f, m, g in zip(mesh.faces, mesh.face_mat, mesh.face_group):
        c = v[list(f)].mean(axis=0)
        if keep(c[0], c[1], c[2]):
            faces.append(f)
            mats.append(m)
            groups.append(g)
    mesh.faces, mesh.face_mat, mesh.face_group = faces, mats, groups
