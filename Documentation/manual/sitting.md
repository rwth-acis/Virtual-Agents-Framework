# Sitting

The agent can sit down on a <xref:i5.VirtualAgents.Chair> using <xref:i5.VirtualAgents.AgentTasks.AgentSittingTask>, or use the convenience shortcut <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*> from <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions> to first walk to the chair and then sit.

## Requirements

The sitting implementation relies on the <xref:i5.VirtualAgents.Chair> component on a game object in the scene that represents the chair. You should add the chair component to the root of the chair and assign at least the following two transforms to the chair component. You can add empty game objects as children of the chair to assign these transforms:

1. <xref:i5.VirtualAgents.Chair.StandingFeetPosition> - This is the position the agent will initially walk to and stand on when sitting down and to where it will return when standing up. Ideally it should be positioned right in front of the chair.
2. <xref:i5.VirtualAgents.Chair.SeatedHipPosition> - This is the position the agent will move its hips to when sitting down. Ideally it should be positioned slightly above the chair seat.

Additional chair settings:
- <xref:i5.VirtualAgents.Chair.CanMove> - Determines whether the agent can move while seated on this chair (e.g. a wheelchair or skateboard). When `false` (default for stationary chairs), the agent will automatically stand up from the chair before executing a movement or rotation task. When `true`, the agent moves with the chair.
- <xref:i5.VirtualAgents.Chair.AutoParentToAgent> - When `true` and `CanMove` is `true`, the chair automatically parents to the agent upon sitting down and unparents upon standing up.
- <xref:i5.VirtualAgents.Chair.SeatedFeetPosition> - Used as the seated foot target, this could be a footrest on the chair. When it is not set, the <xref:i5.VirtualAgents.Chair> falls back to <xref:i5.VirtualAgents.Chair.StandingFeetPosition>.
- <xref:i5.VirtualAgents.Chair.distanceBetweenFeet> - Controls how far apart the left and right foot are placed apart while seated. The default value should work for most agents and chairs.

## Using <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*> (recommended)

You can use convenience shortcuts from <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions> to easily schedule sitting tasks. If you want the agent to walk to the <xref:i5.VirtualAgents.Chair> before sitting, use <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*>. Similarly, you can use <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.StandUp*> to make the agent stand up from the chair (passing the chair is optional if the agent is currently seated):

```csharp
taskSystem.Tasks.GoToAndSit(chair); // chair is a reference to a game object with the Chair component, see sample scene for an example
taskSystem.Tasks.WaitForSeconds(3);
taskSystem.Tasks.StandUp(); // automatically uses the agent's current chair
```

### Contextual Reaction to Subsequent Tasks

When an agent is seated on a chair with `CanMove == false` (e.g. a standard dining chair or stool) and receives a locomotion task like `GoTo(...)` or `AgentMovementTask`, the agent **automatically stands up** from the chair before walking to the destination. There is no need to manually schedule `StandUp()` before moving:

```csharp
taskSystem.Tasks.GoToAndSit(chair);
taskSystem.Tasks.WaitForSeconds(3);
taskSystem.Tasks.GoTo(waypoint); // Automatically stands up first because CanMove is false!
```

## Using <xref:i5.VirtualAgents.AgentTasks.AgentSittingTask>

<xref:i5.VirtualAgents.AgentTasks.AgentSittingTask> takes a <xref:i5.VirtualAgents.Chair> instance (optional when standing up while already seated) and a <xref:i5.VirtualAgents.AgentTasks.SittingDirection>:

- <xref:i5.VirtualAgents.AgentTasks.SittingDirection.SITDOWN> makes the agent sit if it is standing.
- <xref:i5.VirtualAgents.AgentTasks.SittingDirection.STANDUP> makes the agent stand if it is sitting.
- <xref:i5.VirtualAgents.AgentTasks.SittingDirection.TOGGLE> switches between both states depending on the current animation state.

```csharp
AgentSittingTask sittingTask = new AgentSittingTask(chair, SittingDirection.SITDOWN);
AgentSittingTask standingTask = new AgentSittingTask(chair, SittingDirection.STANDUP);

taskSystem.ScheduleTask(sittingTask);
taskSystem.Tasks.WaitForSeconds(3);
taskSystem.ScheduleTask(standingTask);
```

### Chair Occupancy, Reservation & Mutual Exclusion

