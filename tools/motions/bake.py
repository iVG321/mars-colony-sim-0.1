"""Bakes the clips of Quaternius' Universal Animation Library 1 and 2 (CC0) into game/art/crew/clips.bin, for game/View/Motions.cs.

    python tools/motions/bake.py UAL1.glb UAL2.glb

UAL1.glb: AnimationLibrary_Godot_Standard.glb  https://opengameart.org/content/universal-animation-library
UAL2.glb: UAL2_Standard.glb                    https://opengameart.org/content/universal-animation-library-2

Every clip but the root motion ones goes in, so choosing another one is a word in data/motions.json and no new bake. Per frame and joint it
keeps how far the joint is turned from the library's own standing pose (a quaternion in the figure's space), and where the hips are. No mesh,
no bone lengths: the game lays the turns on its own two figures.

The file, little endian: 'MOT1', joints, fps, libraries, clips (4 x i32); per library its joints' standing places (f32 x, y, z each);
per clip its name (u8 length, ascii), library, frames (2 x i32); then per clip, per frame: hips (3 x f32), a quaternion per joint (4 x i16).
"""
import json, struct, sys
from pathlib import Path
import numpy as np

FPS = 30
JOINTS = ["hips", "spine", "chest", "head", "arm_l", "fore_l", "hand_l", "arm_r", "fore_r", "hand_r", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r", "finger_l", "finger_r"]
NAMES = [
    ["DEF-hips", "DEF-spine.001", "DEF-spine.003", "DEF-head", "DEF-upper_arm.L", "DEF-forearm.L", "DEF-hand.L", "DEF-upper_arm.R", "DEF-forearm.R", "DEF-hand.R",
     "DEF-thigh.L", "DEF-shin.L", "DEF-foot.L", "DEF-thigh.R", "DEF-shin.R", "DEF-foot.R", "DEF-f_middle.01.L", "DEF-f_middle.01.R"],
    ["pelvis", "spine_01", "spine_03", "Head", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r",
     "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r", "middle_01_l", "middle_01_r"],
]


def qmul(a, b):
    ax, ay, az, aw = np.moveaxis(a, -1, 0); bx, by, bz, bw = np.moveaxis(b, -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def qinv(q): return q * np.array([-1, -1, -1, 1.0])
def turn(q, v): return qmul(qmul(q, np.concatenate([v, np.zeros(v.shape[:-1] + (1,))], -1)), qinv(q))[..., :3]


def from_matrix(m):
    """The unit quaternion of a rotation matrix."""
    k = np.array([[m[0, 0] - m[1, 1] - m[2, 2], 0, 0, 0], [m[0, 1] + m[1, 0], m[1, 1] - m[0, 0] - m[2, 2], 0, 0],
                  [m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], m[2, 2] - m[0, 0] - m[1, 1], 0], [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], m[0, 0] + m[1, 1] + m[2, 2]]]) / 3
    w, v = np.linalg.eigh(k)
    return v[:, np.argmax(w)]


