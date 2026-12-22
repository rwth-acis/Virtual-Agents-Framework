"""Cleans up the motion capture clip MoCap3.5_sitting_refinement.fbx, which drives sitting down, sitting and standing up.

- Removes tracking spikes and jitter
- Relaxes the fingers and wrists, which the capture left clawed and with the palms facing upwards
- Rests the hands on the thighs while the agent is seated

Only the rotation and translation curves inside the FBX file are replaced. Rig, take name, frame range and Unity's import
settings (.meta) stay as they are.

The input has to be the raw capture, not the cleaned clip. It is the version of the file in commit 3a670ed:
    git show "3a670ed:Assets/Virtual Agents Framework/Runtime/Animations/MoCap3.5_sitting_refinement.fbx" > raw.fbx

Usage (Blender 4.3, from any folder):
    blender -b --factory-startup -P Tools/Animation/clean_sitting_animation.py -- raw.fbx [--out FILE]
"""
import argparse
import math
import os
import re
import sys

import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

import addon_utils

sys.path += [p for p in addon_utils.paths() if p not in sys.path]
from io_scene_fbx import encode_bin, parse_fbx  # noqa: E402

CLIP = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets",
                                     "Virtual Agents Framework", "Runtime", "Animations",
                                     "MoCap3.5_sitting_refinement.fbx"))
FIRST_FRAME = 3260  # Unity's number for the first key
# The hands move onto the thighs between the first two frames and leave them between the last two
HANDS_ON_THIGHS = (3284, 3312, 3352, 3376)
UP = Vector((0, 1, 0))
FINGERS = ("index", "middle", "ring", "pinky")
FINGER_CURL = {"index": (14, 20, 12), "middle": (18, 23, 14), "ring": (21, 25, 15), "pinky": (23, 26, 15)}
SEATED_CURL = 0.75  # flatter fingers on the thighs


# --- FBX access -----------------------------------------------------------------------------------------------------

def child(elem, name):
    return next(e for e in elem.elems if e.id == name)


def read_curves(root):
    """Returns the bones' parents, default transforms and curves: {bone: {"T"|"R"|"S": [curve x, y, z]}}."""
    objects = child(root, b"Objects")
    by_id = {e.props[0]: e for e in objects.elems}
    models = {i: e.props[1].split(b"\0")[0].decode() for i, e in by_id.items() if e.id == b"Model"}
    parents, nodes, curves = {}, {}, {}
    for c in child(root, b"Connections").elems:
        kind, source, target = c.props[:3]
        if kind == b"OO" and source in models and target in models:
            parents[models[source]] = models[target]
        elif kind == b"OP" and target in models and by_id[source].id == b"AnimationCurveNode":
            nodes[source] = (models[target], {b"Lcl Translation": "T", b"Lcl Rotation": "R", b"Lcl Scaling": "S"}[c.props[3]])
    for c in child(root, b"Connections").elems:
        if c.props[0] == b"OP" and c.props[2] in nodes:
            bone, channel = nodes[c.props[2]]
            curves.setdefault(bone, {}).setdefault(channel, [None] * 3)["XYZ".index(c.props[3].decode()[-1])] = by_id[c.props[1]]
    return parents, curves


def values(curve):
    return np.array(child(curve, b"KeyValueFloat").props[0], dtype=float)


def set_values(curve, data):
    child(curve, b"KeyValueFloat").props[0] = np.asarray(data, dtype=np.float32)


ADD = {"B": "add_bool", "C": "add_char", "Z": "add_int8", "Y": "add_int16", "I": "add_int32", "L": "add_int64",
       "F": "add_float32", "D": "add_float64", "R": "add_bytes", "S": "add_string", "i": "add_int32_array",
       "l": "add_int64_array", "f": "add_float32_array", "d": "add_float64_array", "b": "add_bool_array",
       "c": "add_byte_array"}


