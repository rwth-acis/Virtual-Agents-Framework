using System.Collections;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Enables an agent to interact with objects in its proximity in the background.
    /// Supports custom animations via AnimatorOverrideController, full-body IK targeting (spine bending, hip drop/lean, leg pinning),
    /// lightweight arm-only IK, or LookAt targeting.
    /// </summary>
    public class AgentInteractionTask : AgentBodyIKTask
    {
        public Interactable AssociatedInteractable { get; protected set; }
        public AnimationClip InteractionClip { get; protected set; }
        public GameObject TargetObject { get; protected set; }
        public string LayerName { get; protected set; }
        public string ClipToOverride { get; protected set; }
        public string StateName { get; protected set; }
        public InteractionIKMode IkMode { get; protected set; }
        private float duration;
        public float Duration
        {
            get => duration;
            protected set => duration = Mathf.Max(0f, value);
        }

        private float maxWeight = 1.0f;
        public float MaxWeight
        {
            get => maxWeight;
            protected set => maxWeight = Mathf.Clamp01(value);
        }
        public Transform TouchBone { get; protected set; }
        public HumanBodyBones TouchHumanBone { get; protected set; } = HumanBodyBones.LastBone;
        public string TouchBoneName { get; protected set; }

        /// <summary>
        /// Whether to utilize full-body IK (spine bending, hip drop/lean, and leg pinning) during Reach mode.
        /// If false, only the arm constraint is used.
        /// </summary>
        public bool UseBodyIK { get; set; } = true;

        /// <summary>
        /// Whether this task overrides the agent's baseline body IK parameters.
        /// </summary>
        public bool OverrideBodyIK { get; set; } = false;

        private bool finished = false;
        private bool contactTriggered = false;
        private bool hasStartedInteraction = false;
        private bool deactivatedAdaptiveGaze = false;
        private bool hasCachedOriginalIKTargetPose = false;
        private bool hasInvalidInteractable = false;
        private Animator animator;
        private AnimatorOverrideController overrideController;
        private MonoBehaviour activeAimScript;
        private Vector3 originalIKTargetLocalPosition;
        private Quaternion originalIKTargetLocalRotation;
        private Transform originalTip;
        private bool tipModified = false;
        private Coroutine ikReachCoroutine;
        // True from the start of a reach routine until it has ended. Needed because a routine without any duration
        // ends inside StartCoroutine, before the returned coroutine handle is stored.
        private bool reachRunning;
        private Coroutine contactCoroutine;
        private Coroutine timerCoroutine;
        private Coroutine activeAimCoroutine;
        private Coroutine crossFadeCoroutine;

        private string GetPlaceholderForLayer(string layer)
        {
            return layer switch
            {
                "Left Arm" => "LeftPlaceholder",
                "Right Arm" => "RightPlaceholder",
                "Head" => "HeadPlaceholder",
                "Right Leg" => "RightLegPlaceholder",
                "Left Leg" => "LeftLegPlaceholder",
                _ => "BasePlaceholder"
            };
        }

        public AgentInteractionTask() : base() { }

        /// <summary>
        /// Creates an AgentInteractionTask based on an Interactable component.
        /// </summary>
        /// <param name="interactable">The interactable object in the scene.</param>
        public AgentInteractionTask(Interactable interactable) : base()
        {
            if (interactable == null)
            {
                hasInvalidInteractable = true;
                Debug.LogWarning("[AgentInteractionTask] Cannot initialize task: interactable is null.");
                return;
            }

            AssociatedInteractable = interactable;
            InteractionClip = interactable.InteractionClip;
            TargetObject = interactable.InteractionTarget != null ? interactable.InteractionTarget.gameObject : null;
            LayerName = interactable.LayerName;
            ClipToOverride = GetPlaceholderForLayer(LayerName);
            StateName = GetPlaceholderForLayer(LayerName);
            IkMode = interactable.IkMode;
            Duration = interactable.Duration;
            AnimationSpeed = interactable.AnimationSpeed;
            MaxWeight = interactable.MaxWeight;
            TouchBone = interactable.TouchBone;
            TouchHumanBone = interactable.TouchHumanBone;
            TouchBoneName = interactable.TouchBoneName;
            UseBodyIK = interactable.UseBodyIK;
            OverrideBodyIK = interactable.OverrideBodyIK;

            if (OverrideBodyIK)
            {
                MaxArcHeight = interactable.CustomArcHeight;
                MaxSpineWeight = interactable.CustomSpineWeight;
            }
        }

        /// <summary>
        /// Creates a custom AgentInteractionTask with explicit parameters.
        /// </summary>
        public AgentInteractionTask(
            AnimationClip interactionClip,
            GameObject targetObject = null,
            InteractionIKMode ikMode = InteractionIKMode.None,
            string layerName = "Right Arm",
            string clipToOverride = "",
            string stateName = "",
            float duration = 2.0f,
            float animationSpeed = 2.0f,
            float maxWeight = 1.0f,
            Transform touchBone = null,
            HumanBodyBones touchHumanBone = HumanBodyBones.LastBone,
            string touchBoneName = "",
            bool useBodyIK = true,
            Interactable interactable = null
        ) : base()
        {
            AssociatedInteractable = interactable;
            InteractionClip = interactionClip;
            TargetObject = targetObject;
            IkMode = ikMode;
            LayerName = layerName;
            ClipToOverride = string.IsNullOrEmpty(clipToOverride) ? GetPlaceholderForLayer(layerName) : clipToOverride;
            StateName = string.IsNullOrEmpty(stateName) ? GetPlaceholderForLayer(layerName) : stateName;
            Duration = duration;
            AnimationSpeed = animationSpeed;
            MaxWeight = Mathf.Clamp01(maxWeight);
            TouchBone = touchBone;
            TouchHumanBone = touchHumanBone;
            TouchBoneName = touchBoneName;
            UseBodyIK = useBodyIK;
        }

        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);

            if (agent == null)
            {
                Debug.LogWarning("[AgentInteractionTask] Cannot execute task: agent is null.");
                FinishTaskAsFailed();
                return;
            }

            if (hasInvalidInteractable)
            {
                Debug.LogWarning($"[AgentInteractionTask] Cannot execute task on agent {agent.name}: interactable is null.");
                FinishTaskAsFailed();
                return;
            }

            animator = agent.GetComponent<Animator>();
            if (animator == null)
            {
                Debug.LogError($"[AgentInteractionTask] Agent {agent.name} has no Animator component.");
                FinishTaskAsFailed();
                return;
            }

            finished = false;
            contactTriggered = false;
            hasStartedInteraction = false;
            deactivatedAdaptiveGaze = false;
            hasCachedOriginalIKTargetPose = false;

            // Trigger Started Event
            if (AssociatedInteractable != null)
            {
                hasStartedInteraction = true;
                AssociatedInteractable.OnInteractionStarted?.Invoke();
            }

            // Setup Animation Override
            if (InteractionClip != null)
            {
                // The agent owns a per-agent copy, so that the clip override never changes a shared controller asset
                overrideController = agent.EnsureOverrideController();
                if (overrideController == null)
                {
                    Debug.LogWarning($"[AgentInteractionTask] Agent {agent.name} has no RuntimeAnimatorController assigned. Skipping animation override.");
                }
                else
                {
                    if (string.IsNullOrEmpty(ClipToOverride))
                    {
                        ClipToOverride = GetPlaceholderForLayer(LayerName);
                    }
                    if (string.IsNullOrEmpty(StateName))
                    {
                        StateName = GetPlaceholderForLayer(LayerName);
                    }

                    overrideController[ClipToOverride] = InteractionClip;

                    int layerIndex = animator.GetLayerIndex(LayerName);
                    if (layerIndex != -1)
                    {
                        if (animator.IsInTransition(layerIndex))
                        {
                            crossFadeCoroutine = agent.StartCoroutine(DeferredCrossFadeCoroutine(StateName, layerIndex));
                        }
                        else
                        {
                            animator.CrossFadeInFixedTime(StateName, 0.25f, layerIndex);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[AgentInteractionTask] Animator layer '{LayerName}' not found on agent {agent.name}.");
                    }
                }
            }

            // Setup IK Targeting
            bool reachStarted = false;
            if (TargetObject != null)
            {
                if (IkMode == InteractionIKMode.Reach)
                {
                    SocketId socketId = LayerName == "Left Arm" ? SocketId.LeftHand : SocketId.RightHand;

                    if (UseBodyIK)
                    {
                        if (!SetupBodyRig(agent, socketId, out armConstraint))
                        {
                            Debug.LogWarning($"[AgentInteractionTask] Unable to configure full-body IK constraints on agent {agent.name}.");
                        }
                        else
                        {
                            ApplyTouchBoneOverride(agent);
                            if (HasArmTargetAndTip())
                            {
                                PinLegs(agent);
                                CacheOriginalIKTargetPose();

                                reachRunning = true;
                                activeIKCoroutine = agent.StartCoroutine(RunFullBodyIKReachCoroutine(agent));
                                ikReachCoroutine = activeIKCoroutine;
                                reachStarted = true;
                            }
                            else
                            {
                                Debug.LogWarning($"[AgentInteractionTask] The arm IK constraint on agent {agent.name} has no target or tip. Playing animation without IK.");
                            }
                        }
                    }
                    else
                    {
                        MeshSockets sockets = agent.GetComponent<MeshSockets>();
                        if (sockets != null)
                        {
                            armConstraint = socketId == SocketId.LeftHand
                                ? sockets.TwoBoneIKConstraintLeftArm
                                : sockets.TwoBoneIKConstraintRightArm;

                            if (armConstraint != null)
                            {
                                ApplyTouchBoneOverride(agent);
                                if (HasArmTargetAndTip())
                                {
                                    CacheOriginalIKTargetPose();

                                    BeginBodyIKTracking(agent);
                                    reachRunning = true;
                                    ikReachCoroutine = agent.StartCoroutine(RunArmOnlyIKReachCoroutine(agent));
                                    reachStarted = true;
                                }
                                else
                                {
                                    Debug.LogWarning($"[AgentInteractionTask] The arm IK constraint on agent {agent.name} has no target or tip. Playing animation without IK.");
                                }
                            }
                            else
                            {
                                Debug.LogWarning($"[AgentInteractionTask] Selected arm constraint is null on MeshSockets on {agent.name}.");
                            }
                        }
                        else
                        {
                            Debug.LogWarning($"[AgentInteractionTask] Agent {agent.name} lacks MeshSockets component required for Reach IK.");
                        }
                    }
                }
                else if (IkMode == InteractionIKMode.LookAt)
                {
                    switch (LayerName)
                    {
                        case "Right Arm":
                            activeAimScript = agent.gameObject.AddComponent<RightArmPreset>();
                            break;
                        case "Left Arm":
                            activeAimScript = agent.gameObject.AddComponent<LeftArmPreset>();
                            break;
                        case "Right Leg":
                            activeAimScript = agent.gameObject.AddComponent<RightLegPreset>();
                            break;
                        case "Left Leg":
                            activeAimScript = agent.gameObject.AddComponent<LeftLegPreset>();
                            break;
                        case "Head":
                            activeAimScript = agent.gameObject.AddComponent<HeadPreset>();
                            break;
                        case "Base Layer":
                            activeAimScript = agent.gameObject.AddComponent<BaseLayerPreset>();
                            break;
                        default:
                            Debug.LogWarning($"[AgentInteractionTask] No bone set preset available for layer '{LayerName}'.");
                            break;
                    }

                    if (activeAimScript != null)
                    {
                        activeAimCoroutine = agent.StartCoroutine(WaitForCurrentAnimationToFinishAndStartAimScript(agent));
                    }
                }
            }
            else if (IkMode == InteractionIKMode.Reach)
            {
                Debug.LogWarning($"[AgentInteractionTask] Reach IK mode requested on agent {agent.name}, but TargetObject is null. Playing animation without IK.");
            }

            // Start Contact Timer if no reach IK is running (non-Reach mode or Reach IK could not be set up)
            if (AssociatedInteractable != null && !reachStarted)
            {
                contactCoroutine = agent.StartCoroutine(RunNonReachContactCoroutine());
            }

            // Start Duration Timer
            timerCoroutine = agent.StartCoroutine(TimerCoroutine());
        }

        private bool HasArmTargetAndTip()
        {
            return armConstraint != null && armConstraint.data.target != null && armConstraint.data.tip != null;
        }

        private void CacheOriginalIKTargetPose()
        {
            if (armConstraint == null || armConstraint.data.target == null)
            {
                return;
            }

            Transform restRef = armConstraint.data.tip != null ? armConstraint.data.tip : armConstraint.data.target;
            Transform targetParent = armConstraint.data.target.parent;
            originalIKTargetLocalPosition = targetParent != null
                ? targetParent.InverseTransformPoint(restRef.position)
                : restRef.position;
            originalIKTargetLocalRotation = targetParent != null
                ? Quaternion.Inverse(targetParent.rotation) * restRef.rotation
                : restRef.rotation;
            hasCachedOriginalIKTargetPose = true;
        }

        private static string NormalizeBoneName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            return name.Replace("_", string.Empty)
                       .Replace("-", string.Empty)
                       .Replace(" ", string.Empty);
        }

        private void ApplyTouchBoneOverride(Agent agent)
        {
            if (armConstraint == null)
            {
                return;
            }

            Transform resolvedTouchBone = TouchBone;
            if (resolvedTouchBone == null && TouchHumanBone != HumanBodyBones.LastBone)
            {
                if (animator != null && animator.isHuman)
                {
                    resolvedTouchBone = animator.GetBoneTransform(TouchHumanBone);
                }
            }
            if (resolvedTouchBone == null && !string.IsNullOrEmpty(TouchBoneName))
            {
                string normalizedTargetName = NormalizeBoneName(TouchBoneName);
                Transform[] allTransforms = agent.GetComponentsInChildren<Transform>();
                foreach (Transform t in allTransforms)
                {
                    if (NormalizeBoneName(t.name).Equals(normalizedTargetName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        resolvedTouchBone = t;
                        break;
                    }
                }
            }

            if (resolvedTouchBone != null && !resolvedTouchBone.IsChildOf(agent.transform))
            {
                Transform matchedBone = null;
                string normalizedTargetName = NormalizeBoneName(resolvedTouchBone.name);
                Transform[] allTransforms = agent.GetComponentsInChildren<Transform>();
                foreach (Transform t in allTransforms)
                {
                    if (NormalizeBoneName(t.name).Equals(normalizedTargetName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        matchedBone = t;
                        break;
                    }
                }
                resolvedTouchBone = matchedBone;
            }

            originalTip = armConstraint.data.tip;
            if (resolvedTouchBone != null && resolvedTouchBone != originalTip)
            {
                armConstraint.data.tip = resolvedTouchBone;
                tipModified = true;
                RigBuilder rigBuilder = agent.GetComponent<RigBuilder>();
                if (rigBuilder != null)
                {
                    rigBuilder.Build();
                    rigBuilder.SyncLayers();
                    if (animator != null)
                    {
                        animator.Update(0f);
                    }
                }
            }
        }

        /// <summary>
        /// Full-body IK reach routine incorporating adaptive hip crouching/leaning, spine aiming, leg pinning, and arc clearance.
        /// </summary>
        private IEnumerator RunFullBodyIKReachCoroutine(Agent agent)
        {
            try
            {
                yield return RunFullBodyIKReach(agent);
            }
            finally
            {
                reachRunning = false;
            }
        }

        private IEnumerator RunFullBodyIKReach(Agent agent)
        {
            float transitionDuration = Mathf.Min(1.0f / AnimationSpeed, Duration / 2f);
            float holdDuration = Mathf.Max(0f, Duration - (2f * transitionDuration));
            float time = 0f;

            if (armConstraint == null || armConstraint.data.target == null || armConstraint.data.tip == null || TargetObject == null)
            {
                ikReachCoroutine = null;
                activeIKCoroutine = null;
                yield break;
            }

            Vector3 tipPos = armConstraint.data.tip.position;
            Quaternion tipRot = armConstraint.data.tip.rotation;

            armConstraint.data.target.SetPositionAndRotation(tipPos, tipRot);
            armConstraint.weight = 0f;

            if (spineConstraint != null)
            {
                spineConstraint.weight = 0f;
                if (spineAimTarget != null && TargetObject != null)
                {
                    spineAimTarget.position = TargetObject.transform.position;
                }
            }

            CalculateBodyIKFactors(agent.transform.position, TargetObject.transform.position,
                out Vector3 desiredHipOffset, out float desiredHipWeight, out float desiredSpineWeight);

            WriteHipTarget(desiredHipOffset);

            UpdateArmIKHint(agent);

            Vector3 startLocalPos = agent.transform.InverseTransformPoint(tipPos);
            Quaternion startLocalRot = Quaternion.Inverse(agent.transform.rotation) * tipRot;

            // Phase 1: Reach Out with adaptive crouching, spine aiming, and arc trajectory
            while (time < transitionDuration && TargetObject != null)
            {
                time += Time.deltaTime;
                float progress = Mathf.Clamp01(time / transitionDuration);
                Vector3 currentTargetPos = TargetObject.transform.position;
                Quaternion currentTargetRot = TargetObject.transform.rotation;

                CalculateBodyIKFactors(agent.transform.position, currentTargetPos,
                    out desiredHipOffset, out desiredHipWeight, out desiredSpineWeight);

                WriteHipTarget(desiredHipOffset);

                UpdateBodyConstraints(currentTargetPos, desiredHipWeight, desiredSpineWeight, Time.deltaTime * AnimationSpeed);

                Vector3 planarOffset = currentTargetPos - agent.transform.position;
                planarOffset.y = 0f;
                float arcOffset = CalculateArcOffset(progress, planarOffset.magnitude);

                Vector3 startPos = agent.transform.TransformPoint(startLocalPos);
                Quaternion startRot = agent.transform.rotation * startLocalRot;
                Vector3 interpolatedPos = Vector3.Lerp(startPos, currentTargetPos, progress) + (Vector3.up * arcOffset);
                armConstraint.data.target.position = interpolatedPos;
                armConstraint.data.target.rotation = Quaternion.Lerp(startRot, currentTargetRot, progress);
                armConstraint.weight = progress * MaxWeight * ReachAngleFactor;

                float currentDist = Vector3.Distance(armConstraint.data.target.position, currentTargetPos);
                if (currentDist <= ProximityThreshold)
                {
                    break;
                }

                yield return null;
            }

            if (TargetObject != null)
            {
                armConstraint.data.target.SetPositionAndRotation(TargetObject.transform.position, TargetObject.transform.rotation);
                ApplyPeakBodyWeights(TargetObject.transform.position, desiredHipWeight, desiredSpineWeight);
                armConstraint.weight = MaxWeight * ReachAngleFactor;
                UpdateArmIKHint(agent);
            }

            // Trigger Contact Event when peak reach is made
            if (AssociatedInteractable != null && !contactTriggered)
            {
                contactTriggered = true;
                AssociatedInteractable.OnInteractionContact?.Invoke();
            }

            // Freeze at peak if requested (for live Inspector tweaking)
            if (FreezeAtPeak && TargetObject != null)
            {
                yield return FreezeAtPeakRoutine(
                    agent,
                    () => TargetObject.transform.position,
                    () => TargetObject.transform.rotation,
                    () => TargetObject.transform.position,
                    () => TargetObject != null,
                    MaxWeight
                );
            }

            // Phase 2: Hold (Interact)
            time = 0f;
            while (time < holdDuration && TargetObject != null)
            {
                time += Time.deltaTime;
                Vector3 holdTargetPos = TargetObject.transform.position;
                CalculateBodyIKFactors(agent.transform.position, holdTargetPos,
                    out desiredHipOffset, out desiredHipWeight, out desiredSpineWeight);
                WriteHipTarget(desiredHipOffset);
                ApplyPeakBodyWeights(holdTargetPos, desiredHipWeight, desiredSpineWeight);

                armConstraint.weight = MaxWeight * ReachAngleFactor;
                armConstraint.data.target.position = holdTargetPos;
                armConstraint.data.target.rotation = TargetObject.transform.rotation;
                UpdateArmIKHint(agent);
                yield return null;
            }

            // Phase 3: Smooth coordinated body retraction back to baseline
            if (transitionDuration > 0f)
            {
                float retractSpeed = 1f / transitionDuration;
                yield return RetractBodyIKRoutine(retractSpeed);
            }
            else
            {
                ResetConstraintWeights();
            }

            ikReachCoroutine = null;
            activeIKCoroutine = null;
        }

        /// <summary>
        /// Lightweight arm-only IK reach routine (used when UseBodyIK is false).
        /// </summary>
        private IEnumerator RunArmOnlyIKReachCoroutine(Agent agent)
        {
            try
            {
                yield return RunArmOnlyIKReach(agent);
            }
            finally
            {
                reachRunning = false;
            }
        }

        private IEnumerator RunArmOnlyIKReach(Agent agent)
        {
            float transitionDuration = Mathf.Min(1.0f / AnimationSpeed, Duration / 2f);
            float holdDuration = Mathf.Max(0f, Duration - (2f * transitionDuration));
            float time = 0f;

            if (armConstraint == null || armConstraint.data.target == null || armConstraint.data.tip == null || TargetObject == null)
            {
                ikReachCoroutine = null;
                yield break;
            }

            Vector3 startLocalPos = agent.transform.InverseTransformPoint(armConstraint.data.tip.position);
            Quaternion startLocalRot = Quaternion.Inverse(agent.transform.rotation) * armConstraint.data.tip.rotation;

            // Phase 1: Reach Out (Fade In)
            while (time < transitionDuration && TargetObject != null)
            {
                time += Time.deltaTime;
                float progress = Mathf.Clamp01(time / transitionDuration);
                Vector3 startPos = agent.transform.TransformPoint(startLocalPos);
                Quaternion startRot = agent.transform.rotation * startLocalRot;

                UpdateReachAngleFactor(agent, TargetObject.transform.position);
                armConstraint.weight = progress * MaxWeight * ReachAngleFactor;
                armConstraint.data.target.position = Vector3.Lerp(startPos, TargetObject.transform.position, progress);
                armConstraint.data.target.rotation = Quaternion.Lerp(startRot, TargetObject.transform.rotation, progress);

                yield return null;
            }

            // Trigger Contact Event when peak reach is made
            if (AssociatedInteractable != null && !contactTriggered)
            {
                contactTriggered = true;
                AssociatedInteractable.OnInteractionContact?.Invoke();
            }

            // Phase 2: Hold (Interact)
            time = 0f;
            while (time < holdDuration && TargetObject != null)
            {
                time += Time.deltaTime;
                UpdateReachAngleFactor(agent, TargetObject.transform.position);
                armConstraint.weight = MaxWeight * ReachAngleFactor;
                armConstraint.data.target.position = TargetObject.transform.position;
                armConstraint.data.target.rotation = TargetObject.transform.rotation;
                yield return null;
            }

            // Phase 3: Retract (Fade Out), starting from the current (possibly angle-faded) weight
            float retractStartWeight = armConstraint.weight;
            time = 0f;
            Transform targetTransform = armConstraint.data.target;
            Transform targetParent = targetTransform.parent;
            while (time < transitionDuration)
            {
                time += Time.deltaTime;
                float progress = Mathf.Clamp01(time / transitionDuration);
                Vector3 restWorldPos = targetParent != null
                    ? targetParent.TransformPoint(originalIKTargetLocalPosition)
                    : originalIKTargetLocalPosition;
                Quaternion restWorldRot = targetParent != null
                    ? targetParent.rotation * originalIKTargetLocalRotation
                    : originalIKTargetLocalRotation;
                Vector3 fromPos = TargetObject != null ? TargetObject.transform.position : agent.transform.TransformPoint(startLocalPos);
                Quaternion fromRot = TargetObject != null ? TargetObject.transform.rotation : agent.transform.rotation * startLocalRot;

                armConstraint.weight = (1f - progress) * retractStartWeight;
                targetTransform.position = Vector3.Lerp(fromPos, restWorldPos, progress);
                targetTransform.rotation = Quaternion.Lerp(fromRot, restWorldRot, progress);
                yield return null;
            }

            armConstraint.weight = 0f;
            targetTransform.localPosition = originalIKTargetLocalPosition;
            targetTransform.localRotation = originalIKTargetLocalRotation;
            ikReachCoroutine = null;
        }

        private IEnumerator RunNonReachContactCoroutine()
        {
            float transitionDuration = Mathf.Min(1.0f / AnimationSpeed, Duration / 2f);
            yield return new WaitForSeconds(transitionDuration);
            if (AssociatedInteractable != null && !contactTriggered)
            {
                contactTriggered = true;
                AssociatedInteractable.OnInteractionContact?.Invoke();
            }
        }

        private IEnumerator DeferredCrossFadeCoroutine(string stateName, int layerIndex)
        {
            yield return null;
            if (animator != null)
            {
                animator.CrossFadeInFixedTime(stateName, 0.25f, layerIndex);
            }
            crossFadeCoroutine = null;
        }

        private IEnumerator TimerCoroutine()
        {
            float elapsed = 0f;
            while (elapsed < Duration)
            {
                if (!IsFrozenAtPeak)
                {
                    elapsed += Time.deltaTime;
                }
                yield return null;
            }

            while (reachRunning || IsFrozenAtPeak)
            {
                yield return null;
            }

            // The contact timer of interactions without a reach needs at least one frame, so it is caught up here
            if (AssociatedInteractable != null && !contactTriggered)
            {
                contactTriggered = true;
                AssociatedInteractable.OnInteractionContact?.Invoke();
            }

            finished = true;
            FinishTask();
        }

        private IEnumerator WaitForCurrentAnimationToFinishAndStartAimScript(Agent agent)
        {
            int layerIndex = animator.GetLayerIndex(LayerName);
            if (layerIndex == -1)
            {
                Debug.LogError($"[AgentInteractionTask] Layer '{LayerName}' does not exist in the animator of agent {agent.name}.");
                yield break;
            }

            int endOfNextAnimation = (int)System.Math.Ceiling(animator.GetCurrentAnimatorStateInfo(layerIndex).normalizedTime);
            while (animator.GetCurrentAnimatorStateInfo(layerIndex).normalizedTime < endOfNextAnimation &&
                   !(animator.GetCurrentAnimatorStateInfo(layerIndex).normalizedTime < (endOfNextAnimation - 1)))
            {
                yield return null;
            }

            if (activeAimScript != null && TargetObject != null)
            {
                AimAt aimAt = activeAimScript as AimAt;
                if (aimAt != null)
                {
                    aimAt.SetupAndStart(TargetObject.transform);
                }
            }

            AdaptiveGaze lookAroundController = agent.GetComponent<AdaptiveGaze>();
            if (lookAroundController != null && lookAroundController.enabled && LayerName == "Head")
            {
                lookAroundController.Deactivate();
                deactivatedAdaptiveGaze = true;
            }
        }

        public override TaskState EvaluateTaskState()
        {
            if (finished)
            {
                return TaskState.Success;
            }
            return TaskState.Running;
        }

        public override void Reset()
        {
            base.Reset();
            finished = false;
            contactTriggered = false;
            hasStartedInteraction = false;
            deactivatedAdaptiveGaze = false;
            hasCachedOriginalIKTargetPose = false;
            tipModified = false;
            originalTip = null;
            activeAimScript = null;
            reachRunning = false;
        }

        public override void StopExecution()
        {
            base.StopExecution();

            // Trigger Ended Event
            if (hasStartedInteraction && AssociatedInteractable != null)
            {
                hasStartedInteraction = false;
                AssociatedInteractable.OnInteractionEnded?.Invoke();
            }
            else
            {
                hasStartedInteraction = false;
            }

            reachRunning = false;

            // Clean up Coroutines
            if (executingAgent != null)
            {
                if (ikReachCoroutine != null)
                {
                    executingAgent.StopCoroutine(ikReachCoroutine);
                    ikReachCoroutine = null;
                }
                if (contactCoroutine != null)
                {
                    executingAgent.StopCoroutine(contactCoroutine);
                    contactCoroutine = null;
                }
                if (timerCoroutine != null)
                {
                    executingAgent.StopCoroutine(timerCoroutine);
                    timerCoroutine = null;
                }
                if (activeAimCoroutine != null)
                {
                    executingAgent.StopCoroutine(activeAimCoroutine);
                    activeAimCoroutine = null;
                }
                if (crossFadeCoroutine != null)
                {
                    executingAgent.StopCoroutine(crossFadeCoroutine);
                    crossFadeCoroutine = null;
                }
            }

            // Clean up AimAt scripts
            if (activeAimScript != null)
            {
                AimAt aimAt = activeAimScript as AimAt;
                if (aimAt != null)
                {
                    aimAt.Stop();
                }
                Object.Destroy(activeAimScript);
                activeAimScript = null;

                if (deactivatedAdaptiveGaze)
                {
                    deactivatedAdaptiveGaze = false;
                    AdaptiveGaze lookAroundController = executingAgent != null ? executingAgent.GetComponent<AdaptiveGaze>() : null;
                    if (lookAroundController != null)
                    {
                        lookAroundController.Activate();
                    }
                }
            }
            else
            {
                deactivatedAdaptiveGaze = false;
            }

            // Reset IK Constraint & Revert temporary touch bone tip
            if (armConstraint != null)
            {
                armConstraint.weight = 0f;
                if (hasCachedOriginalIKTargetPose && armConstraint.data.target != null)
                {
                    armConstraint.data.target.localPosition = originalIKTargetLocalPosition;
                    armConstraint.data.target.localRotation = originalIKTargetLocalRotation;
                }

                if (tipModified && originalTip != null)
                {
                    armConstraint.data.tip = originalTip;
                    tipModified = false;
                    originalTip = null;
                    RigBuilder rigBuilder = executingAgent != null ? executingAgent.GetComponent<RigBuilder>() : null;
                    if (rigBuilder != null)
                    {
                        rigBuilder.Build();
                        rigBuilder.SyncLayers();
                        if (animator != null)
                        {
                            animator.Update(0f);
                        }
                    }
                }
            }
            hasCachedOriginalIKTargetPose = false;
            tipModified = false;
            originalTip = null;

            // Crossfade to Idle on this layer
            if (animator != null)
            {
                int layerIndex = animator.GetLayerIndex(LayerName);
                if (layerIndex != -1)
                {
                    if (animator.HasState(layerIndex, Animator.StringToHash("Idle")))
                    {
                        animator.CrossFade("Idle", 0.25f, layerIndex);
                    }
                    else if (animator.HasState(layerIndex, Animator.StringToHash("Idle | Walk")))
                    {
                        animator.CrossFade("Idle | Walk", 0.25f, layerIndex);
                    }
                    else
                    {
                        Debug.LogWarning($"[AgentInteractionTask] No Idle state found in layer '{LayerName}' of agent {animator.name}. Could not exit interaction animation.");
                    }
                }
            }
        }

        public override void Serialize(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Layer Name", LayerName);
            serializer.AddSerializedData("Clip to Override", ClipToOverride);
            serializer.AddSerializedData("State Name", StateName);
            serializer.AddSerializedData("IK Mode", (int)IkMode);
            serializer.AddSerializedData("Duration", Duration);
            serializer.AddSerializedData("Max Weight", MaxWeight);
            serializer.AddSerializedData("Touch Human Bone", (int)TouchHumanBone);
            serializer.AddSerializedData("Touch Bone Name", TouchBoneName);
            serializer.AddSerializedData("Touch Bone", TouchBone != null ? TouchBone.gameObject : null);
            serializer.AddSerializedData("Target Object", TargetObject);
            serializer.AddSerializedData("Interactable Object", AssociatedInteractable != null ? AssociatedInteractable.gameObject : null);
            serializer.AddSerializedData("Use Body IK", UseBodyIK);
            serializer.AddSerializedData("Override Body IK", OverrideBodyIK);
            SerializeBodyIK(serializer);
        }

        public override void Deserialize(SerializationDataContainer serializer)
        {
            LayerName = serializer.GetSerializedString("Layer Name");
            ClipToOverride = serializer.GetSerializedString("Clip to Override");
            StateName = serializer.GetSerializedString("State Name");
            IkMode = (InteractionIKMode)serializer.GetSerializedInt("IK Mode");
            Duration = serializer.GetSerializedFloat("Duration");
            MaxWeight = serializer.serializedFloats.KeyExists("Max Weight")
                ? serializer.GetSerializedFloat("Max Weight")
                : 1.0f;
            TouchHumanBone = (HumanBodyBones)serializer.GetSerializedInt("Touch Human Bone");
            TouchBoneName = serializer.GetSerializedString("Touch Bone Name");
            GameObject touchBoneGo = serializer.GetSerializedGameobjects("Touch Bone");
            if (touchBoneGo != null)
            {
                TouchBone = touchBoneGo.transform;
            }
            TargetObject = serializer.GetSerializedGameobjects("Target Object");

            GameObject interactableGo = serializer.GetSerializedGameobjects("Interactable Object");
            if (interactableGo != null)
            {
                AssociatedInteractable = interactableGo.GetComponent<Interactable>();
                if (AssociatedInteractable != null && InteractionClip == null)
                {
                    InteractionClip = AssociatedInteractable.InteractionClip;
                }
            }

            if (serializer.serializedBools.KeyExists("Use Body IK"))
            {
                UseBodyIK = serializer.GetSerializedBool("Use Body IK");
            }
            if (serializer.serializedBools.KeyExists("Override Body IK"))
            {
                OverrideBodyIK = serializer.GetSerializedBool("Override Body IK");
            }
            DeserializeBodyIK(serializer);
        }
    }
}
