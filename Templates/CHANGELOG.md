# Changelog

This document keeps track of the changes between versions of the framework.

## 1.5.0 (unreleased)

### Added

- FrameworkPlayground sample: an interactive scene to try out the framework (interact, pick up, put down, drop, sit, gaze)
- Interaction task (`AgentInteractionTask`) with `Interactable` component and `GoToAndInteract` task action, including full-body IK reaching
- Body IK for pick up, put down and interaction tasks; the IK defaults are configured on the agent's `MeshSockets`
- Item put down task and item drop task
- `OnTaskAborted` event on tasks
- Adaptive gaze: agents can look at each other, gaze targets are registered in a registry and can be grouped in categories
- Chair occupancy management, automatic standing up from chairs, movable chairs
- Automatic assignment of the NavMesh avoidance priority of agents
- `Create Agent from Humanoid Model` offers to straighten spread legs in the T-pose of a model, e.g. from MPFB, which made agents bowlegged. For existing agents there is the menu entry `Straighten Legs of Humanoid Model`
- Motion-captured animation clip `Crouch` in `MoCap3_crouch1.fbx`: crouching down and standing up again. It isn't used by the animator controller yet

### Changes

- The minimum Unity version is now 6000.3 (Unity 6.3 LTS)
- Queued tasks whose prerequisites failed or were aborted are now aborted instead of waiting forever
- Aborting tasks cleans up properly (sitting, rotation, animation, interaction)
- Sample folders were renamed to match the recommended order
- Sample assets were moved to `Runtime/SampleAssets`
- Interactions never change the agent's `AnimatorOverrideController` asset any more: each agent works on its own copy (`Agent.EnsureOverrideController()`)
- During body IK (interact, pick up, put down) legs and hips are released as soon as the agent moves, and spine and arm fade out for targets to the side of or behind the agent
- Adaptive gaze drops targets that were disabled or can't be looked at any more in the next frame
- Replaced the turn animations `Left Turn.anim` and `Right Turn.anim` with new clips in `AgentStandard@TurnLeft.fbx` and `AgentStandard@TurnRight.fbx`
- Removed the unused animation clips `Stand To Sit.anim` and `Sitting Idle.anim`. Sitting uses the clips in `MoCap3.5_sitting_refinement.fbx`
- Cleaned up the sitting animations: removed jitter and jumps of the hands and fingers. Seated agents now rest their hands on their thighs
- Straightened the legs in the T-poses of `human001.fbx` and `human003.fbx`, so that these agents are no longer bowlegged

### Breaking changes

- The minimum Unity version is now 6000.3 (Unity 6.3 LTS)
- `AdaptiveGaze.seeLayers` is obsolete and ignored. Gaze targets no longer need colliders and `AdaptiveGazeTarget` no longer adds a `BoxCollider`
- The default of `AdaptiveGaze.occlusionLayers` changed from Nothing (0) to Default (1) for new components
- `new AgentRotationTask(null)` is ambiguous now because of the new `Transform` overload. Cast the argument, e.g. `new AgentRotationTask((GameObject)null)`
- Sample folders were renamed. Re-import the samples after updating
- Task bundles now fail as soon as any subtask fails or is aborted, and abort the remaining subtasks
- Tasks whose prerequisites failed or were aborted are aborted instead of waiting forever
- `AgentSittingTask` and its `Chair` property use the `Chair` component instead of a `GameObject`. Add a `Chair` component to the chair and assign `SeatedHipPosition` and `StandingFeetPosition` (check the component for further required fields)
- `AgentPickUpTask.IKWeightIncrease` was removed
- `AgentWaitTask` uses scaled time, so it pauses at `Time.timeScale = 0`
- Standing up from a chair the agent isn't sitting on fails. Standing up while already standing succeeds
- A pick up fails if the item has moved out of range during the reach

## 1.4.0 (2026-06-15)

### Added

- Audio task: play pre-recorded audio on the agent
- Rotation task: rotate the agent by an angle, towards a position or towards a GameObject
- Sitting task: let the agent sit down on a chair
- Expanded avatar import: supports more diverse humanoid characters, especially MPFB and Microsoft Rocketbox avatars
- Realistic character models
- Tooltips as in-editor documentation of exposed fields on components
- Further documentation on how to add custom humanoid characters

### Changes
- Revamp of the behaviour tree, making it more robust
- Performance improvements for the aim task
- Stability and performance improvements for path calculation: the calculation now waits for the path to be computed, using the velocity in the meantime to keep the animation going. The path is only recomputes if the target moves
- Updated the project to Unity 6.4
- Switched project and assets to URP

## 1.3.0 (2024-11-18)

### Added
- The task queue can be cleared and tasks can be aborted
- Events to keep track of important events in the task queue, e.g., if it is empty
- Rotation task: Rotate the agent towards a point of interest, e.g., as a preparation for other tasks
- Sitting task: The agent can now sit down on chairs and surfaces
- Audio task: Play audio clips of pre-recorded speech on the agent
- Task bundles which combine multiple tasks into one composite task

## 1.2.1 (2024-03-18)

### Added
- Quality of life enhancements regarding the AdaptiveGaze feature
	- Start and Stop tasks
	- Autonomous gaze behavior can be overwritten with a specific target object
- Item pickup system now offers additional generic mesh sockets for less common item storage positions
- Automatic import feature for humanoid 3D models to turn them into fully functional agents
- Quick start guide introducing the first concepts and further documentation
- Documentation example for importing ReadyPlayerMe avatars and converting them to agents

### Changes
- Streamlined the setup process of a new agent
- AI navigation package is now correctly defined in the package dependencies
- Temporarily removed the behavior tree implementation so that compilations for devices work
- Aiming during animation tasks now considers the animation length
- Bone presets for aiming are not organized into own classes instead of string comparisons
- Unit tests now ensure the functionality of the sample scenes
- Documentation and sample scenes were updated

## 1.2.0 (2023-11-19)

### Added
- Inverse kinematic (IK) system which allows the agent to reach for objects or to target them
- IK targets for the head and hands
- IK support for animations, e.g., to point at objects
- Pointing animation
- Item interaction system which enables the agent to pick up objects, carry them around, and to drop them again
- Adaptive gaze system: an autonomous sub-system which lets the agent look around naturally based on calculated interest factors for items in the environment
- Support for layered animation combinations using body part masks
- Behavior tree runner as an alternative to the task-queue scheduler
- Visual editor for the behavior tree definition in the Unity editor

### Changes
- Project development now uses Unity 2022.3
- Bumped dependency of i5 Toolkit for Unity to 1.9.1

## 1.1.0 (2022-07-26)

### Added
- Parallel task structure which allows the agent to perform multiple animations
- Animation task
- Waiting task
- Task dependency implementation so that tasks on different body parts wait for another
- Waving and head shaking animations
- Example scenes demonstrating the parallel tasks

### Changes
- Task shortcuts now return the created and scheduled task object so that the code can add dependencies to it
- Agent now has one task manager for each relevant body region; the scheduling method can specify which body region is addressed

## 1.0.0 (2022-02-22)

### Added
- Project and package structure
- Sample agent 3D model
- Sample idle and walk animation
- Core task management system and task queue implementation
- Walking task
- Example scene demonstrating the walking tasks on a NavMesh