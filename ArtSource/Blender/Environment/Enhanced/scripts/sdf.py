"""Small signed-distance sculpting kit: blend soft shapes like clay, then turn them into a smooth mesh."""
import numpy as np


class Clay:
    def __init__(self, lo, hi, step=.012):
        self.lo, self.step = np.array(lo, float), step
        self.n = np.ceil((np.array(hi, float) - self.lo) / step).astype(int) + 1
        g = np.meshgrid(*[self.lo[i] + np.arange(self.n[i]) * step for i in range(3)], indexing="ij")
        self.p = np.stack(g, -1)
        self.d = np.full(self.p.shape[:3], 9.0)

    # ---- shapes
    def ellipsoid(self, c, r):
        q, r = self.p - np.array(c), np.array(r, float)
        k0 = np.linalg.norm(q / r, axis=-1)
        k1 = np.linalg.norm(q / (r * r), axis=-1) + 1e-9
        return k0 * (k0 - 1) / k1

    def lock(self, pts, radii, flat=None):
        """Tapered strand through points. flat=(axis vector, factor) squashes its cross-section."""
        out = np.full(self.d.shape, 9.0)
        pts = [np.array(p, float) for p in pts]
        for a, b, ra, rb in zip(pts[:-1], pts[1:], radii[:-1], radii[1:]):
            pa, ba = self.p - a, b - a
            h = np.clip((pa @ ba) / (ba @ ba), 0, 1)[..., None]
            v = pa - h * ba
            if flat:
                ax = np.array(flat[0], float); ax /= np.linalg.norm(ax)
                v = v + ax * ((v @ ax)[..., None]) * (1 / flat[1] - 1)
            out = np.minimum(out, np.linalg.norm(v, axis=-1) - (ra + (rb - ra) * h[..., 0]))
        return out

    # ---- operations
    def add(self, s, k=.02):
        h = np.clip(.5 + .5 * (self.d - s) / k, 0, 1)
        self.d = self.d * (1 - h) + s * h - k * h * (1 - h)

    def cut(self, s, k=.02):
        """Remove the inside (negative side) of s."""
        h = np.clip(.5 - .5 * (self.d + s) / k, 0, 1)
        self.d = self.d * (1 - h) - s * h + k * h * (1 - h)

    # ---- meshing (surface nets)
    def mesh(self):
        d = self.d
        inside = d < 0
        c = np.zeros(np.array(d.shape) - 1, int)
        for i in range(8):
            o = [(i >> a) & 1 for a in range(3)]
            c += inside[tuple(slice(o[a], d.shape[a] - 1 + o[a]) for a in range(3))]
        act = (c > 0) & (c < 8)
        idx = np.full(act.shape, -1); idx[act] = np.arange(act.sum())
        cells = np.argwhere(act)
        acc, cnt = np.zeros((len(cells), 3)), np.zeros(len(cells))
        for ax in range(3):
            for u in (0, 1):
                for v in (0, 1):
                    o = [0, 0, 0]; o[(ax + 1) % 3], o[(ax + 2) % 3] = u, v
                    a = cells + o; b = a.copy(); b[:, ax] += 1
                    da, db = d[tuple(a.T)], d[tuple(b.T)]
                    m = (da < 0) != (db < 0)
                    t = da[m] / (da[m] - db[m])
                    q = a[m].astype(float); q[:, ax] += t
                    acc[m] += q; cnt[m] += 1
        verts = self.lo + acc / cnt[:, None] * self.step
        faces = []
        for ax in range(3):
            u, v = (ax + 1) % 3, (ax + 2) % 3
            s0 = [slice(None)] * 3; s1 = [slice(None)] * 3
            s0[ax] = slice(0, -1); s1[ax] = slice(1, None)
            e = np.argwhere(inside[tuple(s0)] != inside[tuple(s1)])
            e = e[(e[:, u] > 0) & (e[:, v] > 0) & (e[:, u] < act.shape[u]) & (e[:, v] < act.shape[v])]
            for q in e:
                ids = []
                for du, dv in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
                    w = q.copy(); w[u] += du; w[v] += dv
                    ids.append(idx[tuple(w)])
                if min(ids) < 0:
                    continue
                faces.append(ids if inside[tuple(q)] else ids[::-1])
        return verts, faces
