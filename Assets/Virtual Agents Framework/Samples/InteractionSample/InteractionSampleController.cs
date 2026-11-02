using System;
using System.Text;
using UnityEngine;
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

        [Header("Active Agent Indicator")]
        [Tooltip("A GameObject indicator that hovers/floats above the active agent and flies to the next agent upon switching.")]
        [SerializeField] private GameObject activeAgentIndicator;
        private readonly Vector3 indicatorOffset = new Vector3(0, 2.2f, 0);
        private const float indicatorFlySpeed = 5f;
        private const float indicatorBobbingAmplitude = 0.08f;
        private const float indicatorBobbingFrequency = 2f;
        private const float indicatorRotationSpeed = 90f;

         public bool playAutomatically = true;
        public bool pressButtons = true;

        [Header("UI Buttons")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button goToWaypointButton;
        [SerializeField] private Button interactButton1Button;
        [SerializeField] private Button interactButton2Button;
        [SerializeField] private Button pickUpWaterButton;
        [SerializeField] private Button goToWaypoint2Button;
        [SerializeField] private Button rotateToPlantButton;
        [SerializeField] private Button waterPlantButton;
        [SerializeField] private Button putWaterDownButton;
        [SerializeField] private Button sitOnChairButton;
        [SerializeField] private Button interactKeyboardButton;
        [SerializeField] private Button interactScreenButton;
        [SerializeField] private Button standUpFromChairButton;
        [SerializeField] private Button switchAgentButton;
        [SerializeField] private Text queuedTasksText;

        protected override void Start()
        {
            if (agents != null && agents.Length > 0)
            {
                if (activeAgent == null)
                {
                    activeAgent = agents[0];
                }
                currentAgentIndex = Array.IndexOf(agents, activeAgent);
                if (currentAgentIndex < 0)
                {
                    currentAgentIndex = 0;
                    activeAgent = agents[0];
                }
                agent = activeAgent;
            }
            else if (agent != null)
            {
                agents = new Agent[] { agent };
                activeAgent = agent;
                currentAgentIndex = 0;
            }

            base.Start();

            if (activeAgent != null)
            {
                taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;

                if (activeAgentIndicator != null)
                {
                    activeAgentIndicator.transform.position = activeAgent.transform.position + indicatorOffset;
                }
            }

            if (playAutomatically)
            {
                PlayAutomaticSequence();
            }

            if (startButton != null)
            {
                startButton.onClick.AddListener(PlayAutomaticSequence);
            }
            if (goToWaypointButton != null)
            {
                goToWaypointButton.onClick.AddListener(QueueGoToWaypoint);
            }
            if (interactButton1Button != null)
            {
                interactButton1Button.onClick.AddListener(QueueInteractButton1);
            }
            if (interactButton2Button != null)
            {
                interactButton2Button.onClick.AddListener(QueueInteractButton2);
            }
            if (pickUpWaterButton != null)
            {
                pickUpWaterButton.onClick.AddListener(QueuePickUpWater);
            }
            if (goToWaypoint2Button != null)
            {
                goToWaypoint2Button.onClick.AddListener(QueueGoToWaypoint2);
            }
            if (rotateToPlantButton != null)
            {
                rotateToPlantButton.onClick.AddListener(QueueRotateToPlant);
            }
            if (waterPlantButton != null)
            {
                waterPlantButton.onClick.AddListener(QueueWaterPlant);
            }
            if (putWaterDownButton != null)
            {
                putWaterDownButton.onClick.AddListener(QueuePutWaterDown);
            }
            if (sitOnChairButton != null)
            {
                sitOnChairButton.onClick.AddListener(QueueSitOnChair);
            }
            if (interactKeyboardButton != null)
            {
                interactKeyboardButton.onClick.AddListener(QueueInteractKeyboard);
            }
            if (interactScreenButton != null)
            {
                interactScreenButton.onClick.AddListener(QueueInteractScreen);
            }
            if (standUpFromChairButton != null)
            {
                standUpFromChairButton.onClick.AddListener(QueueStandUpFromChair);
            }
            if (switchAgentButton != null)
            {
                switchAgentButton.onClick.AddListener(SwitchAgent);
            }
        }

        /// <summary>
        /// Plays the full automated sample sequence.
        /// </summary>
        public void PlayAutomaticSequence()
        {
            // 1. Initial walk to waypoint & button interactions (optional)
            AgentBaseTask lastArmTask = null;
            if (pressButtons)
            {
                // Initial walk to waypoint (Base Layer)
                AgentBaseTask walkTask1 = taskSystem.Tasks.GoTo(waypoint);

                // Cross-layer: Left Arm waits for Base Layer movement
                AgentBaseTask taskButton1 = taskSystem.Tasks.Interact(button1);
                taskButton1.WaitFor(walkTask1);

                // Same layer (Left Arm): waitTask automatically follows taskButton1 via FIFO
                AgentBaseTask waitTask = taskSystem.Tasks.WaitForSeconds(0.25f, default, "Left Arm");

                // Cross-layer: Right Arm waits for Left Arm pause
                AgentBaseTask taskButton2 = taskSystem.Tasks.Interact(button2);
                taskButton2.WaitFor(waitTask);

                lastArmTask = taskButton2;
            }

            // 2. Water bottle & plant sequence (All scheduled on Base Layer - FIFO executes sequentially)
            AgentBaseTask itemPick = taskSystem.Tasks.GoToAndPickUp(water);
            if (lastArmTask != null)
            {
                // Cross-layer: Base Layer movement waits for button pressing to complete
                itemPick.WaitFor(lastArmTask);
            }

            taskSystem.Tasks.GoTo(waypoint2);                                  // Walk near plant
            taskSystem.ScheduleTask(new AgentRotationTask(plant.gameObject)); // Rotate to plant
            taskSystem.Tasks.Interact(plant);                                  // Water plant (Base Layer)
            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);               // Put water down
            AgentBaseTask chairTask = taskSystem.Tasks.GoToAndSit(chair);      // Sit on chair

            // 3. Desk interactions (Parallel across layers once seated)
            taskSystem.Tasks.Interact(keyboard).WaitFor(chairTask); // Right Arm waits for sitting
            taskSystem.Tasks.Interact(screen).WaitFor(chairTask);   // Head waits for sitting
        }

        /// <summary>
        /// Queues walking to the initial waypoint.
        /// </summary>
        public void QueueGoToWaypoint()
        {
            taskSystem.Tasks.GoTo(waypoint);
        }

        /// <summary>
        /// Queues pressing button 1.
        /// </summary>
        public void QueueInteractButton1()
        {
            taskSystem.Tasks.Interact(button1);
        }

        /// <summary>
        /// Queues pressing button 2.
        /// </summary>
        public void QueueInteractButton2()
        {
            taskSystem.Tasks.Interact(button2);
        }

        /// <summary>
        /// Queues moving to and picking up the water bottle.
        /// </summary>
        public void QueuePickUpWater()
        {
            taskSystem.Tasks.GoToAndPickUp(water);
        }

        /// <summary>
        /// Queues walking to waypoint 2 near the plant.
        /// </summary>
        public void QueueGoToWaypoint2()
        {
            taskSystem.Tasks.GoTo(waypoint2);
        }

        /// <summary>
        /// Queues rotating towards the plant.
        /// </summary>
        public void QueueRotateToPlant()
        {
            taskSystem.ScheduleTask(new AgentRotationTask(plant.gameObject));
        }

        /// <summary>
        /// Queues interacting with (watering) the plant.
        /// </summary>
        public void QueueWaterPlant()
        {
            taskSystem.Tasks.Interact(plant);
        }

        /// <summary>
        /// Queues moving to and putting the water bottle down on the target.
        /// </summary>
        public void QueuePutWaterDown()
        {
            taskSystem.Tasks.GoToAndPutItemDown(waterPutTarget);
        }

        /// <summary>
        /// Queues moving to and sitting on the chair.
        /// </summary>
        public void QueueSitOnChair()
        {
            taskSystem.Tasks.GoToAndSit(chair);
        }

        /// <summary>
        /// Queues typing/interacting with the keyboard.
        /// </summary>
        public void QueueInteractKeyboard()
        {
            taskSystem.Tasks.Interact(keyboard);
        }

        /// <summary>
        /// Queues looking at/interacting with the screen.
        /// </summary>
        public void QueueInteractScreen()
        {
            taskSystem.Tasks.Interact(screen);
        }
        
        public void QueueStandUpFromChair()
        {
            taskSystem.Tasks.StandUp(chair);
        }

        /// <summary>
        /// Switches the active agent to the next agent in the agents array.
        /// The previous agent retains its tasks, while new tasks will be scheduled on the active agent.
        /// </summary>
        public void SwitchAgent()
        {
            if (agents == null || agents.Length == 0)
            {
                Debug.LogWarning("[InteractionSampleController] Cannot switch agent: agents array is null or empty.");
                return;
            }

            if (activeAgent != null && (currentAgentIndex < 0 || currentAgentIndex >= agents.Length || agents[currentAgentIndex] != activeAgent))
            {
                int foundIndex = Array.IndexOf(agents, activeAgent);
                if (foundIndex >= 0)
                {
                    currentAgentIndex = foundIndex;
                }
            }

            currentAgentIndex = (currentAgentIndex + 1) % agents.Length;
            activeAgent = agents[currentAgentIndex];
            agent = activeAgent;

            if (activeAgent != null)
            {
                taskSystem = activeAgent.TaskSystem as ScheduleBasedTaskSystem;
                if (taskSystem == null)
                {
                    Debug.LogWarning($"[InteractionSampleController] Active agent {activeAgent.name} does not have a ScheduleBasedTaskSystem.");
                }
            }
            else
            {
                taskSystem = null;
                Debug.LogWarning($"[InteractionSampleController] Agent at index {currentAgentIndex} is null.");
            }
        }

        public void Update()
        {
            HandleInput();
            UpdateActiveAgentIndicator();

            if (queuedTasksText != null)
            {
                if (taskSystem == null || taskSystem.TaskManagers == null)
                {
                    queuedTasksText.text = activeAgent != null
                        ? $"Queued Tasks ({activeAgent.name}): None"
                        : "Queued Tasks: None";
                    return;
                }

                StringBuilder sb = new StringBuilder();
                if (activeAgent != null)
                {
                    sb.AppendLine($"Queued Tasks ({activeAgent.name}):");
                }
                else
                {
                    sb.AppendLine("Queued Tasks:");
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
                    sb.Append("  None");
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
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                SwitchAgent();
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
    }
}
