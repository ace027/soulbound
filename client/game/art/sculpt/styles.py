"""Hair styles, one function each. They take the head and give a Part. Add a new one here when another character could wear it too."""
from .hair import Hair


def tousled(head, color="8d6c5c", dark="54393c", light="b8937a", shine="f2dcc6", shade="b59aa6", seed=3):
    """Short tousled hair, parted on the left, longer at the nape. Points are (angle from the front, height angle, distance off the skull)."""
    H = Hair(head, color, dark, light, shine, (0.184, 0.012), seed, shade=shade)
    H.cap([(0, 36), (35, 30), (60, 16), (80, 2), (95, -4), (120, -22), (150, -38), (180, -42)])
    # fringe: a few big shapes, no two alike, swept to one side
    H.clump([(48, 85, .008), (14, 62, .020), (-10, 38, .033), (-30, 14, .027), (-50, -16, .016)], .040, split=4, spread=11, sweep=-10, flick=.004)
    H.clump([(48, 85, .008), (22, 60, .019), (3, 36, .032), (-10, 12, .024), (-13, -25, .013)], .030, split=3, spread=-9, sweep=8)
    H.clump([(52, 84, .008), (34, 58, .018), (24, 34, .029), (14, 12, .022), (12, -14, .013)], .024, split=2, spread=9, sweep=10)
    H.clump([(62, 84, .008), (44, 58, .019), (44, 34, .030), (50, 10, .025), (54, -20, .018)], .036, split=3, spread=-10, sweep=16, flick=.010)
    H.clump([(-55, 87, .008), (-26, 64, .019), (-46, 38, .031), (-62, 10, .025), (-72, -28, .018)], .036, split=3, spread=9, sweep=-14, flick=.012)
    H.clump([(80, 82, .006), (62, 54, .019), (60, 30, .022), (66, 6, .018), (72, -20, .012)], .030, split=2, spread=-6, sweep=-6)
    H.clump([(-80, 82, .006), (-66, 54, .018), (-70, 28, .020), (-80, 2, .016), (-84, -24, .012)], .030, split=2, spread=6, sweep=6)
    # beside the face, in front of the ears
    for s in (1, -1):
        H.clump([(s * 75, 80, .006), (s * 72, 50, .019), (s * 76, 18, .021), (s * 79, -16, .013), (s * 76, -60, .010)], .024, split=3, spread=7 * s, sweep=-14 * s)
        H.clump([(s * 95, 80, .008), (s * 92, 54, .021), (s * 97, 26, .031), (s * 108, -6, .027)], .040, split=3, spread=11 * s, sweep=16 * s, flick=.034)
        H.clump([(s * 112, 74, .008), (s * 108, 44, .022), (s * 112, 10, .024), (s * 122, -28, .018)], .036, split=2, spread=10 * s, sweep=12 * s, flick=.030, layer=1)
    # back: three layers, each tip turning out
    for lay, angles, top, end, width, lift, flick in ((0, (-165, -126, 124, 160), 84, 2, .050, .034, .040), (1, (-178, -148, -118, 116, 144, 174), 60, -28, .040, .025, .036), (2, (-176, -160, -144, -126, 128, 144, 160, 176), 25, -72, .030, .011, .022)):
        for a_ in angles:
            j = H.rnd.uniform(10, 24) * (1 if a_ > 0 else -1) * H.rnd.choice([1, 1, -1])
            e = end + H.rnd.uniform(-10, 10)
            H.clump([(a_ * .9, top, .008), (a_, top * .62 + e * .1, lift * .9), (a_, top * .28 + e * .35, lift), (a_, e, lift * .9)], width, split=3 if lay == 0 else 2, spread=14, sweep=j, flick=flick * H.rnd.uniform(.7, 1.3), layer=lay)
    # loose strands over everything
    for i in range(14):
        a_ = H.rnd.uniform(-175, 175)
        near = abs(a_) < 70
        e = H.rnd.uniform(-14, 4) if near else H.rnd.uniform(-30, 4)
        H.clump([(a_ * .8 + 12 * near, 82, .010), (a_ * .92, 52, .032), (a_, 24, .036), (a_, e, .028 if near else .032)], H.rnd.uniform(.006, .011), split=0, sweep=H.rnd.uniform(-22, 22), flick=.006 if near else .036, steps=10)
    # a few that stand up at the crown
    for a_, e, l in ((150, 44, .050), (-140, 50, .048), (100, 46, .046), (-95, 48, .044)):
        H.lock([(a_, 86, .008), (a_, 74, .026), (a_ + 6, 62, .038), (a_ + 14, e, l)], .024)
    return H.part()
