"""Cuts the recordings of real tools in game/sound out of the two packs they come from (game/sound/SOURCES.md has the pages and the licence), and
brings them to one loudness. The packs are not in the repo: download them, unpack them into one folder.

  pip install numpy; ffmpeg with libvorbis on PATH
  python tools/sound/cut_recordings.py FOLDER              all of them
  python tools/sound/cut_recordings.py FOLDER site_drill   only those whose name starts with a word
"""
import glob, os, subprocess, sys, zlib
import numpy as np
import make_sounds
from make_sounds import OUT, SR, add, db, ring_filter

# name: (recording, from s, to s)
CUTS = {
    "site_hammer_1": ("workshop - metal hammering 3", 0.05, 1.70), "site_hammer_2": ("workshop - metal hammering 3", 1.68, 3.20), "site_hammer_3": ("workshop - metal hammering 6", 0.10, 1.80),
    "site_hammer_4": ("workshop - metal hammering 6", 1.78, 4.25), "site_hammer_5": ("workshop - more metal hammering", 0.34, 1.90), "site_hammer_6": ("workshop - more metal hammering", 1.88, 3.42),
    "site_hammer_7": ("workshop - metal hammering", 0.28, 2.45), "site_hammer_8": ("workshop - dull hammering", 0.20, 2.32),
    "site_drag_1": ("workshop - dragging metal", 0.45, 3.35), "site_drag_2": ("workshop - dragging metal", 3.48, 5.70), "site_drag_3": ("workshop - dragging metal", 6.20, 8.48), "site_drag_4": ("workshop - dragging metal", 9.00, 11.35),
    "site_drill_1": ("workshop - drill1", 0.18, 2.60), "site_drill_2": ("workshop - drill2", 0.18, 3.75), "site_drill_3": ("workshop - drill4", 0.00, 5.10), "site_drill_4": ("workshop - drill5", 0.00, 3.10),
    "site_drill_5": ("workshop - drill5", 3.10, 5.50), "site_drill_6": ("workshop - drill short 1", 0.03, 1.50), "site_drill_7": ("workshop - drill long", 0.05, 5.10),
    "site_ratchet_1": ("workshop - ratchet1", 0.00, 1.70), "site_ratchet_2": ("workshop - ratchet1", 1.69, 3.40), "site_ratchet_3": ("workshop - ratchet1", 3.38, 5.15), "site_ratchet_4": ("workshop - ratchet2", 0.03, 2.10), "site_ratchet_5": ("workshop - ratchet2", 2.05, 3.95),
    "bench_machine_1": ("workshop - machine", 0.38, 4.60), "bench_machine_2": ("workshop - machine", 4.60, 9.40), "bench_machine_3": ("workshop - machine", 9.40, 13.70),
    "bench_rummage_1": ("workshop - rummaging through nails", 0.45, 3.35), "bench_rummage_2": ("workshop - rummaging through nails", 3.62, 5.60), "bench_rummage_3": ("workshop - rummaging through nails", 5.60, 8.25),
    "bench_hammer_1": ("workshop - dull hammering", 0.20, 1.45), "bench_hammer_2": ("workshop - dull hammering", 1.50, 3.40), "bench_hammer_3": ("workshop - low hammering", 0.18, 1.75), "bench_hammer_4": ("workshop - low hammering", 2.18, 4.55), "bench_hammer_5": ("workshop - hammering on plastic", 0.25, 2.55),
    "bench_scrape_1": ("workshop - scrapes", 0.10, 2.58), "bench_scrape_2": ("workshop - scrapes", 2.60, 4.36), "bench_scrape_3": ("workshop - scrapes", 4.28, 6.50), "bench_scrape_4": ("workshop - scrapes", 8.60, 10.00),
    "place_1": ("metal_slam_01", 0.03, 0.50), "place_2": ("misc_15", 0.02, 0.46), "place_3": ("workshop - wood on wood thuds", 0.36, 0.80), "place_4": ("workshop - wood on wood thuds", 2.53, 2.98), "place_5": ("misc_03", 0.07, 0.58),
}

