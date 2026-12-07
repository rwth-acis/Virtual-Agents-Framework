using i5.Toolkit.Core.Utilities;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Defines pick up tasks for picking up objects that are near to the agent.
    /// Utilizes full-body inverse kinematics (IK) animations with adaptive ground crouching, spine bending, and leg pinning.
    /// </summary>
    public class AgentPickUpTask : AgentBodyIKTask
    {
        private float minDistanceForPickupValue = 1f;

        /// <summary>
        /// Minimum distance of the agent to the target so that the target can be picked up
        /// </summary>
        public float MinDistanceForPickup
        {
            get => minDistanceForPickupValue;
            set => minDistanceForPickupValue = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Minimum distance of the agent to the target (backwards-compatible alias)
        /// </summary>
        public float minDistanceForPickup
        {
            get => MinDistanceForPickup;
            set => MinDistanceForPickup = value;
        }

        /// <summary>
        /// Object that should be picked up
        /// </summary>
        public GameObject PickupObject { get; protected set; }

        /// <summary>
        /// Agent socket that the object should be attached to
        /// </summary>
        public SocketId SocketId { get; protected set; }

        private Item activePickupItem;
        private bool markedItemPickedUpByThisTask;
        private bool hasAttachedItem;

        public AgentPickUpTask() : base()
        {
        }

        /// <summary>
        /// Create an AgentPickUpTask using the object that should be picked up
        /// </summary>
        /// <param name="pickupObject">The object that the agent should pick up</param>
        /// <param name="socketId">Agent socket that the object should be attached to, standard is the right Hand</param>
        /// <param name="minDistanceForPickup">Minimum distance of the agent to the target so that the target can be picked up</param>
        /// <param name="animationSpeed">Speed of IK animations</param>
        /// <param name="maxHipDrop">Maximum distance in meters the hips can drop to reach low targets</param>
        /// <param name="maxSpineWeight">Maximum weight of the spine aim constraint when bending</param>
        /// <param name="groundReachThreshold">Height threshold above ground below which body adjustment begins</param>
        /// <param name="maxHipForwardShift">Maximum distance in meters the hips can shift horizontally forward towards distant targets</param>
        /// <param name="maxHipBackwardShift">Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets</param>
        /// <param name="comfortableArmReach">Horizontal distance from the agent within which the arm can reach without requiring torso leaning</param>
        /// <param name="maxArcHeight">Maximum vertical elevation of the reach trajectory arc for horizontal clearance</param>
        public AgentPickUpTask(
            GameObject pickupObject,
            SocketId socketId = SocketId.RightHand,
            float minDistanceForPickup = 1f,
            float animationSpeed = 2f,
            float maxHipDrop = 0.5f,
            float maxSpineWeight = 0.6f,
            float groundReachThreshold = 1.3f,
            float maxHipForwardShift = 0.25f,
            float maxHipBackwardShift = 0.15f,
            float comfortableArmReach = 0.5f,
            float maxArcHeight = 0.12f)
            : base(animationSpeed, maxHipDrop, maxSpineWeight, groundReachThreshold, maxHipForwardShift, maxHipBackwardShift, comfortableArmReach, maxArcHeight)
        {
            PickupObject = pickupObject;
            SocketId = socketId;
            MinDistanceForPickup = minDistanceForPickup;
        }

        /// <summary>
        /// Starts the pickUp task
        /// </summary>
        /// <param name="agent">The agent which should execute the pickUp task</param>
        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);

            if (!PickupObject)
            {
                i5Debug.LogError($"[AgentPickUpTask] The pickup object is null on agent {agent.name}. " +
                    "Therefore, it cannot be picked up. Skipping this task.", this);
                FinishTaskAsFailed();
                return;
            }
            if (!PickupObject.TryGetComponent<Item>(out var item))
            {
                i5Debug.LogError($"[AgentPickUpTask] The pickup object {PickupObject.name} on agent {agent.name} does not have an Item component. " +
                    "Therefore, it cannot be picked up. Skipping this task.", this);
                FinishTaskAsFailed();
                return;
            }
            if (!item.CanBePickedUp)
            {
                i5Debug.LogError($"[AgentPickUpTask] The pickup object {PickupObject.name} on agent {agent.name} does not allow the item to be picked up. canBePickedUp = false. " +
                    "Therefore, it cannot be picked up. Skipping this task.", this);
                FinishTaskAsFailed();
                return;
            }
            if (agent.TryGetComponent<MeshSockets>(out var agentSockets)
                && agentSockets.TryGetSocket(item, out var currentSocket)
                && currentSocket == SocketId)
            {
                Debug.Log($"[AgentPickUpTask] Agent {agent.name} is already holding {item.name} in socket {SocketId}. Skipping pickup.");
                FinishTask();
                return;
            }

            Vector3 agentPosition = agent.transform.position;
            Vector3 pickupPosition = PickupObject.transform.position;
            agentPosition.y = 0f;
            pickupPosition.y = 0f;
            float distance = Vector3.Distance(agentPosition, pickupPosition);
            if (distance > MinDistanceForPickup)
            {
                Debug.LogWarning($"[AgentPickUpTask] Object was not close enough for pickup on agent {agent.name}: {distance} > {MinDistanceForPickup}");
                FinishTaskAsFailed();
                return;
            }

            // Setup full body IK rig constraints
            if (!SetupBodyRig(agent, SocketId, out armConstraint))
            {
                Debug.LogWarning($"[AgentPickUpTask] Unable to configure IK constraints on agent {agent.name}. Positioning item directly.");
                PickUpObject(agent, item);
                FinishTask();
                return;
            }

            // Pin legs to the ground during reach
            PinLegs(agent);

            // Start full-body reach routine
            activeIKCoroutine = agent.StartCoroutine(PickUpRoutine(agent, item));
        }

        private IEnumerator PickUpRoutine(Agent agent, Item item)
        {
            Transform grabTarget = item.GrabTarget != null ? item.GrabTarget : item.transform;

            Vector3 tipPos = armConstraint.data.tip != null ? armConstraint.data.tip.position : agent.transform.position;
            Quaternion tipRot = armConstraint.data.tip != null ? armConstraint.data.tip.rotation : agent.transform.rotation;

            // Initialize arm IK target at current hand tip pose
            armConstraint.data.target.SetPositionAndRotation(tipPos, tipRot);
            armConstraint.weight = 1f;

            // Mark item as picked up
            activePickupItem = item;
            markedItemPickedUpByThisTask = !item.IsPickedUp;
            hasAttachedItem = false;
            item.IsPickedUp = true;

            // Initialize spine aim
            if (spineConstraint != null)
            {
                spineConstraint.weight = 0f;
                if (spineAimTarget != null)
                {
                    spineAimTarget.position = grabTarget.position;
                }
            }

            // Calculate initial body IK factors
            CalculateBodyIKFactors(agent.transform.position, grabTarget.position, out Vector3 desiredHipOffset, out float desiredHipWeight, out float desiredSpineWeight);

            if (hipIKTarget != null)
            {
                hipIKTarget.SetPositionAndRotation(initialHipPos + desiredHipOffset, initialHipRot);
            }

            UpdateArmIKHint(agent);

            float maxReachDuration = Mathf.Max(5f, 10f / Mathf.Max(0.1f, AnimationSpeed));
            float reachTimer = 0f;

            // Reaching towards the target object with dynamic full-body crouching, leaning, and spine bending
            while (item != null && grabTarget != null && reachTimer < maxReachDuration)
            {
                reachTimer += Time.deltaTime;
                Vector3 currentGrabPos = grabTarget.position;

                // Dynamically re-calculate body IK factors
                CalculateBodyIKFactors(agent.transform.position, currentGrabPos, out desiredHipOffset, out desiredHipWeight, out desiredSpineWeight);

                if (hipIKTarget != null)
                {
                    hipIKTarget.SetPositionAndRotation(initialHipPos + desiredHipOffset, initialHipRot);
                }

                // Update spine, hip, and leg constraints
                UpdateBodyConstraints(currentGrabPos, desiredHipWeight, desiredSpineWeight, Time.deltaTime * AnimationSpeed);

                // Calculate direction from which grabTarget is approached
                Vector3 toTarget = currentGrabPos - armConstraint.data.tip.position;
                Quaternion direction;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    direction = Quaternion.LookRotation(toTarget);
                    // Adjust direction so that the hand is rotated correctly: formulation preserved for compatibility
                    direction = Quaternion.Euler(direction.eulerAngles.x + ((315f - direction.eulerAngles.x) * 2f), direction.eulerAngles.y - 180f, direction.eulerAngles.z);
                }
                else
                {
                    direction = armConstraint.data.target.rotation;
                }

                // Smoothly interpolate arm target directly towards the object
                armConstraint.data.target.position = Vector3.Lerp(armConstraint.data.target.position, currentGrabPos, Time.deltaTime * AnimationSpeed);
                armConstraint.data.target.rotation = Quaternion.Lerp(armConstraint.data.target.rotation, direction, Time.deltaTime * AnimationSpeed);

                float currentDist = Vector3.Distance(armConstraint.data.target.position, currentGrabPos);
                if (currentDist <= ProximityThreshold)
                {
                    break;
                }

                yield return null;
            }

            if (grabTarget != null)
            {
                armConstraint.data.target.position = grabTarget.position;

                if (hipConstraint != null)
                {
                    hipConstraint.weight = desiredHipWeight;
                }
                if (spineConstraint != null)
                {
                    if (spineAimTarget != null)
                    {
                        spineAimTarget.position = grabTarget.position;
                    }
                    spineConstraint.weight = desiredSpineWeight;
                }
                UpdateArmIKHint(agent);
            }

            // Freeze at peak if requested (for live Inspector tweaking and debugging)
            if (FreezeAtPeak && grabTarget != null)
            {
                IsFrozenAtPeak = true;
                while (FreezeAtPeak && grabTarget != null)
                {
                    Vector3 currentGrabPos = grabTarget.position;
                    CalculateBodyIKFactors(agent.transform.position, currentGrabPos, out desiredHipOffset, out desiredHipWeight, out desiredSpineWeight);

                    if (hipIKTarget != null)
                    {
                        hipIKTarget.SetPositionAndRotation(initialHipPos + desiredHipOffset, initialHipRot);
                    }
                    if (hipConstraint != null)
                    {
                        hipConstraint.weight = desiredHipWeight;
                    }
                    if (spineConstraint != null)
                    {
                        if (spineAimTarget != null)
                        {
                            spineAimTarget.position = currentGrabPos;
                        }
                        spineConstraint.weight = desiredSpineWeight;
                    }

                    armConstraint.data.target.SetPositionAndRotation(currentGrabPos, armConstraint.data.target.rotation);
                    armConstraint.weight = 1f;

                    if (leftLegIK != null && leftLegIK.data.target != null)
                    {
                        leftLegIK.data.target.SetPositionAndRotation(leftFootPinnedPos, leftFootPinnedRot);
                        leftLegIK.weight = 1f;
                    }
                    if (rightLegIK != null && rightLegIK.data.target != null)
                    {
                        rightLegIK.data.target.SetPositionAndRotation(rightFootPinnedPos, rightFootPinnedRot);
                        rightLegIK.weight = 1f;
                    }

                    UpdateArmIKHint(agent);

                    yield return null;
                }
                IsFrozenAtPeak = false;
            }

            // Attach object to mesh socket
            PickUpObject(agent, item);

            // Smooth retraction routine back to idle carrying pose
            yield return RetractBodyIKRoutine(AnimationSpeed);

            FinishTask();
        }

        /// <summary>
        /// Attaches the object to the agent's mesh socket.
        /// </summary>
        /// <param name="agent">The agent executing the pickup.</param>
        /// <param name="item">The item to attach.</param>
        public void PickUpObject(Agent agent, Item item)
        {
            if (meshSockets != null && item != null)
            {
                meshSockets.Attach(item, SocketId);
                hasAttachedItem = true;
            }
        }

        public override void StopExecution()
        {
            base.StopExecution();

            if (markedItemPickedUpByThisTask && !hasAttachedItem && activePickupItem != null
                && (meshSockets == null || !meshSockets.TryGetSocket(activePickupItem, out _)))
            {
                activePickupItem.IsPickedUp = false;
            }

            markedItemPickedUpByThisTask = false;
            activePickupItem = null;
        }

        public override void Reset()
        {
            base.Reset();
            markedItemPickedUpByThisTask = false;
            hasAttachedItem = false;
            activePickupItem = null;
        }

        public override void Serialize(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Pickup Object", PickupObject);
            serializer.AddSerializedData("SocketId", (int)SocketId);
            serializer.AddSerializedData("Min Distance For Pickup", MinDistanceForPickup);
            SerializeBodyIK(serializer);
        }

        public override void Deserialize(SerializationDataContainer serializer)
        {
            PickupObject = serializer.GetSerializedGameobjects("Pickup Object");
            SocketId = (SocketId)serializer.GetSerializedInt("SocketId");
            if (serializer.serializedFloats.KeyExists("Min Distance For Pickup"))
            {
                MinDistanceForPickup = serializer.GetSerializedFloat("Min Distance For Pickup");
            }
            DeserializeBodyIK(serializer);
        }
    }

    /// <summary>
    /// Alias for AgentPickUpTask
    /// </summary>
    public class PickUpTask : AgentPickUpTask
    {
        public PickUpTask() : base() { }
        public PickUpTask(
            GameObject pickupObject,
            SocketId socketId = SocketId.RightHand,
            float minDistanceForPickup = 1f,
            float animationSpeed = 2f,
            float maxHipDrop = 0.5f,
            float maxSpineWeight = 0.6f,
            float groundReachThreshold = 1.3f,
            float maxHipForwardShift = 0.25f,
            float maxHipBackwardShift = 0.15f,
            float comfortableArmReach = 0.5f,
            float maxArcHeight = 0.12f)
            : base(pickupObject, socketId, minDistanceForPickup, animationSpeed, maxHipDrop, maxSpineWeight, groundReachThreshold, maxHipForwardShift, maxHipBackwardShift, comfortableArmReach, maxArcHeight) { }
    }
}
