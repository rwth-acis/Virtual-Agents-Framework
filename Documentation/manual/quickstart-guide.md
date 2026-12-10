# Quickstart Guide

After importing the package, this page is meant to get you going and introduce basic functionality.

> [!TIP]
> Want to explore the framework interactively before building a scene from scratch? Import the **Framework Playground** (`0_FrameworkPlayground`) sample from the Package Manager (see [Samples](#samples) below) and open `FrameworkPlayground.unity`.

## Setting up the scene
1. Have or add a ground to your scene that the agent will walk on, e.g. by right-clicking in the [Hierarchy window](https://docs.unity3d.com/Manual/Hierarchy.html) and selecting ``3D Object > Plane``.
2. In the [Project window](https://docs.unity3d.com/Manual/ProjectView.html), navigate to ``Packages/com.i5.virtualagents/Runtime/Prefabs/`` and drag the ``AgentStandard.prefab`` file into the scene.
3. Add a NavMesh Surface to the scene by right-clicking in the [Hierarchy window](https://docs.unity3d.com/Manual/Hierarchy.html) and selecting ``AI > NavMesh Surface``. 
4. Select the NavMesh Surface and click `Bake` in the [Inspector Window](https://docs.unity3d.com/Manual/UsingTheInspector.html) to create the NavMesh Data. The NavMesh represents where the agent can walk, so this has to be repeated after every change to the possible walking space of the agent.

## Adding Tasks to an Agent
1. Add an empty GameObject to the scene that will function as a controller object.
2. Select the controller object and add a new script. This script will add different tasks to the agent's schedule. We will call it ``ScheduleController``. To start, the script should look like this:

```C#
        using UnityEngine;
        using i5.VirtualAgents;
        using i5.VirtualAgents.ScheduleBasedExecution;
        public class ScheduleController : MonoBehaviour
        {
            // The agent which is controlled by this controller, set in the inspector
            public Agent agent;
            // The taskSystem of the agent
            protected ScheduleBasedTaskSystem taskSystem;

            protected void Start()
            {
                // Get the task system of the agent
                taskSystem = (ScheduleBasedTaskSystem)agent.TaskSystem;

                //Add tasks below
                //...
            }
        }
```

3. To add tasks for the agent multiple TaskActions are available, that can be used like this:
    ```taskSystem.Tasks.GoTo(Vector3.zero);```
This line can be added in the ``Start()`` function to call it once or anywhere else in the script.
With ``GoTo(Vector3.zero)``, a walking Task is added to the agent, that will make the agent walk to the origin of the scene.
To find more explanations of different TaskActions and how tasks work generally see [here](task-system.md#shortcuts).

## Samples
At this point it is recommended to take a look at the samples provided with the package. To access them, follow these steps:
1. In Unity, go to "Window > Package Manager".
2. Make sure that the dropdown menu in the top left of the package manager window is set to "Packages: In Project".
3. Click on the entry for the Virtual Agents Framework in the list.
4. On the right side, expand the samples section.
   Here, you can find a list of available examples.
5. Click the import button to download the samples.
   They are saved in your Assets folder in a folder ``Samples/Virtual Agents Framework/{version}``.
6. Every sample provides one or more documentation objects that explains how the scene and the functions behind that scene work, and also links to recommended manual pages here.

Starting with the interactive playground overview (`0.`) and then going from least to most complex, it is recommended to look at the samples in the following order:

0. Framework Playground (`0_FrameworkPlayground` — interactive all-in-one playground; see [interaction manual](interaction.md#trying-the-framework-playground-sample))
1. Navigation Sample
2. Wait Sample
3. Dynamic Navigation Sample
4. Rotation Sample ([manual page](rotation.md))
5. Audio Sample ([manual page](audio.md))
6. Task Bundle Sample ([manual page](task-bundle.md))
7. Parallel Tasks Sample ([manual page](parallel-tasks.md))
8. Aiming Sample ([manual page](aiming.md))
9. Sitting Sample ([manual page](sitting.md))
10. Adaptive Gaze Sample ([manual page](adaptive-gaze.md))
11. Item Pickup Sample ([manual page](items.md))
12. Multiple Agents Sample
13. Behaviour Tree Samples ([manual page](behaviour-tree.md))

### Framework Playground
If you prefer to explore features together in one scene, **Framework Playground** (`FrameworkPlayground.unity`) provides an interactive playground with:
- A guided 4-step introduction and a **Run Full Sequence** demo showing multi-layer scheduling across interactions, navigation, item pickup and placement, sitting, and desk tasks.
- Direct 3D click-to-interact controls with hover labels (click the ground to walk, objects/chairs/items to interact, sit, or pick up, or an agent to switch control).
- An **Action Playground** (`Interact & Sit`, `Move & Items`, and `Gaze & Queues` tabs) with queue controls (`Pause`, `Abort`, `Clear`) and live <xref:i5.VirtualAgents.ScheduleBasedExecution.TaskActions> C# code hints for every button.
- A live per-layer **Task Queue** inspector displaying running and queued tasks across Animator layers, including nested <xref:i5.VirtualAgents.TaskBundle> hierarchies.

## Alternative to Code
Instead of relying on dedicated code to schedule tasks for the agent, a newer feature allows tasks to be scheduled by creating a behaviour tree through a user-friendly interface. To learn more about this, visit the Behaviour Tree [manual page](behaviour-tree.md).

![Image of Behaviour Tree](~/resources/BehaviourTree.png)

## Customization of Agents
To make the application look more appealing from the beginning custom agent models can be used, see [Adding Own Agent Models and Animations](own-agents.md) for that.
