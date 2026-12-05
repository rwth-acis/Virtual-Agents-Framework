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
1. You should have got a Blender file from FreeMocap, but the animation probably needs some cleaning up.
2. If you recorded multiple animations or takes in one go, choose the one you want to start working with and set the start and end frames in the timeline.
3. Bake the animation in pose mode with `Pose` -> `Animation` -> `Bake action...`, there, activate `Visual Keying` and `Clear Local Constraints`, then click `OK`. If you do not do this, you only have movements as constraints in relation to Empties and cannot easily change anything.
4. Now you can remove jitter with the graph editor view. Here you can especially look at the rotations of certain bones and smooth out spikes with `Alt` + `S`. When `Normalise` is activated, the graphs are normalised between 1 and -1. This is helpful when value ranges are very high or very low, but sometimes it makes sense to disable this to see the real impact of what you are editing. The `Only show selected` button to the right of it, hides graphs of unselected bones.
5. Before cleaning up bigger issues you may want to retarget the animation. FreeMocap outputs an avatar with a T-pose as default. When later in Unity you want to apply the animation to a character with an A-pose as default (like those from MakeHuman/MPFB), or one with a vastly different bone setup, Unity might not be able to correctly assign the animation to them, and it ends up looking wrong. For retargeting you need to import your avatar to Blender and use the Rokoko Blender add-on. Get it [here]( https://support.rokoko.com/hc/en-us/articles/4410463492241-How-to-install-the-Blender-plugin). After installing it in Blender, open the Rokoko menu on the right side of the 3D viewport. Here you might need to install additional dependencies and create a Rokoko account. If you have issues, try out installing the beta version of the add-on. For our purposes, you can ignore all menu items not under "Retargeting". Begin by selecting the animation's rig as source and your character's rig as target. Click `Build Bone List`. Check if there are bones from your avatar that did not correctly get assigned to bones from the animation's rig. Then, in pose mode, move the animation's rig to be in the exact same pose as your avatar's rig. To get the rig into a T-pose, select `Pose` -> `Clear Transform`-> `All`. This is likely a better starting point than the first frame of your animation. To mirror any movements, click the `X` next to the butterfly-like icon in the top right of the viewport. When both rigs have the same pose, click `Current` next to `Use Pose` in the Rokoko menu, and then retarget with `Retarget Animation`. Your avatar should now move in sync with the initial animation rig. If anything looks slightly offset, you may try to undo the retarget, "overcorrect" the position of the rig, and re-retarget. If there are single bones that you cannot get to look correct, you can use `Copy Rotation` bone constraints. If you do this you have to follow up with another bake, done exactly as before.
6. To fix larger issues, like a tilt, the character clipping through the floor or body parts behaving in a wrong way, a workflow using Nonlinear-Animations works best. Open a new `Nonlinear Animation` window and enable `Only Show Selected`. Push the existing animation to an NLA strip using the `Push Down Action` button on top of it. Add a new track with `RMB` + `Add Track`. There, set blending to `Combine` and extrapolation to `Hold Forward` in the right panel. Now you can animate new keyframes on top of the animation nondestructively (the original animation can be retrieved by deleting all keyframes). To fix an issue at a specific part, place a keyframe before and after, then fix with a new corrected keyframe in the middle. To fix a general issue (like a tilt), just fix it in the first frame (or however often needed), and the fix should apply to all following frames automatically.    
 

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
3. Proceed in Unity like with all animations, i.e. set the armature to humanoid, etc. 