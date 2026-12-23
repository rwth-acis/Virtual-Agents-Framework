using System;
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
        /// <summary>The agent has moved if it is further than this (in meters) from where the body IK started.</summary>
        public const float MovementReleaseDistance = 0.05f;
        /// <summary>The agent has moved if it is turned further than this (in degrees) from where the body IK started.</summary>
        public const float MovementReleaseAngle = 15f;
        /// <summary>Angle (in degrees) between the agent's forward direction and the target up to which spine and arm reach fully.</summary>
        public const float ReachAngleFullDegrees = 70f;
        /// <summary>Angle (in degrees) between the agent's forward direction and the target from which spine and arm don't reach at all.</summary>
        public const float ReachAngleZeroDegrees = 110f;
        /// <summary>How fast the reach angle factor follows its target value (per second).</summary>
        public const float ReachAngleFadeSpeed = 4f;
        /// <summary>Time in seconds in which legs and hips fade out after the agent started to move.</summary>
        public const float MovementReleaseDuration = 0.25f;
        private const float minHorizontalDistanceForAngle = 0.05f;

        private float animationSpeedValue = 2f;
        private float proximityThresholdValue = 0.05f;
        private float maxHipDrop = 0.5f;
        private float maxSpineWeight = 0.6f;
        private float groundReachThreshold = 1.3f;
        private float maxHipForwardShift = 0.25f;
        private float maxHipBackwardShift = 0.15f;
        private float comfortableArmReach = 0.5f;
        private float maxArcHeight = 0.12f;

        private bool hasCustomMaxHipDrop;
        private bool hasCustomMaxSpineWeight;
        private bool hasCustomGroundReachThreshold;
        private bool hasCustomMaxHipForwardShift;
        private bool hasCustomMaxHipBackwardShift;
        private bool hasCustomComfortableArmReach;
        private bool hasCustomMaxArcHeight;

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
        /// Maximum distance in meters the hips can drop to get closer to the ground when reaching down.
        /// </summary>
        public float MaxHipDrop
        {
            get => maxHipDrop;
            set
            {
                maxHipDrop = Mathf.Max(0f, value);
                hasCustomMaxHipDrop = true;
            }
        }

        /// <summary>
        /// Maximum weight of the Spine Multi-Aim Constraint when bending down towards the ground.
        /// </summary>
        public float MaxSpineWeight
        {
            get => maxSpineWeight;
            set
            {
                maxSpineWeight = Mathf.Clamp01(value);
                hasCustomMaxSpineWeight = true;
            }
        }

        /// <summary>
        /// Height threshold above ground (in meters) below which the agent starts adjusting hips and spine to get closer to the ground.
        /// </summary>
        public float GroundReachThreshold
        {
            get => groundReachThreshold;
            set
            {
                groundReachThreshold = Mathf.Max(0f, value);
                hasCustomGroundReachThreshold = true;
            }
        }

        /// <summary>
        /// Maximum distance in meters the hips can shift horizontally forward towards distant targets.
        /// </summary>
        public float MaxHipForwardShift
        {
            get => maxHipForwardShift;
            set
            {
                maxHipForwardShift = Mathf.Max(0f, value);
                hasCustomMaxHipForwardShift = true;
            }
        }

        /// <summary>
        /// Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets.
        /// </summary>
        public float MaxHipBackwardShift
        {
            get => maxHipBackwardShift;
            set
            {
                maxHipBackwardShift = Mathf.Max(0f, value);
                hasCustomMaxHipBackwardShift = true;
            }
        }

        /// <summary>
        /// Horizontal distance from the agent within which the arm can reach without requiring torso leaning.
        /// </summary>
        public float ComfortableArmReach
        {
            get => comfortableArmReach;
            set
            {
                comfortableArmReach = Mathf.Max(0.01f, value);
                hasCustomComfortableArmReach = true;
            }
        }

        /// <summary>
        /// Maximum vertical elevation of the reach trajectory arc for horizontal clearance.
        /// </summary>
        public float MaxArcHeight
        {
            get => maxArcHeight;
            set
            {
                maxArcHeight = Mathf.Max(0f, value);
                hasCustomMaxArcHeight = true;
            }
        }

        /// <summary>
        /// Whether the task is currently frozen at the peak of the IK animation.
        /// </summary>
        public bool IsFrozenAtPeak { get; protected set; }

        /// <summary>
        /// Whether the task should freeze when reaching the peak of the IK animation.
        /// </summary>
        public bool FreezeAtPeak { get; set; }

        /// <summary>
        /// Whether custom body IK limits were explicitly assigned, bypassing MeshSockets defaults.
        /// </summary>
        public bool HasCustomIKLimits { get; set; } = false;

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
        protected bool isSitting;
        protected float initialHipWeight;
        protected float initialLeftLegWeight;
        protected float initialRightLegWeight;
        private static readonly int sittingHash = Animator.StringToHash("Sitting");
        protected Vector3 leftFootPinnedPos = Vector3.zero;
        protected Quaternion leftFootPinnedRot = Quaternion.identity;
        protected Vector3 rightFootPinnedPos = Vector3.zero;
        protected Quaternion rightFootPinnedRot = Quaternion.identity;
        protected Coroutine activeIKCoroutine;
        private Vector3 initialArmHintLocalPos;
        private Quaternion initialArmHintLocalRot;
        private bool isInitialArmHintPoseSaved;
        private Vector3 armHintShoulderOffsetLocal;

        // Movement release: once the agent moves, legs and hips are released for the rest of the run
        private Vector3 agentStartPosition;
        private Quaternion agentStartRotation;
        private Vector3 initialHipLocalPos;
        private Quaternion initialHipLocalRot;
        private Vector3 leftLegTargetLocalPos;
        private Quaternion leftLegTargetLocalRot;
        private Vector3 rightLegTargetLocalPos;
        private Quaternion rightLegTargetLocalRot;
        private bool hasLeftLegTargetPose;
        private bool hasRightLegTargetPose;
        private bool legsAndHipsReleased;
        private bool reachAngleFactorInitialized;
        private float reachAngleFactor = 1f;

        /// <summary>
        /// Whether legs and hips were released because the agent moved during the body IK.
        /// </summary>
        public bool LegsAndHipsReleased => legsAndHipsReleased;

        /// <summary>
        /// Smoothed factor (0 to 1) by which spine and arm weights are reduced when the target is to the side of or behind the agent.
        /// </summary>
        protected float ReachAngleFactor => reachAngleFactor;

        public AgentBodyIKTask() : base()
        {
        }

        public AgentBodyIKTask(
            float animationSpeed = 2f,
            float? maxHipDrop = null,
            float? maxSpineWeight = null,
            float? groundReachThreshold = null,
            float? maxHipForwardShift = null,
            float? maxHipBackwardShift = null,
            float? comfortableArmReach = null,
            float? maxArcHeight = null) : base()
        {
            AnimationSpeed = animationSpeed;
            if (maxHipDrop.HasValue) MaxHipDrop = maxHipDrop.Value;
            if (maxSpineWeight.HasValue) MaxSpineWeight = maxSpineWeight.Value;
            if (groundReachThreshold.HasValue) GroundReachThreshold = groundReachThreshold.Value;
            if (maxHipForwardShift.HasValue) MaxHipForwardShift = maxHipForwardShift.Value;
            if (maxHipBackwardShift.HasValue) MaxHipBackwardShift = maxHipBackwardShift.Value;
            if (comfortableArmReach.HasValue) ComfortableArmReach = comfortableArmReach.Value;
            if (maxArcHeight.HasValue) MaxArcHeight = maxArcHeight.Value;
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
            ApplyMeshSocketsDefaults(meshSockets);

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
                    if (meshSockets.TwoBoneIKConstraintLeftArm != null)
                    {
                        meshSockets.TwoBoneIKConstraintLeftArm.data.root = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                        meshSockets.TwoBoneIKConstraintLeftArm.data.mid = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                        meshSockets.TwoBoneIKConstraintLeftArm.data.tip = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    }

                    if (meshSockets.TwoBoneIKConstraintRightArm != null)
                    {
                        meshSockets.TwoBoneIKConstraintRightArm.data.root = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        meshSockets.TwoBoneIKConstraintRightArm.data.mid = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                        meshSockets.TwoBoneIKConstraintRightArm.data.tip = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    }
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

            // Cache initial hip position, rotation, and sitting state
            if (hipConstraint != null && hipIKTarget != null)
            {
                initialHipWeight = hipConstraint.weight;
                isSitting = (animator != null && IsSitting(animator)) || initialHipWeight > 0.01f;

                Transform hipsBone = hipConstraint.data.constrainedObject != null
                    ? hipConstraint.data.constrainedObject
                    : (animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null);

                initialHipPos = hipsBone != null ? hipsBone.position : hipIKTarget.position;
                initialHipRot = hipsBone != null ? hipsBone.rotation : hipIKTarget.rotation;
                isInitialHipPoseSaved = true;
                hipIKTarget.SetPositionAndRotation(initialHipPos, initialHipRot);

                if (!isSitting)
                {
                    hipConstraint.weight = 0f;
                }
            }
            else
            {
                initialHipWeight = 0f;
                isSitting = animator != null && IsSitting(animator);
            }

            initialLeftLegWeight = leftLegIK != null ? leftLegIK.weight : 0f;
            initialRightLegWeight = rightLegIK != null ? rightLegIK.weight : 0f;

            CacheInitialArmHintPose(agent);
            BeginBodyIKTracking(agent);

            return true;
        }

        /// <summary>
        /// Remembers the agent's pose and the hip pose relative to the agent and resets the movement release and the
        /// reach angle fade. Called by <see cref="SetupBodyRig"/>, and by tasks that don't use it.
        /// </summary>
        protected void BeginBodyIKTracking(Agent agent)
        {
            agentStartPosition = agent.transform.position;
            agentStartRotation = agent.transform.rotation;
            legsAndHipsReleased = false;
            reachAngleFactorInitialized = false;
            reachAngleFactor = 1f;
            hasLeftLegTargetPose = false;
            hasRightLegTargetPose = false;

            if (isInitialHipPoseSaved)
            {
                initialHipLocalPos = agent.transform.InverseTransformPoint(initialHipPos);
                initialHipLocalRot = Quaternion.Inverse(agent.transform.rotation) * initialHipRot;
            }
        }

        /// <summary>
        /// Calculates how much spine and arm may reach towards a target depending on the horizontal angle between the
        /// agent's forward direction and the target: 1 up to <see cref="ReachAngleFullDegrees"/>, 0 from
        /// <see cref="ReachAngleZeroDegrees"/>, smooth in between. Heights are ignored.
        /// </summary>
        public static float CalculateReachAngleFactor(Vector3 agentPosition, Vector3 agentForward, Vector3 targetPosition)
        {
            Vector3 toTarget = targetPosition - agentPosition;
            toTarget.y = 0f;
            agentForward.y = 0f;
            if (toTarget.magnitude < minHorizontalDistanceForAngle || agentForward.sqrMagnitude < 0.0001f)
            {
                return 1f;
            }

            float angle = Vector3.Angle(agentForward, toTarget);
            float t = Mathf.InverseLerp(ReachAngleFullDegrees, ReachAngleZeroDegrees, angle);
            return 1f - Mathf.SmoothStep(0f, 1f, t);
        }

        /// <summary>
        /// Whether the agent is further than <see cref="MovementReleaseDistance"/> or turned further than
        /// <see cref="MovementReleaseAngle"/> away from the given start pose.
        /// </summary>
        public static bool HasMovedFromStart(Vector3 startPosition, Quaternion startRotation, Vector3 currentPosition, Quaternion currentRotation)
        {
            return Vector3.Distance(startPosition, currentPosition) > MovementReleaseDistance
                || Quaternion.Angle(startRotation, currentRotation) > MovementReleaseAngle;
        }

        /// <summary>
        /// Moves the smoothed reach angle factor towards the factor for the current agent pose and the given target.
        /// The first call after <see cref="BeginBodyIKTracking"/> takes the factor directly.
        /// </summary>
        protected void UpdateReachAngleFactor(Agent agent, Vector3 targetPosition)
        {
            if (agent == null)
            {
                return;
            }

            float raw = CalculateReachAngleFactor(agent.transform.position, agent.transform.forward, targetPosition);
            if (!reachAngleFactorInitialized)
            {
                reachAngleFactorInitialized = true;
                reachAngleFactor = raw;
            }
            else
            {
                reachAngleFactor = Mathf.MoveTowards(reachAngleFactor, raw, ReachAngleFadeSpeed * Time.deltaTime);
            }
        }

        /// <summary>
        /// Writes the hip IK target for the given offset. The hip pose is kept relative to the agent. Does nothing
        /// after the legs and hips were released.
        /// </summary>
        protected void WriteHipTarget(Vector3 hipOffset)
        {
            if (hipIKTarget == null || legsAndHipsReleased)
            {
                return;
            }

            if (executingAgent != null && isInitialHipPoseSaved)
            {
                hipIKTarget.SetPositionAndRotation(
                    executingAgent.transform.TransformPoint(initialHipLocalPos) + hipOffset,
                    executingAgent.transform.rotation * initialHipLocalRot);
            }
            else
            {
                hipIKTarget.SetPositionAndRotation(initialHipPos + hipOffset, initialHipRot);
            }
        }

        /// <summary>
        /// Applies the weights of a pose immediately (used at the peak of a reach).
        /// </summary>
        protected void ApplyPeakBodyWeights(Vector3 spineTargetPos, float desiredHipWeight, float desiredSpineWeight)
        {
            UpdateBodyConstraints(spineTargetPos, desiredHipWeight, desiredSpineWeight, 1f);
        }

        private void ReleaseLegsAndHips()
        {
            legsAndHipsReleased = true;

            if (hasLeftLegTargetPose && leftLegIK != null && leftLegIK.data.target != null)
            {
                leftLegIK.data.target.SetLocalPositionAndRotation(leftLegTargetLocalPos, leftLegTargetLocalRot);
            }
            if (hasRightLegTargetPose && rightLegIK != null && rightLegIK.data.target != null)
            {
                rightLegIK.data.target.SetLocalPositionAndRotation(rightLegTargetLocalPos, rightLegTargetLocalRot);
            }
            RestoreHipTargetPose();
        }

        private void RestoreHipTargetPose()
        {
            if (hipIKTarget == null || !isInitialHipPoseSaved)
            {
                return;
            }

            if (executingAgent != null)
            {
                hipIKTarget.SetPositionAndRotation(
                    executingAgent.transform.TransformPoint(initialHipLocalPos),
                    executingAgent.transform.rotation * initialHipLocalRot);
            }
            else
            {
                hipIKTarget.SetPositionAndRotation(initialHipPos, initialHipRot);
            }
        }

        private void CacheInitialArmHintPose(Agent agent)
        {
            isInitialArmHintPoseSaved = false;
            if (agent == null || armConstraint == null || armConstraint.data.hint == null || armConstraint.data.root == null)
            {
                return;
            }

            initialArmHintLocalPos = armConstraint.data.hint.localPosition;
            initialArmHintLocalRot = armConstraint.data.hint.localRotation;
            isInitialArmHintPoseSaved = true;

            Vector3 shoulderLocal = agent.transform.InverseTransformPoint(armConstraint.data.root.position);
            Vector3 hintLocal = agent.transform.InverseTransformPoint(armConstraint.data.hint.position);
            armHintShoulderOffsetLocal = hintLocal - shoulderLocal;

            // When starting from a seated pose, the prefab hint sits at standing height above the lowered shoulder.
            if (isSitting)
            {
                float armLength = 0.6f;
                if (armConstraint.data.mid != null && armConstraint.data.tip != null)
                {
                    armLength = Vector3.Distance(armConstraint.data.root.position, armConstraint.data.mid.position)
                              + Vector3.Distance(armConstraint.data.mid.position, armConstraint.data.tip.position);
                }

                float minShoulderDrop = Mathf.Max(0.15f, armLength * 0.45f);
                if (armHintShoulderOffsetLocal.y > -minShoulderDrop)
                {
                    armHintShoulderOffsetLocal.y = -minShoulderDrop;
                }
            }
        }

        /// <summary>
        /// Updates the active arm IK hint position so it follows the shoulder as the agent crouches and leans.
        /// </summary>
        /// <param name="agent">The agent executing the task.</param>
        protected void UpdateArmIKHint(Agent agent)
        {
            if (agent == null || !isInitialArmHintPoseSaved || armConstraint == null || armConstraint.data.hint == null || armConstraint.data.root == null)
            {
                return;
            }

            Vector3 currentShoulderLocal = agent.transform.InverseTransformPoint(armConstraint.data.root.position);
            armConstraint.data.hint.position = agent.transform.TransformPoint(currentShoulderLocal + armHintShoulderOffsetLocal);
        }

        private static bool IsSitting(Animator animator)
        {
            if (animator == null)
            {
                return false;
            }

            foreach (var parameter in animator.parameters)
            {
                if (parameter.nameHash == sittingHash && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    return animator.GetBool(sittingHash);
                }
            }

            return false;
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
                leftLegIK.data.target.GetLocalPositionAndRotation(out leftLegTargetLocalPos, out leftLegTargetLocalRot);
                hasLeftLegTargetPose = true;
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
                rightLegIK.data.target.GetLocalPositionAndRotation(out rightLegTargetLocalPos, out rightLegTargetLocalRot);
                hasRightLegTargetPose = true;
                rightLegIK.data.target.SetPositionAndRotation(rightFootPinnedPos, rightFootPinnedRot);
                rightLegIK.weight = 1f;
            }
        }

        /// <summary>
        /// Synchronizes body IK limits and thresholds from the agent's MeshSockets component if custom limits were not explicitly assigned.
        /// </summary>
        /// <param name="sockets">The MeshSockets component to read defaults from.</param>
        public virtual void ApplyMeshSocketsDefaults(MeshSockets sockets)
        {
            if (sockets == null || HasCustomIKLimits)
            {
                return;
            }

            if (!hasCustomMaxHipDrop) maxHipDrop = Mathf.Max(0f, sockets.DefaultMaxHipDrop);
            if (!hasCustomMaxSpineWeight) maxSpineWeight = Mathf.Clamp01(sockets.DefaultMaxSpineWeight);
            if (!hasCustomGroundReachThreshold) groundReachThreshold = Mathf.Max(0f, sockets.DefaultGroundReachThreshold);
            if (!hasCustomMaxHipForwardShift) maxHipForwardShift = Mathf.Max(0f, sockets.DefaultMaxHipForwardShift);
            if (!hasCustomMaxHipBackwardShift) maxHipBackwardShift = Mathf.Max(0f, sockets.DefaultMaxHipBackwardShift);
            if (!hasCustomComfortableArmReach) comfortableArmReach = Mathf.Max(0.01f, sockets.DefaultComfortableArmReach);
            if (!hasCustomMaxArcHeight) maxArcHeight = Mathf.Max(0f, sockets.DefaultMaxArcHeight);
        }

        /// <summary>
        /// Dynamically calculates desired 3D hip offset, hip constraint weight, and spine aim weight
        /// incorporating both vertical height and planar horizontal distance.
        /// </summary>
        /// <param name="agentPosition">The world position of the agent.</param>
        /// <param name="targetHandPos">The target position for the hand.</param>
        /// <param name="desiredHipOffset">The combined 3D translation offset for the hip IK target.</param>
        /// <param name="desiredHipWeight">The target weight for the hip multi-parent constraint.</param>
        /// <param name="desiredSpineWeight">The target weight for the spine multi-aim constraint.</param>
        protected void CalculateBodyIKFactors(
            Vector3 agentPosition,
            Vector3 targetHandPos,
            out Vector3 desiredHipOffset,
            out float desiredHipWeight,
            out float desiredSpineWeight)
        {
            CalculateBodyIKFactors(
                agentPosition,
                targetHandPos,
                MaxHipDrop,
                MaxSpineWeight,
                GroundReachThreshold,
                MaxHipForwardShift,
                MaxHipBackwardShift,
                ComfortableArmReach,
                isSitting,
                initialHipWeight,
                out desiredHipOffset,
                out desiredHipWeight,
                out desiredSpineWeight);
        }

        /// <summary>
        /// Calculates desired 3D hip offset, hip constraint weight, and spine aim weight from explicit Body IK limits.
        /// </summary>
        public static void CalculateBodyIKFactors(
            Vector3 agentPosition,
            Vector3 targetHandPos,
            float maxHipDrop,
            float maxSpineWeight,
            float groundReachThreshold,
            float maxHipForwardShift,
            float maxHipBackwardShift,
            float comfortableArmReach,
            bool isSitting,
            float initialHipWeight,
            out Vector3 desiredHipOffset,
            out float desiredHipWeight,
            out float desiredSpineWeight)
        {
            // Vertical factors
            float targetHeight = targetHandPos.y - agentPosition.y;
            float threshold = Mathf.Max(0.01f, groundReachThreshold);
            float heightLinearFactor = Mathf.Clamp01((threshold - targetHeight) / threshold);
            float heightCurvedFactor = Mathf.Pow(heightLinearFactor, 0.85f);
            float verticalHipDrop = isSitting ? 0f : maxHipDrop * heightCurvedFactor;

            // Horizontal (Planar) factors
            Vector3 planarDelta = targetHandPos - agentPosition;
            planarDelta.y = 0f;
            float horizontalDist = planarDelta.magnitude;
            Vector3 planarDir = horizontalDist > 0.001f ? planarDelta / horizontalDist : Vector3.forward;

            // Extension factor beyond natural comfortable arm reach, scaling with agent arm and lean dimensions
            float maxReachRange = comfortableArmReach + maxHipForwardShift + (comfortableArmReach * 0.5f);
            float horizontalStretchFactor = Mathf.Clamp01(
                (horizontalDist - comfortableArmReach) / Mathf.Max(0.001f, maxReachRange - comfortableArmReach)
            );

            // Pelvis horizontal displacement
            Vector3 horizontalHipShift = Vector3.zero;
            if (!isSitting)
            {
                if (horizontalDist < 0.3f && heightLinearFactor > 0.4f)
                {
                    // Counterbalance shift backwards for close ground items to avoid knee collisions
                    float backwardFactor = (0.3f - horizontalDist) / 0.3f;
                    horizontalHipShift = -planarDir * (backwardFactor * maxHipBackwardShift);
                }
                else
                {
                    // Forward lean shift towards distant targets
                    horizontalHipShift = planarDir * (horizontalStretchFactor * maxHipForwardShift);
                }
            }

            desiredHipOffset = -(Vector3.up * verticalHipDrop) + horizontalHipShift;

            // Combined weights
            desiredHipWeight = isSitting ? initialHipWeight : Mathf.Clamp01(Mathf.Max(heightLinearFactor * 2.5f, horizontalStretchFactor * 1.5f));
            desiredSpineWeight = Mathf.Clamp01(Mathf.Max(heightCurvedFactor, horizontalStretchFactor)) * maxSpineWeight;
        }

        /// <summary>
        /// Calculates the hand target orientation when reaching from <paramref name="fromPosition"/> toward <paramref name="targetPosition"/>.
        /// </summary>
        public static Quaternion CalculatePickupHandRotation(Vector3 fromPosition, Vector3 targetPosition, Quaternion fallbackRotation)
        {
            Vector3 toTarget = targetPosition - fromPosition;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                Quaternion direction = Quaternion.LookRotation(toTarget);
                // Adjust direction so that the hand is rotated correctly: formulation preserved for compatibility
                return Quaternion.Euler(
                    direction.eulerAngles.x + ((315f - direction.eulerAngles.x) * 2f),
                    direction.eulerAngles.y - 180f,
                    direction.eulerAngles.z);
            }

            return fallbackRotation;
        }

        /// <summary>
        /// Calculates the vertical arc clearance offset for arm trajectories based on progress and horizontal distance.
        /// </summary>
        /// <param name="progress">Normalized reach progress (0 to 1).</param>
        /// <param name="horizontalDist">Planar horizontal distance from agent to target.</param>
        /// <returns>Vertical offset in meters to lift the hand above obstacles and body parts.</returns>
        protected float CalculateArcOffset(float progress, float horizontalDist)
        {
            float maxReachThreshold = Mathf.Max(0.1f, ComfortableArmReach + MaxHipForwardShift);
            float normalizedDist = Mathf.Clamp01(horizontalDist / maxReachThreshold);
            return Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI) * (MaxArcHeight * normalizedDist);
        }

        /// <summary>
        /// Updates the body constraints: keeps the legs pinned and lerps the hip and spine weights, as long as the agent
        /// stands still. Once the agent moved, legs and hips are released and fade out. The spine weight is reduced
        /// by <see cref="ReachAngleFactor"/> for targets to the side of or behind the agent.
        /// </summary>
        protected void UpdateBodyConstraints(
            Vector3 spineTargetPos,
            float desiredHipWeight,
            float desiredSpineWeight,
            float speedDelta)
        {
            UpdateReachAngleFactor(executingAgent, spineTargetPos);

            if (!legsAndHipsReleased && executingAgent != null
                && HasMovedFromStart(agentStartPosition, agentStartRotation, executingAgent.transform.position, executingAgent.transform.rotation))
            {
                ReleaseLegsAndHips();
            }

            if (legsAndHipsReleased)
            {
                // Fade legs and hips out (or back to their seated weights) without writing their targets
                float step = Time.deltaTime / MovementReleaseDuration;
                if (leftLegIK != null)
                {
                    leftLegIK.weight = Mathf.MoveTowards(leftLegIK.weight, isSitting ? initialLeftLegWeight : 0f, step);
                }
                if (rightLegIK != null)
                {
                    rightLegIK.weight = Mathf.MoveTowards(rightLegIK.weight, isSitting ? initialRightLegWeight : 0f, step);
                }
                if (hipConstraint != null)
                {
                    hipConstraint.weight = Mathf.MoveTowards(hipConstraint.weight, isSitting ? initialHipWeight : 0f, step);
                }
            }
            else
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
            }

            // Dynamically adjust Spine Multi-Aim Constraint
            if (spineConstraint != null)
            {
                if (spineAimTarget != null)
                {
                    spineAimTarget.position = spineTargetPos;
                }
                spineConstraint.weight = Mathf.Lerp(spineConstraint.weight, desiredSpineWeight * reachAngleFactor, speedDelta);
            }

            UpdateArmIKHint(executingAgent);
        }

        /// <summary>
        /// Holds the agent at peak IK pose while <see cref="FreezeAtPeak"/> is enabled,
        /// live-syncing body IK limits from <see cref="meshSockets"/> each frame when custom limits are not forced.
        /// </summary>
        protected IEnumerator FreezeAtPeakRoutine(
            Agent agent,
            Func<Vector3> getArmTargetPos,
            Func<Quaternion> getArmTargetRot,
            Func<Vector3> getSpineTargetPos,
            Func<bool> isTargetValid,
            float armWeight = 1f)
        {
            IsFrozenAtPeak = true;
            while (FreezeAtPeak && agent != null && isTargetValid())
            {
                if (meshSockets != null && !HasCustomIKLimits)
                {
                    ApplyMeshSocketsDefaults(meshSockets);
                }

                Vector3 armPos = getArmTargetPos();
                Quaternion armRot = getArmTargetRot();
                Vector3 spinePos = getSpineTargetPos();

                CalculateBodyIKFactors(agent.transform.position, armPos,
                    out Vector3 desiredHipOffset, out float desiredHipWeight, out float desiredSpineWeight);

                WriteHipTarget(desiredHipOffset);
                ApplyPeakBodyWeights(spinePos, desiredHipWeight, desiredSpineWeight);

                if (armConstraint != null && armConstraint.data.target != null)
                {
                    armConstraint.data.target.SetPositionAndRotation(armPos, armRot);
                    armConstraint.weight = armWeight * reachAngleFactor;
                }

                UpdateArmIKHint(agent);
                yield return null;
            }
            IsFrozenAtPeak = false;
        }

        /// <summary>
        /// Smoothly interpolates arm and spine constraint weights back to 0, and restores hip and leg constraint weights.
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

            float targetHipWeight = isSitting ? initialHipWeight : 0f;
            float targetLeftLegWeight = isSitting ? initialLeftLegWeight : 0f;
            float targetRightLegWeight = isSitting ? initialRightLegWeight : 0f;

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
                    hipConstraint.weight = Mathf.Lerp(startHipWeight, targetHipWeight, progress);
                }

                if (spineConstraint != null)
                {
                    spineConstraint.weight = Mathf.Lerp(startSpineWeight, 0f, progress);
                }

                if (leftLegIK != null)
                {
                    leftLegIK.weight = Mathf.Lerp(startLeftLegWeight, targetLeftLegWeight, progress);
                }

                if (rightLegIK != null)
                {
                    rightLegIK.weight = Mathf.Lerp(startRightLegWeight, targetRightLegWeight, progress);
                }

                UpdateArmIKHint(executingAgent);

                yield return null;
            }

            ResetConstraintWeights();
        }

        /// <summary>
        /// Resets temporary constraint weights and restores initial poses and weights.
        /// </summary>
        protected void ResetConstraintWeights()
        {
            if (armConstraint != null)
            {
                armConstraint.weight = 0f;
                if (armConstraint.data.hint != null && isInitialArmHintPoseSaved)
                {
                    armConstraint.data.hint.SetLocalPositionAndRotation(initialArmHintLocalPos, initialArmHintLocalRot);
                }
            }

            if (hipConstraint != null)
            {
                hipConstraint.weight = isSitting ? initialHipWeight : 0f;
                RestoreHipTargetPose();
            }

            if (spineConstraint != null)
            {
                spineConstraint.weight = 0f;
            }

            if (leftLegIK != null)
            {
                leftLegIK.weight = isSitting ? initialLeftLegWeight : 0f;
            }

            if (rightLegIK != null)
            {
                rightLegIK.weight = isSitting ? initialRightLegWeight : 0f;
            }

            isInitialHipPoseSaved = false;
            isInitialArmHintPoseSaved = false;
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
            serializer.AddSerializedData("Max Hip Forward Shift", MaxHipForwardShift);
            serializer.AddSerializedData("Max Hip Backward Shift", MaxHipBackwardShift);
            serializer.AddSerializedData("Comfortable Arm Reach", ComfortableArmReach);
            serializer.AddSerializedData("Max Arc Height", MaxArcHeight);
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
            if (serializer.serializedFloats.KeyExists("Max Hip Forward Shift"))
            {
                MaxHipForwardShift = serializer.GetSerializedFloat("Max Hip Forward Shift");
            }
            if (serializer.serializedFloats.KeyExists("Max Hip Backward Shift"))
            {
                MaxHipBackwardShift = serializer.GetSerializedFloat("Max Hip Backward Shift");
            }
            if (serializer.serializedFloats.KeyExists("Comfortable Arm Reach"))
            {
                ComfortableArmReach = serializer.GetSerializedFloat("Comfortable Arm Reach");
            }
            if (serializer.serializedFloats.KeyExists("Max Arc Height"))
            {
                MaxArcHeight = serializer.GetSerializedFloat("Max Arc Height");
            }
        }

        public abstract void Serialize(SerializationDataContainer serializer);
        public abstract void Deserialize(SerializationDataContainer serializer);
    }
}
