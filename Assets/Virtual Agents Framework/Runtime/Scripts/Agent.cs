using UnityEngine;
using UnityEngine.AI;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Agent's functionality mainly includes managing their task queue,
    /// responding to task execution statuses and changing one's state accordingly
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))] // Responsible for the proxy object's movement
    [RequireComponent(typeof(AgentAnimationUpdater))] // Responsible for the avatar's movement
    public class Agent : MonoBehaviour
    {
        private const float unityDefaultAvoidancePredictionTime = 2f;
        private const int minAutoMovingAvoidancePriority = 40;
        private const int maxAutoMovingAvoidancePriority = 80;
        private const int movingPriorityStride = 13;

        private static bool hasConfiguredAvoidancePredictionTime;
        private static int nextMovingPriorityIndex;
        private static float defaultAvoidancePredictionTime = 4f;

        [Header("Obstacle Avoidance")]
        [Tooltip("When enabled, automatically switches NavMeshAgent.avoidancePriority between stationary and moving states.")]
        [SerializeField] private bool useDynamicAvoidancePriority = true;

        [Tooltip("NavMeshAgent.avoidancePriority while the agent is standing still (lower value = higher priority).")]
        [Range(0, 99)]
        [SerializeField] private int stationaryAvoidancePriority = 10;

        [Tooltip("When enabled, assigns each agent a distinct moving avoidancePriority in the 40-80 range on Awake.")]
        [SerializeField] private bool autoAssignMovingPriority = true;

        [Tooltip("NavMeshAgent.avoidancePriority while moving (used directly when Auto Assign Moving Priority is disabled).")]
        [Range(0, 99)]
        [SerializeField] private int movingAvoidancePriority = 50;

        private NavMeshAgent navMeshAgent;
        private AnimatorOverrideController ownedOverrideController;
        private readonly System.Collections.Generic.List<AnimatorOverrideController> retiredOverrideControllers = new System.Collections.Generic.List<AnimatorOverrideController>();

        /// <summary>
        /// Global NavMesh.avoidancePredictionTime applied once when the first agent initializes,
        /// provided the value is still at Unity's default (2.0s). Clamped to Unity's recommended [0.5, 5.0] range.
        /// </summary>
        public static float DefaultAvoidancePredictionTime
        {
            get => defaultAvoidancePredictionTime;
            set => defaultAvoidancePredictionTime = Mathf.Clamp(value, 0.5f, 5f);
        }

        /// <summary>
        /// When enabled, automatically switches NavMeshAgent.avoidancePriority between stationary and moving states.
        /// </summary>
        public bool UseDynamicAvoidancePriority
        {
            get => useDynamicAvoidancePriority;
            set => useDynamicAvoidancePriority = value;
        }

        /// <summary>
        /// NavMeshAgent.avoidancePriority applied while the agent is standing still (clamped to 0-99).
        /// </summary>
        public int StationaryAvoidancePriority
        {
            get => stationaryAvoidancePriority;
            set => stationaryAvoidancePriority = Mathf.Clamp(value, 0, 99);
        }

        /// <summary>
        /// When enabled, assigns each agent a distinct moving avoidancePriority in the 40-80 range on Awake.
        /// </summary>
        public bool AutoAssignMovingPriority
        {
            get => autoAssignMovingPriority;
            set => autoAssignMovingPriority = value;
        }

        /// <summary>
        /// NavMeshAgent.avoidancePriority applied while the agent is moving (clamped to 0-99).
        /// </summary>
        public int MovingAvoidancePriority
        {
            get => movingAvoidancePriority;
            set => movingAvoidancePriority = Mathf.Clamp(value, 0, 99);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticAvoidanceState()
        {
            hasConfiguredAvoidancePredictionTime = false;
            nextMovingPriorityIndex = 0;
        }

        private static int GetNextMovingAvoidancePriority()
        {
            int range = maxAutoMovingAvoidancePriority - minAutoMovingAvoidancePriority + 1;
            int offset = (nextMovingPriorityIndex * movingPriorityStride) % range;
            nextMovingPriorityIndex++;
            return minAutoMovingAvoidancePriority + offset;
        }

        private static void ConfigureGlobalAvoidancePredictionTime()
        {
            if (hasConfiguredAvoidancePredictionTime)
            {
                return;
            }

            hasConfiguredAvoidancePredictionTime = true;
            if (Mathf.Approximately(NavMesh.avoidancePredictionTime, unityDefaultAvoidancePredictionTime))
            {
                NavMesh.avoidancePredictionTime = defaultAvoidancePredictionTime;
            }
        }

        /// <summary>
        /// The task system which manages the tasks of the agent
        /// </summary>
        public ITaskSystem TaskSystem { get; private set; }

        /// <summary>
        /// The animator component which controls the agent's animations
        /// </summary>
        public Animator Animator { get; private set; }
        
        /// <summary>
        /// The animator override controller used to dynamically override clips without resetting the animator
        /// </summary>
        public AnimatorOverrideController OverrideController { get; private set; }

        /// <summary>
        /// The chair the agent is currently sitting on, or null if standing.
        /// </summary>
        public Chair CurrentChair { get; set; }

        /// <summary>
        /// Indicates whether the agent is currently sitting on a chair.
        /// </summary>
        public bool IsSitting => CurrentChair != null;

        /// <summary>
        /// Indicates whether the agent is seated on an immovable chair that cannot move.
        /// </summary>
        public bool IsSeatedOnImmovableChair => CurrentChair != null && !CurrentChair.CanMove;

        /// <summary>
        /// Stores the original updatePosition setting of the NavMeshAgent before sitting down.
        /// </summary>
        public bool SavedNavMeshUpdatePosition { get; private set; } = true;

        /// <summary>
        /// Stores the original avoidancePriority setting of the NavMeshAgent before sitting down.
        /// </summary>
        public int SavedNavMeshAvoidancePriority { get; private set; } = 50;

        /// <summary>
        /// Indicates whether NavMeshAgent settings were saved when sitting down.
        /// </summary>
        public bool HasSavedNavMeshSettings { get; private set; } = false;

        /// <summary>
        /// Saves the agent's current NavMeshAgent updatePosition and avoidancePriority,
        /// then sets updatePosition to false and avoidancePriority to 0 so the seated agent
        /// is not physically displaced by other agents on the NavMesh.
        /// </summary>
        public void LockNavMeshForSitting()
        {
            if (navMeshAgent == null && !TryGetComponent(out navMeshAgent))
            {
                return;
            }

            if (!HasSavedNavMeshSettings)
            {
                SavedNavMeshUpdatePosition = navMeshAgent.updatePosition;
                SavedNavMeshAvoidancePriority = navMeshAgent.avoidancePriority;
                HasSavedNavMeshSettings = true;
            }
            navMeshAgent.updatePosition = false;
            navMeshAgent.avoidancePriority = 0;
        }

        /// <summary>
        /// Restores the agent's NavMeshAgent updatePosition and avoidancePriority to the values
        /// they had before LockNavMeshForSitting was called.
        /// </summary>
        public void RestoreNavMeshAfterSitting()
        {
            if (!HasSavedNavMeshSettings)
            {
                return;
            }

            if (navMeshAgent == null && !TryGetComponent(out navMeshAgent))
            {
                return;
            }

            navMeshAgent.updatePosition = SavedNavMeshUpdatePosition;
            navMeshAgent.avoidancePriority = SavedNavMeshAvoidancePriority;
            HasSavedNavMeshSettings = false;
        }

        /// <summary>
        /// Applies the agent's moving avoidancePriority if dynamic avoidance priority is enabled
        /// and the agent is not locked for sitting.
        /// </summary>
        public void SetMovingAvoidancePriority()
        {
            if (!useDynamicAvoidancePriority || HasSavedNavMeshSettings)
            {
                return;
            }

            if (navMeshAgent == null && !TryGetComponent(out navMeshAgent))
            {
                return;
            }

            navMeshAgent.avoidancePriority = movingAvoidancePriority;
        }

        /// <summary>
        /// Applies the agent's stationary avoidancePriority if dynamic avoidance priority is enabled
        /// and the agent is not locked for sitting.
        /// </summary>
        public void SetStationaryAvoidancePriority()
        {
            if (!useDynamicAvoidancePriority || HasSavedNavMeshSettings)
            {
                return;
            }

            if (navMeshAgent == null && !TryGetComponent(out navMeshAgent))
            {
                return;
            }

            navMeshAgent.avoidancePriority = stationaryAvoidancePriority;
        }

        /// <summary>
        /// Initialize the agent
        /// </summary>
        private void Awake()
        {
            ConfigureGlobalAvoidancePredictionTime();
            navMeshAgent = GetComponent<NavMeshAgent>();
            if (useDynamicAvoidancePriority)
            {
                if (autoAssignMovingPriority)
                {
                    movingAvoidancePriority = GetNextMovingAvoidancePriority();
                }
                SetStationaryAvoidancePriority();
            }

            Animator = GetComponent<Animator>();
            // Give the animator a per-agent override controller to allow dynamic clip overrides without resetting the animator
            EnsureOverrideController();

            TaskSystem = GetComponent<TaskSystem>();
            // Since there are multiple TaskSystems, enforcing one with RequireComponent is not advisable.
            // If the parent class TaskSystem is enforced, an agent will automatically get a component that implements no own functionality, that can not easily be deleted and that can be confused with the actual task system.
            // If one of its implementations is enforced, it is harder to use one of the other implementations.
            if (TaskSystem == null)
            {
                Debug.LogWarning("Agent has no TaskSystem attached. Attach a component that inherits the TaskSystem class. For example the standard component called \"ScheduledBasedTaskSystem\".");
            }
        }

        /// <summary>
        /// Makes sure the animator uses an override controller that belongs to this agent, so that clip overrides never
        /// change a shared controller asset or another agent. If the animator uses a different controller than the one
        /// this agent created (for example because it was swapped at runtime), a new copy is created.
        /// </summary>
        /// <returns>The agent's override controller or null if the agent has no animator or no controller</returns>
        public AnimatorOverrideController EnsureOverrideController()
        {
            if (Animator == null)
            {
                Animator = GetComponent<Animator>();
            }
            if (Animator == null || Animator.runtimeAnimatorController == null)
            {
                return null;
            }

            RuntimeAnimatorController current = Animator.runtimeAnimatorController;
            if (OverrideController != null && current == OverrideController)
            {
                return OverrideController;
            }

            AnimatorOverrideController copy = current is AnimatorOverrideController existingOverride
                ? Instantiate(existingOverride)
                : new AnimatorOverrideController(current);
            copy.name = current.name + " (" + name + ")";

            RetireOwnedOverrideController(current);
            OverrideController = copy;
            ownedOverrideController = copy;
            Animator.runtimeAnimatorController = copy;
            return copy;
        }

        // The previous copy can't be destroyed right away if the new controller is built on top of it
        private void RetireOwnedOverrideController(RuntimeAnimatorController newBase)
        {
            if (ownedOverrideController == null)
            {
                return;
            }

            RuntimeAnimatorController chain = newBase;
            while (chain is AnimatorOverrideController chainOverride)
            {
                if (chainOverride == ownedOverrideController)
                {
                    retiredOverrideControllers.Add(ownedOverrideController);
                    ownedOverrideController = null;
                    return;
                }
                chain = chainOverride.runtimeAnimatorController;
            }

            Destroy(ownedOverrideController);
            ownedOverrideController = null;
        }

        private void DestroyOwnedOverrideController()
        {
            if (ownedOverrideController != null)
            {
                Destroy(ownedOverrideController);
            }
            ownedOverrideController = null;
            foreach (AnimatorOverrideController retired in retiredOverrideControllers)
            {
                if (retired != null)
                {
                    Destroy(retired);
                }
            }
            retiredOverrideControllers.Clear();
        }

        private void OnDestroy()
        {
            DestroyOwnedOverrideController();
        }

        /// <summary>
        /// Update the task system
        /// </summary>
        private void Update()
        {
            TaskSystem.UpdateTaskSystem();
        }
    }
}
