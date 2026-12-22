"""Cleans up the motion capture clip MoCap3_crouch1.fbx, in which the agent crouches down and stands up again.

- Removes tracking spikes and jitter
- Relaxes the fingers and holds them still
- Removes the shifts of the leg joints. Unity's humanoid retargeting discards them, which moved the feet of the agents
- Rotates the body back around the ankles. It leaned forward in the whole clip, as no camera filmed the actor from behind
- Plants the balls of the feet, which slid over the ground. The heels still lift

Only the rotation and translation curves inside the FBX file are replaced.

The input has to be the raw capture, not the cleaned clip. It is the version of the file in commit fd97b26:
    git show "fd97b26:Assets/Virtual Agents Framework/Runtime/Animations/MoCap3_crouch1.fbx" > raw.fbx

Usage (Blender 4.3, from any folder):
    blender -b --factory-startup -P Tools/Animation/clean_crouch_animation.py -- raw.fbx [--out FILE]
"""
import argparse
import math
import os
import re
import sys

import numpy as np
from mathutils import Euler, Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from clean_sitting_animation import (CLIP as SITTING_CLIP, UP, Skeleton, child, curl_fingers, gauss, median, parse_fbx,  # noqa: E402
                                     pose_limb, read_curves, read_t_pose, set_values, smooth_rotations, values, write_fbx)

CLIP = os.path.join(os.path.dirname(SITTING_CLIP), "MoCap3_crouch1.fbx")
KEYS_PER_SECOND = 24
TICKS_PER_SECOND = 46186158000  # time unit of FBX files
MAX_REACH = 0.99  # legs are never stretched further than this share of their length, so that the knees don't snap
DEFAULTS = {b"Lcl Translation": ("T", (0, 0, 0)), b"Lcl Rotation": ("R", (0, 0, 0)), b"Lcl Scaling": ("S", (1, 1, 1))}


def key_times(curve):
    return np.array(child(curve, b"KeyTime").props[0], dtype=np.int64)


def resample(curves):
    """Gives all curves a key on every frame. The exporter left out keys, which the filters need. Returns the key count."""
    every = [c for channels in curves.values() for channel in channels.values() for c in channel]
    start, end = min(key_times(c)[0] for c in every), max(key_times(c)[-1] for c in every)
    count = round((end - start) / TICKS_PER_SECOND * KEYS_PER_SECOND) + 1
    times = np.round(np.linspace(start, end, count)).astype(np.int64)
    for curve in every:
        assert len(child(curve, b"KeyAttrRefCount").props[0]) == 1
        set_values(curve, np.interp(times, key_times(curve), values(curve)))
        child(curve, b"KeyTime").props[0] = times
        child(curve, b"KeyAttrRefCount").props[0] = np.array([count], dtype=np.int32)
    return count


def read_defaults(root):
    """Local transforms of the objects without curves."""
    result = {}
    for elem in child(root, b"Objects").elems:
        if elem.id == b"Model":
            transform = {key: default for key, default in DEFAULTS.values()}
            transform.update({DEFAULTS[p.props[0]][0]: p.props[4:7] for p in child(elem, b"Properties70").elems
                              if p.props[0] in DEFAULTS})
            result[elem.props[1].split(b"\0")[0].decode()] = transform
    return result


def read_bone_offsets(meta):
    """Positions of the bones in their parents in Unity's import settings, converted to the FBX file's handedness and unit."""
    with open(meta, encoding="utf-8") as file:
        skeleton = file.read().split("    skeleton:")[1]
    return {m[0]: Vector((-float(m[1]), float(m[2]), float(m[3]))) * 100  # m to cm
            for m in re.findall(r"- name: ([^\n]+)\n.*?position: \{x: (\S+), y: (\S+), z: (\S+)\}", skeleton, re.S)}


def tilt_back(sk, count, angle):
    """Rotates the pelvis and everything above it backwards around the axis through both ankles."""
    forward = sum((sk.position("ball_" + s, 0) - sk.position("foot_" + s, 0) for s in "lr"), Vector())
    axis = UP.cross(forward - UP * forward.dot(UP)).normalized()
    for frame in range(count):
        pivot = (sk.position("foot_l", frame) + sk.position("foot_r", frame)) / 2
        turn = Matrix.Translation(pivot) @ Matrix.Rotation(-math.radians(angle), 4, axis) @ Matrix.Translation(-pivot)
        pelvis = turn @ sk.matrix("pelvis", frame)
        sk.t["pelvis"][frame] = sk.matrix(sk.parents["pelvis"], frame).inverted() @ pelvis.to_translation()
        sk.set_rotation("pelvis", frame, pelvis.to_quaternion())


