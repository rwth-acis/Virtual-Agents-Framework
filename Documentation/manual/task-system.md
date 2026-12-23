# Task System

A possible way to influence the agent's behaviour is to assign tasks to the agent which the agent then works on.

## Tasks

Tasks are the elements which tell the agent what to do.

### Structure

All tasks need to implement the <xref:i5.VirtualAgents.AgentTasks.IAgentTask> interface.
It determines the necessary methods that a task must have like <xref:i5.VirtualAgents.ITask.StartExecution(i5.VirtualAgents.Agent)> to start the task's execution or <xref:i5.VirtualAgents.ITask.Tick(i5.VirtualAgents.Agent)> which is called every frame during the execution.

### Pre-Implemented Tasks

The Virtual Agents Framework contains an ever-growing collection of pre-implemented tasks.
These tasks are meant as a starting point for composing behaviours of agents.
Currently, the following tasks exist and can already be used:
- <xref:i5.VirtualAgents.AgentTasks.AgentAnimationTask>: Play animations on the agent
- <xref:i5.VirtualAgents.AgentTasks.AgentMovementTask>: Let the agent walk to a given location or follow an object dynamically
- <xref:i5.VirtualAgents.AgentTasks.AgentWaitTask>: Let the agent wait for a specific amount of time
- <xref:i5.VirtualAgents.AgentTasks.AgentRotationTask>: Let the agent rotate to a specific angle, towards a specific object or towards coordinates
- <xref:i5.VirtualAgents.AgentTasks.AgentPickUpTask>: Let the agent pickup an object next to them
- <xref:i5.VirtualAgents.AgentTasks.AgentPutItemDownTask>: Let the agent put down a held item onto a target transform
- <xref:i5.VirtualAgents.AgentTasks.AgentDropTask>: Let the agent drop an object or all objects that the agent is holding
- <xref:i5.VirtualAgents.AgentTasks.AgentSittingTask>: Let the agent sit down on or stand up from a <xref:i5.VirtualAgents.Chair>, see [sitting](sitting.md) for more information
- <xref:i5.VirtualAgents.AgentTasks.AgentInteractionTask>: Let the agent interact with scene objects or play dynamic interaction animations with optional IK targeting
- <xref:i5.VirtualAgents.AgentTasks.AgentAdaptiveGazeTask>: Starts or stops the [adaptive gaze](adaptive-gaze.md) feature.
- <xref:i5.VirtualAgents.AgentTasks.AgentAudioTask>: Let the agent play an audio clip, see [audio](audio.md) for more information
- <xref:i5.VirtualAgents.AgentTasks.CheckForProximityTask>: Check whether the agent is within a specified distance of a target object
- <xref:i5.VirtualAgents.AgentTasks.CheckForValidPath>: Check whether a valid NavMesh path exists to a destination object

### Adding Own Tasks

In addition to the pre-implemented tasks, developers can also add own tasks that implement the <xref:i5.VirtualAgents.AgentTasks.IAgentTask> interface.
It is recommended to inherit from the <xref:i5.VirtualAgents.AgentTasks.AgentBaseTask> class when creating new tasks.
This base class already contains a lot of common logic for tasks, like marking a task as finished and then automatically invoking the event that is defined in the interface. 

If you have created a generic and configurable task that might be interesting to other developers, feel welcome to post a pull request on GitHub that contributes the task to the framework as a pre-implemented task.

## Task Scheduling

Tasks are scheduled on agents using a priority queue or a behaviour tree.
Each agent has a task manager responsible for evaluating the queue or tree and initiating the execution of the next task. The queue, which offers more options and greater customizability, is managed through code and provides flexibility. On the other hand, the behaviour tree, which is easier to use and understand, can be created using a user-friendly interface. For more details on behaviour trees, see [Behaviour Tree](behaviour-tree.md). To learn more about the queue, continue reading.

### Scheduling a Task Instance on an Agent

To assign a task to an agent, first create an instance of your task by calling its constructor.

```C#
MyTask myTask = new MyTask();
```

Configure the task as required, e.g., by passing arguments to the constructor or by setting properties.
After that, call <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.ScheduleTask(i5.VirtualAgents.AgentTasks.IAgentTask,System.Int32,System.String)> to schedule the task on a specific agent.
Optionally, you can set the priority of the task.
By default, it is set to 0, so negative values will be executed after all other tasks and positive values take priority over default tasks.
The higher the number the earlier the task will be executed.
Moreover, you can provide a layer argument to specify which animation layer the task affects.
The agent is set up with different layers so that multiple actions can happen in parallel.
By default, the "Base Layer" is chosen, so it affects the entire body of the agent.
For more information on parallel layers see the documentation on [parallel tasks](parallel-tasks.md).

### Shortcuts

