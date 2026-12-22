# Adaptive Gaze

To make an agent look more life like it can automatically look at objects in front of him, swerve between the objects, idle in between and pick up on sudden interest changes, like objects that start to move.
To get this functionally the <xref:i5.VirtualAgents.AdaptiveGaze> component needs to be added to the agent.
The automatic gaze is automatically overwritten if a <xref:i5.VirtualAgents.AgentTasks.AgentAnimationTask> is played on the head layer of the agent and will be reactivated when the animation ends. The selection of a gaze Target can also be overwritten, so that the agent looks constantly at the object specified in <xref:i5.VirtualAgents.AdaptiveGaze.OverwriteGazeTarget>.

## Algorithm
The agent scans for active targets in front of it that have the <xref:i5.VirtualAgents.AdaptiveGazeTarget> component and match the agent's `seeCategories` (or all targets if `seeCategories` is empty). Then, it assesses their visibility within its vision cone and checks for obstructions using the `occlusionLayers`. To determine the relevance to the agent, several factors are considered, including distance to the target, target-defined importance, duration of the agent's gaze, and perceived novelty.

`timeLookedAt` is modified in two ways:
- `timeLookedAt` increases every time that the item is looked at.
- `timeLookedAt` decreases every time that the item is not looked at.

`novelty` is modified in three ways:
- `novelty` increases by `5 / detectionInterval` when the selected gaze target changes.
- `novelty` increases by `10 / detectionInterval` if the `importance` of the item increased since the previous check.
- `novelty` decreases by `1 / detectionInterval` (clamped at `0`) on each evaluation while the item is looked at.


## Setup Requirements

- The agent needs the <xref:i5.VirtualAgents.AdaptiveGaze> component.
  - (Optional) Specific gaze categories to look for can be set in `seeCategories`. Leaving it empty means the agent looks at all targets regardless of category.
  - Objects that should obstruct the view of the agent need to be on specific layers, specified in `occlusionLayers` (default is `Default`).
- Objects that should be looked at need the <xref:i5.VirtualAgents.AdaptiveGazeTarget> component.
  - (Optional) A `gazeCategory` can be assigned on the target (default is `"Default"`).
  - Targets do not require colliders to be detected by the agent.

Targets automatically register with a central static registry upon being enabled and unregister when disabled, so no scene layers or colliders need to be configured for targets to be discovered.

## Starting and stopping adaptive gazing
<xref:i5.VirtualAgents.AdaptiveGaze.Activate> and <xref:i5.VirtualAgents.AdaptiveGaze.Deactivate> can be used to start and stop the adaptive gazing directly on the <xref:i5.VirtualAgents.AdaptiveGaze> component. 

The following shortcuts that are part of the task actions are also available to schedule adaptive gazing as a [task](task-system.md) :
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.ActivateOrDeactivateAdaptiveGaze*>: Start or stops adaptive gazing until it is stopped or started again. This is realized with a task that only runs once. This also automatically adds a <xref:i5.VirtualAgents.AdaptiveGaze> component if the agent doesn't have one.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.StartAdaptiveGazeForTime*>: Schedule a task that starts adaptive gazing for the specified time and then deactivates it by scheduling a wait task between a start and stop task. This will also stop adaptive gazing, when it was started with <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.ActivateOrDeactivateAdaptiveGaze*> before.

Starting the adaptive gaze as a task can be useful as it e.g. allows for the task to be scheduled or wait for a different task to finish using the <xref:i5.VirtualAgents.AgentTasks.AgentBaseTask.WaitFor*> function, see example scene.

## Options - <xref:i5.VirtualAgents.AdaptiveGaze>
The <xref:i5.VirtualAgents.AdaptiveGaze> component has several options that can be modified to fit the agents purpose or personality:
- `debugMode` enables or disables console logs and gizmos. When enabled, a 3D vision cone Gizmo and an occlusion-aware planar vision slice are drawn in the Scene view.
- `detectionRadius` defines how far the vision cone extends in front of the agent.
- `detectionAngle` defines the field of view angle (in degrees) of the vision cone.
- `seeCategories` defines which gaze categories the agent considers. If empty, all categories are considered.
- `occlusionLayers` defines the layers that can obstruct the view between the agent and a gaze target. Default is `Default`.
- `maxNumberOfTargetsInRange` should be an upper limit of how many items can be considered at once.
- `detectionIntervalWhenWalking` and `detectionIntervalWhenIdle` is the detection interval in which targets are checked for items in seconds.
  Longer intervals allow the agent to look after items that move, even when they move outside the detection cone.
- `chanceHighestRankedTarget`, `chanceSecondHighestTarget`, `chanceThirdHighestTarget` define the chances for looking at the most interesting, second interesting and third interesting item based on the calculated interest value.
- `chanceRandomTarget` defines the chance for looking at a random item in sight.
- `chanceIdleTarget` defines the chance for the agent to not look at anything specific and to play the idle animation instead.
- `lookSpeed` defines the speed at which the agent looks at and switches between targets.
- <xref:i5.VirtualAgents.AdaptiveGaze.OverwriteGazeTarget> defines a target that the agent will look at as long is it is set

## Options - <xref:i5.VirtualAgents.AdaptiveGazeTarget>
- `gazeCategory` defines the category of this target (e.g., `"Default"`, `"Item"`, `"Agent"`).
- `importance` defines how important the object is to any agent from 1-10.
  If the `importance` increases since the agent last looked at it, the `novelty` for that target will also be increased for that agent.
- `canCurrentlyBeLookedAt` can be used to switch the object's perceivability off.
  This is used by the `Item` component when the item is picked up or dropped.
- `targetObject` optional object or transform where the gaze should be directed (e.g. an agent's head). If not set, the object's root transform is used.

## Example Scenes

The framework contains one example scene that demonstrates the adaptive gaze functionality.
In that the agent walks past multiple objects with the <xref:i5.VirtualAgents.AdaptiveGazeTarget> component and looks at them dynamically.
The `AdaptiveGazeSampleController` adds multiple waypoints where the agent should walk. 
Optionally, the sample controller also provides options to overwrite the adaptive gaze at the beginning for a specified `AimAtTime`. 
Alternatively, while in play mode any object can be dragged into the <xref:i5.VirtualAgents.AdaptiveGaze.OverwriteGazeTarget> attribute of <xref:i5.VirtualAgents.AdaptiveGaze> to make the agent look at it constantly.

The example scene also demonstrates how the Shortcut Task actions can be used to activate adaptive gazing. Activate `useTaskActionsForAdaptiveGaze` on the controller to use that example in Play Mode.