def lower_hips(sk, targets):
    """Lowers the pelvis where a leg would have to stretch too far to reach its target."""
    count = len(next(iter(targets.values())))
    drop = np.zeros(count)
    for s, ankles in targets.items():
        for frame in range(count):
            hip, knee, ankle = (sk.position(b + s, frame) for b in ("thigh_", "calf_", "foot_"))
            reach = ((knee - hip).length + (ankle - knee).length) * MAX_REACH
            offset = hip - ankles[frame]
            horizontal = Vector((offset.x, 0, offset.z)).length
            drop[frame] = max(drop[frame], offset.y - math.sqrt(reach * reach - horizontal * horizontal))
    # The widened maximum keeps the smoothed curve above the required values
    widened = np.array([drop[max(0, i - 6):i + 7].max() for i in range(count)])
    drop = np.maximum(gauss(widened[:, None], 3)[:, 0], 0)
    for frame in range(count):
        parent = sk.matrix(sk.parents["pelvis"], frame)
        position = sk.position("pelvis", frame) - Vector((0, drop[frame], 0))
        sk.t["pelvis"][frame] = parent.inverted() @ position
    return drop.max()


def clean(root, t_pose, offsets, args):
    parents, curves = read_curves(root)
    count = resample(curves)
    translation, rotation, scale = {}, {}, {}
    for bone, default in read_defaults(root).items():
        t, r, s = (np.stack([values(c) for c in curves[bone][k]], axis=1) if k in curves.get(bone, {})
                   else np.tile(default[k], (count, 1)).astype(float) for k in "TRS")
        # The tracking is worst at the hands and feet
        size, sigma = (9, args.sigma * 1.5) if bone.startswith(("hand", "foot", "ball")) else (5, args.sigma)
        translation[bone] = [Vector(v) for v in gauss(median(t, 5), args.sigma)]
        rotation[bone] = smooth_rotations([Euler([math.radians(a) for a in v], "XYZ").to_quaternion() for v in r], size, sigma)
        scale[bone] = [Vector(v) for v in s]
    for bone in curves:
        if bone in t_pose and bone not in ("Root", "pelvis") and bone in parents:
            translation[bone] = [offsets[bone].copy() for _ in range(count)]
    sk = Skeleton(parents, translation, rotation, scale)

    ankles, feet = {}, {}
    for s in "lr":
        foot, ball = "foot_" + s, "ball_" + s
        planted = (sk.position(ball, 0) + sk.position(ball, count - 1)) / 2
        ankles[s] = [planted + sk.position(foot, f) - sk.position(ball, f) for f in range(count)]
        feet[s] = [sk.rotation(foot, f) for f in range(count)]
    tilt_back(sk, count, args.tilt)
    print("Hips lowered by up to %.1f cm" % lower_hips(sk, ankles))
    for s in "lr":
        for frame in range(count):
            curl_fingers(sk, frame, s, t_pose, 1)
            pose_limb(sk, frame, ["thigh_" + s, "calf_" + s, "foot_" + s], ankles[s][frame], sk.position("calf_" + s, frame))
            sk.set_rotation("foot_" + s, frame, feet[s][frame])

    for bone, channels in curves.items():
        if "R" in channels:
            previous, eulers = None, []
            for q in sk.r[bone]:
                previous = q.to_euler("XYZ", previous) if previous else q.to_euler("XYZ")
                eulers.append([math.degrees(a) for a in previous])
            for axis in range(3):
                set_values(channels["R"][axis], np.array(eulers)[:, axis])
        if "T" in channels:
            for axis in range(3):
                set_values(channels["T"][axis], np.array(sk.t[bone])[:, axis])


def main():
    parser = argparse.ArgumentParser(prog="clean_crouch_animation.py")
    parser.add_argument("input", help="the raw capture")
    parser.add_argument("--out", default=CLIP, help="output file, by default the clip in the package")
    parser.add_argument("--sigma", type=float, default=2, help="strength of the smoothing in frames")
    parser.add_argument("--tilt", type=float, default=5, help="how far the body is rotated backwards in degrees")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    root, version = parse_fbx.parse(args.input)
    clean(root, read_t_pose(CLIP + ".meta"), read_bone_offsets(CLIP + ".meta"), args)
    write_fbx(args.out, root, version)
    print("Written:", args.out)


if __name__ == "__main__":
    main()
