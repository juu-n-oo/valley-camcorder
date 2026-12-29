"""Prepare short CC0 recordings for the existing runtime mechanical voices.

See FIELD_FOLEY.md for origins. Pass a folder containing the four named
Freesound HQ previews. No network or music input is used by this script.
"""
import argparse
from hashlib import sha256
from pathlib import Path
import subprocess
import wave

import numpy as np

RATE = 44100
SOURCES = {
    "46655": "5cb296a9aeb19ca7efdb4018988bb72df84bfba01438cea18ef550eb39d096ed",
    "588734": "d520011e3464430144895363d627304fdc8dd8739301f9dbe46150c2800fca82",
    "755495": "671cd518b7108dac47ba13a7d351202e7a4b384ed9f861eed564e8f1655ad79e",
    "773860": "f83c3e8f097081f370fd0927fe52f5aa5a4720a0021f4429a3ee39243cfd701a",
}
CUTS = {
    "PumpPull": ("755495", .176, .390, .020),
    "PumpClose": ("755495", .394, .679, .037),
    "PumpPullB": ("755495", 2.407, 2.601, .016),
    "PumpCloseB": ("755495", 2.605, 2.860, .036),
    "HullTouch": ("773860", 0, .242, .035),
    "HullRoll": ("773860", .250, .545, .028),
    "MagLock": ("588734", 1.346, 1.850, .052),
    "MagCatch": ("588734", .931, 1.230, .040),
    "TreeLine": ("46655", .385, 1.395, .335),
    "CarbineSnap": ("46655", .385, .631, .099),
}


def extract(ffmpeg, root, out):
    sources = {}
    out.mkdir(parents=True, exist_ok=True)
    for name, expected in SOURCES.items():
        mp3 = root / (name + ".mp3")
        if sha256(mp3.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Unexpected preview: {mp3}")
        args = [str(ffmpeg), "-nostdin", "-loglevel", "error", "-i", str(mp3),
                "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"]
        audio = subprocess.run(args, capture_output=True, check=True).stdout
        sources[name] = np.frombuffer(audio, "<f4")
    for clip, (source, begin, end, fade_out) in CUTS.items():
        lo, hi = round(begin*RATE), round(end*RATE)
        pcm = sources[source][lo:hi].astype(np.float64)
        if len(pcm) != hi-lo or not np.isfinite(pcm).all():
            raise ValueError(f"Invalid cut: {clip}")
        pcm -= pcm.mean()
        for edge, n in ((pcm, 28), (pcm[::-1], round(fade_out*RATE))):
            edge[:n] *= np.sin(np.linspace(0, np.pi/2, n))**2
        # Normalize after cutting to preserve MP3 overshoots in the float decode.
        pcm *= .89 / max(.003, float(np.max(np.abs(pcm))))
        data = np.rint(pcm*32767).astype("<i2")
        with wave.open(str(out / (clip + ".wav")), "wb") as dest:
            dest.setparams((1, 2, RATE, len(data), "NONE", "not compressed"))
            dest.writeframes(data.tobytes())
        print(clip, len(data), int(np.max(np.abs(data))), round(float(np.sqrt(np.mean(pcm*pcm))), 4))


if __name__ == "__main__":
    arg = argparse.ArgumentParser()
    arg.add_argument("source", type=Path)
    arg.add_argument("target", type=Path)
    arg.add_argument("--ffmpeg", default="ffmpeg")
    opts = arg.parse_args()
    extract(opts.ffmpeg, opts.source, opts.target)
