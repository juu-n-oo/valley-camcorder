"""Close-mic return sounds for the game's 26 firing props. Pure synthesis.
Run from the project root with NumPy installed. Use --out DIRECTORY to audition
the short PCM clips in isolation. The runtime plays one existing pooled voice
at the actual return of the prop, never a delayed duplicate of its report.
"""
import argparse
import os
from pathlib import Path
import re
import uuid
import wave

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import numpy as np

HZ = 48000
OUT = Path("unity/Assets/Valley/Resources/FieldFoley")
# Each texture combines a damped broad knock and a much shorter edge.
# Centre, bandwidth, decay (ms), edge centre, edge width, edge ratio.
SHAPE = {
    "shell":    ( 675, 315, 10.2, 1890,  840, .48),
    "tab":      (1270, 470,  5.6, 3730, 1470, .34),
    "wheel":    ( 515, 280,  4.3, 1620,  690, .28),
    "axle":     ( 970, 225,  6.5, 4310, 1490, .55),
    "bead":     (1850, 540,  6.9, 5030, 1270, .41),
    "cradle":   ( 488, 231,  8.1, 1730,  875, .42),
    "velvet":   ( 227, 162, 22.1,  732,  430, .19),
    "linen":    ( 527, 403, 17.4, 2140, 1530, .19),
    "grommet":  ( 301, 148, 14.9,  899,  490, .34),
    "shoulder": ( 179, 102, 26.8,  514,  309, .37),
    "timber":   ( 313, 193, 16.2, 1180,  751, .41),
    "grain":    ( 735, 432, 11.6, 2610, 1370, .25),
    "box":      ( 245, 110, 18.4,  886,  450, .51),
    "pad":      ( 398, 194, 11.7,  977,  580, .37),
    "rail":     ( 677, 255,  7.8, 2470, 1070, .66),
    "nickel":   ( 918, 529,  5.2, 4780, 1880, .76),
    "catch":    (1255, 535,  4.6, 3690, 1170, .58),
    "rim":      ( 804, 371,  8.3, 2720, 1440, .52),
}
# Per model, approximate duration (ms), energy relative to the previous pooled
# texture, then successive contacts (delay in ms, texture, gain, colour).
SCORE = {
     1: (119, 1.21, [(0,"shell",1,.89),(2,"axle",.46,1.12),(14,"wheel",.81,1.1),
                     (27,"axle",.65,1.08),(43,"wheel",.60,.99),(66,"tab",.40,1)]),
     2: ( 97, 1.13, [(0,"shell",1,1.21),(1,"tab",.56,1.06),(14,"cradle",.69,1.16),
                     (22,"axle",.41,.95),(39,"wheel",.41,.89)]),
     3: (106, 1.08, [(0,"cradle",1,.96),(.6,"bead",.68,1.13),(9,"bead",.55,.91),
                     (26,"shell",.41,1.19),(35,"bead",.57,1.02),(56,"bead",.31,1.08)]),
     5: (154, 1.46, [(0,"box",1,.95),(2,"velvet",.78,1.1),(14,"linen",.36,.95),
                     (31,"rim",.49,.89),(56,"catch",.42,.87)]),
     6: (104, 1.12, [(0,"pad",1,.86),(.9,"nickel",.72,.91),(14,"rail",.70,.94),
                     (23,"grommet",.51,.94)]),
     7: ( 80, 1.01, [(0,"pad",1,1.18),(.7,"tab",.53,1.14),(8,"rail",.58,1.14),
                     (13,"shell",.40,1.08)]),
     8: (102, 1.15, [(0,"pad",1,.83),(.4,"rim",.60,.95),(6,"nickel",.54,.82),
                     (19,"catch",.52,1.06),(39,"rail",.40,1.15)]),
     9: ( 87, 1.08, [(0,"pad",1,1.03),(.6,"nickel",.65,1.08),(13,"rail",.68,1.02),
                     (15,"catch",.39,.94)]),
    10: ( 76, 1.00, [(0,"box",1,1.24),(.3,"nickel",.75,1.12),(7,"rail",.55,1.17),
                     (12,"rim",.45,1.08)]),
    11: ( 86, 1.03, [(0,"pad",1,1.12),(1,"rim",.77,1.14),(12,"box",.58,1.18),
                     (18,"catch",.36,1.17)]),
    12: (147, 1.42, [(0,"shoulder",1,1.11),(.8,"rail",.54,.92),(4,"linen",.31,1.1),
                     (33,"rim",.48,.83),(47,"grommet",.42,.91)]),
    13: (132, 1.36, [(0,"timber",1,.97),(1,"shoulder",.87,1.09),(7,"grain",.34,.97),
                     (32,"catch",.48,.96),(39,"rim",.33,.96)]),
    14: (143, 1.40, [(0,"shoulder",1,.97),(.8,"timber",.86,1.16),(9,"grain",.41,.92),
                     (20,"linen",.46,.88),(46,"rail",.37,1.05)]),
    15: (151, 1.45, [(0,"shoulder",1,.91),(1,"timber",.82,.91),(7,"rim",.32,.98),
                     (36,"timber",.74,1.12),(57,"linen",.32,.91)]),
    18: (136, 1.34, [(0,"shoulder",1,1.17),(.5,"box",.77,1.08),(12,"rim",.40,1.09),
                     (26,"rail",.42,1.02),(44,"linen",.31,1)]),
    19: (146, 1.39, [(0,"shoulder",1,1.04),(.9,"timber",.74,1.03),(9,"grain",.31,1.17),
                     (23,"velvet",.34,.93),(51,"catch",.39,.96)]),
    20: (123, 1.31, [(0,"shoulder",1,1.21),(.4,"rim",.53,1.20),(5,"box",.62,1.25),
                     (17,"tab",.49,1),(28,"linen",.27,1)]),
    21: ( 83, 1.02, [(0,"grommet",1,1.24),(.5,"rail",.77,1.15),(9,"nickel",.44,1.12),
                     (15,"pad",.51,1.14)]),
    22: ( 89, 1.06, [(0,"pad",1,.98),(.9,"shell",.54,.98),(12,"tab",.39,.97),
                     (21,"grommet",.47,1.14)]),
    23: ( 94, 1.09, [(0,"box",1,1.19),(.6,"rail",.77,.98),(6,"catch",.43,.92),
                     (18,"rim",.53,.86)]),
    24: (129, 1.38, [(0,"shoulder",1,1.12),(.7,"timber",.63,1.19),(3,"rim",.49,1.1),
                     (20,"grain",.55,.85),(36,"nickel",.37,.92)]),
    25: ( 98, 1.07, [(0,"grommet",1,1.18),(.2,"shell",.65,1.13),(9,"tab",.36,.85),
                     (14,"pad",.57,.91),(22,"linen",.22,1.14)]),
    26: (154, 1.41, [(0,"shoulder",1,.98),(.6,"box",.72,.91),(3,"velvet",.58,1.04),
                     (32,"rim",.48,1.02),(63,"catch",.32,.91)]),
    27: (166, 1.48, [(0,"shoulder",1,.88),(.2,"rail",.53,.83),(3,"grommet",.81,.85),
                     (26,"linen",.38,.93),(46,"rim",.43,.87),(56,"velvet",.32,.92)]),
    28: (138, 1.41, [(0,"shoulder",1,1.06),(1,"box",.68,1.05),(4,"rail",.50,.97),
                     (24,"rim",.50,.99),(39,"linen",.30,.91)]),
    29: (159, 1.43, [(0,"shoulder",1,.93),(.5,"grommet",.70,.98),(2,"nickel",.47,.92),
                     (26,"velvet",.35,1.11),(55,"rail",.47,1.1)]),
}


