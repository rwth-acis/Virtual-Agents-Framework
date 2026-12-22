# FreeMocap Recordings

FreeMocap allows the creation of motion-capture animations from real-life camera recordings. In theory, the animations should be ready to use in Unity, but in practice, they very likely need to be touched up. For this reason, if you want to do this, you should at least know the very basics of Blender, i.e., how to navigate the viewport, how to rotate, scale and move objects, and how to switch between different modes and windows, etc.
## Setup of the Recording
1. To download and install FreeMocap, you can follow the [guide](https://docs.freemocap.org/). The following points are tips and tricks we found to be important when creating previous recordings:
2. In our experience you need to use the multi camera setup for usable full body animations
3. The ChArUco board must be visible from at least two cameras at all times
4. The ChArUco board works better when printed on A3 format. 
5. Record outside or with lots of light
6. All cameras should film the whole body at all times, do not try to have cameras for certain body parts and details, it confuses the model
7. Our best setup was using six cameras. All positioned in a half circle in front of the actor. We had no cameras in the back, because the cameras have to be close enough to one another for the calibration to work.
8. With no camera in the back, the animation will be tilted forwards, but that can be fixed later.
9. Clap in the recording to sync the videos, as you cannot start them all at exactly the same time.

## Setup for the FreeMocap Software
1. For FreeMocap to work with the clips they must all be the same length, down to the frame. 
2. FreeMocap offers ways to sync the clips, but in our experience they were unreliable
3. Use a video editing software of your choice, e.g., kdenlive, to cut the videos to the same length manually
4. Sync up the frames where the actor's hands touch while clapping. Syncing up the sound may not work as different cameras have a different delay between video and sound.
5. In kdenlive there is a multitrack view in the monitor menu that allows you to see all videos side by side.
6. If the videos have different frame rates re-encode the smoother videos to have the same frame rate as the video with the lowest frame rate. 
7. Now you can input the files in the FreeMocap software and follow the guide to create the animations.

## Clean-up in Blender

Clean-up removes noise, but it can't repair a bad recording. If limbs are swapped, the body is tilted differently throughout the clip or the tracking is lost for longer than a few frames, record the motion again. This is usually faster and looks better.

Avoid correcting the animation frame by frame. It takes long and creates new jitter, because neighboring frames no longer fit together. Use filters on the whole curves instead, in the following order.

### 1. Prepare the animation

1. Open the Blender file from FreeMocap. If you recorded multiple animations or takes in one go, choose one and set its start and end frame in the timeline.
2. Bake the animation in pose mode with `Pose` -> `Animation` -> `Bake Action...`. Activate `Visual Keying` and `Clear Constraints`. Without this step, the movement only exists as constraints to empties and can't be edited.

### 2. Retarget to your character

FreeMocap outputs a rig in a T-pose. If your character has a different default pose (e.g. the A-pose of MakeHuman/MPFB) or a very different bone setup, retarget the animation in Blender first:

1. Import your character and install the [Rokoko Blender add-on](https://support.rokoko.com/hc/en-us/articles/4410463492241-How-to-install-the-Blender-plugin). It may ask you to install dependencies and to create an account. You only need its "Retargeting" section, in the sidebar of the 3D viewport.
2. Select the animation's rig as source and your character's rig as target. Click `Build Bone List` and check that all bones are assigned correctly.
3. In pose mode, move the animation's rig into exactly the same pose as your character's rig. `Pose` -> `Clear Transform` -> `All` resets it to the T-pose, which is a good starting point. To mirror your changes, activate the `X` next to the butterfly icon in the top right of the viewport.
4. Click `Current` next to `Use Pose` and then `Retarget Animation`.

### 3. Remove bone shifts

Only the hips may change their location, all other bones should only rotate. Unity discards the location of all other bones in humanoid animations, so a clip that relies on them looks right in Blender but wrong in Unity, e.g. with sliding feet.

Delete the location channels of all bones except the hips in the Graph Editor. Then reset the location of these bones with `Pose` -> `Clear Transform` -> `Location`.

### 4. Remove jitter

Select the bones in pose mode and their keyframes in the Graph Editor.

1. If there isn't a keyframe on every frame, add them with `Key` -> `Density` -> `Bake Keyframes`.
2. If the bones use Euler rotations, run `Key` -> `Discontinuity (Euler) Filter`. It removes jumps between -180 and 180 degrees, which smoothing would turn into spins.
3. Remove spikes. Delete the keyframes of the bad frames, so that Blender interpolates between the good ones. Do this before smoothing, which only turns a spike into a bump. `Normalize` makes it easier to find spikes in curves with different value ranges.
4. Smooth the curves with `Key` -> `Smooth` -> `Smooth (Gaussian)`. Start with the default values and increase the filter width if the jitter is still visible. `Butterworth Smooth` is an alternative that preserves fast movements better.

Hands and feet are tracked worst and may need stronger smoothing than the rest of the body. Too much smoothing makes movements look soft and floating.

### 5. Correct hands and feet

- **Fingers:** The finger tracking is usually not usable. Give the fingers one relaxed, slightly curled pose and delete all their other keyframes.
- **Palms:** Check that they face the body while the character is standing.
- **Feet:** Keep the balls of the feet in place while they are on the ground. The heels may lift. For this, add an `Inverse Kinematics` constraint with a chain length of 2 to each lower leg and use an empty at the ankle as its target. Then bake the action again as in step 1. If a knee snaps when the leg is almost straight, lower the hips slightly.

### 6. Fix constant offsets

Offsets such as a tilt of the whole body can be fixed without changing the original animation:

1. Open the `Nonlinear Animation` editor and turn the animation into a strip with `Push Down Action`.
2. Add a track above it. Set the blending of its strip to `Combine` and the extrapolation to `Hold Forward`.
3. Correct the pose in the first frame. The correction applies to the whole animation.
4. Bake the action again before exporting, as the export settings below don't include NLA strips.

A common case is a body that leans forward in the whole clip, which happens without a camera behind the actor. Look at the character from the side while it is standing: the hips should be above the ankles. Otherwise, rotate the hips back around the ankles by the same angle in all frames (5 degrees in our crouching animation). Keep the feet in place with the inverse kinematics from step 5, so that they don't tilt as well.

### Example scripts

The sitting and crouching animations of the framework were cleaned up with Python scripts that automate steps 3 to 5, and the crouching script also corrects a forward lean: [clean_sitting_animation.py](https://github.com/rwth-acis/Virtual-Agents-Framework/blob/develop/Tools/Animation/clean_sitting_animation.py) and [clean_crouch_animation.py](https://github.com/rwth-acis/Virtual-Agents-Framework/blob/develop/Tools/Animation/clean_crouch_animation.py). They are written for these two clips and don't work for others without changes, but they can serve as a starting point.

## Import to Unity
1. Make sure that scale is set to 1 and location is set to the origin. First export from Blender as an `.fbx`.  In the export options do the following:
   1. Enable `Selected Objects`
   2. Set `Object Types` to `Armature` and `Mesh`
   3. Set `Forward` to `Z Forward`
   4. Enable `Apply Transform`
   5. Under `Armature`, disable `Add Leaf Bones`, enable `Only Deform Bones`
   6. Enable `Animation`
   7. Disable `NLA Strips`
   8. Disable `All Actions`
2. Import in Unity as new asset. 
3. In the `Rig` tab, set the animation type to `Humanoid`. Open `Configure...` and check the T-pose: the arms should be horizontal, the palms should face down and the legs should be vertical. Unity adds every deviation to all poses of the animation, e.g. as turned hands. If the legs are spread, which is common for MPFB models, select the model and use the menu entry `Virtual Agents Framework` -> `Custom Agent Model Import` -> `Straighten Legs of Humanoid Model`.
4. In the `Animation` tab, activate `Bake Into Pose` for the root transform rotation, position (Y) and position (XZ) if the agent stays in place during the animation. Otherwise, an agent that crouches down can end up in mid-air.
5. Check the animation on multiple agents, e.g. on the mannequin and on an MPFB agent. Clips can look right on one model and wrong on another, because the proportions differ.
