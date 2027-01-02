"""Edit the owner's summit field recording into the stereo Citadel loop.

Pass the original 20260919_135141.mp4 and the destination WAV. Requires
NumPy and FFmpeg. The camera file stays outside of the game repository.
"""
import argparse
from pathlib import Path
import subprocess
import wave

import numpy as np

RATE = 48000


def smooth(v):
    t = np.clip(v, 0, 1)
    return t * t * (3 - 2 * t)


def field_loop(sound):
    if len(sound) < 25 * RATE:
        raise ValueError("Expected the full 25-second summit recording")
    # Leave the microphone bump and stop button outside the loop. Work on
    # both channels together to preserve the direction of individual calls.
    sound = sound[RATE:25 * RATE].astype(np.float64)
    f = np.fft.rfftfreq(len(sound), 1 / RATE)
    # The main clusters are near 4.6, 6.2 and 8.5 kHz. Reject wind, nearby
    # conversation, breath and high-frequency microphone hiss.
    gain = .045 * smooth((f - 1000) / 1300) + .955 * smooth((f - 2150) / 1420)
    gain *= (1 - .32 * smooth((f - 5800) / 2680)) * (1 - smooth((f - 8820) / 2450))
    sound = np.fft.irfft(np.fft.rfft(sound, axis=0) * gain[:, None], axis=0)
    # Three close clicks. Patch them with adjacent air from the same take.
    for start, stop, offset in [(8.455, 8.562, -.163), (20.875, 21.00, .158),
                                 (22.815, 22.986, .257)]:
        i, j = round((start - 1) * RATE), round((stop - 1) * RATE)
        k = round(offset * RATE)
        phase = np.arange(j - i)
        blend = smooth(np.minimum(phase, phase[::-1]) / (.025 * RATE))[:, None] * np.pi / 2
        sound[i:j] = sound[i:j] * np.cos(blend) + sound[i+k:j+k] * np.sin(blend)
    # Correct a small microphone imbalance without erasing the natural ebb
    # in the last half. The middle of a continuous call becomes the seam.
    sound *= np.array([1.10, .90])
    sound = sound[round(.35 * RATE):round(23.85 * RATE)]
    n = round(2.5 * RATE)
    angle = smooth(np.linspace(0, 1, n))[:, None] * (np.pi / 2)
    head = sound[-n:] * np.cos(angle) + sound[:n] * np.sin(angle)
    loop = np.concatenate((head, sound[n:-n]))
    loop *= min(10 ** (-24 / 20) / np.sqrt(np.mean(loop ** 2)), .79 / np.max(np.abs(loop)))
    if not np.isfinite(loop).all() or np.max(np.abs(loop)) < .01:
        raise ValueError("Invalid source level")
    return loop


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("source", type=Path)
    p.add_argument("output", type=Path)
    p.add_argument("--ffmpeg", default="ffmpeg")
    args = p.parse_args()
    if args.output.suffix.lower() != ".wav" or args.source.resolve() == args.output.resolve():
        p.error("Choose a separate WAV destination")
    raw = subprocess.check_output([args.ffmpeg, "-v", "error", "-i", str(args.source),
                                   "-map", "0:a:0", "-t", "26", "-ac", "2",
                                   "-ar", str(RATE), "-f", "f32le", "-"])
    loop = field_loop(np.frombuffer(raw, dtype="<f4").reshape(-1, 2))
    with wave.open(str(args.output), "wb") as wav:
        wav.setparams((2, 2, RATE, 0, "NONE", "not compressed"))
        wav.writeframes(np.rint(loop * 32767).astype("<i2").tobytes())
    print(f"{len(loop)/RATE:.2f} s, RMS {10*np.log10(np.mean(loop**2)):.1f} dBFS, "
          f"peak {20*np.log10(np.max(np.abs(loop))):.1f} dBFS")


if __name__ == "__main__":
    main()
