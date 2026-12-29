"""The bare body as one solid, its joints, its hands, and which bone moves what.

Body space: soles at z = 0, the middle at x = 0, facing -Y. Arms rest 45 degrees down. Made for a head 0.231 m high; the whole is scaled at the end.
"""
import numpy as np

from .form import *
from .solid import *

BASE = {
    # z, half width, front, back, middle y, squareness
    "trunk": [
        (0.780, 0.080, 0.060, 0.070, 0.012, 2.0),
        (0.830, 0.128, 0.078, 0.094, 0.010, 2.1),
        (0.880, 0.145, 0.082, 0.098, 0.010, 2.2),
        (0.930, 0.143, 0.082, 0.086, 0.008, 2.2),
        (0.980, 0.131, 0.080, 0.072, 0.004, 2.2),
        (1.030, 0.119, 0.078, 0.064, 0.002, 2.2),
        (1.080, 0.126, 0.082, 0.066, 0.002, 2.3),
        (1.140, 0.136, 0.089, 0.076, 0.004, 2.4),
        (1.200, 0.146, 0.093, 0.086, 0.006, 2.5),
        (1.260, 0.151, 0.092, 0.092, 0.010, 2.5),
        (1.310, 0.143, 0.082, 0.088, 0.014, 2.4),
        (1.350, 0.114, 0.064, 0.076, 0.020, 2.2),
        (1.380, 0.078, 0.050, 0.062, 0.024, 2.0),
        (1.400, 0.052, 0.042, 0.050, 0.026, 2.0),
    ],
    "neck": [(1.350, 0.056, 0.050, 0.052, 0.028, 2.0), (1.400, 0.0475, 0.045, 0.047, 0.026, 2.0), (1.450, 0.0445, 0.043, 0.046, 0.022, 2.0), (1.505, 0.0440, 0.042, 0.048, 0.022, 2.0)],
    "shoulder": (0.151, 0.012, 1.334), "elbow": (0.331, 0.022, 1.148), "wrist": (0.491, 0.004, 0.983),
    # along the arm: sideways (in the plane of the arm), front, back
    "arm": [(0.00, 0.049, 0.048, 0.048), (0.12, 0.049, 0.047, 0.046), (0.28, 0.041, 0.041, 0.041), (0.42, 0.038, 0.039, 0.039), (0.52, 0.0345, 0.034, 0.035),
            (0.62, 0.0365, 0.037, 0.034), (0.75, 0.0325, 0.032, 0.030), (0.90, 0.0245, 0.0215, 0.0210), (1.00, 0.0245, 0.0195, 0.0190)],
    "hip": (0.080, 0.010, 0.850), "knee": (0.092, 0.002, 0.468), "ankle": (0.100, 0.026, 0.085),
    # along the leg: sideways, front, back, forward shift
    "leg": [(0.00, 0.074, 0.076, 0.082, 0.0), (0.12, 0.074, 0.078, 0.080, 0.0), (0.30, 0.066, 0.071, 0.068, 0.0), (0.45, 0.053, 0.056, 0.054, 0.0), (0.505, 0.0485, 0.052, 0.050, 0.003),
            (0.60, 0.0490, 0.045, 0.058, 0.0), (0.70, 0.0510, 0.043, 0.064, 0.0), (0.85, 0.0390, 0.038, 0.045, 0.0), (1.00, 0.0320, 0.036, 0.036, 0.0)],
    "chest": 0.001,   # how far the chest muscles stand out
    "hand": 1.0,
}


