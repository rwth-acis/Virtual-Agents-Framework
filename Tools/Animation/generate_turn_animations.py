"""Generates AgentStandard@TurnLeft.fbx and AgentStandard@TurnRight.fbx from the mannequin's idle animation.

The clips are step turns on the spot. The framework rotates the agent itself (AgentRotationTask), so planted feet rotate
against that rotation to stay in place on the ground. This only fits exactly at the angular speed given by --speed.

Usage (Blender 4.3, from any folder):
    blender -b --factory-startup -P Tools/Animation/generate_turn_animations.py -- [--out FOLDER] [--speed 110] ...

By default the clips in the package are overwritten. Unity keeps the import settings (.meta files).
If --frames changes, also adapt the last frame of the clip in Unity's import settings.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

ANIMATIONS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets",
                                           "Virtual Agents Framework", "Runtime", "Animations"))
FPS = 30
STANCE = 0.62  # share of the cycle in which a foot is planted
FORWARD = Vector((0, -1, 0))  # the mannequin looks along -Y in Blender


def rotate_about_head(matrix, axis, degrees):
    """Rotates a bone matrix around its own head, about an axis of the armature space."""
    head = matrix.to_translation()
    return Matrix.Translation(head) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-head) @ matrix


def foot_motion(phase, amplitude):
    """Yaw relative to the agent (degrees), lift (0 to 1) and pitch (-1 to 1) of a foot."""
    if phase < STANCE:
        return amplitude - 2 * amplitude * phase / STANCE, 0, 0
    u = (phase - STANCE) / (1 - STANCE)
    eased = u * u * u * (u * (6 * u - 15) + 10)
    return -amplitude + 2 * amplitude * eased, math.sin(math.pi * u) ** 1.5, math.sin(2 * math.pi * u) * math.sin(math.pi * u)


def solve_leg(bones, side, target, foot_forward):
    """Two-bone IK: places the foot at the target matrix."""
    upper, lower, foot = bones["UpperLeg." + side], bones["LowerLeg." + side], bones["Foot." + side]
    hip, knee, ankle = (b.matrix.to_translation() for b in (upper, lower, foot))
    goal = target.to_translation()
    l1, l2 = (knee - hip).length, (ankle - knee).length
    distance = min((goal - hip).length, (l1 + l2) * 0.9995)
    direction = (goal - hip).normalized()
    # The knee points halfway between the foot's direction and the agent's forward direction
    pole = (target.to_3x3() @ foot_forward).xy.to_3d().normalized() * 0.5 + FORWARD * 0.5
    pole = (pole - direction * pole.dot(direction)).normalized()
    cos_hip = (l1 * l1 + distance * distance - l2 * l2) / (2 * l1 * distance)
    new_knee = hip + direction * l1 * cos_hip + pole * l1 * math.sqrt(max(0, 1 - cos_hip * cos_hip))

    def aim(bone, current, wanted):
        head = bone.matrix.to_translation()
        rotation = current.rotation_difference(wanted).to_matrix().to_4x4()
        bone.matrix = Matrix.Translation(head) @ rotation @ Matrix.Translation(-head) @ bone.matrix
        bpy.context.view_layer.update()

    aim(upper, knee - hip, new_knee - hip)
    lower_head = lower.matrix.to_translation()
    aim(lower, foot.matrix.to_translation() - lower_head, goal - lower_head)
    foot.matrix = target
    bpy.context.view_layer.update()


def generate(side, args):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ANIMATIONS, "AgentStandard@Idle.fbx"))
    scene = bpy.context.scene
    armature = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    bones = armature.pose.bones
    scene.render.fps = FPS
    frames = args.frames

    # The first idle frame is the base pose
    scene.frame_set(1)
    bpy.context.view_layer.update()
    base = {b.name: b.matrix.copy() for b in bones}
    basis = {b.name: b.matrix_basis.copy() for b in bones}
    armature.animation_data_clear()
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    for bone in bones:
        bone.rotation_mode = "QUATERNION"

    sign = 1 if side == "Left" else -1
    lead = "L" if side == "Left" else "R"
    amplitude = args.speed * frames / FPS * STANCE / 2
    foot_forward = {s: base["Foot." + s].to_3x3().inverted() @ FORWARD for s in "LR"}

    for frame in range(frames + 1):
        p = (frame % frames) / frames

        def wave(peak, harmonic=1):
            return math.cos(2 * math.pi * harmonic * (p - peak))

        for bone in bones:
            bone.matrix_basis = basis[bone.name]
        bpy.context.view_layer.update()

        feet = {s: foot_motion((p + STANCE + (0 if s == lead else 0.5)) % 1, amplitude) for s in "LR"}
        shift = feet["R"][1] - feet["L"][1]  # weight moves over the planted foot

        # Pelvis
        hips = base["Hips"].copy()
        hips.translation += Vector((0.027 * shift, 0, -0.003 - 0.003 * math.cos(4 * math.pi * p)))
        hips = rotate_about_head(hips, "Z", (0.06 * (feet["L"][0] + feet["R"][0]) + 3 * wave(0.80)) * sign)
        bones["Hips"].matrix = rotate_about_head(hips, "Y", 1.6 * shift)
        bpy.context.view_layer.update()

        # Upper body: the shoulders counter the pelvis, the head leads the turn and stays steady
        twist = wave(0.80) * sign
        rotations = [
            ("Spine", "Z", 3 * sign - 1.5 * twist), ("Chest", "Z", 3 * sign - 3 * twist),
            ("Spine", "X", 1.2 + 0.6 * wave(0.1, 2)), ("Spine", "Y", -1.6 * shift), ("Chest", "Y", -1.2 * shift),
            ("Neck", "Z", 5 * sign + 2 * twist), ("Head", "Z", 7 * sign + 2 * twist),
            ("Head", "Y", 1.2 * shift), ("Head", "X", -0.8 - 0.5 * wave(0.16, 2)),
        ]
        # Arms: swing in opposition, forearm and hand follow later, the outer arm trails behind
        for s, outward in (("L", 1), ("R", -1)):
            inner = 1 if s == lead else -1
            swing = outward * sign
            rotations += [
                ("Shoulder." + s, "X", -1.5 * swing * wave(0.80)),
                ("UpperArm." + s, "X", -(3.5 * inner + args.arm_swing * swing * wave(0.84) + 1.5 * wave(0.2, 2))),
                ("UpperArm." + s, "Y", -outward * (3 + 1.2 * wave(0.84) * swing)),
                ("LowerArm." + s, "X", -(6 + 0.65 * args.arm_swing * swing * wave(0.92))),
                ("Hand." + s, "X", -0.5 * args.arm_swing * swing * wave(0.99)),
            ]
        for name, axis, degrees in rotations:
            bones[name].matrix = rotate_about_head(bones[name].matrix, axis, degrees)
            bpy.context.view_layer.update()

        # Legs
        for s in "LR":
            yaw, lift, pitch = feet[s]
            target = base["Foot." + s].copy()
            target.translation.x += args.stance_width * (1 if s == "L" else -1)
            turn = Matrix.Rotation(math.radians(yaw) * sign, 4, "Z")
            target = turn @ target
            right = (turn.to_3x3() @ FORWARD).cross(Vector((0, 0, 1)))
            target = rotate_about_head(target, right, -16 * pitch)
            target.translation += Vector((0, 0, args.step_height * lift))
            solve_leg(bones, s, target, foot_forward[s])

        for bone in bones:
            bone.keyframe_insert("rotation_quaternion", frame=frame + 1)
        bones["Hips"].keyframe_insert("location", frame=frame + 1)

    name = "AgentStandard@Turn" + side
    armature.animation_data.action.name = "Turn " + side
    scene.name = name  # becomes the take name that Unity's import settings refer to
    scene.frame_start, scene.frame_end = 1, frames + 1
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(args.out, name + ".fbx"), object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_actions=False, bake_anim_simplify_factor=0.0)


def main():
    parser = argparse.ArgumentParser(prog="generate_turn_animations.py")
    parser.add_argument("--out", default=ANIMATIONS, help="output folder")
    parser.add_argument("--speed", type=float, default=110, help="angular speed of the agent in degrees per second")
    parser.add_argument("--frames", type=int, default=22, help="length of the loop (two steps) in frames at 30 fps")
    parser.add_argument("--stance-width", type=float, default=0.035, help="how far each foot moves outwards in m")
    parser.add_argument("--step-height", type=float, default=0.065, help="how high the feet are lifted in m")
    parser.add_argument("--arm-swing", type=float, default=6, help="swing of the upper arms in degrees")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    args.out = os.path.abspath(args.out)
    for side in ("Left", "Right"):
        generate(side, args)


main()