def write_fbx(path, root, version):
    def convert(elem):
        result = encode_bin.FBXElem(elem.id)
        for prop, kind in zip(elem.props, elem.props_type):
            getattr(result, ADD[chr(kind)])(prop)
        result.elems.extend(convert(e) for e in elem.elems)
        return result

    encode_bin.write(path, convert(root), version)


def read_t_pose(meta):
    """Local rotations of the T-pose in Unity's import settings, converted from Unity's to the FBX file's handedness."""
    with open(meta, encoding="utf-8") as file:
        skeleton = file.read().split("    skeleton:")[1]
    pattern = r"- name: (\S+)\n.*?rotation: \{x: (\S+), y: (\S+), z: (\S+), w: (\S+)\}"
    return {m[0]: Quaternion((float(m[4]), float(m[1]), -float(m[2]), -float(m[3])))
            for m in re.findall(pattern, skeleton, re.S)}


def palms_in_t_pose(parents, translation, scale, t_pose):
    """Direction in the hand's local space that Unity's retargeting treats as the palm, for each side.

    The palms should face down in a T-pose, but in this rig's T-pose they are turned by about 46 degrees. Retargeting
    adds this error to the hands of the agents. Posing the hands with this direction instead of the visible palm cancels it.
    """
    armature = next(b for b in translation if b not in parents)
    rotation = {b: [t_pose[b] if b != armature else next(q for n, q in t_pose.items() if n.endswith("(Clone)"))]
                for b in translation}
    sk = Skeleton(parents, translation, rotation, scale)
    return {s: sk.rotation("hand_" + s, 0).inverted() @ -UP for s in "lr"}


# --- Filters --------------------------------------------------------------------------------------------------------

