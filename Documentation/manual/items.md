# Items

Objects that an agent can interact with in any way, should get the <xref:i5.VirtualAgents.Item> component.
Currently, this allows items to be picked up and dropped.

## Picking Up and Dropping Items
Items can be picked up with a <xref:i5.VirtualAgents.AgentTasks.AgentPickUpTask> or <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PickUp*> when they are close enough; the task will fail if the object is not near enough or if <xref:i5.VirtualAgents.Item.CanBePickedUp> of the item returns false.
To bring an agent easily in reach of an item, the shortcut <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPickUp*> can be used. If the item defines an <xref:i5.VirtualAgents.Item.ApproachPosition> (or an `approachTransform` is specified), the agent walks to that designated position and automatically adjusts the pickup proximity threshold to avoid false distance failures.
With all methods, a socket can be specified to which the item will be attached after it is picked up.
Currently, the following sockets are supported:

1. `MeshSockets.SocketId.RightHand`
2. `MeshSockets.SocketId.LeftHand`
3. `MeshSockets.SocketId.RightLowerArm`
4. `MeshSockets.SocketId.LeftLowerArm`
5. `MeshSockets.SocketId.RightUpperArm`
6. `MeshSockets.SocketId.LeftUpperArm`
7. `MeshSockets.SocketId.RightBack`
8. `MeshSockets.SocketId.LeftBack`
9. `MeshSockets.SocketId.HipsFrontLeft`
10. `MeshSockets.SocketId.HipsFrontRight`
11. `MeshSockets.SocketId.HipsBackLeft`
12. `MeshSockets.SocketId.HipsBackRight`
13. `MeshSockets.SocketId.AdditionalSocket1` to `MeshSockets.SocketId.AdditionalSocket10`

The position and rotation of existing sockets can be changed by modifying the corresponding game objects in the Agent Prefab under `Agent > AnimationRigging > MeshSockets`. Up to 10 additional Sockets can also be added there, by creating a new game object with a `Multi-Parent Constraint` and the <xref:i5.VirtualAgents.MeshSocket> component. In the <xref:i5.VirtualAgents.MeshSocket> component one of the 10 `MeshSockets.SocketId.AdditionalSocketX` can be selected and then also be used in the code.


When the LeftHand or RightHand socket is selected, a full-body [inverse kinematics](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/constraints/TwoBoneIKConstraint.html) (IK) animation will be played using arm IK, leg pinning, hip dropping, and spine aiming to naturally reach objects at any height; for all other sockets the arm animation will be played on the right hand.
The item can also specify a <xref:i5.VirtualAgents.Item.GrabTarget>; this is where the reach IK animation will aim for and how the item is aligned with the socket. The socket attachment deterministically aligns the <xref:i5.VirtualAgents.Item.GrabTarget> to the socket in position and orientation while correctly accounting for non-uniform object scale, and upon grasping the object, the agent smoothly retracts its arm and posture back to the resting pose.

Items can be dropped with a <xref:i5.VirtualAgents.AgentTasks.AgentDropTask> or the shortcut <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.DropItem*>.
This will detach the item from the agent and invoke the <xref:i5.VirtualAgents.Item.dropEvent> of the Item.
When an item with a `Rigidbody` is attached or detached, <xref:i5.VirtualAgents.MeshSocket> automatically manages its kinematic state (`isKinematic = true` with zeroed velocities while held, `isKinematic = false` upon detachment).

Items can also be placed specifically at a target transform using <xref:i5.VirtualAgents.AgentTasks.AgentPutItemDownTask> or the shortcuts <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.PutItemDown*> and <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPutItemDown*>.
This acts as the reverse of the pickup task: the agent smoothly reaches with inverse kinematics (IK) to position the carried item at the target transform, detaches it, and retracts the arm back to the resting pose. If the agent is not currently holding an item, the task completes gracefully without failing.

### Tuning Body IK Settings
Each agent model has slightly different proportions, so the default Body IK parameters (`Default Max Hip Drop`, `Default Max Spine Weight`, `Default Ground Reach Threshold`, hip shifts, arm reach, and arc height) can be adjusted directly on the agent's <xref:i5.VirtualAgents.MeshSockets> component. To preview and tune these values interactively in Edit Mode:
1. Select an agent instance in a Scene (or open its prefab in Prefab Mode) and inspect its <xref:i5.VirtualAgents.MeshSockets> component.
2. In the **Body IK Edit Mode Preview** section, choose **Preview Task** (`PickUp` or `PutDown`) and **Preview Arm** (`RightHand` or `LeftHand`), then click **Start Edit Mode Preview**.
3. Adjust the `Default Body IK Settings` sliders, scrub **Reach Progress**, or drag the cyan **Body IK Target** handle in the Scene View (or use the `Floor` / `Table` / `Far` presets or assign a scene target Transform / <xref:i5.VirtualAgents.Item>) to inspect the reach pose live. Note that `Default Max Arc Height` applies only to curved reach trajectories during Play Mode.
4. Click **Stop Preview** when done—your tuned `Default Body IK Settings` stay saved directly on the component/prefab, while all temporary bone poses and rig weights automatically reset.


## Requirements
1. The agent needs the `MeshSockets` and `RigBuilder` components, as well as everything that is part of the `AnimationRigging` child object in the agent prefab, in which the Sockets for the item positions are defined as well as the inverse kinematics animation for the grab animation.
   For more information on the used Unity Package see [animation rigging package](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/index.html).
2. Items that should be picked up need the <xref:i5.VirtualAgents.Item> component.
    1. The Item's <xref:i5.VirtualAgents.Item.CanBePickedUp> method needs to return true.
    2. (optional) A <xref:i5.VirtualAgents.Item.GrabTarget> can be defined; that's where the agent will aim its reach IK and what attaches to the specified socket when picking the object up. The default is the local zero coordinates of the item.
    3. (optional) An <xref:i5.VirtualAgents.Item.ApproachPosition> can be defined; when using <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPickUp*>, the agent will navigate to this transform instead of walking directly to the item.


## Example Scenes

The framework contains an example scene that demonstrates the ability to pick up and drop items.

The samples contain a `ItemController` that controls the movement of the items in the scene, moving them in squares as long as there are not picked up.
It also listens to the items <xref:i5.VirtualAgents.Item.dropEvent> and activates the Rigidbody physics of the sword item when the event is invoked.
The `ItemPickUpSampleController` schedules pickup, put-down, and drop tasks for the items in the scene, as defined in the controller object:
1. The first item (a sword) is picked up into the `RightHand` socket and then placed down at a target transform via <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndPutItemDown*>.
2. The second item is picked up and attached to the `LeftBack` socket.
3. The third item is picked up and attached to the `RightLowerArm` socket.
4. Any remaining items are picked up into the `RightHand` socket.
5. Next, the second item is dropped at a specified point via <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndDropItem*>.
6. Finally, all remaining held items are dropped at another point before the agent walks away.

## [Adaptive Gaze](adaptive-gaze.md)

To make an agent appear more life-like it can automatically look at objects and items in front of him, swerve between the objects, idle in between and pick up on sudden interest changes, like objects that start to move.
To make the agent look at objects that are about to be picked up the <xref:i5.VirtualAgents.AdaptiveGazeTarget> component can be added to the object.
It will automatically be deactivated when the object is picked up.

See [adaptive gaze](adaptive-gaze.md) for more information.