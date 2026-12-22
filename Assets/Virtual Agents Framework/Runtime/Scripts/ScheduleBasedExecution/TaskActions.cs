using i5.VirtualAgents.AgentTasks;
using UnityEngine;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.ScheduleBasedExecution
{
    /// <summary>
    /// List of shortcuts to schedule actions on an agent
    /// </summary>
    public class TaskActions
    {
        // the schedule system for which these tasks actions are
        private ScheduleBasedTaskSystem scheduleTaskSystem;

        /// <summary>
        /// Creates a new task actions shortcut and registers the schedule system on which the tasks are scheduled
        /// </summary>
        /// <param name="scheduleTaskSystem">The agent on which the tasks are scheduled and executed</param>
        public TaskActions(ScheduleBasedTaskSystem scheduleTaskSystem)
        {
            this.scheduleTaskSystem = scheduleTaskSystem;
        }

        /// <summary>
        /// Creates an AgentMovementTask for walking/running and schedules it or forces its execution.
        /// Schedules a AgentRotationTask to rotate the agent towards the destination
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationCoordinates">Position the agent should go to</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        public AgentBaseTask GoTo(Vector3 destinationCoordinates, int priority = 0)
        {
            AgentMovementTask movementTask = new AgentMovementTask(destinationCoordinates);
            scheduleTaskSystem.ScheduleTask(movementTask, priority);
            AgentRotationTask rotationTask = new AgentRotationTask(destinationCoordinates);
            scheduleTaskSystem.ScheduleTask(rotationTask, priority);
            return movementTask;
        }

        /// <summary>
        /// Creates an AgentMovementTask for walking/running and schedules it or forces its execution.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationTransform">Transform the agent should go to</param>
        /// <param name="offset"> Destination offset applied to the transforms position</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        public AgentBaseTask GoTo(Transform destinationTransform, Vector3 offset = default, int priority = 0)
        {
            return GoTo(destinationTransform.position + offset, priority);
        }

        /// <summary>
        /// Creates an AgentMovementTask for walking/running to a specific GameObject and schedules it or forces its execution.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationObject">GameObject the agent should go to</param>
        /// <param name="offset">Destination offset applied to the object's position</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="follow">Decides if the Agent should follow the GameObject, dynamically, even if the path cannot reach the GameObject</param>
        public AgentBaseTask GoTo(GameObject destinationObject, Vector3 offset = default, int priority = 0, bool follow = false)
        {
            if (follow)
            {
                AgentMovementTask movementTask = new AgentMovementTask(destinationObject, offset, followGameObject: true);
                scheduleTaskSystem.ScheduleTask(movementTask, priority);
                AgentRotationTask rotationTask = new AgentRotationTask(destinationObject);
                scheduleTaskSystem.ScheduleTask(rotationTask, priority);
                return movementTask;
            }
            else
            {
                return GoTo(destinationObject.transform, offset, priority);
            }
        }

        /// <summary>
        /// Lets the agent wait for the given number of seconds in an idle position
        /// Shortcut queue management function
        /// </summary>
        /// <param name="seconds">The time span in seconds for which the agent should wait</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="layer">The animation layer on which the task should be executed</param>
        public AgentBaseTask WaitForSeconds(float seconds, int priority = 0, string layer = "Base Layer")
        {
            AgentWaitTask agentWaitTask = new AgentWaitTask(seconds);
            scheduleTaskSystem.ScheduleTask(agentWaitTask, priority, layer);
            return agentWaitTask;
        }


        /// <summary>
        /// Play an animation through the agents animation controller
        /// Shortcut queue management function
        /// </summary>
        /// <param name="startTrigger"> Trigger that starts the animation</param>
        /// <param name="playTime"> Time in seconds after which the animation should stop</param>
        /// <param name="stopTrigger"> Trigger that stops the animation. If not provided, start trigger is used again</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="layer"> The animation layer on which the task should be executed </param>
        /// <param name="aimTarget">The target at which the agent should aim while playing the animation</param>
        public AgentBaseTask PlayAnimation(string startTrigger, float playTime, string stopTrigger = "", int priority = 0, string layer = "Base Layer", GameObject aimTarget = null)
        {
            AgentAnimationTask animationTask = new AgentAnimationTask(startTrigger, playTime, stopTrigger, layer, aimTarget);
            scheduleTaskSystem.ScheduleTask(animationTask, priority, layer);
            return animationTask;
        }

        /// <summary>
        /// Pick up an object with the Item component that is currently in reach of the agent
        /// Shortcut queue management function
        /// </summary>
        /// <param name="pickupObject">Object that should be picked up. Needs to have an item component and be near to the agent.</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="bodyAttachPoint">Agent socket that the object should be attached to, standard is the right Hand</param>
        /// <param name="minDistance">Minimum distance to the object for pickup</param>
        /// <param name="animationSpeed">Speed of the pickup IK animation</param>
        /// <returns>The created AgentPickUpTask</returns>
        public AgentBaseTask PickUp(GameObject pickupObject, int priority = 0, SocketId bodyAttachPoint = SocketId.RightHand, float minDistance = 1f, float animationSpeed = 2f)
        {
            AgentPickUpTask pickUpTask = new AgentPickUpTask(pickupObject, bodyAttachPoint, minDistance, animationSpeed);
            scheduleTaskSystem.ScheduleTask(pickUpTask, priority);
            return pickUpTask;
        }
        /// <summary>
        /// Navigates to an object with the Item component (or its designated approach position) and picks it up using IK animation.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationObject">Object the agent should go to and pick up. Needs to have an item component and be reachable by the agent.</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="bodyAttachPoint">Agent socket that the object should be attached to, standard is the right Hand</param>
        /// <param name="minDistance">Distance to the destination or approach transform at which the agent finishes walking and begins picking up the object</param>
        /// <param name="animationSpeed">Speed of the pickup IK animation</param>
        /// <param name="approachTransform">Optional transform to approach before picking up the object. If null, item.ApproachPosition or destinationObject is used.</param>
        /// <returns>The scheduled task bundle</returns>
        public AgentBaseTask GoToAndPickUp(GameObject destinationObject, int priority = 0, SocketId bodyAttachPoint = SocketId.RightHand, float minDistance = 0.5f, float animationSpeed = 2f, Transform approachTransform = null)
        {
            if (destinationObject == null)
            {
                Debug.LogWarning("Cannot schedule GoToAndPickUp: destinationObject is null.");
                return null;
            }

            Item item = destinationObject.GetComponent<Item>();
            Transform walkTarget = approachTransform != null
                ? approachTransform
                : (item != null && item.ApproachPosition != null ? item.ApproachPosition : destinationObject.transform);

            AgentMovementTask movementTask = new AgentMovementTask(walkTarget.gameObject, followGameObject: true)
                {
                    MinDistance = minDistance
                };
            AgentRotationTask rotationTask = new AgentRotationTask(destinationObject);

            // Expand pickup threshold when approaching a separate approach position so the task does not falsely fail
            float pickupMinDistance = 1f;
            if (walkTarget != destinationObject.transform)
            {
                Vector3 walkPos = walkTarget.position;
                Vector3 destPos = destinationObject.transform.position;
                walkPos.y = 0f;
                destPos.y = 0f;
                pickupMinDistance = Mathf.Max(1f, Vector3.Distance(walkPos, destPos) + minDistance + 0.5f);
            }

            AgentPickUpTask pickUpTask = new AgentPickUpTask(destinationObject, bodyAttachPoint, pickupMinDistance, animationSpeed);

            TaskBundle pickUpBundle = new TaskBundle();
            pickUpBundle.AddTask(movementTask);
            pickUpBundle.AddTask(rotationTask);
            pickUpBundle.AddTask(pickUpTask);

            scheduleTaskSystem.ScheduleTask(pickUpBundle, priority);
            return pickUpBundle;
        }

        /// <summary>
        /// Drop one specified or all object that are currently attached to the agent and have the Item component
        /// Shortcut queue management function
        /// </summary>
        /// <param name="dropObject">The item that should be dropped, no item will result in all items being dropped</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <returns></returns>
        public AgentBaseTask DropItem(GameObject dropObject = null, int priority = 0)
        {
            AgentDropTask dropTask = new AgentDropTask(dropObject);
            scheduleTaskSystem.ScheduleTask(dropTask, priority);
            return dropTask;
        }
        /// <summary>
        /// Go to coordinates and drop one specified or all object that are currently attached to the agent and have the Item component
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationCoordinates">Position the agent should go to</param>
        /// <param name="dropObject">The item that should be dropped, no item will result in all items being dropped</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <returns></returns>
        public AgentBaseTask GoToAndDropItem(Vector3 destinationCoordinates, GameObject dropObject = null, int priority = 0)
        {
            AgentMovementTask movementTask = new AgentMovementTask(destinationCoordinates);
            AgentDropTask dropTask = new AgentDropTask(dropObject);

            TaskBundle dropTaskBundle = new TaskBundle();
            dropTaskBundle.AddTask(movementTask);
            dropTaskBundle.AddTask(dropTask);

            scheduleTaskSystem.ScheduleTask(dropTaskBundle, priority);
            return dropTaskBundle;
        }
        /// <summary>
        /// Go to a transform and drop one specified or all object that are currently attached to the agent and have the Item component
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationTransform">Transform the agent should go to</param>
        /// <param name="dropObject">The item that should be dropped, no item will result in all items being dropped</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <returns></returns>
        public AgentBaseTask GoToAndDropItem(Transform destinationTransform, GameObject dropObject = null, int priority = 0)
        {
            AgentMovementTask movementTask = new AgentMovementTask(destinationTransform.position);
            AgentDropTask dropTask = dropObject == null ? new AgentDropTask() : new AgentDropTask(dropObject);

            TaskBundle dropTaskBundle = new TaskBundle();
            dropTaskBundle.AddTask(movementTask);
            dropTaskBundle.AddTask(dropTask);

            scheduleTaskSystem.ScheduleTask(dropTaskBundle, priority);
            return dropTaskBundle;
        }

        /// <summary>
        /// Places the item currently carried by the agent (or a specified item) at the target transform using IK animation.
        /// If the agent is not carrying any item, the task completes gracefully.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="targetTransform">Target transform where the item should be placed</param>
        /// <param name="itemToPutDown">Optional specific item to put down. If null, any currently carried item is put down</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="minDistance">Minimum distance from the agent to the target transform to execute the task</param>
        /// <param name="animationSpeed">Speed of the placement IK animation</param>
        /// <returns>The created AgentPutItemDownTask</returns>
        public AgentBaseTask PutItemDown(Transform targetTransform, GameObject itemToPutDown = null, int priority = 0, float minDistance = 1f, float animationSpeed = 2f)
        {
            AgentPutItemDownTask putDownTask = new AgentPutItemDownTask(targetTransform, itemToPutDown, minDistance, animationSpeed);
            scheduleTaskSystem.ScheduleTask(putDownTask, priority);
            return putDownTask;
        }

        /// <summary>
        /// Navigates to a target transform and puts down the item currently carried by the agent (or a specified item) using IK animation.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="destinationTransform">Target transform where the agent should walk to and place the item</param>
        /// <param name="itemToPutDown">Optional specific item to put down. If null, any currently carried item is put down</param>
        /// <param name="priority">Priority of the task bundle. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="minDistance">Distance to the destination at which the agent finishes walking and begins putting down the item</param>
        /// <param name="animationSpeed">Speed of the placement IK animation</param>
        /// <param name="approachTransform">Optional transform defining where the agent should walk to before placing the item</param>
        /// <returns>The created TaskBundle</returns>
        public AgentBaseTask GoToAndPutItemDown(Transform destinationTransform, GameObject itemToPutDown = null, int priority = 0, float minDistance = 0.3f, float animationSpeed = 2f, Transform approachTransform = null)
        {
            if (destinationTransform == null)
            {
                Debug.LogWarning("Cannot schedule GoToAndPutItemDown: destinationTransform is null.");
                return null;
            }

            Item targetItem = destinationTransform.GetComponent<Item>();
            Transform walkTarget = approachTransform != null
                ? approachTransform
                : (targetItem != null && targetItem.ApproachPosition != null ? targetItem.ApproachPosition : destinationTransform);

            AgentMovementTask movementTask = new AgentMovementTask(walkTarget.gameObject, followGameObject: true)
                {
                    MinDistance = minDistance
                };
            AgentRotationTask rotationTask = new AgentRotationTask(destinationTransform);

            // Expand put-down threshold when approaching a separate approach position so the task does not falsely fail
            float putDownMinDistance = 1f;
            if (walkTarget != destinationTransform)
            {
                Vector3 walkPos = walkTarget.position;
                Vector3 destPos = destinationTransform.position;
                walkPos.y = 0f;
                destPos.y = 0f;
                putDownMinDistance = Mathf.Max(1f, Vector3.Distance(walkPos, destPos) + minDistance + 0.5f);
            }

            AgentPutItemDownTask putDownTask = new AgentPutItemDownTask(destinationTransform, itemToPutDown, putDownMinDistance, animationSpeed);

            TaskBundle putDownBundle = new TaskBundle();
            putDownBundle.AddTask(movementTask);
            putDownBundle.AddTask(rotationTask);
            putDownBundle.AddTask(putDownTask);

            scheduleTaskSystem.ScheduleTask(putDownBundle, priority);
            return putDownBundle;
        }

        /// <summary>
        /// Schedules a task to go to a chair and sit down on that chair
        /// This composes a movement task to the chair's StandingFeetPosition and an AgentSittingTask for the chair.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="chair">The chair object that the agent should sit on.</param>
        /// <param name="priority">Priority of the composed task bundle</param>
        /// <param name="minDistance">Minimum distance to the StandingFeetPosition for the movement task to complete</param>
        public AgentBaseTask GoToAndSit(Chair chair, int priority = 0, float minDistance = 0.1f)
        {
            if (chair == null)
            {
                Debug.LogWarning("Cannot schedule GoToAndSit: The chair is null.");
                return null;
            }
            if (!chair.HasValidConfiguration)
            {
                Debug.LogWarning($"Cannot schedule GoToAndSit: chair {chair.name} is missing StandingFeetPosition or SeatedHipPosition.");
                return null;
            }
            
            Transform destination = chair.StandingFeetPosition;
            
            AgentMovementTask movementTask = new AgentMovementTask(destination.gameObject)
            {
                MinDistance = minDistance
            };
            AgentSittingTask sittingTask = new AgentSittingTask(chair, SittingDirection.SITDOWN);

            TaskBundle sitBundle = new TaskBundle();

            sitBundle.AddPrecondition(() =>
            {
                if (chair == null)
                {
                    Debug.LogWarning("[GoToAndSit] Chair is null or has been destroyed. Cannot sit down.");
                    return false;
                }
                Agent currentAgent = scheduleTaskSystem.GetAgent();
                if (!chair.IsAvailable(currentAgent))
                {
                    string reason = chair.IsOccupied ? $"occupied by {chair.CurrentOccupant.name}" : $"reserved by {chair.ReservedBy.name}";
                    Debug.LogWarning($"[GoToAndSit] Chair {chair.name} is {reason}. Agent {(currentAgent != null ? currentAgent.name : "unknown")} cannot sit down.");
                    return false;
                }
                return true;
            });

            sitBundle.OnTaskStarted += () =>
            {
                Agent currentAgent = scheduleTaskSystem.GetAgent();
                if (chair != null && chair.IsAvailable(currentAgent))
                {
                    chair.ReservedBy = currentAgent;
                }
            };

            void ReleaseChairReservation()
            {
                Agent currentAgent = scheduleTaskSystem.GetAgent();
                if (chair != null && chair.ReservedBy == currentAgent)
                {
                    chair.ReservedBy = null;
                }
            }

            sitBundle.OnTaskFinished += ReleaseChairReservation;
            sitBundle.OnTaskAborted += ReleaseChairReservation;

            sitBundle.AddTask(movementTask);
            sitBundle.AddTask(sittingTask);

            scheduleTaskSystem.ScheduleTask(sitBundle, priority);
            return sitBundle;
        }
        /// <summary>
        /// Schedules a task to stand up from a chair
        /// Shortcut queue management function
        /// </summary>
        /// <param name="chair">The chair to stand up from. If null, the chair the agent sits on when the task starts is used. Fails if the agent sits on a different chair.</param>
        /// <param name="priority"></param>
        /// <returns></returns>
        public AgentBaseTask StandUp(Chair chair = null, int priority = 0)
        {
            // Without an explicit chair, the task resolves the agent's current chair when it starts,
            // because the agent may sit on a different chair by then
            if (chair != null && !chair.HasValidConfiguration)
            {
                Debug.LogWarning($"Cannot schedule StandUp: chair {chair.name} is missing StandingFeetPosition or SeatedHipPosition.");
                return null;
            }

            AgentSittingTask standUpTask = new AgentSittingTask(chair, SittingDirection.STANDUP);

            scheduleTaskSystem.ScheduleTask(standUpTask, priority);
            return standUpTask;
        }

        /// <summary>
        /// Creates an adaptiveGazeTask that activates the AdaptiveGaze component, then a wait task on the head and then a task that deactivates the AdaptiveGaze component. These a scheduled so that they play one after another.
        /// </summary>
        /// <param name="seconds">Time in seconds after which the gazing should stop</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <returns>Returns a AgentBaseTask array with two elements. The first has the starting Task (e.g. for startTask.waitFor(differentTask), and the second the stop Task ((e.g. for differentTask.waitFor(stopTask))</returns>
        public AgentBaseTask[] StartAdaptiveGazeForTime(float seconds, int priority = 0)
        {
            AgentBaseTask adaptiveGazeTaskStart = new AgentAdaptiveGazeTask(true);
            AgentWaitTask agentWaitTask = new AgentWaitTask(seconds);
            AgentBaseTask adaptiveGazeTaskStop = new AgentAdaptiveGazeTask(false);

            TaskBundle adaptiveGazeBundle = new TaskBundle();
            adaptiveGazeBundle.AddTask(adaptiveGazeTaskStart);
            adaptiveGazeBundle.AddTask(agentWaitTask);
            adaptiveGazeBundle.AddTask(adaptiveGazeTaskStop);

            scheduleTaskSystem.ScheduleTask(adaptiveGazeBundle, priority, "Head");
            return new [] { adaptiveGazeTaskStart, adaptiveGazeTaskStop };
        }
        /// <summary>
        /// Creates an adaptiveGazeTask that activates or deactivates the AdaptiveGaze component on the agent
        /// </summary>
        /// <param name="shouldStartOrStop">If true, will start adaptive Gaze. If false will stop adaptive gaze</param>
        /// <param name="priority">Priority of the task. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <returns></returns>
        public void ActivateOrDeactivateAdaptiveGaze(bool shouldStartOrStop, int priority = 0)
        {
            AgentBaseTask adaptiveGazeTask = new AgentAdaptiveGazeTask(shouldStartOrStop);
            scheduleTaskSystem.ScheduleTask(adaptiveGazeTask, priority, "Head");
        }

        /// <summary>
        /// Use this function to make the agent point at a target object with one arm
        /// If the target is behind the agent, the agent will first rotate towards the target
        /// </summary>
        /// <param name="target">Target to point at</param>
        /// <param name="aimLeftArm">True if the agent should aim with the left arm</param>
        /// <param name="aimRightArm">True if the agent should aim with the right arm</param>
        /// <param name="aimAtTime">How long the agent aims</param>
        /// <param name="priority">Priority of the task</param>
        /// <returns></returns>
        public AgentBaseTask PointAt(GameObject target, bool aimLeftArm = false, bool aimRightArm = false, int aimAtTime = 5, int priority = 0)
        {
            AgentAnimationTask pointing = null;
            Agent agent = scheduleTaskSystem.GetAgent();
            // Add rotation before pointing if target is behind agent
            Vector3 directionToTarget = target.transform.position - agent.transform.position;
            float angleToTarget = Vector3.Angle(agent.transform.forward, directionToTarget);

            // If the target is behind the agent (angle greater than 90 degrees)
            if (angleToTarget is > 90 and < 270)
            {
                // Schedule a rotation task towards the target
                AgentRotationTask rotationTask = new AgentRotationTask(target);
                scheduleTaskSystem.ScheduleTask(rotationTask, priority, "Left Arm");
            }
            if (aimLeftArm)
            {
                pointing = new AgentAnimationTask("PointingLeft", aimAtTime, "", "Left Arm", target);
                scheduleTaskSystem.ScheduleTask(pointing, priority, "Left Arm");
            }
            else if (aimRightArm)
            {
                pointing = new AgentAnimationTask("PointingRight", aimAtTime, "", "Right Arm", target);
                scheduleTaskSystem.ScheduleTask(pointing, priority, "Right Arm");
            }
            return pointing;
        }

        /// <summary>
        /// Schedules an interaction task on the agent based on an Interactable component.
        /// </summary>
        /// <param name="interactable">The interactable component on the target object</param>
        /// <param name="priority">The scheduling priority of the task</param>
        public AgentBaseTask Interact(Interactable interactable, int priority = 0)
        {
            if (interactable == null)
            {
                Debug.LogWarning("Cannot schedule Interact: interactable is null.");
                return null;
            }

            AgentInteractionTask interactionTask = new AgentInteractionTask(interactable);
            scheduleTaskSystem.ScheduleTask(interactionTask, priority, interactable.LayerName);
            return interactionTask;
        }

        /// <summary>
        /// Schedules an interaction task on the agent with explicit parameters.
        /// </summary>
        public AgentBaseTask Interact(
            AnimationClip animationClip,
            GameObject targetObject = null,
            InteractionIKMode ikMode = InteractionIKMode.None,
            string layerName = "Right Arm",
            float duration = 2.0f,
            float maxWeight = 1.0f,
            Transform touchBone = null,
            HumanBodyBones touchHumanBone = HumanBodyBones.LastBone,
            string touchBoneName = "",
            int priority = 0,
            bool useBodyIK = true,
            float animationSpeed = 2.0f
        )
        {
            AgentInteractionTask interactionTask = new AgentInteractionTask(
                animationClip,
                targetObject,
                ikMode,
                layerName,
                duration: duration,
                animationSpeed: animationSpeed,
                maxWeight: maxWeight,
                touchBone: touchBone,
                touchHumanBone: touchHumanBone,
                touchBoneName: touchBoneName,
                useBodyIK: useBodyIK
            );
            scheduleTaskSystem.ScheduleTask(interactionTask, priority, layerName);
            return interactionTask;
        }

        /// <summary>
        /// Navigates to an interactable object (or its designated approach position), rotates towards it, and executes the interaction.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="interactable">The interactable component on the target object</param>
        /// <param name="priority">Priority of the task bundle. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="minDistance">Distance to the destination or approach transform at which the agent finishes walking and begins interacting</param>
        /// <param name="approachTransform">Optional transform to approach before interacting with the object. If null, interactable.ApproachPosition, item.ApproachPosition, or interactable.transform is used.</param>
        /// <returns>The scheduled task bundle, or null if interactable is null</returns>
        public AgentBaseTask GoToAndInteract(Interactable interactable, int priority = 0, float minDistance = 0.5f, Transform approachTransform = null)
        {
            if (interactable == null)
            {
                Debug.LogWarning("Cannot schedule GoToAndInteract: interactable is null.");
                return null;
            }

            Transform walkTarget = ResolveInteractionWalkTarget(interactable.transform, interactable, approachTransform);
            AgentInteractionTask interactionTask = new AgentInteractionTask(interactable);
            return ScheduleGoToAndInteractBundle(walkTarget, interactable.transform, interactionTask, minDistance, priority);
        }

        /// <summary>
        /// Navigates to a target object (or designated approach position), rotates towards it, and executes a custom interaction task.
        /// Shortcut queue management function
        /// </summary>
        /// <param name="animationClip">The animation clip to play during the interaction</param>
        /// <param name="targetObject">The target object to walk to, rotate towards, and interact with</param>
        /// <param name="ikMode">The IK mode used during the interaction</param>
        /// <param name="layerName">The Animator layer on which the interaction animation is played</param>
        /// <param name="duration">The duration of the interaction in seconds</param>
        /// <param name="maxWeight">The maximum IK weight applied during the interaction</param>
        /// <param name="touchBone">Optional direct Transform reference on the agent to use as the IK tip</param>
        /// <param name="touchHumanBone">Optional humanoid bone on the agent to use as the IK tip</param>
        /// <param name="touchBoneName">Optional bone name on the agent hierarchy to use as the IK tip</param>
        /// <param name="priority">Priority of the task bundle. Tasks with high importance should get a positive value, less important tasks a negative value. Default tasks have a priority of 0.</param>
        /// <param name="useBodyIK">Whether to utilize full-body IK during Reach mode</param>
        /// <param name="minDistance">Distance to the destination or approach transform at which the agent finishes walking and begins interacting</param>
        /// <param name="approachTransform">Optional transform to approach before interacting. If null, ApproachPosition on the target or targetObject.transform is used.</param>
        /// <param name="animationSpeed">Speed of the IK reach/touch transition</param>
        /// <returns>The scheduled task bundle, or null if both targetObject and approachTransform are null</returns>
        public AgentBaseTask GoToAndInteract(
            AnimationClip animationClip,
            GameObject targetObject,
            InteractionIKMode ikMode = InteractionIKMode.None,
            string layerName = "Right Arm",
            float duration = 2.0f,
            float maxWeight = 1.0f,
            Transform touchBone = null,
            HumanBodyBones touchHumanBone = HumanBodyBones.LastBone,
            string touchBoneName = "",
            int priority = 0,
            bool useBodyIK = true,
            float minDistance = 0.5f,
            Transform approachTransform = null,
            float animationSpeed = 2.0f
        )
        {
            if (targetObject == null && approachTransform == null)
            {
                Debug.LogWarning("Cannot schedule GoToAndInteract: targetObject and approachTransform are both null.");
                return null;
            }

            Transform targetTransform = targetObject != null ? targetObject.transform : null;
            Interactable interactable = targetObject != null ? targetObject.GetComponent<Interactable>() : null;
            Transform walkTarget = ResolveInteractionWalkTarget(targetTransform, interactable, approachTransform);

            AgentInteractionTask interactionTask = new AgentInteractionTask(
                animationClip,
                targetObject,
                ikMode,
                layerName,
                duration: duration,
                animationSpeed: animationSpeed,
                maxWeight: maxWeight,
                touchBone: touchBone,
                touchHumanBone: touchHumanBone,
                touchBoneName: touchBoneName,
                useBodyIK: useBodyIK,
                interactable: interactable
            );

            return ScheduleGoToAndInteractBundle(walkTarget, targetTransform, interactionTask, minDistance, priority);
        }

        private Transform ResolveInteractionWalkTarget(Transform targetTransform, Interactable interactable, Transform approachTransform)
        {
            if (approachTransform != null)
            {
                return approachTransform;
            }
            if (interactable != null && interactable.ApproachPosition != null)
            {
                return interactable.ApproachPosition;
            }
            if (targetTransform != null && targetTransform.TryGetComponent(out Item item) && item.ApproachPosition != null)
            {
                return item.ApproachPosition;
            }
            return targetTransform;
        }

        private TaskBundle ScheduleGoToAndInteractBundle(Transform walkTarget, Transform rotationTarget, AgentInteractionTask interactionTask, float minDistance, int priority)
        {
            AgentMovementTask movementTask = new AgentMovementTask(walkTarget.gameObject, followGameObject: true)
                {
                    MinDistance = minDistance
                };

            TaskBundle interactBundle = new TaskBundle();
            interactBundle.AddTask(movementTask);
            if (rotationTarget != null)
            {
                interactBundle.AddTask(new AgentRotationTask(rotationTarget));
            }
            interactBundle.AddTask(interactionTask);

            scheduleTaskSystem.ScheduleTask(interactBundle, priority);
            return interactBundle;
        }
    }
}
