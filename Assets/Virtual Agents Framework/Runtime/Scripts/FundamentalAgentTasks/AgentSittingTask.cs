using System.Collections;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace i5.VirtualAgents.AgentTasks
{
    public enum SittingDirection
    {
        SITDOWN,
        STANDUP,
        TOGGLE
    }

    public class AgentSittingTask: AgentBaseTask, ISerializable
    {
        private static readonly int Sitting = Animator.StringToHash("Sitting");

        /// <summary>
        /// The direction of the sitting task
        /// Can be sit down, stand up or toggle
        /// SITDOWN: the agent will sit down or stay sitting
        /// STANDUP: the agent will stand up or stay standing
        /// TOGGLE: if the agent is sitting, it will stand up; if the agent is standing, it will sit down
        /// </summary>
        public SittingDirection Direction { get; protected set; }
        /// <summary>
        /// The chair the agent should sit on
        /// </summary>
        public Chair Chair{ get; protected set; }
        
        private bool sitting = false;
        
        private const string animationSitDownStateName = "Sit Down";
        private const string animationStandUpStateName = "Stand Up";

        private float animationDurationSitDown = 2.917f;
        /// <summary>
        /// How long the sitting down animation takes, to synchronize the IK fade and task length with the animation (in seconds).
        /// </summary>
        public float AnimationDurationSitDown
        {
            get => animationDurationSitDown;
            set => animationDurationSitDown = Mathf.Max(0f, value);
        }
        
        private float animationDurationStandup = 2.917f;
        /// <summary>
        /// How long the standing up animation takes, to synchronize the IK fade and task length with the animation (in seconds).
        /// </summary>
        public float AnimationDurationStandup
        {
            get => animationDurationStandup;
            set => animationDurationStandup = Mathf.Max(0f, value);
        }
        
        
        private float animationSitDownHipStableReached = 0.55f;
        /// <summary>
        /// When does the animation reach the sitting pose i.e. the hip is stable (in percent).
        /// </summary>
        public float AnimationSitDownHipStableReached
        {
            get => animationSitDownHipStableReached;
            set => animationSitDownHipStableReached = Mathf.Clamp01(value);
        }
        
        private float animationStandUpHipMovingReached = 0.65f;
        /// <summary>
        /// When does the animation reach the standing pose i.e. the hip is starting to move (in percent).
        /// </summary>
        public float AnimationStandUpHipMovingReached
        {
            get => animationStandUpHipMovingReached;
            set => animationStandUpHipMovingReached = Mathf.Clamp01(value);
        }
        private bool finished = false;
        private bool failed = false;
        private TwoBoneIKConstraint leftLegIK;
        private Transform leftLegIKTarget;
        private TwoBoneIKConstraint rightLegIK;
        private Transform rightLegIKTarget;
        private MultiParentConstraint hipConstraint;
        private Transform hipIKTarget;
        private Coroutine rotateCoroutine;
        private Coroutine fadeIKCoroutine;

        // For serialization purposes
        public AgentSittingTask()
        {
        }
        
        /// <summary>
        /// Enables the agent to sit on a prepared chair GameObject
        /// </summary>
        /// <param name="chair">The chair to be sat on. Needs to have at least "FeetPosition" and "SitPosition" child objects. If null, resolves from the agent's current chair.</param>
        /// <param name="direction">Either SITDOWN, STANDUP or TOGGLE. TOGGLE is equivalent to SITDOWN while standing and STANDUP while sitting.</param>
        public AgentSittingTask(Chair chair = null, SittingDirection direction = SittingDirection.TOGGLE)
        {
            Direction = direction;
            Chair = chair;
        }

        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);
            finished = false;
            failed = false;

            if (Chair == null && agent.CurrentChair != null)
            {
                Chair = agent.CurrentChair;
            }

            if (Chair == null)
            {
                Debug.LogWarning($"[AgentSittingTask] No Chair assigned to AgentSittingTask on agent {agent.name}. Aborting sitting task.");
                failed = true;
                return;
            }

            if (!Chair.HasValidConfiguration)
            {
                Debug.LogWarning($"[AgentSittingTask] The chair {Chair.name} assigned to agent {agent.name} does not have all necessary alignment points (SeatedHipPosition and StandingFeetPosition) assigned. Aborting sitting task.");
                failed = true;
                return;
            }
            
            Animator animator = agent.GetComponent<Animator>();
            if (animator == null)
            {
                Debug.LogWarning($"[AgentSittingTask] No Animator component found on agent {agent.name}. Aborting sitting task.");
                failed = true;
                return;
            }
            sitting = animator.GetBool(Sitting);
            bool oldState = sitting;

            if (Direction == SittingDirection.TOGGLE)
            {
                // toggle the sitting state
                sitting = !sitting;
            }
            else if (Direction == SittingDirection.SITDOWN)
            {
                // if no toggle set, sit down if not already sitting
                sitting = true;
            }
            else
            {
                // if no toggle set, stand up if not already standing
                sitting = false;
            }

            bool currentState = sitting;

            if (currentState && !Chair.IsAvailable(agent))
            {
                string reason = Chair.IsOccupied ? $"occupied by {Chair.CurrentOccupant.name}" : $"reserved by {Chair.ReservedBy.name}";
                Debug.LogWarning($"[AgentSittingTask] Chair {Chair.name} is {reason}. Agent {agent.name} cannot sit down.");
                failed = true;
                return;
            }
            if (currentState && oldState && agent.CurrentChair != null && agent.CurrentChair != Chair)
            {
                Debug.LogWarning($"[AgentSittingTask] Agent {agent.name} is already sitting on {agent.CurrentChair.name} and cannot sit down on {Chair.name} without standing up first.");
                failed = true;
                return;
            }
            // check if animation is needed
            if (oldState != currentState)
            {
                MeshSockets agentSockets = agent.GetComponent<MeshSockets>();

                if (!agentSockets)
                {
                    Debug.LogWarning($"[AgentSittingTask] No MeshSockets component found on agent {agent.name}. Aborting sitting task.");
                    failed = true;
                    return;
                }
                if (!agentSockets.VerifySetUpOfAllConstraints(false, true, true))
                {
                    Debug.LogWarning($"[AgentSittingTask] The agent {agent.name}'s MeshSockets component is not set up properly. Aborting sitting task.");
                    failed = true;
                    return;
                }
                
                // get all constraints
                leftLegIK = agentSockets.TwoBoneIKConstraintLeftLeg;
                leftLegIKTarget = leftLegIK.data.target;
                rightLegIK = agentSockets.TwoBoneIKConstraintRightLeg;
                rightLegIKTarget = rightLegIK.data.target;
                hipConstraint = agentSockets.MultiParentConstraintHip;
                hipIKTarget = hipConstraint.data.sourceObjects.GetTransform(0);

                // case: sitting down
                if (currentState)
                {
                    agent.CurrentChair = Chair;
                    Chair.CurrentOccupant = agent;
                    if (Chair.ReservedBy == agent)
                    {
                        Chair.ReservedBy = null;
                    }
                    agent.LockNavMeshForSitting();

                    rotateCoroutine = agent.StartCoroutine(RotateOverTime(agent, Chair.SeatedHipPosition.transform.rotation));
                    hipIKTarget.transform.position = Chair.SeatedHipPosition.position;

                    animator.SetBool(Sitting, sitting);

                    fadeIKCoroutine = agent.StartCoroutine(FadeIK(agent, true, animator));
                }
                // case: standing up
                else
                {
                    animator.SetBool(Sitting, false);
                    fadeIKCoroutine = agent.StartCoroutine(FadeIK(agent, false, animator));
                }

            }
            else
            {
                // Agent is already doing what it is instructed to do
                finished = true;
            }

        }

        /// <summary>
        /// This method fades IK in or out during the sit down / stand up animations. It also slowly moves the agent towards the chair or the feet position.
        /// </summary>
        /// <param name="agent">The agent</param>
        /// <param name="fadeIn">Whether to fade in or fade out the IK, etc. In other words: whether the agent sits down (true) or stands up (false)</param>
        /// <param name="animator">The animator of the agent</param>
        /// <returns></returns>
        private IEnumerator FadeIK(Agent agent, bool fadeIn, Animator animator)
        {
            float animationDuration = fadeIn ? AnimationDurationSitDown : AnimationDurationStandup;
            float hipReached = fadeIn
                ? AnimationSitDownHipStableReached
                : AnimationStandUpHipMovingReached;
            float fadeStart = fadeIn ? 0f : hipReached;
            float fadeEnd = fadeIn ? hipReached : 1f;
            float waitBeforeFade = animationDuration * fadeStart;
            float fadeDuration = animationDuration * (fadeEnd - fadeStart);
            float waitAfterFade = Mathf.Max(0f, animationDuration - waitBeforeFade - fadeDuration);
            float elapsed = 0f;
            float startWeight = fadeIn ? 0f : 1f;
            float endWeight = fadeIn ? 1f : 0f;
            Vector3 ikPosition = fadeIn ? Chair.SeatedFeetPosition.position : Chair.StandingFeetPosition.position;
            
            while (elapsed < waitBeforeFade)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float fadeProgress = fadeDuration > 0f ? Mathf.Clamp01(elapsed / fadeDuration) : 1f;
                leftLegIK.weight = Mathf.SmoothStep(startWeight, endWeight, fadeProgress);
                rightLegIK.weight = Mathf.SmoothStep(startWeight, endWeight, fadeProgress);

                // move ik target when standing up, to avoid, that the agent suddenly fully stretches their legs
                Vector3 curIkPosition =
                    fadeIn ? ikPosition : Vector3.Lerp(Chair.SeatedFeetPosition.position, Chair.StandingFeetPosition.position, fadeProgress);
                leftLegIKTarget.position = curIkPosition - Chair.SeatedFeetPosition.right * Chair.distanceBetweenFeet/2;
                rightLegIKTarget.position = curIkPosition + Chair.SeatedFeetPosition.right * Chair.distanceBetweenFeet/2;
                
                hipConstraint.weight = Mathf.SmoothStep(startWeight, endWeight, fadeProgress);
                hipIKTarget.position = Chair.SeatedHipPosition.position;
                yield return null;
            }
            leftLegIK.weight = endWeight;
            rightLegIK.weight = endWeight;
            hipConstraint.weight = endWeight;
            leftLegIKTarget.position = ikPosition - Chair.SeatedFeetPosition.right * Chair.distanceBetweenFeet/2;
            rightLegIKTarget.position = ikPosition + Chair.SeatedFeetPosition.right * Chair.distanceBetweenFeet/2;
            hipIKTarget.position = Chair.SeatedHipPosition.position;
            
            // Wait for the animation to finish completely
            elapsed = 0f;
            while (elapsed < waitAfterFade)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            // Ensure the task does not finish while the sit-down/stand-up animation is
            // still playing (< 100%) or transitioning to the next state.
            int stateHash = Animator.StringToHash(fadeIn ? animationSitDownStateName : animationStandUpStateName);

            while (true)
            {
                AnimatorStateInfo currentInfo = animator.GetCurrentAnimatorStateInfo(0);
                bool isInTransition = animator.IsInTransition(0);

                // Still playing the target animation clip
                bool isPlayingTarget = currentInfo.shortNameHash == stateHash && currentInfo.normalizedTime < 1.0f;

                if (!isPlayingTarget && !isInTransition)
                {
                    break;
                }

                yield return null;
            }

            if (fadeIn)
            {
                if (Chair != null)
                {
                    if (Chair.CanMove && Chair.AutoParentToAgent)
                    {
                        Chair.transform.SetParent(agent.transform);
                    }
                    if (Chair.ReservedBy == agent)
                    {
                        Chair.ReservedBy = null;
                    }
                }
            }
            else
            {
                if (Chair != null)
                {
                    if (Chair.CanMove && Chair.AutoParentToAgent && Chair.transform.parent == agent.transform)
                    {
                        Chair.transform.SetParent(null);
                    }
                    if (Chair.CurrentOccupant == agent)
                    {
                        Chair.CurrentOccupant = null;
                    }
                    if (Chair.ReservedBy == agent)
                    {
                        Chair.ReservedBy = null;
                    }
                }
                agent.CurrentChair = null;
                agent.RestoreNavMeshAfterSitting();
            }

            finished = true;

        }

        /// <summary>
        /// Smoothly rotate the agent to align its back to the chair
        /// </summary>
        /// <param name="agent">The agent</param>
        /// <param name="targetRotation">The target rotation to rotate towards</param>
        /// <param name="duration">The duration of the rotation</param>
        /// <returns></returns>
        private IEnumerator RotateOverTime(Agent agent, Quaternion targetRotation, float duration = 1f)
        {
            float time = 0;
            Quaternion startRotation = agent.transform.rotation;

            while (time < duration)
            {
                time += Time.deltaTime;
                agent.transform.rotation = Quaternion.Slerp(startRotation, targetRotation, time / duration);
                yield return null;
            }

            agent.transform.rotation = targetRotation;
        }

        public override TaskState EvaluateTaskState()
        {
            if (finished)
            {
                FinishTask();
                return TaskState.Success;
            }

            if (failed)
            {
                FinishTaskAsFailed();
                return TaskState.Failure;
            }
            return TaskState.Running;
        }

        public override void StopExecution()
        {
            base.StopExecution();
            if (rotateCoroutine != null && executingAgent != null)
            {
                executingAgent.StopCoroutine(rotateCoroutine);
                rotateCoroutine = null;
            }
            if (fadeIKCoroutine != null && executingAgent != null)
            {
                executingAgent.StopCoroutine(fadeIKCoroutine);
                fadeIKCoroutine = null;
            }
            if (failed && executingAgent != null)
            {
                if (executingAgent.CurrentChair == Chair && !finished)
                {
                    executingAgent.CurrentChair = null;
                    if (Chair != null && Chair.CurrentOccupant == executingAgent)
                    {
                        Chair.CurrentOccupant = null;
                    }
                    if (Chair != null && Chair.ReservedBy == executingAgent)
                    {
                        Chair.ReservedBy = null;
                    }
                    executingAgent.RestoreNavMeshAfterSitting();
                }
            }
        }

        public override void Abort()
        {
            if (State != TaskState.Running && State != TaskState.Waiting)
            {
                return;
            }

            if (State == TaskState.Running && executingAgent != null && !finished)
            {
                Animator animator = executingAgent.GetComponent<Animator>();
                if (animator != null)
                {
                    animator.SetBool(Sitting, false);
                }
                if (leftLegIK != null)
                {
                    leftLegIK.weight = 0f;
                }
                if (rightLegIK != null)
                {
                    rightLegIK.weight = 0f;
                }
                if (hipConstraint != null)
                {
                    hipConstraint.weight = 0f;
                }

                if (executingAgent.CurrentChair == Chair)
                {
                    executingAgent.CurrentChair = null;
                    if (Chair != null && Chair.CurrentOccupant == executingAgent)
                    {
                        Chair.CurrentOccupant = null;
                    }
                    if (Chair != null && Chair.ReservedBy == executingAgent)
                    {
                        Chair.ReservedBy = null;
                    }
                    executingAgent.RestoreNavMeshAfterSitting();
                }
            }

            base.Abort();
        }

        public override void Reset()
        {
            base.Reset();
            finished = false;
            failed = false;
            rotateCoroutine = null;
            fadeIKCoroutine = null;
        }
        
        public void Serialize(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Chair", Chair != null ? Chair.gameObject : null);
            serializer.AddSerializedData("Direction", (int)Direction);
        }

        public void Deserialize(SerializationDataContainer serializer)
        {
            GameObject chairObject = serializer.GetSerializedGameobjects("Chair");
            Chair = chairObject != null ? chairObject.GetComponent<Chair>() : null;
            Direction = (SittingDirection)serializer.GetSerializedInt("Direction");
        }
    }
}