class Body:
    def __init__(self, s=None):
        self.s = {**BASE, **(s or {})}
        s = self.s
        self.J = {k: np.array(s[k], float) for k in ("shoulder", "elbow", "wrist", "hip", "knee", "ankle")}
        d = self.J["wrist"] - self.J["elbow"]
        self.way = d / np.linalg.norm(d)

    # ---- the solid ------------------------------------------------------------------------

    def trunk(self, p):
        q = mirror(p)
        d = cuts(q, self.s["trunk"])
        m = self.s["chest"]
        if m:
            d = melt(d, ball(q, (0.064, -0.050 - m, 1.262), (0.084, 0.034, 0.050)), 0.060)
        d = melt(d, limb(q, [(0.02, 0.030, 1.420), (0.085, 0.026, 1.383), (0.144, 0.014, 1.344)], [(0, 0.034, 0.030, 0.034), (0.5, 0.036, 0.034, 0.038), (1, 0.046, 0.044, 0.044)]), 0.06)
        return melt(d, cuts(q, self.s["neck"]), 0.045)

    def arm(self, p, grow=0.0, rows=None):
        return limb(mirror(p), [self.J["shoulder"], self.J["elbow"], self.J["wrist"]], rows or self.s["arm"], up=(0, -1, 0)) - grow

    def leg(self, p, rows=None):
        return limb(mirror(p), [self.J["hip"], self.J["knee"], self.J["ankle"]], rows or self.s["leg"], up=(0, -1, 0))

    def bare(self, p):
        d = melt(self.trunk(p), self.arm(p), 0.045)
        return melt(d, self.leg(p), 0.030)

    # ---- hands ----------------------------------------------------------------------------

    def hand(self, curl=(16, 24, 16), thumb=(10, 14, 12), spread=4.0):
        """The left hand's solid. curl: how far the joints of the fingers bend, in degrees. The palm looks at the thigh, the thumb to the front."""
        k = self.s["hand"]
        x = self.way                                   # toward the fingertips
        y = np.array([0, -1.0, 0])                     # toward the thumb
        y = y - x * (x @ y)
        y /= np.linalg.norm(y)
        z = np.cross(x, y)                             # out of the back of the hand
        if z[0] < 0:
            z = -z
        o = self.J["wrist"]
        at = lambda a, b, c: o + (x * a + y * b + z * c) * k
        bones = []
        # fingers: root along, across, back; lengths; radii
        for i, (a, b, c, ls, r0, r1) in enumerate((
                (0.082, 0.0275, 0.002, (0.0400, 0.0245, 0.0195), 0.0088, 0.0066), (0.086, 0.0090, 0.004, (0.0445, 0.0275, 0.0205), 0.0090, 0.0068),
                (0.083, -0.0095, 0.003, (0.0410, 0.0255, 0.0200), 0.0086, 0.0065), (0.076, -0.0270, 0.000, (0.0320, 0.0195, 0.0180), 0.0077, 0.0060))):
            turn_, p0, side = 0.0, at(a, b, c), np.radians(spread * (1.5 - i))
            for j, l in enumerate(ls):
                turn_ += np.radians(curl[j] * (1 + 0.10 * i))
                d = (x * np.cos(side) + y * np.sin(side)) * np.cos(turn_) - z * np.sin(turn_)
                p1 = p0 + d * l * k
                ra, rb = r0 + (r1 - r0) * j / 3, r0 + (r1 - r0) * (j + 1) / 3
                bones.append((i, p0, p1, ra * k, rb * k))
                p0 = p1
        p0 = at(0.022, 0.022, -0.006)
        held = [at(0.050, 0.040, -0.027), at(0.076, 0.036, -0.051), at(0.092, 0.020, -0.060)] if isinstance(thumb, str) else None   # wrapped over the fingers
        for j, l in enumerate((0.040, 0.031, 0.025)):
            r = (0.0135, 0.0100, 0.0092, 0.0068)
            if held:
                bones.append((4, p0, held[j], r[j] * k, r[j + 1] * k))
                p0 = held[j]
                continue
            a = np.radians(44 - sum(thumb[:j + 1]) * 0.9)
            b = np.radians(24 + sum(thumb[:j + 1]) * 0.9)
            d = x * np.cos(a) + y * np.sin(a) * np.cos(b) - z * np.sin(a) * np.sin(b) - z * 0.10 * j
            d /= np.linalg.norm(d)
            p1 = p0 + d * l * k
            bones.append((4, p0, p1, r[j] * k, r[j + 1] * k))
            p0 = p1
        self._grip = np.mean([b[1] for b in bones if b[0] < 4] + [b[2] for b in bones if b[0] < 4], 0)
        frame = np.stack([x, y, z], 1)

        def f(p):
            q = (p - o) @ frame / k
            # palm: a flat, slightly cupped slab, wider at the knuckles
            wide = pchip([0, 0.03, 0.085], [0.0250, 0.0340, 0.0385], q[:, 0])
            deep = pchip([0, 0.03, 0.085], [0.0165, 0.0150, 0.0110], q[:, 0])
            e = 2.6
            m = ((np.abs(q[:, 1]) / wide) ** e + (np.abs(q[:, 2] + 0.0015 - 0.05 * q[:, 1] ** 2 / 0.04) / deep) ** e) ** (1 / e)
            r = np.hypot(q[:, 1], q[:, 2])
            d = np.where(m > 1e-6, r * (1 - 1 / np.maximum(m, 1e-6)), -0.012)
            over = np.maximum(-0.02 - q[:, 0], q[:, 0] - 0.082)
            d = np.where(over > 0, np.hypot(np.maximum(d, 0), over), d) * k
            for i in range(4):
                g = np.full(len(p), FAR)
                for n, a, b, ra, rb in bones:
                    if n == i:
                        g = melt(g, rod(p, a, b, ra, rb), 0.0025)
                d = melt(d, g, 0.007) if i == 0 else np.where(g < d + 0.02, melt(d, g, 0.0035), d)
            g = np.full(len(p), FAR)
            for n, a, b, ra, rb in bones:
                if n == 4:
                    g = melt(g, rod(p, a, b, ra, rb), 0.004)
            d = melt(d, g, 0.012)
            return melt(d, limb(p, [self.J["shoulder"], self.J["elbow"], self.J["wrist"]], self.s["arm"]), 0.010)
        return f

    # ---- weights --------------------------------------------------------------------------

    def weights(self, p, soft=1.0):
        """Shares of each bone at each point: a dict of arrays. Skin and the cloth on it use the same."""
        q = mirror(p)
        left = p[:, 0] >= 0
        J, z = self.J, q[:, 2]
        # up the trunk
        up = [("hips", None), ("spine", 1.000), ("chest", 1.130), ("neck", 1.392), ("head", 1.468)]
        w, rest = {}, np.ones(len(p))
        for (b, at), blend in zip(up[:0:-1], (0.018, 0.022, 0.055, 0.055)):
            k = ramp(z, at - blend, at + blend)
            w[b] = rest * k
            rest = rest * (1 - k)
        w["hips"] = rest
        # arms
        a, t = self.arm(p), self.trunk(p)
        along = (q - J["shoulder"]) @ ((J["elbow"] - J["shoulder"]) / np.linalg.norm(J["elbow"] - J["shoulder"]))
        ka = ramp(along, -0.035, 0.060) * (z > 1.0 - 2 * (q[:, 0] - 0.2))
        ka = np.where(q[:, 0] > 0.205, 1.0, ka) * ramp(t - a, -0.050, 0.030)
        ka = np.where(q[:, 0] > 0.24, (z < 1.36) * 1.0, ka)
        ks = ramp(q[:, 0], 0.045, 0.135) * ramp(z, 1.24, 1.34) * (1 - ka) * 0.75
        bis = lambda a_, b_, c_: ((b_ - a_) / np.linalg.norm(b_ - a_) + (c_ - b_) / np.linalg.norm(c_ - b_))
        n = bis(J["shoulder"], J["elbow"], J["wrist"])
        n /= np.linalg.norm(n)
        fore = ramp((q - J["elbow"]) @ n, -0.035, 0.035)
        hand = ramp((q - J["wrist"]) @ self.way, -0.022, 0.016)
        # legs
        kl = ramp(z, 0.915, 0.800) * ramp(q[:, 0], -0.02, 0.03) * (1 - ka)
        kl = np.where(z < 0.76, 1.0, kl) * (1 - ka)
        shin, foot = ramp(z, J["knee"][2] + 0.040, J["knee"][2] - 0.040), ramp(z, J["ankle"][2] + 0.040, J["ankle"][2] - 0.005)
        for b in list(w):
            w[b] = w[b] * (1 - ka) * (1 - ks) * (1 - kl)
        for s, on in (("_L", left), ("_R", ~left)):
            w["shoulder" + s] = ks * (1 - kl) * on
            w["arm" + s] = ka * (1 - fore) * on
            w["forearm" + s] = ka * fore * (1 - hand) * on
            w["hand" + s] = ka * fore * hand * on
            w["leg" + s] = kl * (1 - shin) * on
            w["shin" + s] = kl * shin * (1 - foot) * on
            w["foot" + s] = kl * shin * foot * on
        return w