# A longer shift is heard when the toy is turned in the hands. The wheel
# sets brake at different times. The loose glass responds in a short cascade.
TURNS = {
    1: ("Axles", (266, 1.77, [
        (0,"shell",.75,.82), (4,"axle",.59,.77), (11,"wheel",.77,1.04),
        (19,"wheel",.48,1.03), (32,"wheel",.67,1.01), (49,"axle",.53,1.13),
        (64,"wheel",.65,.96), (86,"wheel",.58,.92), (112,"tab",.40,.95),
        (145,"wheel",.42,.86), (173,"axle",.37,.93), (207,"wheel",.26,.94),
    ])),
    2: ("Runner", (215, 1.64, [
        (0,"tab",.55,1.03), (2,"axle",.64,1.18), (8,"shell",.80,.99),
        (34,"cradle",.62,1.19), (59,"wheel",.37,.96), (85,"axle",.68,.81),
        (92,"tab",.60,1.12), (99,"wheel",.36,1.1), (109,"wheel",.27,1.07),
        (123,"wheel",.19,.92), (152,"cradle",.26,1.01),
    ])),
    3: ("Marbles", (247, 1.55, [
        (0,"bead",.75,.85), (1,"cradle",.86,.96), (14,"bead",.55,1.13),
        (33,"bead",.40,.98), (56,"shell",.60,1.18), (70,"bead",.51,1.04),
        (83,"bead",.36,.91), (94,"bead",.51,.86), (123,"bead",.38,.97),
        (128,"cradle",.37,.89), (158,"bead",.29,1.12), (183,"bead",.22,.92),
    ])),
}