When multiple agents interact with chairs in the scene:
1. **Precondition & Chair Reservation**: When <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*> is called, a precondition checks <xref:i5.VirtualAgents.Chair.IsAvailable*> before the agent begins walking. If another agent is already seated on or has reserved the chair, the task fails immediately before the agent starts moving. While an agent is walking to or sitting down on the chair, the chair is reserved via <xref:i5.VirtualAgents.Chair.ReservedBy>.
2. **Physical Push Prevention (NavMesh Locking)**: While an agent is seated, the agent's <xref:i5.VirtualAgents.Agent.LockNavMeshForSitting> sets `NavMeshAgent.updatePosition = false` and `NavMeshAgent.avoidancePriority = 0` (highest obstacle priority). This prevents other moving agents on the NavMesh from physically displacing or sliding the seated agent across the floor.
3. **Exact Value Restoration**: When the agent stands up or begins moving in a mobile chair, <xref:i5.VirtualAgents.Agent.RestoreNavMeshAfterSitting> explicitly restores `NavMeshAgent.updatePosition` and `NavMeshAgent.avoidancePriority` to whatever values they had before sitting down.
4. **Direct Sitting Safeguard**: If an agent attempts to execute <xref:i5.VirtualAgents.AgentTasks.AgentSittingTask> on a chair that is occupied or reserved by another agent, the task logs an informative warning and fails gracefully, preventing character mesh overlap or state corruption.

## Interacting with Mobile Seats (e.g. Wheelchairs & Skateboards)

You can combine sitting with agent movement to implement mobile seats such as wheelchairs or skateboards by setting <xref:i5.VirtualAgents.Chair.CanMove> to `true`. When `CanMove` is `true`, the agent does not stand up upon receiving movement tasks; instead, the agent remains seated and navigates using the chair.

With `AutoParentToAgent` enabled (default for mobile chairs), the chair automatically parents to the agent upon sitting down. You can still subscribe to the task events of <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndSit*> to activate custom components such as wheel animations or custom movement dynamics:

> [!NOTE]
> <xref:i5.VirtualAgents.AgentTasks.AgentMovementTask> relies on Unity's NavMesh system which allows in-place rotation. It is suitable for simple prototyping and works well for wheelchair movement, but not for realistic vehicle steering physics.

### Wheelchair Example
For a wheelchair, `CanMove` is set to `true`:

```csharp
// Sit on the wheelchair
TaskBundle wheelChairTask = (TaskBundle) taskSystem.Tasks.GoToAndSit(wheelchair);

// Connect custom wheel animation script when seated
wheelChairTask.OnTaskFinished += () =>
{
    if (wheelChairTask.State != TaskState.Success) return;
    wheelchair.GetComponent<TireAnimation>().agent = agent.GetComponent<NavMeshAgent>();
};

// Instruct the agent to move to a waypoint (the agent remains seated and the wheelchair moves with it)
taskSystem.Tasks.GoTo(waypoint1);

// Stand up from/leave the wheelchair
AgentBaseTask wheelChairTaskEnd = taskSystem.Tasks.StandUp(wheelchair);

wheelChairTaskEnd.OnTaskFinished += () =>
{
    if (wheelChairTaskEnd.State != TaskState.Success) return;
    wheelchair.GetComponent<TireAnimation>().agent = null;
};
```

## Example Scenes

The framework contains an example scene that demonstrates sitting on different chairs, stools, and mobile seats.

During execution of the scene in the `AgentSittingController`:
1. The agent walks to a static chair, sits down, waits for 3 seconds, and then stands up.
2. The agent sits on a stool, waits, and stands up.
3. The agent sits on a wheelchair (`CanMove == true`), moves with it to a waypoint while seated, and then leaves the wheelchair.
4. The agent sits on a skateboard (`CanMove == true`), alters velocity/rotation attributes, picks up an item while riding, travels to a waypoint, and then steps off.

Check out the `Chair`, `Stool`, `Wheelchair`, and `Skateboard` GameObjects in the scene to see how the <xref:i5.VirtualAgents.Chair> component is set up and how the different transforms are assigned.

## Related

The <xref:i5.VirtualAgents.Chair> component is a subclass of <xref:i5.VirtualAgents.Item> component, so it can also be picked up and dropped like any other item. Learn more about items in the [items documentation](items.md).
