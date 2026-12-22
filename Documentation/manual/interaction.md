# Interaction

The framework allows agents to interact with environment objects (like wall-mounted buttons, computer screens, plants, or light switches) in the background. This is handled using the <xref:i5.VirtualAgents.Interactable> component and the <xref:i5.VirtualAgents.AgentTasks.AgentInteractionTask>.

The interaction task uses `AnimatorOverrideController` to dynamically swap the interaction animation clip at runtime without requiring any modifications to the agent's main Animator Controller.

---

## The `Interactable` Component

The easiest way to define an interactive object in the scene is by adding the **Interactable** component to it.

### Parameters:
1. **Interaction Target**: The precise `Transform` that the agent's hand or head should target during the interaction (defaults to the object itself if left empty).
2. **Interaction Clip**: The `AnimationClip` to play (e.g., button pressing, typing, looking/gazing).
3. **Layer Name**: The Animator controller layer to play the animation on (typically `"Right Arm"`, `"Left Arm"`, or `"Head"`).
4. **IK Mode**:
   - `None`: Play the animation clip without any IK targeting.
   - `Reach`: Smoothly move the agent's hand to touch the `Interaction Target` and return. Supports multi-constraint full-body IK (spine bending, hip crouching/leaning, leg pinning, and arc clearance) or lightweight arm-only IK.
   - `LookAt`: Align/aim the body part (using `AimAt` or adaptive gaze) to point at the target.
5. **Use Body IK**: When using `Reach` mode, controls whether to engage full-body IK (spine bending, hip drop/counterbalance, leg pinning). Enabled by default. When unchecked, only the arm constraint is used.
6. **Override Body IK**: Optionally override default arc clearance height (`Custom Arc Height`) or spine aim weight (`Custom Spine Weight`) for confined or obstacle-dense spaces.
7. **Duration**: The total time of the interaction in seconds.
8. **Animation Speed**: The speed of the reaching/touching transitions.
9. **Approach Position**: Optional `Transform` where the agent should stand when navigating to the interactable via <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndInteract*>.
10. **On Interaction Started / Contact / Ended**: UnityEvents triggered when the agent begins, reaches peak contact, or finishes the interaction (useful for activating screens, playing sounds, turning on lights, etc.).

---

## Usage

You can trigger interactions in code either by passing the `Interactable` component directly, or by passing explicit parameters. Use <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.GoToAndInteract*> to have the agent walk to the interactable (or its `ApproachPosition`), rotate towards it, and interact, or <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions.Interact*> if the agent is already in position.

### 1. Using the `Interactable` Component (Recommended)
Add the <xref:i5.VirtualAgents.Interactable> component to your scene object, configure it in the Inspector, and trigger it via <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions>:

```csharp
using i5.VirtualAgents;
using i5.VirtualAgents.ScheduleBasedExecution;
using UnityEngine;

public class InteractionTrigger : MonoBehaviour
{
    [SerializeField] private ScheduleBasedTaskSystem taskSystem;
    [SerializeField] private Interactable buttonInteractable;

    private void Start()
    {
        // Agent walks to the button (or its ApproachPosition), turns towards it, and interacts with it
        taskSystem.Tasks.GoToAndInteract(buttonInteractable);

        // Or interact directly if the agent is already in reach:
        // taskSystem.Tasks.Interact(buttonInteractable);
    }
}
```

### 2. Using Explicit Parameters
You can also construct the task programmatically using custom animations and targets without an `Interactable` component:

```csharp
AnimationClip buttonPressClip; // Reference to your animation clip
GameObject screenObject;      // Screen target to point/look at

// Schedule using TaskActions:
taskSystem.Tasks.Interact(buttonPressClip, screenObject, InteractionIKMode.Reach, "Right Arm", duration: 3.0f);

// Or walk to the target, rotate towards it, and then interact:
taskSystem.Tasks.GoToAndInteract(buttonPressClip, screenObject, InteractionIKMode.Reach, "Right Arm", duration: 3.0f);
```

---

## How It Works (Dynamic Animations)

To avoid modifying the Animator Controller for every new animation clip, <xref:i5.VirtualAgents.AgentTasks.AgentInteractionTask> uses Unity's **`AnimatorOverrideController`**:

1. At runtime, the task wraps the agent's runtime controller in an override controller.
2. It overrides the default placeholder clip assigned to the target layer (e.g., `"LeftPlaceholder"` for the Left Arm layer, `"RightPlaceholder"` for the Right Arm layer, etc.) with the custom `InteractionClip` provided by the task or the `Interactable` component.
3. It blends into the state via `animator.CrossFadeInFixedTime(StateName, 0.25f, layerIndex)` (deferring if the layer is currently in transition).
4. When the task finishes or gets aborted, it automatically blends back into `Idle` using `CrossFade` while maintaining other concurrent layer animations.

---

## Trying the Framework Playground Sample

To explore interactions and other framework features in action, import the **Framework Playground** sample from Unity's Package Manager (`Window > Package Manager > Virtual Agents Framework > Samples`) and open `FrameworkPlayground.unity`.

The sample is set up as a beginner-friendly interactive playground:
1. **Multi-Step Introduction & Full Sequence**: Press Play to step through a guided 4-step introduction that automatically reveals the **Action Playground** and **Task Queue** as they are introduced, and click **Run Full Sequence** in the top bar to watch an agent press buttons, pick up a watering can, water a plant, sit at a desk, and use a keyboard and screen.
2. **Action Playground & Live Code Hints**: Switch between the `Interact & Sit`, `Move & Items`, and `Gaze & Queues` tabs, control execution with `Pause`, `Abort`, and `Clear`, and inspect the corresponding <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions> C# snippet as you click.
3. **Live Task Queue**: Monitor active and queued tasks across every Animator layer (including nested <xref:i5.VirtualAgents.TaskBundle> hierarchies) on the right panel.
4. **Interactive Controls**: Left-click the ground to send the active agent to any NavMesh position, press `Space` to switch agents, and right-drag/scroll/use `WASD` to orbit, zoom, and pan the camera.
