"""Cut the CC0 location responses used by ValleyAudio. See FIELD_FOLEY.md.

Supply the numbered MP3 previews and the output folder on the command line.
Keep field_hull_foley.py next to this script.
"""
import argparse
from pathlib import Path

from field_hull_foley import extract

SOURCES = {
    "151065": "9f634a574fd40597e7a628bd461bf2e07b0244b923dbb673ba94fd6ac90f8893",
    "151066": "3fb7c8b0523a31fd021cf42c70fa36a470362117830a7450a16458a82122e8a9",
    "151067": "0203b09cf712a632f4bc53c5ec154df2a275067ec2f68d4b88dac47b4ee764a1",
    "151069": "645e5a6c876e666accd3bbaa42b2418f52362d491dd37c1a26d2a8f1138c7354",
    "151070": "0d01b0df774f31a4df3f205ef24fdfce49e2e2480c871a1cec1f5a3dd9dbbac8",
    "151071": "7c71a0fc6167f3b2f434e93bd973044e4c250c874a4b4014f49bcd9c6efcf2b0",
    "151075": "b1c06ee7fff07d8461b8d3a8ac2b6cbbbaf6f39c4e599e3f4c5b2c485450f839",
    "159707": "c7c3661f2a81ba9718290175b664192006e9947f4d4397952338a3ac2ce92292",
    "201667": "846c072c8ff752a4d5155e946226909d624da9666b38b030ea36adc1f13c0909",
    "201669": "9dd33b783c7f24e1d436d6d6943316289dbe97e1749e425dde45c393c5c3e5d6",
    "201670": "017be3dca57428cc57e09a4b072c539849aa25bb3dccf28368d1498f6a57f084",
    "249161": "5d54a4cdacac356ef630712a3a86e915d0eb3cb43a70fd108559bc37745d6742",
    "508747": "ac695311f800a63c255d456c2cd052dffbb6c0016e8ea061f183c10602298af9",
    "628693": "f045c0b52141036b224421a5b4c350690252906b6bf3e9d303441afd964dffc0",
    "760469": "a9c01da5a222045aa7b9057953878c11cb6b20940a9b4a945cc24bcffcb15f58",
    "855596": "0c7ec240bd89537a8927e85b7a693687992521e70b87985093e1110a0a153d2f",
    "880542": "4057360decd4f4087dd606e046e590f779d28c58fa1c9336e8c7df895b131373",
}
CUTS = {
    "ServiceReport": ("151075", 0.029, 0.389, 0.135),
    "ServiceReportB": ("151075", 0.871, 1.305, 0.113),
    "DoorBurst": ("201667", 0, 0.071, 0.009),
    "DoorLast": ("201667", 1.063, 1.39, 0.149),
    "DistantVolley": ("201669", 0.352, 0.443, 0.019),
    "DistantLast": ("201669", 2.151, 2.61, 0.179),
    "StreetRelease": ("201670", 2.928, 3.434, 0.242),
    "HeavyPulse": ("151071", 0.04, 0.476, 0.118),
    "HeavyStop": ("151069", 0.039, 0.783, 0.235),
    "HeavyRelease": ("151070", 0.069, 0.285, 0.029),
    "LightPulse": ("151065", 0.182, 0.701, 0.123),
    "LightStop": ("151066", 0, 0.749, 0.093),
    "LightRelease": ("151067", 0.079, 0.25, 0.037),
    "CompactSlide": ("880542", 8.743, 9.008, 0.054),
    "SwingClear": ("760469", 7.165, 7.615, 0.06),
    "TopBolt": ("628693", 1.731, 2.103, 0.062),
    "ForestTail": ("159707", 0.346, 1.059, 0.302),
    "StripLift": ("508747", 3.064, 3.38, 0.073),
    "StripPress": ("508747", 9.028, 9.785, 0.091),
    "StripLock": ("508747", 20.152, 20.772, 0.043),
    "ScopeLift": ("249161", 0.155, 0.452, 0.049),
    "ScopePull": ("249161", 0.665, 0.94, 0.056),
    "ScopeClose": ("249161", 1.611, 1.85, 0.063),
    "HeavyRange": ("855596", 0.0015, 0.941, 0.327),
}


if __name__ == "__main__":
    arg = argparse.ArgumentParser()
    arg.add_argument("source", type=Path)
    arg.add_argument("target", type=Path)
    arg.add_argument("--ffmpeg", default="ffmpeg")
    opts = arg.parse_args()
    extract(opts.ffmpeg, opts.source, opts.target, SOURCES, CUTS)

