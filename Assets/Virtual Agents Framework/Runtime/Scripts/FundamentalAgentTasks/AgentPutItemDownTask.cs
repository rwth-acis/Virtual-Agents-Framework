using i5.Toolkit.Core.Utilities;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Defines a task for putting down an item currently held by an agent onto a specified target Transform.
    /// Acts as the reverse of AgentPickUpTask using inverse kinematics (IK) animations.
    /// Pins Left Leg IK and Right Leg IK to the ground and dynamically adjusts the Hip Constraint and Spine Multi-Aim-Constraint
    /// as necessary to naturally reach targets on the floor/ground.
    /// If the agent is not holding any item, the task completes gracefully.
    /// </summary>
    public class AgentPutItemDownTask : AgentBodyIKTask
    {
        private float minDistanceForPutDownValue = 1f;

        /// <summary>
        /// Minimum distance of the agent to the target so that the item can be put down
        /// </summary>
        public float MinDistanceForPutDown
        {
            get => minDistanceForPutDownValue;
            set => minDistanceForPutDownValue = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Target transform at which the item should be positioned
        /// </summary>
        public Transform TargetTransform { get; set; }

        /// <summary>
        /// Specific item GameObject to put down, if specified. If null, the currently held item will be automatically detected.
        /// </summary>
        public GameObject ItemObject { get; set; }

        /// <summary>
        /// The agent socket that the item was attached to
        /// </summary>
        public SocketId SocketId { get; protected set; }

        /// <summary>
        /// The item currently being put down
        /// </summary>
        public Item ItemBeingPutDown { get; protected set; }

        /// <summary>
        /// Parameterless constructor required for serialization and behavior tree node instantiation
        /// </summary>
        public AgentPutItemDownTask() : base()
        {
        }

        /// <summary>
        /// Creates an AgentPutItemDownTask to put down the currently held item (or specified item) at the target transform.
        /// </summary>
        /// <param name="targetTransform">The target Transform at which the agent will place the item</param>
        /// <param name="itemObject">Optional specific item to put down. If null, any item currently held by the agent will be placed</param>
        /// <param name="minDistanceForPutDown">Minimum distance from the agent to the target transform</param>
        /// <param name="animationSpeed">Speed of the IK arm placement and retract animations</param>
        /// <param name="maxHipDrop">Maximum distance in meters the hips can drop to reach low targets</param>
        /// <param name="maxSpineWeight">Maximum weight of the spine aim constraint when bending</param>
        /// <param name="groundReachThreshold">Height threshold above ground below which body adjustment begins</param>
        /// <param name="maxHipForwardShift">Maximum distance in meters the hips can shift horizontally forward towards distant targets</param>
        /// <param name="maxHipBackwardShift">Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets</param>
        /// <param name="comfortableArmReach">Horizontal distance from the agent within which the arm can reach without requiring torso leaning</param>
        /// <param name="maxArcHeight">Maximum vertical elevation of the reach trajectory arc for horizontal clearance</param>
        public AgentPutItemDownTask(
            Transform targetTransform,
            GameObject itemObject = null,
            float minDistanceForPutDown = 1f,
            float animationSpeed = 2.5f,
            float? maxHipDrop = null,
            float? maxSpineWeight = null,
            float? groundReachThreshold = null,
            float? maxHipForwardShift = null,
            float? maxHipBackwardShift = null,
            float? comfortableArmReach = null,
            float? maxArcHeight = null)
            : base(animationSpeed, maxHipDrop, maxSpineWeight, groundReachThreshold, maxHipForwardShift, maxHipBackwardShift, comfortableArmReach, maxArcHeight)
        {
            TargetTransform = targetTransform;
            ItemObject = itemObject;
            MinDistanceForPutDown = minDistanceForPutDown;
        }

        /// <summary>
        /// Starts the put item down task execution
        /// </summary>
        /// <param name="agent">The agent executing the task</param>
        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);

            if (TargetTransform == null)
            {
                i5Debug.LogError($"[AgentPutItemDownTask] The target transform is null on agent {agent.name}. Cannot put down item. Skipping this task.", this);
                FinishTaskAsFailed();
                return;
            }

            meshSockets = agent.GetComponent<MeshSockets>();
            if (meshSockets == null)
            {
                Debug.LogWarning($"[AgentPutItemDownTask] Agent {agent.name} has no MeshSockets component. Aborting task.");
                FinishTaskAsFailed();
                return;
            }

            meshSockets.InitializeSocketMap();

            // Determine which item to put down
            Item itemToPutDown = null;
            SocketId socketId = SocketId.RightHand;

            if (ItemObject != null)
            {
                if (!ItemObject.TryGetComponent<Item>(out itemToPutDown))
                {
                    i5Debug.LogError($"[AgentPutItemDownTask] The object {ItemObject.name} does not have an Item component. Skipping task.", this);
                    FinishTaskAsFailed();
                    return;
                }

                if (!meshSockets.TryGetSocket(itemToPutDown, out socketId))
                {
                    Debug.LogWarning($"[AgentPutItemDownTask] The specified item {ItemObject.name} is not currently attached to any socket on agent {agent.name}. Skipping task.");
                    FinishTask();
                    return;
                }
            }
            else
            {
                // Find any item currently held by the agent
                if (!meshSockets.TryGetAnyAttachedItem(out itemToPutDown, out socketId))
                {
                    itemToPutDown = FindItemInHierarchy(agent.transform);
                    if (itemToPutDown == null)
                    {
                        Debug.Log($"[AgentPutItemDownTask] Agent {agent.name} is not currently holding any item to put down. Task completed.");
                        FinishTask();
                        return;
                    }
                    meshSockets.TryGetSocket(itemToPutDown, out socketId);
                }
            }

            ItemBeingPutDown = itemToPutDown;
            SocketId = socketId;

            // Check distance to target transform on XZ plane
            Vector3 agentPosition = agent.transform.position;
            Vector3 targetPosition = TargetTransform.position;
            agentPosition.y = 0f;
            targetPosition.y = 0f;
            float distance = Vector3.Distance(agentPosition, targetPosition);
            if (distance > MinDistanceForPutDown)
            {
                Debug.LogWarning($"[AgentPutItemDownTask] Target was not close enough to put down item on agent {agent.name}: {distance} > {MinDistanceForPutDown}");
                FinishTaskAsFailed();
                return;
            }

            if (!SetupBodyRig(agent, SocketId, out armConstraint))
            {
                Debug.LogWarning($"[AgentPutItemDownTask] Unable to configure IK constraints on agent {agent.name}. Positioning item directly.");
                PlaceAndReleaseItem(itemToPutDown);
                FinishTask();
                return;
            }

            PinLegs(agent);

            activeIKCoroutine = agent.StartCoroutine(PutDownRoutine(agent, itemToPutDown));
        }

        private IEnumerator PutDownRoutine(Agent agent, Item item)
        {
            // Metric offset between item and hand tip in the item's orientation frame
            Vector3 tipPos = armConstraint.data.tip != null ? armConstraint.data.tip.position : agent.transform.position;
            Quaternion tipRot = armConstraint.data.tip != null ? armConstraint.data.tip.rotation : agent.transform.rotation;
            Vector3 worldHandOffset = tipPos - item.transform.position;
            Vector3 localHandOffset = Quaternion.Inverse(item.transform.rotation) * worldHandOffset;
            Quaternion localHandRot = Quaternion.Inverse(item.transform.rotation) * tipRot;

            Vector3 initialTargetHandPos = TargetTransform != null
                ? TargetTransform.position + (TargetTransform.rotation * localHandOffset)
                : Vector3.zero;

            // Initialize arm IK target at current hand pose
            armConstraint.data.target.SetPositionAndRotation(tipPos, tipRot);
            armConstraint.weight = 1f;

            // Initialize spine aim
            if (spineConstraint != null)
            {
                spineConstraint.weight = 0f;
                if (spineAimTarget != null && TargetTransform != null)
                {
                    spineAimTarget.position = TargetTransform.position;
                }
            }

            CalculateBodyIKFactors(agent.transform.position, initialTargetHandPos, out Vector3 desiredHipOffset, out float desiredHipWeight, out float desiredSpineWeight);

            if (hipIKTarget != null)
            {
                hipIKTarget.SetPositionAndRotation(initialHipPos + desiredHipOffset, initialHipRot);
            }

            UpdateArmIKHint(agent);

            float maxReachDuration = Mathf.Max(5f, 10f / Mathf.Max(0.1f, AnimationSpeed));
            float reachTimer = 0f;

            // Reach out smoothly to place item at TargetTransform, dynamically crouching, leaning, and bending as necessary
            while (TargetTransform != null && reachTimer < maxReachDuration)
            {
                reachTimer += Time.deltaTime;
                Vector3 targetHandPos = TargetTransform.position + (TargetTransform.rotation * localHandOffset);
                Quaternion targetHandRot = TargetTransform.rotation * localHandRot;

                CalculateBodyIKFactors(agent.transform.position, targetHandPos, out desiredHipOffset, out desiredHipWeight, out desiredSpineWeight);

                if (hipIKTarget != null)
                {
                    hipIKTarget.SetPositionAndRotation(initialHipPos + desiredHipOffset, initialHipRot);
                }

                UpdateBodyConstraints(TargetTransform.position, desiredHipWeight, desiredSpineWeight, Time.deltaTime * AnimationSpeed);

                // Smoothly interpolate arm target towards the placement target
                armConstraint.data.target.position = Vector3.Lerp(armConstraint.data.target.position, targetHandPos, Time.deltaTime * AnimationSpeed);
                armConstraint.data.target.rotation = Quaternion.Lerp(armConstraint.data.target.rotation, targetHandRot, Time.deltaTime * AnimationSpeed);

                float currentDist = Vector3.Distance(armConstraint.data.target.position, targetHandPos);
                if (currentDist <= ProximityThreshold)
                {
                    break;
                }

                yield return null;
            }

            if (TargetTransform != null)
            {
                Vector3 finalHandTargetPos = TargetTransform.position + (TargetTransform.rotation * localHandOffset);
                Quaternion finalHandTargetRot = TargetTransform.rotation * localHandRot;
                armConstraint.data.target.SetPositionAndRotation(finalHandTargetPos, finalHandTargetRot);

                if (hipConstraint != null)
                {
                    hipConstraint.weight = desiredHipWeight;
                }
                if (spineConstraint != null)
                {
                    if (spineAimTarget != null)
                    {
                        spineAimTarget.position = TargetTransform.position;
                    }
                    spineConstraint.weight = desiredSpineWeight;
                }
                UpdateArmIKHint(agent);
            }

            // Freeze at peak if requested (for live Inspector tweaking)
            if (FreezeAtPeak && TargetTransform != null)
            {
                yield return FreezeAtPeakRoutine(
                    agent,
                    () => TargetTransform.position + (TargetTransform.rotation * localHandOffset),
                    () => TargetTransform.rotation * localHandRot,
                    () => TargetTransform.position,
                    () => TargetTransform != null
                );
            }

            // Detach from socket and position precisely at TargetTransform
            PlaceAndReleaseItem(item);

            // Retract arm, hips, spine, and leg constraints smoothly back to idle pose
            yield return RetractBodyIKRoutine(AnimationSpeed);

            FinishTask();
        }

        private void PlaceAndReleaseItem(Item item)
        {
            if (item != null)
            {
                if (meshSockets != null && meshSockets.TryGetSocket(item, out _))
                {
                    meshSockets.Detach(item);
                }
                else
                {
                    if (item.transform.parent != null)
                    {
                        item.transform.SetParent(null, true);
                    }
                    item.IsDropped();
                }

                if (TargetTransform != null)
                {
                    item.transform.SetPositionAndRotation(TargetTransform.position, TargetTransform.rotation);

                    if (item.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }
            }
        }

        private Item FindItemInHierarchy(Transform root)
        {
            if (root.TryGetComponent<Item>(out var item) && item.IsPickedUp)
            {
                return item;
            }

            foreach (Transform child in root)
            {
                Item found = FindItemInHierarchy(child);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        public override void Serialize(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Target Transform", TargetTransform);
            serializer.AddSerializedData("Item Object", ItemObject);
            serializer.AddSerializedData("Min Distance For Put Down", MinDistanceForPutDown);
            SerializeBodyIK(serializer);
        }

        public override void Deserialize(SerializationDataContainer serializer)
        {
            TargetTransform = serializer.GetSerializedTransform("Target Transform");
            ItemObject = serializer.GetSerializedGameobjects("Item Object");
            if (serializer.serializedFloats.KeyExists("Min Distance For Put Down"))
            {
                MinDistanceForPutDown = serializer.GetSerializedFloat("Min Distance For Put Down");
            }
            DeserializeBodyIK(serializer);
        }
    }
}
