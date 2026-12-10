using System;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using UnityEngine.Rendering;
using UnityEngine.UI;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Examples
{
    /// <summary>
    /// Manages the beginner-friendly tabbed UI, multi-step introduction, live C# code hints,
    /// full-sequence step banner, and per-layer Task Queue inspector for FrameworkPlayground.
    /// </summary>
    public class FrameworkPlaygroundUI : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private FrameworkPlaygroundController controller;
        [SerializeField] private SampleCameraController cameraController;

        [Header("Top Bar")]
        [SerializeField] private Text activeAgentText;
        [SerializeField] private Button switchAgentButton;
        [SerializeField] private Button runSequenceButton;
        [SerializeField] private Button cameraPresetButton;
        [SerializeField] private Text cameraPresetLabel;
        [SerializeField] private Button guideToggleButton;

        [Header("Action Playground Panel")]
        [SerializeField] private GameObject leftPanelBody;
        [SerializeField] private Button toggleLeftPanelButton;
        [SerializeField] private Text toggleLeftPanelLabel;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private ScrollRect tabScrollRect;
        [SerializeField] private LayoutElement tabScrollLayoutElement;
        [SerializeField] private GameObject[] tabPanels;
        [SerializeField] private Text categoryDescriptionText;
        [SerializeField] private Text codeHintText;

        [Header("Action Playground - Queue Controls")]
        [SerializeField] private Button pauseResumeButton;
        [SerializeField] private Text pauseResumeLabel;
        [SerializeField] private Button abortTasksButton;
        [SerializeField] private Button clearQueuesButton;

        [Header("Tab 1 - Interact & Sit")]
        [SerializeField] private Button interactButton1Button;
        [SerializeField] private Button interactButton2Button;
        [SerializeField] private Button waterPlantButton;
        [SerializeField] private Button sitOnChairButton;
        [SerializeField] private Button sitAndKeyboardButton;
        [SerializeField] private Button sitAndScreenButton;
        [SerializeField] private Button interactKeyboardButton;
        [SerializeField] private Button interactScreenButton;
        [SerializeField] private Button standUpFromChairButton;
        [SerializeField] private Button sitOnWheelchairButton;
        [SerializeField] private Button standUpFromWheelchairButton;

        [Header("Tab 2 - Move & Items")]
        [SerializeField] private Button goToWaypointButton;
        [SerializeField] private Button goToWaypoint2Button;
        [SerializeField] private Button goToWaypoint3Button;
        [SerializeField] private Button followAgentButton;
        [SerializeField] private Button rotateToPlantButton;
        [SerializeField] private Button rotateToAgentButton;
        [SerializeField] private Button rotateToCameraButton;
        [SerializeField] private Button putWaterDownButton;
        [SerializeField] private Button pickUpWaterButton;
        [SerializeField] private Button pickUpWaterLeftButton;
        [SerializeField] private Button dropWaterButton;
        [SerializeField] private Button dropAllButton;

        [Header("Tab 3 - Gaze & Queues")]
        [SerializeField] private Button pointTargetButton;
        [SerializeField] private Button pointAgentButton;
        [SerializeField] private Button toggleGazeButton;
        [SerializeField] private Text toggleGazeLabel;
        [SerializeField] private Button waveRightArmButton;
        [SerializeField] private Button waveLeftArmButton;
        [SerializeField] private Button shakeHeadButton;
        [SerializeField] private Button playDialogueButton;
        [SerializeField] private Button playSoundEffectButton;
        [SerializeField] private Button parallelTasksButton;
        [SerializeField] private Button preconditionedBundleButton;
        [SerializeField] private Button urgentInterruptButton;

        [Header("Right Task Queue Panel")]
        [SerializeField] private GameObject rightPanelBody;
        [SerializeField] private Button toggleRightPanelButton;
        [SerializeField] private Text toggleRightPanelLabel;
        [SerializeField] private Text queuedTasksText;

        [Header("Welcome & Sequence Banner")]
        [SerializeField] private GameObject welcomePanel;
        [SerializeField] private Text welcomeTitleText;
        [SerializeField] private Text welcomeBodyText;
        [SerializeField] private Button welcomeBackButton;
        [SerializeField] private Button welcomeSkipButton;
        [SerializeField] private Button welcomeNextButton;
        [SerializeField] private Text welcomeNextLabel;
        [SerializeField] private GameObject sequenceBannerPanel;
        [SerializeField] private Text sequenceBannerText;

        [Header("World Hover Label")]
        [SerializeField] private RectTransform hoverLabelPanel;
        [SerializeField] private Text hoverLabelText;

        private static readonly string[] categoryDescriptions =
        {
            "Use Interactables (buttons, plant, desk) and Chairs with dynamic animations and IK.",
            "Navigate waypoints, follow agents, rotate in place, and pick up or place items.",
            "Point, toggle Adaptive Gaze, play emotes or audio, and test parallel layers or bundles."
        };

        private static readonly string[] introTitles =
        {
            "1/4 • Welcome to Framework Playground",
            "2/4 • Action Playground & Code Hints",
            "3/4 • Live Task Queue (Per Layer)",
            "4/4 • Run Full Sequence & Explore"
        };

        private static readonly string[] introBodies =
        {
            "Explore Virtual Agents Framework behaviors interactively in this 3D scene:\n\n" +
            "  •  Left-Click 3D Scene: Walk to the ground, click objects to interact/sit/pick up, or click an agent to switch.\n" +
            "  •  Right-Drag / Scroll / WASD: Orbit, zoom, and pan the camera.\n" +
            "  •  Space (or Switch Agent): Toggle between AgentBasedOnhuman003 and AgentStandard.\n" +
            "  •  Cam: Overview / Follow: Switch between room overview and agent tracking.",

            "The Action Playground on the left is now open!\n\n" +
            "  •  Switch across 3 tabs: Interact & Sit, Move & Items, and Gaze & Queues.\n" +
            "  •  Click any action button to schedule tasks on the active agent.\n" +
            "  •  Use Pause, Abort, and Clear at the bottom to control execution.\n" +
            "  •  Check Live C# Code Hint to see the exact TaskActions call behind each click.",

            "The Task Queue on the right is now open!\n\n" +
            "  •  Agents run independent tasks concurrently across Animator layers (Base Layer, Left Arm, Right Arm, Head).\n" +
            "  •  Watch running tasks, queued tasks, and nested TaskBundle steps update live.\n" +
            "  •  Click Hide on either side panel anytime if you want an unobstructed view.",

            "You're ready to explore the Framework Playground!\n\n" +
            "  •  Click Run Full Sequence in the top bar to watch a multi-layer demo (buttons, watering can, plant, desk).\n" +
            "  •  Or try individual buttons, Left-Click the ground to walk, and switch agents with Space.\n" +
            "  •  Click ? Guide in the top-right corner anytime to revisit this walkthrough."
        };

        private readonly Color activeTabColor = new Color(0.24f, 0.52f, 0.85f, 1f);
        private readonly Color inactiveTabColor = new Color(0.22f, 0.25f, 0.30f, 1f);
        private readonly Color gazeActiveColor = new Color(0.25f, 0.65f, 0.35f, 1f);
        private readonly Color gazeInactiveColor = new Color(0.68f, 0.28f, 0.28f, 1f);

        private int activeTabIndex;
        private int introStepIndex;
        private bool isLeftPanelOpen;
        private bool isRightPanelOpen;

        private void Awake()
        {
            EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem.GetComponent<BaseInputModule>() == null)
            {
#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER
                eventSystem.gameObject.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private void OnEnable()
        {
            controller.OnActionScheduled += HandleActionScheduled;
            controller.OnSequenceStepChanged += HandleSequenceStepChanged;
            controller.OnAgentSwitched += RefreshHeaderAndStates;
        }

        private void OnDisable()
        {
            controller.OnActionScheduled -= HandleActionScheduled;
            controller.OnSequenceStepChanged -= HandleSequenceStepChanged;
            controller.OnAgentSwitched -= RefreshHeaderAndStates;
        }

        private void Start()
        {
            WireButtons();
            SelectTab(0);
            RefreshHeaderAndStates();

            SetLeftPanelOpen(false);
            SetRightPanelOpen(false);
            sequenceBannerPanel.SetActive(false);
            hoverLabelPanel.gameObject.SetActive(false);
            codeHintText.text = "// Click any action or interact directly with 3D objects";

            if (controller.playAutomatically)
            {
                welcomePanel.SetActive(false);
            }
            else
            {
                OpenIntroduction();
            }
        }

        private void Update()
        {
            HandleWorldInput();
            UpdateAdaptiveGazeDisplay();
            UpdateTaskQueueDisplay();
            UpdateTabScrollHeight();
        }

        private void UpdateTabScrollHeight()
        {
            if (!isLeftPanelOpen)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            float canvasHeight = ((RectTransform)transform).rect.height;
            float contentHeight = LayoutUtility.GetPreferredHeight(tabScrollRect.content) + 16f;
            float maxHeight = Mathf.Max(140f, canvasHeight - 88f - 16f - 348f);
            tabScrollLayoutElement.preferredHeight = Mathf.Min(contentHeight, maxHeight);
            tabScrollLayoutElement.minHeight = tabScrollLayoutElement.preferredHeight;
        }

        private void WireButtons()
        {
            switchAgentButton.onClick.AddListener(controller.SwitchAgent);
            runSequenceButton.onClick.AddListener(RunSequenceFromUI);
            cameraPresetButton.onClick.AddListener(() =>
            {
                cameraController.ToggleFollowAgent();
                RefreshHeaderAndStates();
            });
            guideToggleButton.onClick.AddListener(ToggleIntroduction);

            pauseResumeButton.onClick.AddListener(() =>
            {
                controller.TogglePause();
                RefreshHeaderAndStates();
            });
            abortTasksButton.onClick.AddListener(controller.AbortCurrentTasks);
            clearQueuesButton.onClick.AddListener(controller.ClearAllQueues);

            toggleLeftPanelButton.onClick.AddListener(() => SetLeftPanelOpen(!isLeftPanelOpen));
            toggleRightPanelButton.onClick.AddListener(() => SetRightPanelOpen(!isRightPanelOpen));

            for (int i = 0; i < tabButtons.Length; i++)
            {
                int tabIndex = i;
                tabButtons[i].onClick.AddListener(() => SelectTab(tabIndex));
            }

            interactButton1Button.onClick.AddListener(controller.QueueInteractButton1);
            interactButton2Button.onClick.AddListener(controller.QueueInteractButton2);
            waterPlantButton.onClick.AddListener(controller.QueueWaterPlant);
            sitOnChairButton.onClick.AddListener(controller.QueueSitOnChair);
            sitAndKeyboardButton.onClick.AddListener(controller.QueueSitAndUseKeyboard);
            sitAndScreenButton.onClick.AddListener(controller.QueueSitAndUseScreen);
            interactKeyboardButton.onClick.AddListener(controller.QueueInteractKeyboard);
            interactScreenButton.onClick.AddListener(controller.QueueInteractScreen);
            standUpFromChairButton.onClick.AddListener(controller.QueueStandUpFromChair);
            sitOnWheelchairButton.onClick.AddListener(controller.QueueSitOnWheelchair);
            standUpFromWheelchairButton.onClick.AddListener(controller.QueueStandUpFromWheelchair);

            goToWaypointButton.onClick.AddListener(controller.QueueGoToWaypoint);
            goToWaypoint2Button.onClick.AddListener(controller.QueueGoToWaypoint2);
            goToWaypoint3Button.onClick.AddListener(controller.QueueGoToWaypoint3);
            followAgentButton.onClick.AddListener(controller.QueueFollowOtherAgent);
            rotateToPlantButton.onClick.AddListener(controller.QueueRotateToPlant);
            rotateToAgentButton.onClick.AddListener(controller.QueueRotateToAgent);
            rotateToCameraButton.onClick.AddListener(controller.QueueRotateToCamera);
            putWaterDownButton.onClick.AddListener(controller.QueuePutWaterDown);
            pickUpWaterButton.onClick.AddListener(controller.QueuePickUpWater);
            pickUpWaterLeftButton.onClick.AddListener(controller.QueuePickUpWaterLeft);
            dropWaterButton.onClick.AddListener(controller.QueueDropHeldItem);
            dropAllButton.onClick.AddListener(controller.QueueDropAllItems);

            pointTargetButton.onClick.AddListener(controller.QueuePointAtTarget);
            pointAgentButton.onClick.AddListener(controller.QueuePointAtOtherAgent);
            toggleGazeButton.onClick.AddListener(controller.ToggleAdaptiveGaze);
            waveRightArmButton.onClick.AddListener(controller.QueueWaveRightArm);
            waveLeftArmButton.onClick.AddListener(controller.QueueWaveLeftArm);
            shakeHeadButton.onClick.AddListener(controller.QueueShakeHead);
            playDialogueButton.onClick.AddListener(controller.QueuePlayDialogue);
            playSoundEffectButton.onClick.AddListener(controller.QueuePlaySoundEffect);
            parallelTasksButton.onClick.AddListener(controller.QueueParallelDemonstration);
            preconditionedBundleButton.onClick.AddListener(controller.QueuePreconditionedBundle);
            urgentInterruptButton.onClick.AddListener(controller.QueueUrgentInterrupt);

            welcomeBackButton.onClick.AddListener(() => ShowWelcomeStep(introStepIndex - 1));
            welcomeSkipButton.onClick.AddListener(() => welcomePanel.SetActive(false));
            welcomeNextButton.onClick.AddListener(AdvanceIntroduction);
        }

        private void OpenIntroduction()
        {
            welcomePanel.SetActive(true);
            ShowWelcomeStep(0);
        }

        private void ToggleIntroduction()
        {
            if (welcomePanel.activeSelf)
            {
                welcomePanel.SetActive(false);
            }
            else
            {
                OpenIntroduction();
            }
        }

        private void AdvanceIntroduction()
        {
            if (introStepIndex >= introTitles.Length - 1)
            {
                welcomePanel.SetActive(false);
            }
            else
            {
                ShowWelcomeStep(introStepIndex + 1);
            }
        }

        private void ShowWelcomeStep(int step)
        {
            introStepIndex = Mathf.Clamp(step, 0, introTitles.Length - 1);
            welcomeTitleText.text = introTitles[introStepIndex];
            welcomeBodyText.text = introBodies[introStepIndex];

            // Auto-open Action Playground on Step 2 and Task Queue on Step 3
            if (introStepIndex == 0)
            {
                SetLeftPanelOpen(false);
                SetRightPanelOpen(false);
            }
            else if (introStepIndex == 1)
            {
                SetLeftPanelOpen(true);
                SetRightPanelOpen(false);
            }
            else
            {
                SetLeftPanelOpen(true);
                SetRightPanelOpen(true);
            }

            bool isFirst = introStepIndex == 0;
            bool isLast = introStepIndex == introTitles.Length - 1;
            welcomeBackButton.gameObject.SetActive(!isFirst);
            welcomeSkipButton.gameObject.SetActive(!isLast);
            welcomeNextLabel.text = isLast ? "Start Exploring" : "Next >";
        }

        private void RunSequenceFromUI()
        {
            welcomePanel.SetActive(false);
            SetRightPanelOpen(true);
            controller.RunFullSequence();
        }

        private void SelectTab(int index)
        {
            activeTabIndex = index;
            for (int i = 0; i < tabPanels.Length; i++)
            {
                bool selected = i == activeTabIndex;
                tabPanels[i].SetActive(selected);
                tabButtons[i].image.color = selected ? activeTabColor : inactiveTabColor;
            }
            categoryDescriptionText.text = categoryDescriptions[activeTabIndex];
            tabScrollRect.verticalNormalizedPosition = 1f;
            UpdateTabScrollHeight();
        }

        private void SetLeftPanelOpen(bool open)
        {
            isLeftPanelOpen = open;
            leftPanelBody.SetActive(isLeftPanelOpen);
            toggleLeftPanelLabel.text = isLeftPanelOpen ? "Hide" : "Show";
            UpdateTabScrollHeight();
        }

        private void SetRightPanelOpen(bool open)
        {
            isRightPanelOpen = open;
            rightPanelBody.SetActive(isRightPanelOpen);
            toggleRightPanelLabel.text = isRightPanelOpen ? "Hide" : "Show";
        }

        private void HandleActionScheduled(string description, string codeSnippet)
        {
            codeHintText.text = $"// {description}\n{codeSnippet}";
        }

        private void HandleSequenceStepChanged(string stepMessage)
        {
            bool hasMessage = !string.IsNullOrEmpty(stepMessage);
            sequenceBannerPanel.SetActive(hasMessage);
            if (hasMessage)
            {
                sequenceBannerText.text = stepMessage;
            }
        }

        private void RefreshHeaderAndStates()
        {
            activeAgentText.text = $"Agent: {controller.ActiveAgent.name}";
            pauseResumeLabel.text = controller.IsPaused ? "Resume Agent" : "Pause / Resume Agent";
            cameraPresetLabel.text = cameraController.IsFollowingAgent ? "Cam: Follow" : "Cam: Overview";
        }

        private void HandleWorldInput()
        {
            bool switchAgentPressed = false;
            bool leftClickPressed = false;
            bool hasPointer = false;
            Vector2 pointerPosition = Vector2.zero;

#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                switchAgentPressed = true;
            }

            if (Mouse.current != null)
            {
                hasPointer = true;
                pointerPosition = Mouse.current.position.ReadValue();
                leftClickPressed = Mouse.current.leftButton.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Space))
            {
                switchAgentPressed = true;
            }

            hasPointer = true;
            pointerPosition = Input.mousePosition;
            leftClickPressed = Input.GetMouseButtonDown(0);
#endif

            if (switchAgentPressed)
            {
                controller.SwitchAgent();
            }

            if (!hasPointer || EventSystem.current.IsPointerOverGameObject() || welcomePanel.activeSelf || cameraController.IsOrbiting)
            {
                HideHoverLabel();
                return;
            }

            Ray ray = Camera.main.ScreenPointToRay(pointerPosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                || !TryResolveWorldTarget(hit, out string hoverLabel, out Action clickAction))
            {
                HideHoverLabel();
                return;
            }

            if (!string.IsNullOrEmpty(hoverLabel))
            {
                UpdateHoverLabel(hoverLabel, pointerPosition);
            }
            else
            {
                HideHoverLabel();
            }

            if (leftClickPressed && clickAction != null)
            {
                clickAction.Invoke();
            }
        }

        private bool TryResolveWorldTarget(RaycastHit hit, out string hoverLabel, out Action clickAction)
        {
            Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
            if (interactable != null)
            {
                hoverLabel = GetInteractableHoverLabel(interactable);
                clickAction = () => controller.QueueInteractWith(interactable);
                return true;
            }

            Chair targetChair = hit.collider.GetComponentInParent<Chair>();
            if (targetChair != null)
            {
                if (controller.ActiveAgent.CurrentChair == targetChair)
                {
                    hoverLabel = $"Click to stand up from {targetChair.name}";
                }
                else if (!targetChair.IsAvailable(controller.ActiveAgent))
                {
                    hoverLabel = $"{targetChair.name} (Occupied)";
                }
                else
                {
                    hoverLabel = $"Click to sit on {targetChair.name}";
                }

                clickAction = () => controller.QueueSitOrStand(targetChair);
                return true;
            }

            Item item = hit.collider.GetComponentInParent<Item>();
            if (item != null && item.CanBePickedUp && !item.IsPickedUp)
            {
                hoverLabel = $"Click to pick up {item.name}";
                clickAction = () => controller.QueuePickUpItem(item);
                return true;
            }

            Agent clickedAgent = hit.collider.GetComponentInParent<Agent>();
            if (clickedAgent != null)
            {
                if (clickedAgent == controller.ActiveAgent)
                {
                    hoverLabel = $"{clickedAgent.name} (Active)";
                    clickAction = null;
                }
                else
                {
                    hoverLabel = $"Click to switch to {clickedAgent.name}";
                    clickAction = () => controller.SelectAgent(clickedAgent);
                }
                return true;
            }

            if (hit.collider.gameObject.name == "Ground")
            {
                hoverLabel = null;
                Vector3 hitPoint = hit.point;
                clickAction = () =>
                {
                    if (NavMesh.SamplePosition(hitPoint, out NavMeshHit navHit, 1f, NavMesh.AllAreas))
                    {
                        controller.QueueGoToPosition(navHit.position);
                        SpawnGroundClickDot(navHit.position);
                    }
                };
                return true;
            }

            hoverLabel = null;
            clickAction = null;
            return false;
        }

        private string GetInteractableHoverLabel(Interactable target)
        {
            if (target == controller.button1) return "Click to press Button 1 (Left Arm)";
            if (target == controller.button2) return "Click to press Button 2 (Right Arm, IK)";
            if (target == controller.plant) return "Click to water Plant";
            if (target == controller.keyboard)
            {
                return controller.ActiveAgent.CurrentChair == controller.chair
                    ? "Click to type on Keyboard"
                    : "Click to sit & type on Keyboard";
            }
            if (target == controller.screen)
            {
                return controller.ActiveAgent.CurrentChair == controller.chair
                    ? "Click to look at Screen"
                    : "Click to sit & look at Screen";
            }
            return $"Click to interact with {target.name}";
        }

        private void UpdateHoverLabel(string label, Vector2 screenPosition)
        {
            if (!hoverLabelPanel.gameObject.activeSelf)
            {
                hoverLabelPanel.gameObject.SetActive(true);
            }

            if (hoverLabelText.text != label)
            {
                hoverLabelText.text = label;
                LayoutRebuilder.ForceRebuildLayoutImmediate(hoverLabelPanel);
            }

            RectTransform canvasTransform = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasTransform, screenPosition, null, out Vector2 localPoint);

            Rect canvasRect = canvasTransform.rect;
            Vector2 labelSize = hoverLabelPanel.rect.size;
            float clampedX = Mathf.Clamp(localPoint.x + 16f, canvasRect.xMin + 8f, canvasRect.xMax - labelSize.x - 8f);
            float clampedY = Mathf.Clamp(localPoint.y - 16f, canvasRect.yMin + labelSize.y + 8f, canvasRect.yMax - 8f);
            hoverLabelPanel.anchoredPosition = new Vector2(clampedX, clampedY);
        }

        private void HideHoverLabel()
        {
            if (hoverLabelPanel.gameObject.activeSelf)
            {
                hoverLabelPanel.gameObject.SetActive(false);
            }
        }

        private void SpawnGroundClickDot(Vector3 position)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dot.name = "GroundClickDot";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.position = position + new Vector3(0f, 0.025f, 0f);
            dot.transform.localScale = new Vector3(0.28f, 0.02f, 0.28f);

            Renderer dotRenderer = dot.GetComponent<Renderer>();
            dotRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dotRenderer.material.color = Color.red;

            Destroy(dot, 5f);
        }

        private void UpdateAdaptiveGazeDisplay()
        {
            bool isGazeActive = controller.IsAdaptiveGazeEnabled();
            toggleGazeButton.image.color = isGazeActive ? gazeActiveColor : gazeInactiveColor;
            toggleGazeLabel.text = isGazeActive ? "Adaptive Gaze: ON" : "Adaptive Gaze: OFF";
        }

        private void UpdateTaskQueueDisplay()
        {
            ScheduleBasedTaskSystem taskSystem = controller.CurrentTaskSystem;
            StringBuilder sb = new StringBuilder();
            string pauseTag = controller.IsPaused ? " [PAUSED]" : "";
            sb.AppendLine($"Active: {controller.ActiveAgent.name}{pauseTag}");

            bool hasAnyTask = false;
            foreach (var layer in taskSystem.TaskManagers)
            {
                AgentTaskManager taskManager = layer.Value;
                bool hasCurrent = taskManager.CurrentTask != null;
                bool hasQueued = taskManager.Queue.taskQueue.Count > 0;
                if (!hasCurrent && !hasQueued)
                {
                    continue;
                }

                hasAnyTask = true;
                sb.AppendLine($"  {layer.Key}:");
                if (hasCurrent)
                {
                    AppendTaskHierarchy(sb, taskManager.CurrentTask, "    ", true);
                }
                foreach (var entry in taskManager.Queue.taskQueue)
                {
                    AppendTaskHierarchy(sb, entry.task, "    ", false);
                }
            }

            if (!hasAnyTask)
            {
                sb.AppendLine("  Idle (no active or queued tasks)");
            }

            queuedTasksText.text = sb.ToString();
        }

        private void AppendTaskHierarchy(StringBuilder sb, IAgentTask task, string indent, bool isCurrent)
        {
            string status = isCurrent ? " (Running)" : "";
            sb.AppendLine($"{indent}- {task.GetType().Name}{status}");

            if (task is TaskBundle bundle && bundle.TaskManager != null)
            {
                string subIndent = indent + "    ";
                if (bundle.TaskManager.CurrentTask != null)
                {
                    AppendTaskHierarchy(sb, bundle.TaskManager.CurrentTask, subIndent, true);
                }
                foreach (var subEntry in bundle.TaskManager.Queue.taskQueue)
                {
                    AppendTaskHierarchy(sb, subEntry.task, subIndent, false);
                }
            }
        }
    }
}