def median(data, size):
    padded = np.pad(data, ((size // 2, size // 2), (0, 0)), mode="edge")
    return np.median(np.stack([padded[i:i + len(data)] for i in range(size)]), axis=0)


def gauss(data, sigma):
    radius = int(4 * sigma) + 1
    kernel = np.exp(-0.5 * (np.arange(-radius, radius + 1) / sigma) ** 2)
    # Mirrored through the end points, so that the first and the last pose stay in place
    padded = np.concatenate([2 * data[:1] - data[radius:0:-1], data, 2 * data[-1:] - data[-2:-radius - 2:-1]])
    return np.stack([np.convolve(c, kernel / kernel.sum(), "valid") for c in padded.T], axis=1)


def smooth_rotations(rotations, size, sigma):
    data = np.array([q[:] for q in rotations])
    for i in range(1, len(data)):
        if data[i] @ data[i - 1] < 0:
            data[i] *= -1
    return [Quaternion(q).normalized() for q in gauss(median(data, size), sigma)]


def smoothstep(x):
    x = min(max(x, 0), 1)
    return x * x * x * (x * (6 * x - 15) + 10)


# --- Posing ---------------------------------------------------------------------------------------------------------

class Skeleton:
    """Forward kinematics on the FBX file's local transforms."""

    def __init__(self, parents, translation, rotation, scale):
        self.parents, self.t, self.r, self.s = parents, translation, rotation, scale

    def matrix(self, bone, frame):
        local = Matrix.LocRotScale(self.t[bone][frame], self.r[bone][frame], self.s[bone][frame])
        parent = self.parents.get(bone)
        return self.matrix(parent, frame) @ local if parent else local

    def position(self, bone, frame):
        return self.matrix(bone, frame).to_translation()

    def rotation(self, bone, frame):
        return self.matrix(bone, frame).to_quaternion()

    def set_rotation(self, bone, frame, world):
        self.r[bone][frame] = (self.rotation(self.parents[bone], frame).inverted() @ world).normalized()

    def rotate(self, bone, frame, delta):
        self.set_rotation(bone, frame, delta @ self.rotation(bone, frame))


def hand_axes(skeleton, frame, s):
    """Direction of the fingers and normal of the palm (pointing out of the palm) of a hand."""
    hand = skeleton.position("hand_" + s, frame)
    along = (skeleton.position("middle_01_" + s, frame) - hand).normalized()
    across = skeleton.position("index_01_" + s, frame) - skeleton.position("pinky_01_" + s, frame)
    palm = along.cross(across) if s == "l" else across.cross(along)
    return along, palm.normalized()


def basis(along, palm):
    palm = (palm - along * palm.dot(along)).normalized()
    return Matrix((along, palm, along.cross(palm))).transposed().to_quaternion()


def curl_fingers(sk, frame, s, t_pose, amount):
    for finger in FINGERS:
        for joint in range(3):
            name = f"{finger}_0{joint + 1}_{s}"
            sk.r[name][frame] = t_pose[name].copy()
    for joint in range(3):
        sk.r[f"thumb_0{joint + 1}_{s}"][frame] = t_pose[f"thumb_0{joint + 1}_{s}"].copy()
    along, palm = hand_axes(sk, frame, s)
    axis = along.cross(palm).normalized()
    for finger in FINGERS:
        for joint in range(3):
            angle = math.radians(FINGER_CURL[finger][joint] * amount)
            sk.rotate(f"{finger}_0{joint + 1}_{s}", frame, Quaternion(axis, angle))


def pose_limb(sk, frame, bones, wrist, elbow_hint):
    """Two-bone IK: moves the wrist to the given position, with the elbow towards the hint. Also works for legs."""
    upper, lower, end = bones
    shoulder, elbow, hand = (sk.position(b, frame) for b in bones)
    l1, l2 = (elbow - shoulder).length, (hand - elbow).length
    offset = wrist - shoulder
    distance = min(offset.length, (l1 + l2) * 0.999)
    direction = offset.normalized()
    pole = elbow_hint - shoulder
    pole = (pole - direction * pole.dot(direction)).normalized()
    cosine = (l1 * l1 + distance * distance - l2 * l2) / (2 * l1 * distance)
    new_elbow = shoulder + direction * l1 * cosine + pole * l1 * math.sqrt(max(0, 1 - cosine * cosine))
    sk.rotate(upper, frame, (elbow - shoulder).rotation_difference(new_elbow - shoulder))
    elbow = sk.position(lower, frame)
    current = sk.position(end, frame) - elbow
    sk.rotate(lower, frame, current.rotation_difference(shoulder + direction * distance - elbow))


def orient_hand(sk, frame, s, t_pose, palm_local, along, palm):
    """Turns the hand towards the given axes. The forearm takes over the twist, the wrist only bends."""
    forearm = (sk.position("hand_" + s, frame) - sk.position("lowerarm_" + s, frame)).normalized()
    sk.r["hand_" + s][frame] = t_pose["hand_" + s].copy()
    current_along = hand_axes(sk, frame, s)[0]
    current_palm = sk.rotation("hand_" + s, frame) @ palm_local
    target = basis(along, palm) @ basis(current_along, current_palm).inverted()
    twist = 2 * math.atan2(Vector((target.x, target.y, target.z)).dot(forearm), target.w)
    twist = (twist + math.pi) % (2 * math.pi) - math.pi
    hand = target @ sk.rotation("hand_" + s, frame)
    sk.rotate("lowerarm_" + s, frame, Quaternion(forearm, twist))
    sk.set_rotation("hand_" + s, frame, hand)


def clean(root, t_pose, args):
    parents, curves = read_curves(root)
    translation, rotation, scale = {}, {}, {}
    for bone, channels in curves.items():
        t, r, s = (np.stack([values(c) for c in channels[k]], axis=1) for k in "TRS")
        count = len(t)
        is_hand = bone.startswith("hand")
        translation[bone] = [Vector(v) for v in gauss(median(t, 5), args.sigma)]
        rotations = [Euler([math.radians(a) for a in v], "XYZ").to_quaternion() for v in r]
        rotation[bone] = smooth_rotations(rotations, 9 if is_hand else 5, args.sigma)
        scale[bone] = [Vector(v) for v in s]
    for bone in curves:
        if bone not in parents:  # the armature object isn't animated
            assert np.ptp(np.stack([values(c) for c in curves[bone]["R"]]), axis=1).max() < 1e-3
    sk = Skeleton(parents, translation, rotation, scale)
    palms = palms_in_t_pose(parents, translation, scale, t_pose)

    # The agent looks where its feet point
    forward = sum(((sk.position("ball_" + s, 0) - sk.position("foot_" + s, 0)) for s in "lr"), Vector())
    forward = (forward - UP * forward.dot(UP)).normalized()
    meter = 0.418 / (sk.position("calf_l", 0) - sk.position("thigh_l", 0)).length

    for s in "lr":
        for frame in range(count):
            number = FIRST_FRAME + frame
            a, b, c, d = HANDS_ON_THIGHS
            seated = smoothstep((number - a) / (b - a)) * smoothstep((d - number) / (d - c))
            curl_fingers(sk, frame, s, t_pose, 1 + (SEATED_CURL - 1) * seated)

            hip, knee = sk.position("thigh_" + s, frame), sk.position("calf_" + s, frame)
            shoulder, elbow, wrist = (sk.position(n + s, frame) for n in ("upperarm_", "lowerarm_", "hand_"))
            side = sk.position("upperarm_l", frame) - sk.position("upperarm_r", frame)
            outward = (side - UP * side.dot(UP)).normalized() * (1 if s == "l" else -1)
            thigh = (knee - hip).normalized()
            above = (UP - thigh * UP.dot(thigh)).normalized()

            # Standing: the hand continues the forearm and the palm faces the leg
            forearm = (wrist - elbow).normalized()
            standing = basis(forearm, -outward - forward * 0.35)
            # Seated: the palm lies on the thigh, the fingers point to the knee and slightly inwards
            resting = basis((thigh - outward * args.inward - above * 0.12).normalized(), -above)
            on_thigh = hip.lerp(knee, args.along_thigh) + (above * args.height + outward * args.outward) / meter
            hint = shoulder + (-UP - forward * 0.5 + outward * 0.45) / meter

            pose_limb(sk, frame, [b + s for b in ("upperarm_", "lowerarm_", "hand_")], wrist.lerp(on_thigh, seated),
                      elbow.lerp(hint, seated))
            hand = standing.slerp(resting, seated).to_matrix()
            orient_hand(sk, frame, s, t_pose, palms[s], hand.col[0], hand.col[1])

    for bone, channels in curves.items():
        if bone not in parents:
            continue
        previous, eulers = None, []
        for q in sk.r[bone]:
            previous = q.to_euler("XYZ", previous) if previous else q.to_euler("XYZ")
            eulers.append([math.degrees(a) for a in previous])
        for axis in range(3):
            set_values(channels["R"][axis], np.array(eulers)[:, axis])
            set_values(channels["T"][axis], np.array(sk.t[bone])[:, axis])


def main():
    parser = argparse.ArgumentParser(prog="clean_sitting_animation.py")
    parser.add_argument("input", help="the raw capture")
    parser.add_argument("--out", default=CLIP, help="output file, by default the clip in the package")
    parser.add_argument("--sigma", type=float, default=2, help="strength of the smoothing in frames")
    parser.add_argument("--along-thigh", type=float, default=0.68, help="position of the wrists between hip (0) and knee (1)")
    parser.add_argument("--height", type=float, default=0.1, help="height of the wrists above the thigh bones in m")
    parser.add_argument("--outward", type=float, default=0.01, help="how far the wrists lie outside of the thigh bones in m")
    parser.add_argument("--inward", type=float, default=0.15, help="how much the fingers point inwards")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    root, version = parse_fbx.parse(args.input)
    clean(root, read_t_pose(CLIP + ".meta"), args)
    write_fbx(args.out, root, version)
    print("Written:", args.out)


if __name__ == "__main__":
    main()
