using System;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Examples
{
    public class InteractionSampleController : SampleScheduleController
    {
        [Header("Agents")]
        [Tooltip("The array of agents available in this interaction sample.")]
        public Agent[] agents;

        [Tooltip("The currently active agent whose task system will be used.")]
        public Agent activeAgent;

        /// <summary>
        /// Property to access the currently active agent.
        /// </summary>
        public Agent ActiveAgent => activeAgent;

        /// <summary>
        /// The index of the currently active agent in the agents array.
        /// </summary>
        public int CurrentAgentIndex => currentAgentIndex;

        private int currentAgentIndex = 0;
        private bool isPaused = false;

        [Header("Interactables & Waypoints")]
        public Interactable button1;
        public Interactable button2;
        public Interactable plant;
        public Chair chair;
        public Interactable keyboard;
        public Interactable screen;
        public GameObject water;
        public Transform waterPutTarget;
        public GameObject waypoint;
        public GameObject waypoint2;
        public GameObject waypoint3;

        [Header("Aiming & Gazing")]
        [Tooltip("Target transform or object for pointing and aiming tasks.")]
        public Transform aimTarget;

        [Header("Audio")]
        [Tooltip("Speech audio clip played via AgentAudioTask.")]
        public AudioClip dialogueClip;
        [Tooltip("Short sound effect audio clip played via AgentAudioTask.")]
        public AudioClip soundEffectClip;

        [Header("Active Agent Indicator")]
        [Tooltip("A GameObject indicator that hovers/floats above the active agent and flies to the next agent upon switching.")]
        [SerializeField] private GameObject activeAgentIndicator;
        private readonly Vector3 indicatorOffset = new Vector3(0, 2.2f, 0);
        private const float indicatorFlySpeed = 5f;
        private const float indicatorBobbingAmplitude = 0.08f;
        private const float indicatorBobbingFrequency = 2f;
        private const float indicatorRotationSpeed = 90f;

        public bool playAutomatically = false;
        public bool pressButtons = true;

        [Header("UI Buttons - Preset Sequences")]
        public Button startButton;
        public Button parallelTasksButton;
        public Button preconditionedBundleButton;

        [Header("UI Buttons - Locomotion & Navigation")]
        public Button goToWaypointButton;
        public Button goToWaypoint2Button;
        public Button goToWaypoint3Button;
        public Button rotateToPlantButton;
        public Button rotateToAgentButton;
        public Button rotateToCameraButton;
        public Button followAgentButton;

        [Header("UI Buttons - Items & IK Placement")]
        public Button pickUpWaterButton;
        public Button pickUpWaterLeftButton;
        public Button putWaterDownButton;
        public Button dropWaterButton;
        public Button dropAllButton;

        [Header("UI Buttons - Precision Interactions")]
        public Button interactButton1Button;
        public Button interactButton2Button;
        public Button waterPlantButton;
        public Button interactKeyboardButton;
        public Button interactScreenButton;
        public Button prereqKeyboardButton;
        public Button prereqScreenButton;

        [Header("UI Buttons - Chair & Posture")]
        public Button sitOnChairButton;
        public Button standUpFromChairButton;

        [Header("UI Buttons - Aiming, Gazing & Emotes")]
        public Button pointTargetButton;
        public Button pointAgentButton;
        public Button toggleGazeButton;
        public Button waveRightArmButton;
        public Button waveLeftArmButton;
        public Button shakeHeadButton;

        [Header("UI Buttons - Voice & Audio")]
        public Button playDialogueButton;
        public Button playSoundEffectButton;

        [Header("UI Buttons - Queue Management & Multi-Agent")]
        public Button switchAgentButton;
        public Button abortTasksButton;
        public Button clearQueuesButton;
        public Button pauseResumeButton;
        public Button urgentInterruptButton;

        [Header("HUD Display")]
        public Text queuedTasksText;

        protected override void Start()
        {
            if (activeAgent == null && agents != null && agents.Length > 0)
            {
                activeAgent = agents[0];
            }
            currentAgentIndex = Array.IndexOf(agents, activeAgent);
            agent = activeAgent;

            base.Start();

            taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;

            if (activeAgentIndicator != null)
            {
                activeAgentIndicator.transform.position = activeAgent.transform.position + indicatorOffset;
            }

            if (playAutomatically)
            {
                PlayAutomaticSequence();
            }

            // Direct button listeners
            startButton.onClick.AddListener(PlayAutomaticSequence);
            parallelTasksButton.onClick.AddListener(QueueParallelDemonstration);
            preconditionedBundleButton.onClick.AddListener(QueuePreconditionedBundle);

            goToWaypointButton.onClick.AddListener(QueueGoToWaypoint);
            goToWaypoint2Button.onClick.AddListener(QueueGoToWaypoint2);
            goToWaypoint3Button.onClick.AddListener(QueueGoToWaypoint3);
            rotateToPlantButton.onClick.AddListener(QueueRotateToPlant);
            rotateToAgentButton.onClick.AddListener(QueueRotateToAgent);
            rotateToCameraButton.onClick.AddListener(QueueRotateToCamera);
            followAgentButton.onClick.AddListener(QueueFollowOtherAgent);

            pickUpWaterButton.onClick.AddListener(QueuePickUpWater);
            pickUpWaterLeftButton.onClick.AddListener(QueuePickUpWaterLeft);
            putWaterDownButton.onClick.AddListener(QueuePutWaterDown);
            dropWaterButton.onClick.AddListener(QueueDropHeldItem);
            dropAllButton.onClick.AddListener(QueueDropAllItems);

            interactButton1Button.onClick.AddListener(QueueInteractButton1);
            interactButton2Button.onClick.AddListener(QueueInteractButton2);
            waterPlantButton.onClick.AddListener(QueueWaterPlant);
            interactKeyboardButton.onClick.AddListener(QueueInteractKeyboard);
            interactScreenButton.onClick.AddListener(QueueInteractScreen);

            prereqKeyboardButton.onClick.AddListener(QueueSitOnChair);
            prereqScreenButton.onClick.AddListener(QueueSitOnChair);

            sitOnChairButton.onClick.AddListener(QueueSitOnChair);
            standUpFromChairButton.onClick.AddListener(QueueStandUpFromChair);

            pointTargetButton.onClick.AddListener(QueuePointAtTarget);
            pointAgentButton.onClick.AddListener(QueuePointAtOtherAgent);
            toggleGazeButton.onClick.AddListener(ToggleAdaptiveGaze);
            waveRightArmButton.onClick.AddListener(QueueWaveRightArm);
            waveLeftArmButton.onClick.AddListener(QueueWaveLeftArm);
            shakeHeadButton.onClick.AddListener(QueueShakeHead);

            playDialogueButton.onClick.AddListener(QueuePlayDialogue);
            playSoundEffectButton.onClick.AddListener(QueuePlaySoundEffect);

            switchAgentButton.onClick.AddListener(SwitchAgent);
            abortTasksButton.onClick.AddListener(AbortCurrentTasks);
            clearQueuesButton.onClick.AddListener(ClearAllQueues);
            pauseResumeButton.onClick.AddListener(TogglePause);
            urgentInterruptButton.onClick.AddListener(QueueUrgentInterrupt);
        }

        /// <summary>
        /// Plays the full automated sample sequence showcasing multi-layer coordination.
        /// </summary>
        public void PlayAutomaticSequence()
        {
            AgentBaseTask lastArmTask = null;
            if (pressButtons)
            {
                AgentBaseTask taskButton1 = taskSystem.Tasks.GoToAndInteract(button1, minDistance: 0.1f, approachTransform: waypoint.transform);
                AgentBaseTask waitTask = taskSystem.Tasks.WaitForSeconds(0.25f, default, "Left Arm");
                waitTask.WaitFor(taskButton1);
                AgentBaseTask taskButton2 = taskSystem.Tasks.Interact(button2);
                taskButton2.WaitFor(waitTask);
                lastArmTask = taskButton2;
            }

            AgentBaseTask itemPick = taskSystem.Tasks.GoToAndPickUp(water);
            if (lastArmTask != null)
            {
                itemPick.WaitFor(lastArmTask);
            }

            taskSystem.Tasks.GoToAndInteract(plant, minDistance: 0.1f, approachTransform: waypoint2.transform);
            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);
            AgentBaseTask chairTask = taskSystem.Tasks.GoToAndSit(chair);

            taskSystem.Tasks.Interact(keyboard).WaitFor(chairTask);
            taskSystem.Tasks.Interact(screen).WaitFor(chairTask);
        }

        public void QueueGoToWaypoint()
        {
            taskSystem.Tasks.GoTo(waypoint);
        }

        public void QueueGoToWaypoint2()
        {
            taskSystem.Tasks.GoTo(waypoint2);
        }

        public void QueueGoToWaypoint3()
        {
            taskSystem.Tasks.GoTo(waypoint3);
        }

        public void QueueFollowOtherAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.Tasks.GoTo(otherAgent.gameObject, new Vector3(1.2f, 0, 0), follow: true);
        }

        public void QueueRotateToPlant()
        {
            taskSystem.ScheduleTask(new AgentRotationTask(plant.gameObject));
        }

        public void QueueRotateToAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.ScheduleTask(new AgentRotationTask(otherAgent.gameObject));
        }

        public void QueueRotateToCamera()
        {
            taskSystem.ScheduleTask(new AgentRotationTask(Camera.main.gameObject));
        }

        public void QueueInteractButton1()
        {
            taskSystem.Tasks.GoToAndInteract(button1, minDistance: 0.1f, approachTransform: waypoint.transform);
        }

        public void QueueInteractButton2()
        {
            taskSystem.Tasks.GoToAndInteract(button2, minDistance: 0.1f, approachTransform: waypoint.transform);
        }

        public void QueuePickUpWater()
        {
            taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.RightHand);
        }

        public void QueuePickUpWaterLeft()
        {
            taskSystem.Tasks.GoToAndPickUp(water, bodyAttachPoint: MeshSockets.SocketId.LeftHand);
        }

        public void QueuePutWaterDown()
        {
            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);
        }

        public void QueueDropHeldItem()
        {
            taskSystem.Tasks.DropItem(water);
        }

        public void QueueDropAllItems()
        {
            taskSystem.Tasks.DropItem();
        }

        public void QueueWaterPlant()
        {
            taskSystem.Tasks.GoToAndInteract(plant, minDistance: 0.1f, approachTransform: waypoint2.transform);
        }

        public void QueueSitOnChair()
        {
            taskSystem.Tasks.GoToAndSit(chair);
        }

        public void QueueStandUpFromChair()
        {
            taskSystem.Tasks.StandUp(chair);
        }


        public void QueueInteractKeyboard()
        {
            taskSystem.Tasks.Interact(keyboard);
        }

        public void QueueInteractScreen()
        {
            taskSystem.Tasks.Interact(screen);
        }

        public void QueuePointAtTarget()
        {
            GameObject targetObj = aimTarget != null ? aimTarget.gameObject : plant.gameObject;
            taskSystem.Tasks.PointAt(targetObj, aimRightArm: true, aimAtTime: 4);
        }

        public void QueuePointAtOtherAgent()
        {
            Agent otherAgent = GetInactiveAgent();
            taskSystem.Tasks.PointAt(otherAgent.gameObject, aimRightArm: true, aimAtTime: 4);
        }

        public void ToggleAdaptiveGaze()
        {
            AdaptiveGaze gazeComp = activeAgent.GetComponent<AdaptiveGaze>();
            taskSystem.Tasks.ActivateOrDeactivateAdaptiveGaze(!gazeComp.enabled);
        }

        public void QueueWaveRightArm()
        {
            taskSystem.Tasks.PlayAnimation("WaveRight", 3.5f, layer: "Right Arm");
        }

        public void QueueWaveLeftArm()
        {
            taskSystem.Tasks.PlayAnimation("WaveLeft", 3.5f, layer: "Left Arm");
        }

        public void QueueShakeHead()
        {
            taskSystem.Tasks.PlayAnimation("ShakeHead", 3f, layer: "Head");
        }

        public void QueuePlayDialogue()
        {
            taskSystem.ScheduleTask(new AgentAudioTask(dialogueClip));
        }

        public void QueuePlaySoundEffect()
        {
            taskSystem.ScheduleTask(new AgentAudioTask(soundEffectClip));
        }

        public void QueueParallelDemonstration()
        {
            taskSystem.Tasks.GoTo(waypoint);
            taskSystem.Tasks.PlayAnimation("WaveRight", 4f, layer: "Right Arm");
            taskSystem.Tasks.PlayAnimation("ShakeHead", 4f, layer: "Head");
        }

        public void QueueUrgentInterrupt()
        {
            taskSystem.Tasks.GoTo(waypoint3, priority: 10);
        }

        public void QueuePreconditionedBundle()
        {
            TaskBundle bundle = new TaskBundle();
            bundle.AddPrecondition(() => activeAgent.Animator != null);
            bundle.AddTask(new AgentWaitTask(0.5f));
            bundle.AddTask(new AgentAnimationTask("WaveLeft", 2.5f, layer: "Left Arm"));
            taskSystem.ScheduleTask(bundle, 0, "Left Arm");
        }

        public void AbortCurrentTasks()
        {
            taskSystem.AbortAllLayers();
        }

        public void ClearAllQueues()
        {
            taskSystem.ClearAllLayers(clearCurrentTask: true);
        }

        public void TogglePause()
        {
            isPaused = !isPaused;
            foreach (AgentTaskManager manager in taskSystem.TaskManagers.Values)
            {
                manager.IsActive = !isPaused;
            }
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
            return null;
        }

        /// <summary>
        /// Switches the active agent to the next agent in the agents array.
        /// </summary>
        public void SwitchAgent()
        {
            currentAgentIndex = (currentAgentIndex + 1) % agents.Length;
            activeAgent = agents[currentAgentIndex];
            agent = activeAgent;
            taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;
        }

        public void Update()
        {
            HandleInput();
            UpdateActiveAgentIndicator();
            UpdateToggleAdaptiveGazeButtonColor();

            if (queuedTasksText != null)
            {
                StringBuilder sb = new StringBuilder();
                string pauseStatus = isPaused ? " [PAUSED]" : "";

                if (activeAgent != null)
                {
                    sb.AppendLine($"Active Agent: {activeAgent.name}{pauseStatus}");
                }
                else
                {
                    sb.AppendLine($"Active Agent: None{pauseStatus}");
                }

                if (taskSystem == null || taskSystem.TaskManagers == null)
                {
                    sb.AppendLine("Queued Tasks: None");
                    queuedTasksText.text = sb.ToString();
                    return;
                }

                bool hasAnyTask = false;

                foreach (var layer in taskSystem.TaskManagers)
                {
                    string layerName = layer.Key;
                    AgentTaskManager taskManager = layer.Value;

                    if (taskManager == null)
                    {
                        continue;
                    }

                    bool hasCurrent = taskManager.CurrentTask != null;
                    bool hasQueued = taskManager.Queue != null && taskManager.Queue.taskQueue.Count > 0;

                    if (!hasCurrent && !hasQueued)
                    {
                        continue;
                    }

                    hasAnyTask = true;
                    sb.AppendLine($"  {layerName}:");

                    if (hasCurrent)
                    {
                        AppendTaskHierarchy(sb, taskManager.CurrentTask, "    ", true);
                    }

                    if (hasQueued)
                    {
                        foreach (var entry in taskManager.Queue.taskQueue)
                        {
                            AppendTaskHierarchy(sb, entry.task, "    ", false);
                        }
                    }
                }

                if (!hasAnyTask)
                {
                    sb.AppendLine("  No active or queued tasks.");
                }

                queuedTasksText.text = sb.ToString();
            }
        }

        private void AppendTaskHierarchy(StringBuilder sb, IAgentTask task, string indent, bool isCurrent)
        {
            if (task == null)
            {
                return;
            }

            string status = isCurrent ? " (Running)" : "";
            sb.AppendLine($"{indent}- {task.GetType().Name}{status}");

            if (task is TaskBundle bundle && bundle.TaskManager != null)
            {
                string subIndent = indent + "    ";
                if (bundle.TaskManager.CurrentTask != null)
                {
                    AppendTaskHierarchy(sb, bundle.TaskManager.CurrentTask, subIndent, true);
                }

                if (bundle.TaskManager.Queue != null)
                {
                    foreach (var subEntry in bundle.TaskManager.Queue.taskQueue)
                    {
                        AppendTaskHierarchy(sb, subEntry.task, subIndent, false);
                    }
                }
            }
        }

        private void HandleInput()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    SwitchAgent();
                    Debug.Log($"[InteractionSampleController] Space pressed - switched active agent to {activeAgent.name}.");
                }
            }

            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                GoToClickedGroundPosition();
            }
        }

        private void GoToClickedGroundPosition()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.gameObject.name == "Ground")
            {
                Debug.Log($"[InteractionSampleController] Right-clicked ground at {hit.point}.");
                if (NavMesh.SamplePosition(hit.point, out NavMeshHit navHit, 1f, NavMesh.AllAreas))
                {
                    taskSystem.Tasks.GoTo(navHit.position);
                }
            }
        }

        private void UpdateActiveAgentIndicator()
        {
            if (activeAgentIndicator == null || activeAgent == null)
            {
                return;
            }

            Vector3 targetPosition = activeAgent.transform.position + indicatorOffset;
            if (indicatorBobbingAmplitude > 0f && indicatorBobbingFrequency > 0f)
            {
                targetPosition.y += Mathf.Sin(Time.time * indicatorBobbingFrequency) * indicatorBobbingAmplitude;
            }

            activeAgentIndicator.transform.position = Vector3.Lerp(
                activeAgentIndicator.transform.position,
                targetPosition,
                Time.deltaTime * indicatorFlySpeed
            );

            activeAgentIndicator.transform.Rotate(Vector3.up, indicatorRotationSpeed * Time.deltaTime, Space.World);
        }

        private void UpdateToggleAdaptiveGazeButtonColor()
        {
            if (toggleGazeButton == null || activeAgent == null)
            {
                return;
            }

            AdaptiveGaze gazeComp = activeAgent.GetComponent<AdaptiveGaze>();
            bool isGazeActive = gazeComp != null && gazeComp.enabled;
            Color targetColor = isGazeActive ? Color.green : Color.red;

            if (toggleGazeButton.image != null)
            {
                toggleGazeButton.image.color = targetColor;
            }

            ColorBlock colors = toggleGazeButton.colors;
            colors.normalColor = targetColor;
            toggleGazeButton.colors = colors;
        }
    }
}
