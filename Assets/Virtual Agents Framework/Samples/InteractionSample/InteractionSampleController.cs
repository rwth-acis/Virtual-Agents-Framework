using UnityEngine;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Examples
{
    public class InteractionSampleController : SampleScheduleController
    {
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

        public bool pressButtons = true;

        protected override void Start()
        {
            base.Start();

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
    }
}