# Put together from several, each at its second and with its loudness against the others: (at s, recording, from s, to s, dB)
MIXES = {
    "broke_1": [(0, "motor workshop - drill4", 0.5, 3.6, -4), (1.75, "metal_slam_01", 0, 0.57, 0)],
    "broke_2": [(0, "motor workshop - drill2", 0.4, 3.0, -4), (1.70, "workshop - thuds", 0.05, 0.50, 0)],
    "broke_3": [(0, "motor workshop - drill long", 0.6, 4.2, -4), (1.80, "misc_03", 0.05, 0.60, 0)],
    "broke_4": [(0, "metal_slam_01", 0, 0.57, 0), (0.16, "workshop - loud clatter", 0.15, 1.50, -3), (1.35, "workshop - thuds", 0.85, 1.40, -6)],
    "broke_5": [(0, "misc_07", 0, 0.90, 0), (0.30, "workshop - metal clatter", 0.36, 1.50, -4), (1.50, "workshop - thuds", 0.55, 1.40, -7)],
}
for _i, (_latch, _door) in enumerate(((("lock_open_01", 0.03, 0.72), ("metal_slam_01", 0, 0.57)), (("metal_close_01", 0.04, 0.80), ("metal_slam_01", 0, 0.57)), (("lock_open_01", 0.03, 0.72), ("misc_07", 0, 0.90)), (("metal_close_01", 0.04, 0.80), ("workshop - thuds", 0.05, 0.50))), 1):
    MIXES[f"lock_in_{_i}"] = [(0, "air in", 0, 3.0, 0), (0, *_latch, -4), (2.05, *_door, 2)]
    MIXES[f"lock_out_{_i}"] = [(0, "air out", 0, 3.0, 0), (0, *_latch, -4), (2.20, *_door, 0)]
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


def cut(folder, name, a, b):
    """A piece of a recording with soft ends. "motor NAME": it runs down and seizes. "air in", "air out": an airlock's own air, made in code."""
    if name.startswith("air"): return make_sounds.lock_air(name == "air out")
    motor = name.startswith("motor ")
    x = load(folder, name.removeprefix("motor "))
    x = ring_filter(np.pad(x, (0, SR // 2)), lambda f: 1 / np.sqrt(1 + (90 / f) ** 6))[int(a * SR):int(b * SR)]      # the bench it lay on rumbles under 90 Hz
    if motor:
        t = np.arange(int(1.9 * SR)) / SR
        speed = 0.75 * np.clip(1 - t / 1.95, 0.04, 1) ** 0.8 * (1 - 0.25 * (np.sin(2 * np.pi * 5 * t) > 0.6))      # it catches five times a second on the way
        x = np.interp(np.cumsum(speed), np.arange(len(x)), x) * np.clip(1 - t / 1.9, 0, 1) ** 0.7
    n, m = int(0.008 * SR), min(int(0.12 * SR), len(x) // 2)
    x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m) ** 2
    return x


def main(folder, words):
    for name in [*CUTS, *MIXES]:
        if words and not any(name.startswith(w) for w in words): continue
        make_sounds.rng = np.random.default_rng(zlib.crc32(name.encode()))
        if name in CUTS: x = cut(folder, *CUTS[name])
        else:
            parts = [(at, cut(folder, source, a, b), level) for at, source, a, b, level in MIXES[name]]
            x = np.zeros(max(int(at * SR) + len(y) for at, y, _ in parts))
            for at, y, level in parts: add(x, y, at, db(level - loudness(y)))
        x *= min(db(LOUD_DB - loudness(x)), db(-1.5) / np.abs(x).max())      # only ever turned up or down: squeezed, a click becomes a rattle in a pipe
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "5",
                        os.path.join(OUT, name + ".ogg")], input=(np.clip(x, -1, 1) * 32767).astype("<i2").tobytes(), check=True)
        print(f"{name:16}{len(x) / SR:6.2f} s  loud {loudness(x):6.1f} dB  peak {20 * np.log10(np.abs(x).max()):6.1f} dB")


if __name__ == "__main__":
    if len(sys.argv) < 2: sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2:])
