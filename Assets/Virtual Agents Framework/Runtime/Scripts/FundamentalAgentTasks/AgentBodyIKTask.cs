using System.Collections;
using i5.Toolkit.Core.Utilities;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Base class for tasks requiring full-body IK coordination (arm reaching, leg pinning, hip dropping, and spine aiming).
    /// Provides shared rigging discovery, ground-reach adaptation, leg stabilization, and smooth retraction routines.
    /// </summary>
    public abstract class AgentBodyIKTask : AgentBaseTask, ISerializable
    {
        private float animationSpeedValue = 2f;
        private float proximityThresholdValue = 0.05f;
        private float maxHipDrop = 0.5f;
        private float maxSpineWeight = 0.6f;
        private float groundReachThreshold = 0.8f;

        /// <summary>
        /// Speed of IK reaching and retracting animations
        /// </summary>
        public float AnimationSpeed
        {
            get => animationSpeedValue;
            set => animationSpeedValue = Mathf.Max(0.01f, value);
        }

        /// <summary>
        /// Speed of IK animations (backwards-compatible alias)
        /// </summary>
        public float animationSpeed
        {
            get => AnimationSpeed;
            set => AnimationSpeed = value;
        }

        /// <summary>
        /// How near an IK target has to be to the actual target position to be considered reached
        /// </summary>
        public float ProximityThreshold
        {
            get => proximityThresholdValue;
            set => proximityThresholdValue = Mathf.Max(0.001f, value);
        }

        /// <summary>
        /// How near an IK target has to be to the actual target position to be considered reached (backwards-compatible alias)
        /// </summary>
        public float proximityThreshold
        {
            get => ProximityThreshold;
            set => ProximityThreshold = value;
        }

        /// <summary>
        /// Maximum distance in meters the hips can drop to get closer to the ground when reaching down.
        /// </summary>
        public float MaxHipDrop
        {
            get => maxHipDrop;
            set => maxHipDrop = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Maximum weight of the Spine Multi-Aim Constraint when bending down towards the ground.
        /// </summary>
        public float MaxSpineWeight
        {
            get => maxSpineWeight;
            set => maxSpineWeight = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Height threshold above ground (in meters) below which the agent starts adjusting hips and spine to get closer to the ground.
        /// </summary>
        public float GroundReachThreshold
        {
            get => groundReachThreshold;
            set => groundReachThreshold = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Whether the task is currently frozen at the peak of the IK animation.
        /// </summary>
        public bool IsFrozenAtPeak { get; protected set; }

        /// <summary>
        /// Whether the task should freeze when reaching the peak of the IK animation.
        /// </summary>
        public bool FreezeAtPeak { get; set; }

        protected MeshSockets meshSockets;
        protected TwoBoneIKConstraint armConstraint;
        protected TwoBoneIKConstraint leftLegIK;
        protected TwoBoneIKConstraint rightLegIK;
        protected MultiParentConstraint hipConstraint;
        protected MultiAimConstraint spineConstraint;
        protected Transform hipIKTarget;
        protected Transform spineAimTarget;
        protected Vector3 initialHipPos;
        protected Quaternion initialHipRot;
        protected bool isInitialHipPoseSaved;
        protected Vector3 leftFootPinnedPos = Vector3.zero;
        protected Quaternion leftFootPinnedRot = Quaternion.identity;
        protected Vector3 rightFootPinnedPos = Vector3.zero;
        protected Quaternion rightFootPinnedRot = Quaternion.identity;
        protected Coroutine activeIKCoroutine;

        public AgentBodyIKTask() : base()
        {
        }

        public AgentBodyIKTask(
            float animationSpeed = 2f,
            float maxHipDrop = 0.5f,
            float maxSpineWeight = 0.6f,
            float groundReachThreshold = 0.8f) : base()
        {
            AnimationSpeed = animationSpeed;
            MaxHipDrop = maxHipDrop;
            MaxSpineWeight = maxSpineWeight;
            GroundReachThreshold = groundReachThreshold;
        }

        /// <summary>
        /// Resolves and auto-configures the arm, leg, hip, and spine constraints on the agent's MeshSockets component.
        /// </summary>
        /// <param name="agent">The agent executing the task.</param>
        /// <param name="socketId">Socket identifying which arm (Left or Right) should be used.</param>
        /// <param name="selectedArmConstraint">The resolved TwoBoneIKConstraint for the arm.</param>
        /// <returns>True if the required arm constraint exists; otherwise, false.</returns>
        protected bool SetupBodyRig(Agent agent, SocketId socketId, out TwoBoneIKConstraint selectedArmConstraint)
        {
            meshSockets = agent.GetComponent<MeshSockets>();
            if (meshSockets == null)
            {
                Debug.LogWarning($"[{GetType().Name}] Agent {agent.name} has no MeshSockets component.");
                selectedArmConstraint = null;
                return false;
            }

            meshSockets.InitializeSocketMap();

            if (socketId == SocketId.LeftHand)
            {
                selectedArmConstraint = meshSockets.TwoBoneIKConstraintLeftArm;
            }
            else
            {
                selectedArmConstraint = meshSockets.TwoBoneIKConstraintRightArm;
            }

            armConstraint = selectedArmConstraint;
            if (!armConstraint || armConstraint.data.target == null)
            {
                Debug.LogWarning($"[{GetType().Name}] No TwoBoneIKConstraint or IK target found for {(socketId == SocketId.LeftHand ? "LeftArm" : "RightArm")} on {agent.name}.");
                return false;
            }

            Animator animator = agent.GetComponent<Animator>();
            bool needsRigRebuild = false;

            // Ensure Arm IK constraint root, mid, and tip are configured
            if (!armConstraint.data.tip || !armConstraint.data.mid || !armConstraint.data.root)
            {
                if (animator != null)
                {
                    meshSockets.TwoBoneIKConstraintLeftArm.data.root = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    meshSockets.TwoBoneIKConstraintLeftArm.data.mid = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    meshSockets.TwoBoneIKConstraintLeftArm.data.tip = animator.GetBoneTransform(HumanBodyBones.LeftHand);

                    meshSockets.TwoBoneIKConstraintRightArm.data.root = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    meshSockets.TwoBoneIKConstraintRightArm.data.mid = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    meshSockets.TwoBoneIKConstraintRightArm.data.tip = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    needsRigRebuild = true;
                }
            }

            // Retrieve and configure Leg IK constraints
            leftLegIK = meshSockets.TwoBoneIKConstraintLeftLeg;
            rightLegIK = meshSockets.TwoBoneIKConstraintRightLeg;

            if (leftLegIK != null && (!leftLegIK.data.tip || !leftLegIK.data.mid || !leftLegIK.data.root))
            {
                if (animator != null)
                {
                    leftLegIK.data.root = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    leftLegIK.data.mid = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    leftLegIK.data.tip = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    needsRigRebuild = true;
                }
            }

            if (rightLegIK != null && (!rightLegIK.data.tip || !rightLegIK.data.mid || !rightLegIK.data.root))
            {
                if (animator != null)
                {
                    rightLegIK.data.root = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    rightLegIK.data.mid = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    rightLegIK.data.tip = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    needsRigRebuild = true;
                }
            }

            // Retrieve and configure Hip Multi-Parent constraint
            hipConstraint = meshSockets.MultiParentConstraintHip;
            if (hipConstraint != null)
            {
                if (hipConstraint.data.constrainedObject == null && animator != null)
                {
                    hipConstraint.data.constrainedObject = animator.GetBoneTransform(HumanBodyBones.Hips);
                    needsRigRebuild = true;
                }

                if (hipConstraint.data.sourceObjects.Count > 0 && hipConstraint.data.sourceObjects.GetTransform(0) != null)
                {
                    hipIKTarget = hipConstraint.data.sourceObjects.GetTransform(0);
                }
                else
                {
                    Transform existingHipTarget = hipConstraint.transform.Find("Hip IK_target");
                    if (existingHipTarget == null && hipConstraint.transform.parent != null)
                    {
                        existingHipTarget = hipConstraint.transform.parent.Find("Hip IK_target");
                    }
                    if (existingHipTarget == null)
                    {
                        GameObject go = new GameObject("Hip IK_target");
                        go.transform.SetParent(hipConstraint.transform, false);
                        existingHipTarget = go.transform;
                    }
                    hipIKTarget = existingHipTarget;
                    hipConstraint.data.sourceObjects = new WeightedTransformArray
                    {
                        new WeightedTransform(hipIKTarget, 1f)
                    };
                    needsRigRebuild = true;
                }
            }

            // Retrieve and configure Spine Multi-Aim constraint
            spineConstraint = meshSockets.MultiAimConstraintSpine;
            if (spineConstraint != null)
            {
                if (spineConstraint.data.constrainedObject == null && animator != null)
                {
                    spineConstraint.data.constrainedObject = animator.GetBoneTransform(HumanBodyBones.Spine);
                    needsRigRebuild = true;
                }

                if (spineConstraint.data.sourceObjects.Count > 0 && spineConstraint.data.sourceObjects.GetTransform(0) != null)
                {
                    spineAimTarget = spineConstraint.data.sourceObjects.GetTransform(0);
                }
                else
                {
                    Transform existingSpineTarget = spineConstraint.transform.Find("Spine Aim_target");
                    if (existingSpineTarget != null)
                    {
                        spineAimTarget = existingSpineTarget;
                    }
                    else
                    {
                        GameObject go = new GameObject("Spine Aim_target");
                        go.transform.SetParent(spineConstraint.transform, false);
                        spineAimTarget = go.transform;
                    }
                    spineConstraint.data.sourceObjects = new WeightedTransformArray
                    {
                        new WeightedTransform(spineAimTarget, 1f)
                    };
                    needsRigRebuild = true;
                }
            }

            if (needsRigRebuild)
            {
                RigBuilder rigs = agent.GetComponent<RigBuilder>();
                if (rigs != null)
                {
                    rigs.Build();
                }
            }

            // Cache initial hip position and rotation
            if (hipConstraint != null && hipIKTarget != null)
            {
                Transform hipsBone = hipConstraint.data.constrainedObject != null
                    ? hipConstraint.data.constrainedObject
                    : (animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null);

                initialHipPos = hipsBone != null ? hipsBone.position : hipIKTarget.position;
                initialHipRot = hipsBone != null ? hipsBone.rotation : hipIKTarget.rotation;
                isInitialHipPoseSaved = true;
                hipIKTarget.SetPositionAndRotation(initialHipPos, initialHipRot);
                hipConstraint.weight = 0f;
            }

            return true;
        }

        /// <summary>
        /// Pins Left Leg IK and Right Leg IK to the ground at their current contact positions.
        /// </summary>
        /// <param name="agent">The agent executing the task.</param>
        protected void PinLegs(Agent agent)
        {
            Animator animator = agent.GetComponent<Animator>();

            if (leftLegIK != null && leftLegIK.data.target != null)
            {
                Transform leftFootTip = leftLegIK.data.tip != null
                    ? leftLegIK.data.tip
                    : (animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null);
                leftFootPinnedPos = leftFootTip != null ? leftFootTip.position : leftLegIK.data.target.position;
                leftFootPinnedRot = leftFootTip != null ? leftFootTip.rotation : leftLegIK.data.target.rotation;
                leftLegIK.data.target.SetPositionAndRotation(leftFootPinnedPos, leftFootPinnedRot);
                leftLegIK.weight = 1f;
            }

            if (rightLegIK != null && rightLegIK.data.target != null)
            {
                Transform rightFootTip = rightLegIK.data.tip != null
                    ? rightLegIK.data.tip
                    : (animator != null ? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null);
                rightFootPinnedPos = rightFootTip != null ? rightFootTip.position : rightLegIK.data.target.position;
                rightFootPinnedRot = rightFootTip != null ? rightFootTip.rotation : rightLegIK.data.target.rotation;
                rightLegIK.data.target.SetPositionAndRotation(rightFootPinnedPos, rightFootPinnedRot);
                rightLegIK.weight = 1f;
            }
        }

        /// <summary>
        /// Dynamically calculates desired hip drop, hip weight, and spine weight based on target hand height relative to the agent.
        /// </summary>
        protected void CalculateGroundFactors(
            Vector3 agentPosition,
            Vector3 targetHandPos,
            out float desiredHipDrop,
            out float desiredHipWeight,
            out float desiredSpineWeight)
        {
            float targetHeight = targetHandPos.y - agentPosition.y;
            float threshold = Mathf.Max(0.01f, GroundReachThreshold);
    
            // Linear 0..1 factor below threshold
            float linearFactor = Mathf.Clamp01((threshold - targetHeight) / threshold);

            // Concave curve (Pow < 1) boosts bending at mid/knee heights
            float curvedFactor = Mathf.Pow(linearFactor, 0.65f);

            desiredHipDrop = MaxHipDrop * curvedFactor;
            // Set weight to 1 (or smoothly ramp in quickly) so hipIKTarget position isn't multiplied by groundFactor twice
            desiredHipWeight = Mathf.Clamp01(linearFactor * 2.5f);
            desiredSpineWeight = curvedFactor * MaxSpineWeight;
        }

        /// <summary>
        /// Updates the body constraints (keeping legs pinned, lerping hip weight, and lerping spine weight).
        /// </summary>
        protected void UpdateBodyConstraints(
            Vector3 spineTargetPos,
            float desiredHipWeight,
            float desiredSpineWeight,
            float speedDelta)
        {
            // Keep Left and Right Leg IK pinned to the ground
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

            // Dynamically adjust Hip Constraint weight
            if (hipConstraint != null)
            {
                hipConstraint.weight = Mathf.Lerp(hipConstraint.weight, desiredHipWeight, speedDelta);
            }

            // Dynamically adjust Spine Multi-Aim Constraint
            if (spineConstraint != null)
            {
                if (spineAimTarget != null)
                {
                    spineAimTarget.position = spineTargetPos;
                }
                spineConstraint.weight = Mathf.Lerp(spineConstraint.weight, desiredSpineWeight, speedDelta);
            }
        }

        /// <summary>
        /// Smoothly interpolates arm, hip, spine, and leg constraint weights back to 0.
        /// </summary>
        protected IEnumerator RetractBodyIKRoutine(float speed)
        {
            float retractTime = 0f;
            float retractDuration = Mathf.Max(0.05f, 1f / Mathf.Max(0.1f, speed));
            float startArmWeight = armConstraint != null ? armConstraint.weight : 0f;
            float startHipWeight = hipConstraint != null ? hipConstraint.weight : 0f;
            float startSpineWeight = spineConstraint != null ? spineConstraint.weight : 0f;
            float startLeftLegWeight = leftLegIK != null ? leftLegIK.weight : 0f;
            float startRightLegWeight = rightLegIK != null ? rightLegIK.weight : 0f;

            while (retractTime < retractDuration)
            {
                retractTime += Time.deltaTime;
                float progress = Mathf.Clamp01(retractTime / retractDuration);

                if (armConstraint != null)
                {
                    armConstraint.weight = Mathf.Lerp(startArmWeight, 0f, progress);
                }

                if (hipConstraint != null)
                {
                    hipConstraint.weight = Mathf.Lerp(startHipWeight, 0f, progress);
                }

                if (spineConstraint != null)
                {
                    spineConstraint.weight = Mathf.Lerp(startSpineWeight, 0f, progress);
                }

                if (leftLegIK != null)
                {
                    leftLegIK.weight = Mathf.Lerp(startLeftLegWeight, 0f, progress);
                }

                if (rightLegIK != null)
                {
                    rightLegIK.weight = Mathf.Lerp(startRightLegWeight, 0f, progress);
                }

                yield return null;
            }

            ResetConstraintWeights();
        }

        /// <summary>
        /// Resets all constraint weights to zero and restores the initial hip pose.
        /// </summary>
        protected void ResetConstraintWeights()
        {
            if (armConstraint != null)
            {
                armConstraint.weight = 0f;
            }

            if (hipConstraint != null)
            {
                hipConstraint.weight = 0f;
                if (hipIKTarget != null && isInitialHipPoseSaved)
                {
                    hipIKTarget.SetPositionAndRotation(initialHipPos, initialHipRot);
                }
            }

            if (spineConstraint != null)
            {
                spineConstraint.weight = 0f;
            }

            if (leftLegIK != null)
            {
                leftLegIK.weight = 0f;
            }

            if (rightLegIK != null)
            {
                rightLegIK.weight = 0f;
            }

            isInitialHipPoseSaved = false;
        }

        /// <summary>
        /// Stops execution of the task, cancelling any active IK routines and resetting weights.
        /// </summary>
        public override void StopExecution()
        {
            base.StopExecution();

            IsFrozenAtPeak = false;

            if (executingAgent != null && activeIKCoroutine != null)
            {
                executingAgent.StopCoroutine(activeIKCoroutine);
                activeIKCoroutine = null;
            }

            ResetConstraintWeights();
        }

        /// <summary>
        /// Serializes common body IK properties.
        /// </summary>
        protected void SerializeBodyIK(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Animation Speed", AnimationSpeed);
            serializer.AddSerializedData("Max Hip Drop", MaxHipDrop);
            serializer.AddSerializedData("Max Spine Weight", MaxSpineWeight);
            serializer.AddSerializedData("Ground Reach Threshold", GroundReachThreshold);
        }

        /// <summary>
        /// Deserializes common body IK properties if present.
        /// </summary>
        protected void DeserializeBodyIK(SerializationDataContainer serializer)
        {
            if (serializer.serializedFloats.KeyExists("Animation Speed"))
            {
                AnimationSpeed = serializer.GetSerializedFloat("Animation Speed");
            }
            if (serializer.serializedFloats.KeyExists("Max Hip Drop"))
            {
                MaxHipDrop = serializer.GetSerializedFloat("Max Hip Drop");
            }
            if (serializer.serializedFloats.KeyExists("Max Spine Weight"))
            {
                MaxSpineWeight = serializer.GetSerializedFloat("Max Spine Weight");
            }
            if (serializer.serializedFloats.KeyExists("Ground Reach Threshold"))
            {
                GroundReachThreshold = serializer.GetSerializedFloat("Ground Reach Threshold");
            }
        }

        public abstract void Serialize(SerializationDataContainer serializer);
        public abstract void Deserialize(SerializationDataContainer serializer);
    }
}