def model(slot, take, turning=False):
    ms, energy, hits = TURNS[slot][1] if turning else SCORE[slot]
    rng = np.random.default_rng(161129 + slot * 41 + take + (3527 if turning else 0))
    n = round(ms * HZ / 1000)
    t = np.arange(n) * (1000 / HZ)
    freq = np.fft.rfftfreq(n, 1 / HZ)
    buf = np.zeros(n)

    def grain(centre, width):
        raw = np.fft.rfft(rng.standard_normal(n))
        band = np.exp(-.5*((freq-centre)/width)**2)
        band *= np.minimum(1, freq/120) * np.minimum(1, np.maximum(0, (10200-freq)/2900))
        v = np.fft.irfft(raw*band, n=n)
        return v / (np.std(v) + 1.e-10)

    for delay, material, gain, colour in hits:
        base, span, decay, edge, spread, grit = SHAPE[material]
        age = np.maximum(0, t - delay*rng.uniform(.925, 1.07))
        colour *= rng.uniform(.959, 1.039)
        decay *= rng.uniform(.914, 1.087)
        tail = np.exp(-age/decay)
        ramp = 1-np.exp(-age/(.12 + min(1.14, decay*.022)))
        if material in ("grain", "velvet", "linen"):
            ramp *= 1-np.exp(-age/2)
            tail *= .75 + .33*np.minimum(1.9, abs(grain(51, 31)))
        texture = grain(base*colour, span)*tail*ramp
        texture += grit*grain(edge*colour, spread)*np.exp(-age/(.75+decay*.31))*(1-np.exp(-age/.13))
        if material in ("bead","axle","nickel"):
            # Diffuse, inharmonic contact with a short, hand-damped ring.
            for band in (1.14, 1.89, 2.6):
                q = band*base*colour*rng.uniform(.89,1.12)
                texture += .138*grain(q, .059*q)*ramp*np.exp(-age/(1.52*decay))
        if material in ("shell", "bead", "axle", "box", "nickel", "timber"):
            # Pitched neither to a note nor to a regular sequence. Very short
            # inharmonic modes from tapping the differently coloured pieces.
            modes = {
                "shell":  (869, 1460, 2203, .19,  6.5),
                "bead":   (1928, 3374, 5756, .47, 10.8),
                "axle":   (1361, 2398, 5947, .26,  7.8),
                "box":    (315,  771, 1123, .16, 10.2),
                "nickel": (1557, 2850, 4623, .28,  8.7),
                "timber": (411,  639, 1142, .20,  9.2),
            }[material]
            for j, centre in enumerate(modes[:3]):
                omega = centre*colour*rng.uniform(.973, 1.025)*np.pi*.002
                fall = np.exp(-age*(1+.28*j)/modes[4])
                texture += modes[3]*np.sin(omega*age)*ramp*fall/(1+.23*j)
        buf += gain*rng.uniform(.91, 1.07)*texture
    if slot in (1, 7, 14, 18, 22, 24, 25, 29):
        # Trapped friction between the grip and the moving shell or cloth.
        centre = {1:840,7:1290,14:741,18:1660,22:1334,24:960,25:1517,29:1360}[slot]
        start = rng.uniform(4,11)
        duration = ms*(.28 if slot in (7, 18, 22) else .42)
        progress = np.clip((t-start)/duration,0,1)
        value = grain(centre,centre*.19)+.34*grain(centre*2.71,980)
        buf += value*(.127+.118*abs(grain(67,34)))*np.sin(np.pi*progress)**2
    buf -= np.mean(buf)
    buf *= np.minimum(t/.114,1) * np.minimum(1,(ms-t)/14)
    buf[-1] = 0
    # Compare integrated energy across takes. A soft shoulder is longer than
    # a tiny switch, and does not need the same maximum amplitude.
    buf *= energy / np.sqrt(np.dot(buf, buf)*1000/HZ)
    buf = .765 * np.tanh(buf/.765)
    buf *= min(.76/np.max(abs(buf)), energy / np.sqrt(np.dot(buf, buf)*1000/HZ))
    return np.rint(32767 * buf).astype("<i2")


def emit(folder):
    template = (OUT/"Bolt.wav.meta").read_text(encoding="utf-8-sig")
    folder.mkdir(parents=True, exist_ok=True)
    assert set(SCORE) == {1, 2, 3, 5, *range(6, 16), *range(18, 30)}
    jobs = [(slot, f"Return{slot:02d}", False) for slot in SCORE]
    jobs.extend((slot, item[0], True) for slot,item in TURNS.items())
    for slot, name, turning in jobs:
        for take in range(2):
            path = folder/f"Touch{name}{take}.wav"
            samples = model(slot, take, turning)
            with wave.open(str(path),"wb") as w:
                w.setparams((1, 2, HZ, len(samples), "NONE", "not compressed"))
                w.writeframes(samples.tobytes())
            meta = path.with_name(path.name+".meta")
            if not meta.exists():
                uid = uuid.uuid5(uuid.NAMESPACE_URL, "valley-camcorder/foley/"+path.name).hex
                meta.write_text(re.sub("guid: [0-9a-f]+", "guid: "+uid, template), encoding="utf-8")
    print(f"Generated {2*len(SCORE)} return and {2*len(TURNS)} movement clips in {folder}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=OUT)
    emit(parser.parse_args().out)

