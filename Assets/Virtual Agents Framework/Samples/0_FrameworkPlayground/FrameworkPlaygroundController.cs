using System;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using i5.VirtualAgents;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Examples
{
    /// <summary>
    /// Demonstrates core Virtual Agents Framework capabilities using <see cref="ScheduleBasedTaskSystem"/>
    /// and <see cref="TaskActions"/>: interactions, locomotion, item pickup/placement, sitting,
    /// aiming, adaptive gaze, animations, audio, task bundles, and multi-agent control.
    /// </summary>
    public class FrameworkPlaygroundController : SampleScheduleController
    {
        [Header("Agents")]
        [Tooltip("The agents available to control in this playground.")]
        public Agent[] agents;

        [Tooltip("The currently selected agent whose task system receives commands.")]
        public Agent activeAgent;

        public Agent ActiveAgent => activeAgent;
        public int CurrentAgentIndex => currentAgentIndex;
        public ScheduleBasedTaskSystem CurrentTaskSystem => taskSystem;
        public bool IsPaused => taskSystem != null && taskSystem.TaskManagers.TryGetValue("Base Layer", out AgentTaskManager baseManager) && !baseManager.IsActive;

        private int currentAgentIndex;
        private int previousAgentTypeId;

        [Header("Interactables & Waypoints")]
        public Interactable button1;
        public Interactable button2;
        public Interactable plant;
        public Chair chair;
        public Chair wheelchair;
        public NavMeshSurface wheelchairNavMeshSurface;
        public Interactable keyboard;
        public Interactable screen;
        public GameObject water;
        public Transform waterPutTarget;
        public GameObject waypoint;
        public GameObject waypoint2;
        public GameObject waypoint3;

        [Header("Aiming & Audio")]
        [Tooltip("Target transform for pointing and aiming tasks.")]
        public Transform aimTarget;

        [Tooltip("Speech audio clip played via AgentAudioTask.")]
        public AudioClip dialogueClip;

        [Tooltip("Short sound effect clip played via AgentAudioTask.")]
        public AudioClip soundEffectClip;

        [Header("Active Agent Indicator")]
        [Tooltip("Floating indicator hovering above the currently active agent.")]
        [SerializeField] private GameObject activeAgentIndicator;
        private readonly Vector3 indicatorOffset = new Vector3(0f, 2.2f, 0f);
        private const float indicatorFlySpeed = 5f;
        private const float indicatorBobbingAmplitude = 0.08f;
        private const float indicatorBobbingFrequency = 2f;
        private const float indicatorRotationSpeed = 90f;

        [Header("Sequence Options")]
        [Tooltip("If enabled, the full sequence starts automatically when entering Play Mode.")]
        public bool playAutomatically = false;
        public bool pressButtons = true;

        /// <summary>
        /// Fired whenever a task is scheduled: (shortDescription, codeSnippet).
        /// </summary>
        public event Action<string, string> OnActionScheduled;

        /// <summary>
        /// Fired during the full sequence to update the on-screen step banner.
        /// </summary>
        public event Action<string> OnSequenceStepChanged;

        /// <summary>
        /// Fired when the active agent changes.
        /// </summary>
        public event Action OnAgentSwitched;

        protected override void Start()
        {
            if (activeAgent == null)
            {
                activeAgent = agents[0];
            }

            currentAgentIndex = Array.IndexOf(agents, activeAgent);
            agent = activeAgent;

            base.Start();

            activeAgentIndicator.transform.position = activeAgent.transform.position + indicatorOffset;

            if (playAutomatically)
            {
                RunFullSequence();
            }
        }

        private void Update()
        {
            UpdateActiveAgentIndicator();
        }

        /// <summary>
        /// Schedules the full multi-layer sequence across Button 2, item pickup, plant watering, sitting, and desk tasks.
        /// </summary>
        public void RunFullSequence()
        {
            AgentBaseTask lastArmTask = null;

            if (pressButtons)
            {
                AgentBaseTask taskButton2 = taskSystem.Tasks.GoToAndInteract(button2, minDistance: 0.1f, approachTransform: waypoint.transform);
                taskButton2.OnTaskStarted += () => OnSequenceStepChanged?.Invoke("Step 1/4: Walking to the console and pressing Button 2...");
                lastArmTask = taskButton2;
            }

            AgentBaseTask itemPick = taskSystem.Tasks.GoToAndPickUp(water);
            if (lastArmTask != null)
            {
                itemPick.WaitFor(lastArmTask);
            }
            itemPick.OnTaskStarted += () => OnSequenceStepChanged?.Invoke("Step 2/4: Picking up the watering can into RightHand...");

            AgentBaseTask waterPlant = taskSystem.Tasks.GoToAndInteract(plant, minDistance: 0.1f, approachTransform: waypoint2.transform);
            waterPlant.OnTaskStarted += () => OnSequenceStepChanged?.Invoke("Step 3/4: Watering the plant, then placing the watering can down...");

            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);

            AgentBaseTask chairTask = taskSystem.Tasks.GoToAndSit(chair);
            chairTask.OnTaskStarted += () => OnSequenceStepChanged?.Invoke("Step 4/4: Sitting at the desk and using Keyboard + Screen...");

            taskSystem.Tasks.Interact(keyboard).WaitFor(chairTask);
            AgentBaseTask screenTask = taskSystem.Tasks.Interact(screen);
            screenTask.WaitFor(chairTask);
            screenTask.OnTaskFinished += () => OnSequenceStepChanged?.Invoke("Full sequence complete! Explore tabs or left-click the ground.");

            NotifyAction("Scheduled full multi-layer sequence",
                "taskSystem.Tasks.GoToAndInteract(button2, ...);\ntaskSystem.Tasks.GoToAndPickUp(water);\ntaskSystem.Tasks.GoToAndSit(chair);");
        }

        // --- Locomotion & Rotation ---

        public void QueueGoToPosition(Vector3 position)
        {
            taskSystem.Tasks.GoTo(position);
            NotifyAction($"Walking to ({position.x:F1}, {position.z:F1})",
                $"taskSystem.Tasks.GoTo(new Vector3({position.x:F1}f, {position.y:F1}f, {position.z:F1}f));");
        }

        public void QueueGoToWaypoint()
        {
            taskSystem.Tasks.GoTo(waypoint);
            NotifyAction("Walking to Waypoint 1 (Console)",
                "taskSystem.Tasks.GoTo(waypoint);");
        }

        public void QueueGoToWaypoint2()
        {
            taskSystem.Tasks.GoTo(waypoint2);
            NotifyAction("Walking to Waypoint 2 (Plant)",
                "taskSystem.Tasks.GoTo(waypoint2);");
        }

        public void QueueGoToWaypoint3()
        {
            taskSystem.Tasks.GoTo(waypoint3);
            NotifyAction("Walking to Waypoint 3 (Side Area)",
                "taskSystem.Tasks.GoTo(waypoint3);");
        }

        public void QueueFollowOtherAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.Tasks.GoTo(otherAgent.gameObject, new Vector3(1.2f, 0f, 0f), follow: true);
            NotifyAction($"Following {otherAgent.name}",
                "taskSystem.Tasks.GoTo(otherAgent.gameObject, new Vector3(1.2f, 0, 0), follow: true);");
        }

        public void QueueRotateToPlant()
        {
            taskSystem.ScheduleTask(new AgentRotationTask(plant.gameObject));
            NotifyAction("Rotating toward Plant",
                "taskSystem.ScheduleTask(new AgentRotationTask(plant.gameObject));");
        }

        public void QueueRotateToAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.ScheduleTask(new AgentRotationTask(otherAgent.gameObject));
            NotifyAction($"Rotating toward {otherAgent.name}",
                "taskSystem.ScheduleTask(new AgentRotationTask(otherAgent.gameObject));");
        }

        public void QueueRotateToCamera()
        {
            taskSystem.ScheduleTask(new AgentRotationTask(Camera.main.gameObject));
            NotifyAction("Rotating toward Main Camera",
                "taskSystem.ScheduleTask(new AgentRotationTask(Camera.main.gameObject));");
        }

        // --- Interactions ---

        public void QueueInteractButton1()
        {
            taskSystem.Tasks.GoToAndInteract(button1, minDistance: 0.1f, approachTransform: waypoint.transform);
            NotifyAction("Going to press Button 1",
                "taskSystem.Tasks.GoToAndInteract(button1, minDistance: 0.1f, approachTransform: waypoint.transform);");
        }

        public void QueueInteractButton2()
        {
            taskSystem.Tasks.GoToAndInteract(button2, minDistance: 0.1f, approachTransform: waypoint.transform);
            NotifyAction("Going to press Button 2",
                "taskSystem.Tasks.GoToAndInteract(button2, minDistance: 0.1f, approachTransform: waypoint.transform);");
        }

        public void QueueWaterPlant()
        {
            taskSystem.Tasks.GoToAndInteract(plant, minDistance: 0.1f, approachTransform: waypoint2.transform);
            NotifyAction("Going to water the Plant",
                "taskSystem.Tasks.GoToAndInteract(plant, minDistance: 0.1f, approachTransform: waypoint2.transform);");
        }

        public void QueueInteractKeyboard()
        {
            taskSystem.Tasks.Interact(keyboard);
            NotifyAction("Interacting with Keyboard (in-place)",
                "taskSystem.Tasks.Interact(keyboard);");
        }

        public void QueueInteractScreen()
        {
            taskSystem.Tasks.Interact(screen);
            NotifyAction("Looking at Screen (Head layer)",
                "taskSystem.Tasks.Interact(screen);");
        }

        public void QueueSitAndUseKeyboard()
        {
            AgentBaseTask sitTask = taskSystem.Tasks.GoToAndSit(chair);
            taskSystem.Tasks.Interact(keyboard).WaitFor(sitTask);
            NotifyAction("Sitting on Chair, then typing on Keyboard",
                "AgentBaseTask sitTask = taskSystem.Tasks.GoToAndSit(chair);\ntaskSystem.Tasks.Interact(keyboard).WaitFor(sitTask);");
        }

        public void QueueSitAndUseScreen()
        {
            AgentBaseTask sitTask = taskSystem.Tasks.GoToAndSit(chair);
            taskSystem.Tasks.Interact(screen).WaitFor(sitTask);
            NotifyAction("Sitting on Chair, then looking at Screen",
                "AgentBaseTask sitTask = taskSystem.Tasks.GoToAndSit(chair);\ntaskSystem.Tasks.Interact(screen).WaitFor(sitTask);");
        }

        // --- Items & Posture ---

        public void QueuePickUpWater()
        {
            taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.RightHand);
            NotifyAction("Picking up Watering Can (Right Hand)",
                "taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.RightHand);");
        }

        public void QueuePickUpWaterLeft()
        {
            taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.LeftHand);
            NotifyAction("Picking up Watering Can (Left Hand)",
                "taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.LeftHand);");
        }

        public void QueuePutWaterDown()
        {
            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);
            NotifyAction("Placing held item at WaterTarget",
                "taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);");
        }

        public void QueueDropHeldItem()
        {
            taskSystem.Tasks.DropItem(water);
            NotifyAction("Dropping Watering Can",
                "taskSystem.Tasks.DropItem(water);");
        }

        public void QueueDropAllItems()
        {
            taskSystem.Tasks.DropItem();
            NotifyAction("Dropping all held items",
                "taskSystem.Tasks.DropItem();");
        }

        public void QueueSitOnChair()
        {
            taskSystem.Tasks.GoToAndSit(chair);
            NotifyAction("Walking to Chair and sitting down",
                "taskSystem.Tasks.GoToAndSit(chair);");
        }

        public void QueueStandUpFromChair()
        {
            taskSystem.Tasks.StandUp(chair);
            NotifyAction("Standing up from Chair",
                "taskSystem.Tasks.StandUp(chair);");
        }

        public void QueueSitOnWheelchair()
        {
            NavMeshAgent navMeshAgent = activeAgent.GetComponent<NavMeshAgent>();
            AgentBaseTask sitTask = taskSystem.Tasks.GoToAndSit(wheelchair);
            sitTask.OnTaskFinished += () =>
            {
                if (sitTask.State != TaskState.Success) return;
                wheelchair.GetComponent<TireAnimation>().agent = navMeshAgent;
                wheelchair.GetComponent<NavMeshObstacle>().enabled = false;
                if (navMeshAgent.agentTypeID != wheelchairNavMeshSurface.agentTypeID)
                {
                    previousAgentTypeId = navMeshAgent.agentTypeID;
                    navMeshAgent.agentTypeID = wheelchairNavMeshSurface.agentTypeID;
                }
            };
            NotifyAction("Walking to Wheelchair and sitting down",
                "taskSystem.Tasks.GoToAndSit(wheelchair);");
        }

        /// <summary>
        /// Gives the agent its normal navigation back and stops the wheelchair's wheels, if the agent no longer sits in
        /// the wheelchair and the wheels were driven by this agent.
        /// </summary>
        private void RestoreAfterWheelchair(Agent agent, NavMeshAgent navMeshAgent)
        {
            if (agent == null || navMeshAgent == null || agent.CurrentChair == wheelchair)
            {
                return;
            }

            TireAnimation tireAnimation = wheelchair.GetComponent<TireAnimation>();
            if (tireAnimation.agent != navMeshAgent)
            {
                return;
            }

            tireAnimation.agent = null;
            wheelchair.GetComponent<NavMeshObstacle>().enabled = true;
            navMeshAgent.agentTypeID = previousAgentTypeId;
        }

        public void QueueStandUpFromWheelchair()
        {
            // Capture the agent now, as the active agent can change before the task ends
            Agent agent = activeAgent;
            NavMeshAgent navMeshAgent = agent.GetComponent<NavMeshAgent>();
            AgentBaseTask standUpTask = taskSystem.Tasks.StandUp(wheelchair);
            standUpTask.OnTaskFinished += () =>
            {
                if (standUpTask.State != TaskState.Success) return;
                RestoreAfterWheelchair(agent, navMeshAgent);
            };
            // An aborted stand up may already have released the wheelchair
            standUpTask.OnTaskAborted += () => RestoreAfterWheelchair(agent, navMeshAgent);
            NotifyAction("Standing up from Wheelchair",
                "taskSystem.Tasks.StandUp(wheelchair);");
        }

        // --- Aiming, Gaze, Emotes & Audio ---

        public void QueuePointAtTarget()
        {
            taskSystem.Tasks.PointAt(aimTarget.gameObject, aimRightArm: true, aimAtTime: 4);
            NotifyAction($"Pointing Right Arm at {aimTarget.name}",
                "taskSystem.Tasks.PointAt(aimTarget.gameObject, aimRightArm: true, aimAtTime: 4);");
        }

        public void QueuePointAtOtherAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.Tasks.PointAt(otherAgent.gameObject, aimRightArm: true, aimAtTime: 4);
            NotifyAction($"Pointing Right Arm at {otherAgent.name}",
                "taskSystem.Tasks.PointAt(otherAgent.gameObject, aimRightArm: true, aimAtTime: 4);");
        }

        public void ToggleAdaptiveGaze()
        {
            bool nextState = !IsAdaptiveGazeEnabled();
            taskSystem.Tasks.ActivateOrDeactivateAdaptiveGaze(nextState);
            NotifyAction($"Adaptive Gaze {(nextState ? "enabled" : "disabled")}",
                $"taskSystem.Tasks.ActivateOrDeactivateAdaptiveGaze({nextState.ToString().ToLowerInvariant()});");
        }

        public bool IsAdaptiveGazeEnabled()
        {
            return activeAgent.GetComponent<AdaptiveGaze>().enabled;
        }

        public void QueueWaveRightArm()
        {
            taskSystem.Tasks.PlayAnimation("WaveRight", 3.5f, layer: "Right Arm");
            NotifyAction("Waving Right Arm",
                "taskSystem.Tasks.PlayAnimation(\"WaveRight\", 3.5f, layer: \"Right Arm\");");
        }

        public void QueueWaveLeftArm()
        {
            taskSystem.Tasks.PlayAnimation("WaveLeft", 3.5f, layer: "Left Arm");
            NotifyAction("Waving Left Arm",
                "taskSystem.Tasks.PlayAnimation(\"WaveLeft\", 3.5f, layer: \"Left Arm\");");
        }

        public void QueueShakeHead()
        {
            taskSystem.Tasks.PlayAnimation("ShakeHead", 3f, layer: "Head");
            NotifyAction("Shaking Head",
                "taskSystem.Tasks.PlayAnimation(\"ShakeHead\", 3f, layer: \"Head\");");
        }

        public void QueuePlayDialogue()
        {
            taskSystem.ScheduleTask(new AgentAudioTask(dialogueClip));
            NotifyAction("Playing speech AudioClip",
                "taskSystem.ScheduleTask(new AgentAudioTask(dialogueClip));");
        }

        public void QueuePlaySoundEffect()
        {
            taskSystem.ScheduleTask(new AgentAudioTask(soundEffectClip));
            NotifyAction("Playing sound effect AudioClip",
                "taskSystem.ScheduleTask(new AgentAudioTask(soundEffectClip));");
        }

        // --- Queues, Bundles & Multi-Agent ---

        public void QueueParallelDemonstration()
        {
            taskSystem.Tasks.GoTo(waypoint);
            taskSystem.Tasks.PlayAnimation("WaveRight", 4f, layer: "Right Arm");
            taskSystem.Tasks.PlayAnimation("ShakeHead", 4f, layer: "Head");
            NotifyAction("Running 3 Animator layers in parallel (Walk + Wave + ShakeHead)",
                "taskSystem.Tasks.GoTo(waypoint);\ntaskSystem.Tasks.PlayAnimation(\"WaveRight\", 4f, layer: \"Right Arm\");\ntaskSystem.Tasks.PlayAnimation(\"ShakeHead\", 4f, layer: \"Head\");");
        }

        public void QueuePreconditionedBundle()
        {
            TaskBundle bundle = new TaskBundle();
            bundle.AddPrecondition(() => activeAgent.Animator != null);
            bundle.AddTask(new AgentWaitTask(0.5f));
            bundle.AddTask(new AgentAnimationTask("WaveLeft", 2.5f, layer: "Left Arm"));
            taskSystem.ScheduleTask(bundle, 0, "Left Arm");
            NotifyAction("Scheduled preconditioned TaskBundle on Left Arm",
                "TaskBundle bundle = new TaskBundle();\nbundle.AddPrecondition(() => activeAgent.Animator != null);\nbundle.AddTask(new AgentWaitTask(0.5f));\nbundle.AddTask(new AgentAnimationTask(\"WaveLeft\", 2.5f, layer: \"Left Arm\"));\ntaskSystem.ScheduleTask(bundle, 0, \"Left Arm\");");
        }

        public void QueueUrgentInterrupt()
        {
            taskSystem.Tasks.GoTo(waypoint3, priority: 10);
            NotifyAction("Scheduled high-priority GoTo (priority: 10)",
                "taskSystem.Tasks.GoTo(waypoint3, priority: 10);");
        }

        public void AbortCurrentTasks()
        {
            taskSystem.AbortAllLayers();
            OnSequenceStepChanged?.Invoke(string.Empty);
            NotifyAction("Aborted currently running tasks on all layers",
                "taskSystem.AbortAllLayers();");
        }

        public void ClearAllQueues()
        {
            taskSystem.ClearAllLayers(clearCurrentTask: true);
            OnSequenceStepChanged?.Invoke(string.Empty);
            NotifyAction("Cleared all active and queued tasks",
                "taskSystem.ClearAllLayers(clearCurrentTask: true);");
        }

        public void TogglePause()
        {
            bool nextPaused = !IsPaused;
            foreach (AgentTaskManager manager in taskSystem.TaskManagers.Values)
            {
                manager.IsActive = !nextPaused;
            }
            NotifyAction(nextPaused ? "Paused task execution" : "Resumed task execution",
                "foreach (var manager in taskSystem.TaskManagers.Values) manager.IsActive = !isPaused;");
        }

        public Agent GetInactiveAgent()
        {
            for (int i = 0; i < agents.Length; i++)
            {
                if (agents[i] != activeAgent)
                {
                    return agents[i];
                }
            }
            return activeAgent;
        }

        /// <summary>
        /// Switches control to a specific agent in the <see cref="agents"/> array.
        /// </summary>
        public void SelectAgent(Agent targetAgent)
        {
            if (targetAgent == activeAgent)
            {
                return;
            }

            currentAgentIndex = Array.IndexOf(agents, targetAgent);
            activeAgent = targetAgent;
            agent = activeAgent;
            taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;
            OnAgentSwitched?.Invoke();
            NotifyAction($"Switched active agent to {activeAgent.name}",
                "taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;");
        }

        /// <summary>
        /// Switches control to the next agent in the <see cref="agents"/> array.
        /// </summary>
        public void SwitchAgent()
        {
            SelectAgent(agents[(currentAgentIndex + 1) % agents.Length]);
        }

        public void QueueInteractWith(Interactable target)
        {
            if (target == button1) { QueueInteractButton1(); return; }
            if (target == button2) { QueueInteractButton2(); return; }
            if (target == plant) { QueueWaterPlant(); return; }
            if (target == keyboard)
            {
                if (activeAgent.CurrentChair == chair) QueueInteractKeyboard();
                else QueueSitAndUseKeyboard();
                return;
            }
            if (target == screen)
            {
                if (activeAgent.CurrentChair == chair) QueueInteractScreen();
                else QueueSitAndUseScreen();
                return;
            }

            taskSystem.Tasks.GoToAndInteract(target);
            NotifyAction($"Interacting with {target.name}",
                $"taskSystem.Tasks.GoToAndInteract({target.name});");
        }

        public void QueueSitOrStand(Chair targetChair)
        {
            bool isSeatedOnTarget = activeAgent.CurrentChair == targetChair;

            if (targetChair == wheelchair)
            {
                if (isSeatedOnTarget) QueueStandUpFromWheelchair();
                else QueueSitOnWheelchair();
                return;
            }

            if (targetChair == chair)
            {
                if (isSeatedOnTarget) QueueStandUpFromChair();
                else QueueSitOnChair();
                return;
            }

            if (isSeatedOnTarget)
            {
                taskSystem.Tasks.StandUp(targetChair);
                NotifyAction($"Standing up from {targetChair.name}",
                    "taskSystem.Tasks.StandUp();");
            }
            else
            {
                taskSystem.Tasks.GoToAndSit(targetChair);
                NotifyAction($"Walking to {targetChair.name} and sitting down",
                    $"taskSystem.Tasks.GoToAndSit({targetChair.name});");
            }
        }

        public void QueuePickUpItem(Item targetItem)
        {
            if (targetItem.gameObject == water)
            {
                QueuePickUpWater();
                return;
            }

            taskSystem.Tasks.GoToAndPickUp(targetItem.gameObject);
            NotifyAction($"Picking up {targetItem.name}",
                $"taskSystem.Tasks.GoToAndPickUp({targetItem.name});");
        }

        private void NotifyAction(string description, string codeSnippet)
        {
            OnActionScheduled?.Invoke(description, codeSnippet);
        }

        private void UpdateActiveAgentIndicator()
        {
            Vector3 targetPosition = activeAgent.transform.position + indicatorOffset;
            targetPosition.y += Mathf.Sin(Time.time * indicatorBobbingFrequency) * indicatorBobbingAmplitude;

            activeAgentIndicator.transform.position = Vector3.Lerp(
                activeAgentIndicator.transform.position,
                targetPosition,
                Time.deltaTime * indicatorFlySpeed
            );

            activeAgentIndicator.transform.Rotate(Vector3.up, indicatorRotationSpeed * Time.deltaTime, Space.World);
        }
    }
}