In order to keep the code brief and understandable, it is not always necessary to create the task instance object yourself and to schedule it on the agent explicitly.
For common actions, it is also possible to call one of the shortcut functions on the agent.
Currently, the following shortcut functions exist:
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoTo*>
  - <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoTo(UnityEngine.Vector3,System.Int32)>: Let the agent walk and turn to the specified coordinates.
  - <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoTo(UnityEngine.Transform,UnityEngine.Vector3,System.Int32)>: Let the agent walk and turn to the specified transform of an object in the scene.
  You can add an optional offset so that the agent does not run into the object but stops next to it.
  - <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoTo(UnityEngine.GameObject,UnityEngine.Vector3,System.Int32,System.Boolean)>: Let the agent walk and turn to the specified object in the scene.
  You can add an optional offset so that the agent does not run into the object but stops next to it.
  Setting the `follow` parameter to `true` lets the agent follow the object dynamically until it is reached and also allows partial incomplete paths.
  
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.WaitForSeconds*>: The agent waits for the given amount of seconds.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PlayAnimation*>: Play an animation for the given time.
Specify a start and stop trigger which will cause the animation to start and stop in the animator.
If you add you own animations, set them up in a way that there are transitions in and out of your animation with the start and stop triggers set as conditions for entering the transition.
Specifying a GameObject as an `aimTarget` for the animation, will start inverse kinematics (IK) on the specified layer. This can be used with `NoAnimation` as a start trigger to start the IK with no animation or with animations that benefit from the IK, for example the provided `pointingLeft` and `pointingRight` animation. 
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PickUp*>: Pick up an item that is currently in reach of the agent, see [items](items.md) for more information
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPickUp*>: Schedules a movement task that makes the agent walk to the item (or its approach position) before picking it up
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PutItemDown*>: Places down a held item at a target transform using inverse kinematics (IK) animation
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPutItemDown*>: Schedules a movement task to walk to the target transform (or approach position) and place down the held item
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.DropItem*>: Drop the specified item if it is currently held by the agent; if no item is specified, all items are dropped.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndDropItem*>: Schedules a movement task that makes the agent walk to the specified coordinates or transform before dropping the specified item or all items, if no item is specified.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*>: Schedules a movement task to walk to a <xref:i5.VirtualAgents.Chair> and sit down on it, see [sitting](sitting.md) for more information.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.StandUp*>: Let the agent stand up from its current <xref:i5.VirtualAgents.Chair> (or a specified chair).
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.ActivateOrDeactivateAdaptiveGaze*>: Start or stops adaptive gazing until it is stopped or started again. This is realized with a task that only runs once. This also automatically adds a <xref:i5.VirtualAgents.AdaptiveGaze> component if the agent doesn't have one.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.StartAdaptiveGazeForTime*>: Schedule a task that starts adaptive gazing for the specified time and then deactivates it by scheduling a wait task between a start and stop task.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PointAt*>: Point at the specified object with the left or right arm. If the object is behind the agent, the agent will turn around to point at it.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.Interact*>: Interact with an <xref:i5.VirtualAgents.Interactable> object or with explicit animation and target parameters, see [interaction](interaction.md) for more information.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndInteract*>: Schedules a movement task to walk to the interactable or target object (or its approach position), rotate towards it, and execute the interaction.


### Removing Tasks
The following functions can be used to remove tasks from the agent:
- <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.RemoveTask*>: Remove a task from the agent by specifying the task instance and its layer.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.Clear*>: Clear all tasks on a layer. You can specify the layer and whether the current task should be aborted. By default, the Base Layer is used and the current task is aborted.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.ClearAllLayers*>: Clear all tasks on all layers. You can specify whether the current task should be aborted. By default, the current task is aborted.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.Abort*>: Abort the current task on a layer. You can specify the layer. By default, the Base Layer is used.
- <xref:i5.VirtualAgents.ScheduleBasedExecution.ScheduleBasedTaskSystem.AbortAllLayers*>: Abort the current task on all layers.

When a task is aborted or fails, any queued tasks that depend on it via <xref:i5.VirtualAgents.AgentTasks.AgentBaseTask.WaitFor*> are automatically cancelled (aborted and removed from their queues) so independent queued tasks are not blocked.


## Multi-Agent Obstacle Avoidance

To reduce bumping and prevent moving agents from pushing stationary agents in multi-agent scenes, <xref:i5.VirtualAgents.Agent> automatically manages two Unity NavMesh avoidance settings:

1. **Dynamic `avoidancePriority`**: When <xref:i5.VirtualAgents.Agent.UseDynamicAvoidancePriority> is enabled (default), each agent switches its `NavMeshAgent.avoidancePriority` based on state:
   - **Seated**: `0` (via <xref:i5.VirtualAgents.Agent.LockNavMeshForSitting>, highest priority).
   - **Stationary**: defaults to `10` (<xref:i5.VirtualAgents.Agent.StationaryAvoidancePriority>), so moving agents steer around standing agents instead of displacing them.
   - **Moving**: automatically distributed across `40`–`80` on `Awake` when <xref:i5.VirtualAgents.Agent.AutoAssignMovingPriority> is enabled, preventing symmetric head-on deadlocks. Disable <xref:i5.VirtualAgents.Agent.AutoAssignMovingPriority> to assign a fixed <xref:i5.VirtualAgents.Agent.MovingAvoidancePriority> per agent, or disable <xref:i5.VirtualAgents.Agent.UseDynamicAvoidancePriority> for full manual control.
2. **Global `NavMesh.avoidancePredictionTime`**: When the first <xref:i5.VirtualAgents.Agent> initializes, `NavMesh.avoidancePredictionTime` is raised from Unity's default `2.0s` to <xref:i5.VirtualAgents.Agent.DefaultAvoidancePredictionTime> (`4.0s`) so agents begin steering around each other earlier. Any custom value already set on `NavMesh.avoidancePredictionTime` before the first agent initializes is preserved.
