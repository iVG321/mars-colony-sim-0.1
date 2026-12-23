"""Cuts the recordings of real tools in game/sound out of the packs they come from (game/sound/SOURCES.md has the pages and the licence), and
brings them to one loudness. The packs are not in the repo: download them, unpack them into one folder.

  pip install numpy; ffmpeg with libvorbis on PATH
  python tools/sound/cut_recordings.py FOLDER              all of them
  python tools/sound/cut_recordings.py FOLDER site_drill   only those whose name starts with a word
"""
import glob, os, subprocess, sys
import numpy as np
from make_sounds import OUT, SR, db, ring_filter

# name: (recording, from s, to s)
CUTS = {
    "site_hammer_1": ("workshop - metal hammering 3", 0.05, 1.70), "site_hammer_2": ("workshop - metal hammering 3", 1.68, 3.20), "site_hammer_3": ("workshop - metal hammering 6", 0.10, 1.80),
    "site_hammer_4": ("workshop - metal hammering 6", 1.78, 4.25), "site_hammer_5": ("workshop - more metal hammering", 0.34, 1.90), "site_hammer_6": ("workshop - more metal hammering", 1.88, 3.42),
    "site_hammer_7": ("workshop - metal hammering", 0.28, 2.45), "site_hammer_8": ("workshop - dull hammering", 0.20, 2.32),
    "site_drag_1": ("workshop - dragging metal", 0.45, 3.35), "site_drag_2": ("workshop - dragging metal", 3.48, 5.70), "site_drag_3": ("workshop - dragging metal", 6.20, 8.48), "site_drag_4": ("workshop - dragging metal", 9.00, 11.35),
    "site_drill_1": ("workshop - drill1", 0.18, 2.60), "site_drill_2": ("workshop - drill2", 0.18, 3.75), "site_drill_3": ("workshop - drill4", 0.00, 5.10), "site_drill_4": ("workshop - drill5", 0.00, 3.10),
    "site_drill_5": ("workshop - drill5", 3.10, 5.50), "site_drill_6": ("workshop - drill short 1", 0.03, 1.50), "site_drill_7": ("workshop - drill long", 0.05, 5.10),
    "site_ratchet_1": ("workshop - ratchet1", 0.00, 1.70), "site_ratchet_2": ("workshop - ratchet1", 1.69, 3.40), "site_ratchet_3": ("workshop - ratchet1", 3.38, 5.15), "site_ratchet_4": ("workshop - ratchet2", 0.03, 2.10), "site_ratchet_5": ("workshop - ratchet2", 2.05, 3.95),
}
LOUD_DB = -28      # how loud each is where it sounds, as the ear weighs it


def load(folder, name):
    hits = [f for f in glob.glob(os.path.join(folder, "**", "*"), recursive=True) if os.path.splitext(os.path.basename(f))[0] == name]
    if not hits: sys.exit(f"{name} is not in {folder}")
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", hits[0], "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def loudness(x):
    """A-weighted, under the slope the game takes off its top (outside_db_oct: 3 dB an octave from 1000 Hz), over the tenths of a second in which it sounds."""
    f = lambda F: 12194 ** 2 * F ** 4 / ((F ** 2 + 20.6 ** 2) * np.sqrt((F ** 2 + 107.7 ** 2) * (F ** 2 + 737.9 ** 2)) * (F ** 2 + 12194 ** 2)) * 1.259 / np.maximum(1, F / 1000) ** 0.5
    y = ring_filter(np.pad(x, (0, SR // 2)), f)[:len(x)]
    e = np.convolve(y * y, np.ones(4410) / 4410, "same")
    return 10 * np.log10(np.mean(e[e > e.max() * 0.1]))


def main(folder, words):
    for name, (source, a, b) in CUTS.items():
        if words and not any(name.startswith(w) for w in words): continue
        x = load(folder, source)
        x = ring_filter(np.pad(x, (0, SR // 2)), lambda f: 1 / np.sqrt(1 + (90 / f) ** 6))[int(a * SR):int(b * SR)]      # the bench it lay on rumbles under 90 Hz
        n, m = int(0.008 * SR), int(0.12 * SR)
        x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m) ** 2
        x *= min(db(LOUD_DB - loudness(x)), db(-1.5) / np.abs(x).max())      # only ever turned up or down: squeezed, a click becomes a rattle in a pipe
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "5",
                        os.path.join(OUT, name + ".ogg")], input=(np.clip(x, -1, 1) * 32767).astype("<i2").tobytes(), check=True)
        print(f"{name:16}{len(x) / SR:6.2f} s  loud {loudness(x):6.1f} dB  peak {20 * np.log10(np.abs(x).max()):6.1f} dB")


if __name__ == "__main__":
    if len(sys.argv) < 2: sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2:])
