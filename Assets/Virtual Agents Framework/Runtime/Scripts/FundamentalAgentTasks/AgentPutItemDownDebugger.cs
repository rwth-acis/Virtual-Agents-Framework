using System;
using UnityEngine;
using i5.VirtualAgents.ScheduleBasedExecution;
using static i5.VirtualAgents.MeshSockets;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Debugging and testing component for AgentPutItemDownTask.
    /// Attach this script to an agent GameObject to dynamically test and fine-tune all settings of AgentPutItemDownTask in the Inspector.
    /// When attached to an agent, AgentPutItemDownTask freezes at the peak of the IK animation,
    /// allowing live inspection and real-time adjustment of body posture (hips drop, spine aim, arm reach, and ground thresholds).
    /// </summary>
    [AddComponentMenu("Virtual Agents/Debug/Agent Put Item Down Debugger")]
    [DisallowMultipleComponent]
    public class AgentPutItemDownDebugger : MonoBehaviour
    {
        /// <summary>
        /// Lifecycle state of the debug task execution
        /// </summary>
        public enum TaskDebugState
        {
            Idle,
            ReachingTarget,
            FrozenAtPeak,
            Retracting,
            Completed,
            Failed
        }

        [Header("Target & Item Settings")]
        [Tooltip("Target transform where the item should be placed.")]
        [SerializeField] private Transform targetTransform;

        [Tooltip("Specific item GameObject to put down. If unassigned, automatically detects any item currently carried by the agent.")]
        [SerializeField] private GameObject itemObject;

        [Header("Put Down Task Parameters")]
        [Tooltip("Minimum distance of the agent to the target so that the item can be placed.")]
        [SerializeField] private float minDistanceForPutDown = 1f;

        [Tooltip("Speed of the IK animations reaching towards and retracting from the target.")]
        [SerializeField] private float animationSpeed = 2.5f;

        [Tooltip("Maximum distance in meters the hips can drop to get closer to the ground when putting an item down.")]
        [Range(0f, 2f)]
        [SerializeField] private float maxHipDrop = 0.5f;

        [Tooltip("Maximum weight of the Spine Multi-Aim Constraint when bending down towards the ground.")]
        [Range(0f, 1f)]
        [SerializeField] private float maxSpineWeight = 0.5f;

        [Tooltip("Height threshold above ground (in meters) below which the agent starts adjusting hips and spine.")]
        [SerializeField] private float groundReachThreshold = 1.3f;

        [Header("Horizontal Reach & Trajectory Settings")]
        [Tooltip("Maximum distance in meters the hips can shift horizontally forward towards distant targets.")]
        [Range(0f, 1f)]
        [SerializeField] private float maxHipForwardShift = 0.25f;

        [Tooltip("Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets.")]
        [Range(0f, 1f)]
        [SerializeField] private float maxHipBackwardShift = 0.15f;

        [Tooltip("Horizontal distance from the agent within which the arm can reach without requiring torso leaning.")]
        [Range(0.05f, 1.5f)]
        [SerializeField] private float comfortableArmReach = 0.5f;

        [Tooltip("Maximum vertical elevation of the reach trajectory arc for horizontal clearance.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float maxArcHeight = 0.12f;

        [Header("Debug & Freeze Controls")]
        [Tooltip("When enabled, the task will freeze at the peak of the IK animation so values can be adjusted live in the Inspector.")]
        [SerializeField] private bool freezeAtPeak = true;

        [Tooltip("If enabled, skips the reach animation duration and immediately snaps to the peak IK pose.")]
        [SerializeField] private bool instantReach = false;

        [Tooltip("If enabled, settings configured in this component will override the task's initial settings when the task starts.")]
        [SerializeField] private bool overrideTaskSettings = true;

        [Header("Automation & Test Setup")]
        [Tooltip("Automatically execute the put down task when entering Play Mode.")]
        [SerializeField] private bool executeOnStart = false;

        [Tooltip("Automatically attach an item to the agent's hand if none is attached before running the task.")]
        [SerializeField] private bool autoAttachItem = true;

        [Tooltip("Socket to attach the item to when auto-attaching.")]
        [SerializeField] private SocketId autoAttachSocket = SocketId.RightHand;

        [Tooltip("If true and no Target Transform is assigned, automatically creates a debug target placed in front of the agent.")]
        [SerializeField] private bool autoCreateTargetIfNone = true;

        [Tooltip("Offset relative to the agent where the auto-created target should be placed.")]
        [SerializeField] private Vector3 defaultTargetOffset = new Vector3(0.2f, 0.1f, 0.5f);

        [Header("Task State (Read Only)")]
        [Tooltip("Current state of the debug task.")]
        [SerializeField] private TaskDebugState taskStatus = TaskDebugState.Idle;

        /// <summary>
        /// Target transform where the item should be placed
        /// </summary>
        public Transform TargetTransform
        {
            get => targetTransform;
            set => targetTransform = value;
        }

        /// <summary>
        /// Specific item GameObject to put down
        /// </summary>
        public GameObject ItemObject
        {
            get => itemObject;
            set => itemObject = value;
        }

        /// <summary>
        /// Minimum distance of the agent to the target so that the item can be placed
        /// </summary>
        public float MinDistanceForPutDown
        {
            get => minDistanceForPutDown;
            set => minDistanceForPutDown = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Speed of the IK animations reaching towards and retracting from the target
        /// </summary>
        public float AnimationSpeed
        {
            get => animationSpeed;
            set => animationSpeed = Mathf.Max(0.01f, value);
        }

        /// <summary>
        /// Maximum distance in meters the hips can drop to get closer to the ground
        /// </summary>
        public float MaxHipDrop
        {
            get => maxHipDrop;
            set => maxHipDrop = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Maximum weight of the Spine Multi-Aim Constraint when bending down
        /// </summary>
        public float MaxSpineWeight
        {
            get => maxSpineWeight;
            set => maxSpineWeight = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Height threshold above ground (in meters) below which the agent starts adjusting hips and spine
        /// </summary>
        public float GroundReachThreshold
        {
            get => groundReachThreshold;
            set => groundReachThreshold = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Maximum distance in meters the hips can shift horizontally forward towards distant targets
        /// </summary>
        public float MaxHipForwardShift
        {
            get => maxHipForwardShift;
            set => maxHipForwardShift = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets
        /// </summary>
        public float MaxHipBackwardShift
        {
            get => maxHipBackwardShift;
            set => maxHipBackwardShift = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Horizontal distance from the agent within which the arm can reach without requiring torso leaning
        /// </summary>
        public float ComfortableArmReach
        {
            get => comfortableArmReach;
            set => comfortableArmReach = Mathf.Max(0.01f, value);
        }

        /// <summary>
        /// Maximum vertical elevation of the reach trajectory arc for horizontal clearance
        /// </summary>
        public float MaxArcHeight
        {
            get => maxArcHeight;
            set => maxArcHeight = Mathf.Max(0f, value);
        }

        /// <summary>
        /// When enabled, the task will freeze at the peak of the IK animation
        /// </summary>
        public bool FreezeAtPeak
        {
            get => freezeAtPeak;
            set => freezeAtPeak = value;
        }

        /// <summary>
        /// If enabled, skips the reach animation duration and immediately snaps to the peak IK pose
        /// </summary>
        public bool InstantReach
        {
            get => instantReach;
            set => instantReach = value;
        }

        /// <summary>
        /// If enabled, settings configured in this component will override the task's initial settings
        /// </summary>
        public bool OverrideTaskSettings
        {
            get => overrideTaskSettings;
            set => overrideTaskSettings = value;
        }

        /// <summary>
        /// Socket to attach the item to when auto-attaching
        /// </summary>
        public SocketId AutoAttachSocket
        {
            get => autoAttachSocket;
            set => autoAttachSocket = value;
        }

        /// <summary>
        /// Current state of the debug task
        /// </summary>
        public TaskDebugState TaskStatus => taskStatus;

        /// <summary>
        /// Whether the active task is currently frozen at the peak
        /// </summary>
        public bool IsFrozenAtPeak => ActiveTask != null && ActiveTask.IsFrozenAtPeak;

        /// <summary>
        /// The active AgentPutItemDownTask being debugged, if one is currently executing
        /// </summary>
        public AgentPutItemDownTask ActiveTask { get; private set; }

        private void Start()
        {
            if (executeOnStart)
            {
                ExecuteTask();
            }
        }

        private void OnValidate()
        {
            minDistanceForPutDown = Mathf.Max(0f, minDistanceForPutDown);
            animationSpeed = Mathf.Max(0.01f, animationSpeed);
            maxHipDrop = Mathf.Max(0f, maxHipDrop);
            maxSpineWeight = Mathf.Clamp01(maxSpineWeight);
            groundReachThreshold = Mathf.Max(0f, groundReachThreshold);
            maxHipForwardShift = Mathf.Max(0f, maxHipForwardShift);
            maxHipBackwardShift = Mathf.Max(0f, maxHipBackwardShift);
            comfortableArmReach = Mathf.Max(0.01f, comfortableArmReach);
            maxArcHeight = Mathf.Max(0f, maxArcHeight);
        }

        /// <summary>
        /// Executes the AgentPutItemDownTask using the parameters configured in this component.
        /// Prepares the item and target as necessary, schedules the task, and freezes at the peak if freezeAtPeak is true.
        /// </summary>
        [ContextMenu("Execute Task")]
        public void ExecuteTask()
        {
            Agent agent = GetComponent<Agent>();
            if (agent == null)
            {
                Debug.LogError($"[AgentPutItemDownDebugger] No Agent component found on {gameObject.name}.", this);
                return;
            }

            // Ensure TargetTransform
            if (targetTransform == null && autoCreateTargetIfNone)
            {
                GameObject targetObj = new GameObject("DebugPutDownTarget");
                targetObj.transform.position = transform.TransformPoint(defaultTargetOffset);
                targetObj.transform.rotation = transform.rotation;
                targetTransform = targetObj.transform;
            }

            if (targetTransform == null)
            {
                Debug.LogWarning($"[AgentPutItemDownDebugger] No TargetTransform assigned for AgentPutItemDownTask on agent {agent.name}.", this);
                return;
            }

            // Ensure Item is prepared
            PrepareItemForTask();

            ScheduleBasedTaskSystem taskSystem = agent.GetComponent<ScheduleBasedTaskSystem>();
            if (taskSystem == null)
            {
                Debug.LogError($"[AgentPutItemDownDebugger] Agent {agent.name} has no ScheduleBasedTaskSystem attached.", this);
                return;
            }

            AgentPutItemDownTask task = new AgentPutItemDownTask(
                targetTransform,
                itemObject,
                minDistanceForPutDown,
                animationSpeed,
                maxHipDrop,
                maxSpineWeight,
                groundReachThreshold,
                maxHipForwardShift,
                maxHipBackwardShift,
                comfortableArmReach,
                maxArcHeight
            );

            task.Debugger = this;
            task.FreezeAtPeak = freezeAtPeak;
            taskSystem.ScheduleTask(task);
        }

        /// <summary>
        /// Unfreezes the task currently held at the peak of the IK animation, allowing it to complete and retract.
        /// </summary>
        [ContextMenu("Unfreeze (Complete Task)")]
        public void Unfreeze()
        {
            freezeAtPeak = false;
            if (ActiveTask != null)
            {
                ActiveTask.FreezeAtPeak = false;
            }
        }

        /// <summary>
        /// Re-enables freeze at peak.
        /// </summary>
        [ContextMenu("Freeze at Peak")]
        public void Freeze()
        {
            freezeAtPeak = true;
            if (ActiveTask != null)
            {
                ActiveTask.FreezeAtPeak = true;
            }
        }

        /// <summary>
        /// Cancels and stops the active task, resetting all constraint weights.
        /// </summary>
        [ContextMenu("Stop Task")]
        public void StopTask()
        {
            if (ActiveTask != null)
            {
                ActiveTask.StopExecution();
                ActiveTask = null;
            }
            taskStatus = TaskDebugState.Idle;
        }

        /// <summary>
        /// Stops any currently active task, re-attaches the item if needed, and executes the task again from the beginning.
        /// </summary>
        [ContextMenu("Restart Task")]
        public void RestartTask()
        {
            StopTask();
            ExecuteTask();
        }

        /// <summary>
        /// Prepares the agent and item for task execution.
        /// Attaches the item to the agent's hand socket if autoAttachItem is enabled and the agent is not currently carrying any item.
        /// </summary>
        /// <returns>The item to be placed down</returns>
        public Item PrepareItemForTask()
        {
            MeshSockets sockets = GetComponent<MeshSockets>();
            if (sockets == null)
            {
                Debug.LogWarning($"[AgentPutItemDownDebugger] Agent {name} does not have a MeshSockets component.", this);
                return null;
            }

            sockets.InitializeSocketMap();

            // 1. If an item is already attached to any socket, use it
            if (sockets.TryGetAnyAttachedItem(out var alreadyAttached, out _))
            {
                if (itemObject == null)
                {
                    itemObject = alreadyAttached.gameObject;
                }
                return alreadyAttached;
            }

            if (!autoAttachItem)
            {
                return null;
            }

            // 2. If itemObject was specified or previously assigned, attach it
            if (itemObject != null)
            {
                if (!itemObject.TryGetComponent<Item>(out var item))
                {
                    item = itemObject.AddComponent<Item>();
                    item.CanBePickedUp = true;
                }
                sockets.Attach(item, autoAttachSocket);
                item.IsPickedUp = true;
                return item;
            }

            // 3. If no item exists, create a temporary debug item
            if (autoCreateTargetIfNone)
            {
                GameObject tempObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tempObj.name = "DebugCubeItem";
                tempObj.transform.localScale = Vector3.one * 0.1f;
                Item tempItem = tempObj.AddComponent<Item>();
                tempItem.CanBePickedUp = true;
                sockets.Attach(tempItem, autoAttachSocket);
                tempItem.IsPickedUp = true;
                itemObject = tempObj;
                return tempItem;
            }

            return null;
        }

        /// <summary>
        /// Synchronizes this debugger's inspector fields with the settings of an executing task.
        /// </summary>
        /// <param name="task">The task to synchronize from</param>
        public void SyncFromTask(AgentPutItemDownTask task)
        {
            if (task == null) return;
            if (task.TargetTransform != null) targetTransform = task.TargetTransform;
            if (task.ItemObject != null) itemObject = task.ItemObject;
            minDistanceForPutDown = task.minDistanceForPutDown;
            animationSpeed = task.animationSpeed;
            maxHipDrop = task.MaxHipDrop;
            maxSpineWeight = task.MaxSpineWeight;
            groundReachThreshold = task.GroundReachThreshold;
            maxHipForwardShift = task.MaxHipForwardShift;
            maxHipBackwardShift = task.MaxHipBackwardShift;
            comfortableArmReach = task.ComfortableArmReach;
            maxArcHeight = task.MaxArcHeight;
        }

        /// <summary>
        /// Registers an active AgentPutItemDownTask with this debugger.
        /// </summary>
        /// <param name="task">The task being started</param>
        public void RegisterActiveTask(AgentPutItemDownTask task)
        {
            ActiveTask = task;
            taskStatus = TaskDebugState.ReachingTarget;
            task.OnTaskFinished += OnActiveTaskFinished;
        }

        /// <summary>
        /// Called by AgentPutItemDownTask when reaching the peak of the IK animation.
        /// </summary>
        /// <param name="task">The task reaching peak</param>
        public void NotifyPeakReached(AgentPutItemDownTask task)
        {
            if (ActiveTask == task)
            {
                taskStatus = TaskDebugState.FrozenAtPeak;
            }
        }

        /// <summary>
        /// Called by AgentPutItemDownTask when exiting the peak of the IK animation to begin retracting.
        /// </summary>
        /// <param name="task">The task exiting peak</param>
        public void NotifyPeakExited(AgentPutItemDownTask task)
        {
            if (ActiveTask == task)
            {
                taskStatus = TaskDebugState.Retracting;
            }
        }

        /// <summary>
        /// Called by AgentPutItemDownTask when task successfully completes.
        /// </summary>
        /// <param name="task">The task that completed</param>
        public void NotifyTaskFinished(AgentPutItemDownTask task)
        {
            if (ActiveTask == task)
            {
                taskStatus = TaskDebugState.Completed;
            }
        }

        /// <summary>
        /// Called by AgentPutItemDownTask when task fails.
        /// </summary>
        /// <param name="task">The task that failed</param>
        public void NotifyTaskFailed(AgentPutItemDownTask task)
        {
            if (ActiveTask == task)
            {
                taskStatus = TaskDebugState.Failed;
            }
        }

        /// <summary>
        /// Called when the task is stopped or aborted.
        /// </summary>
        /// <param name="task">The task stopped</param>
        public void NotifyTaskStopped(AgentPutItemDownTask task)
        {
            if (ActiveTask == task)
            {
                taskStatus = TaskDebugState.Idle;
                ActiveTask = null;
            }
        }

        private void OnActiveTaskFinished()
        {
            if (ActiveTask != null)
            {
                ActiveTask.OnTaskFinished -= OnActiveTaskFinished;
                ActiveTask = null;
            }
        }
    }
}
