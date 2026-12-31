"""Edit the existing cast's effort and breath takes for Najin's field arrival.

All inputs are credited in CAST.md. No dialogue, music, or external downloads.
With numpy, run from the game repository, passing --output for an audition.
"""
import argparse
from pathlib import Path
import wave

import numpy as np


def cut(bank, name, first, last, pace, tail, level):
    with wave.open(str(bank / ("Najin" + name + ".wav")), "rb") as src:
        assert (src.getnchannels(), src.getsampwidth(), src.getframerate()) == (1, 2, 32000)
        data = np.frombuffer(src.readframes(src.getnframes()), "<i2") / 32768.
    t = np.arange(int(32000 * (last - first) / ((pace + tail) * .5))) / 32000.
    at = first + t * (pace + (tail - pace) * t / (2 * t[-1]))
    clip = np.interp(at * 32000, np.arange(len(data)), data, left=0, right=0)
    # Keep the voice continuous at the cut, including the consonant onset.
    return (clip * level * np.sin(np.pi * .5 * np.clip(t / .017, 0, 1)) ** 2
            * np.sin(np.pi * .5 * np.clip((t[-1] - t) / .065, 0, 1)) ** 2)


def render(bank, output):
    for i, layers in enumerate([
        # A short, audible rush in, a hard push and a slow release.
        [(0., "Cue6", .45, .92, 1.060, .955, .43),
         (.353, "Check4", .16, .76, .991, .908, .99),
         (.825, "Cue4", .326, 1.512, .98, .94, .61)],
        # A longer, breaking cry followed by a single breath.
        [(0., "Cue6", .015, .49, .973, 1.025, .49),
         (.397, "Check5", .161, .835, .886, .895, .95),
         (1.083, "Cue6", 1.544, 2.64, 1.03, .945, .57)],
        [(0., "Cue5", .145, .648, 1.05, 1.018, .57),
         (.367, "Check2", .112, .627, .997, .972, .96),
         (.796, "Cue5", 1.193, 2.421, 1.001, .95, .69)]
    ]):
        tracks = [np.pad(cut(bank, *layer), (round(start * 32000), 0)) for start, *layer in layers]
        stage = np.zeros(max(map(len, tracks)) + 384)
        for line in tracks:
            stage[:len(line)] += line
        # Match the closest 100 ms to the cast's existing level. Keep
        # full headroom on the breath and do not gate its release.
        power = np.cumsum(np.insert(stage ** 2, 0, 0))
        rms = ((power[3200:] - power[:-3200]) / 3200).max() ** .5
        stage *= min(.80 / np.max(abs(stage)), .205 / rms)
        name = "NajinArrive" + str(i)
        with wave.open(str(output / (name + ".wav")), "wb") as dst:
            dst.setparams((1, 2, 32000, 0, "NONE", "not compressed"))
            dst.writeframes((stage * 32767).round().astype("<i2").tobytes())
        print(name, len(stage) / 32000, abs(stage).max())


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    bank = args.source or Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/Reflex"
    render(bank, args.output or bank)