class Glb:
    def __init__(self, path):
        b = Path(path).read_bytes()
        n = struct.unpack("<I", b[12:16])[0]
        self.j = json.loads(b[20:20 + n]); self.bin = b[28 + n:]
        self.parent = {c: i for i, nd in enumerate(self.j["nodes"]) for c in nd.get("children", [])}
        self.id = {nd.get("name"): i for i, nd in enumerate(self.j["nodes"])}

    def read(self, i):
        a = self.j["accessors"][i]; v = self.j["bufferViews"][a["bufferView"]]
        kind = {5126: ("<f4", 4), 5122: ("<i2", 2), 5123: ("<u2", 2), 5121: ("u1", 1), 5120: ("i1", 1)}[a["componentType"]]
        wide = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        at = v.get("byteOffset", 0) + a.get("byteOffset", 0); step = v.get("byteStride", kind[1] * wide)
        out = np.stack([np.frombuffer(self.bin, kind[0], wide, at + k * step) for k in range(a["count"])]).astype(np.float64)
        return np.maximum(out / {5122: 32767, 5123: 65535, 5121: 255, 5120: 127}[a["componentType"]], -1) if a.get("normalized") else out

    def standing(self, names):
        """Each joint's place and turn as the skin is bound."""
        skin = self.j["skins"][0]
        m = np.linalg.inv(self.read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1))
        slot = {self.j["nodes"][n].get("name"): k for k, n in enumerate(skin["joints"])}
        m = np.stack([m[slot[n]] for n in names])
        return m[:, :3, 3], np.stack([from_matrix(x[:3, :3] / np.linalg.norm(x[:3, :3], axis=0)) for x in m])

    def pose(self, anim, names):
        """Per frame each joint's place and turn in the figure's space."""
        moves = {}
        long = 0
        for c in anim["channels"]:
            s = anim["samplers"][c["sampler"]]
            t = self.read(s["input"])[:, 0]; long = max(long, t[-1])
            moves[(c["target"]["node"], c["target"]["path"])] = (t, self.read(s["output"]))
        n = max(2, int(round(long * FPS)) + 1)
        at = np.linspace(0, long, n)

        def track(node, path, rest):
            if (node, path) not in moves: return np.broadcast_to(np.array(rest, float), (n, len(rest)))
            t, v = moves[(node, path)]
            if len(t) == 1: return np.broadcast_to(v[0], (n, v.shape[1]))
            k = np.clip(np.searchsorted(t, at, "right") - 1, 0, len(t) - 2)
            u = np.clip((at - t[k]) / (t[k + 1] - t[k]), 0, 1)[:, None]
            a, b = v[k], v[k + 1]
            if path == "rotation": b = np.where((a * b).sum(1, keepdims=True) < 0, -b, b)
            o = a + (b - a) * u
            return o / np.linalg.norm(o, axis=1, keepdims=True) if path == "rotation" else o

        done = {}

        def world(node):
            if node in done: return done[node]
            nd = self.j["nodes"][node]
            p, q = track(node, "translation", nd.get("translation", [0, 0, 0])), track(node, "rotation", nd.get("rotation", [0, 0, 0, 1]))
            if node in self.parent:
                pp, pq = world(self.parent[node])
                p, q = pp + turn(pq, p), qmul(pq, q)
            done[node] = (p, q)
            return done[node]
        return [world(self.id[n]) for n in names]


def main():
    libs, clips = [], []
    for k, path in enumerate(sys.argv[1:3]):
        g = Glb(path)
        places, turns = g.standing(NAMES[k])
        libs.append(places)
        for a in g.j["animations"]:
            if "_RM" in a["name"] or any(c[0] == a["name"] for c in clips): continue
            pose = g.pose(a, NAMES[k])
            clips.append((a["name"], k, pose[0][0], np.stack([qmul(q, np.broadcast_to(qinv(turns[j]), q.shape)) for j, (_, q) in enumerate(pose)], 1)))
    out = bytearray(b"MOT1" + struct.pack("<4i", len(JOINTS), FPS, len(libs), len(clips)))
    for p in libs: out += p.astype("<f4").tobytes()
    for name, lib, hips, _ in clips: out += bytes([len(name)]) + name.encode() + struct.pack("<2i", lib, len(hips))
    for _, _, hips, q in clips:
        for f in range(len(hips)): out += hips[f].astype("<f4").tobytes() + np.round(q[f] * 32767).astype("<i2").tobytes()
    to = Path(__file__).resolve().parents[2] / "game/art/crew/clips.bin"
    to.write_bytes(out)
    print(f"{len(clips)} clips, {sum(len(c[2]) for c in clips)} frames, {len(out) // 1024} KB -> {to}")
    for p in libs: print({j: [round(float(x), 2) for x in v] for j, v in zip(JOINTS, p)})
    for name, lib, hips, _ in clips: print(f"  {name}: {len(hips) / FPS:.1f} s, hips y {hips[:, 1].min():.2f}..{hips[:, 1].max():.2f} z {hips[:, 2].min():.2f}..{hips[:, 2].max():.2f}")


main()
