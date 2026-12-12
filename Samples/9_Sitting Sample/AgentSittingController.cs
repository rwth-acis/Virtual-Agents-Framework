using i5.VirtualAgents;
using i5.VirtualAgents.AgentTasks;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace i5.VirtualAgents.Examples
{
    /// <summary>
    /// Demonstrates different sitting behaviors using the Virtual Agents Framework.
    /// This includes sitting/standing on static chairs, stools, and interacting with mobile seats
    /// (wheelchair and skateboard) which automatically parent to the agent via AutoParentToAgent,
    /// move with the agent when CanMove is true, and automatically stand up when CanMove is false.
    /// </summary>
    public class AgentSittingController : SampleScheduleController
    {
        /// <summary>
        /// The static chair used in the first example for explicit sitting and standing tasks.
        /// </summary>
        [Tooltip("The static chair used in the first example for explicit sitting and standing tasks.")]
        [SerializeField]
        private Chair chair;

        /// <summary>
        /// The stool used in the second example to demonstrate sitting on stationary seats.
        /// </summary>
        [Tooltip("The stool used in the second example to demonstrate sitting on stationary seats.")]
        [SerializeField]
        private Chair stool;

        /// <summary>
        /// The wheelchair used in the third example to show how a mobile seat moves with the agent.
        /// </summary>
        [Tooltip("The wheelchair used in the third example to show how a mobile seat moves with the agent.")]
        [SerializeField]
        private Chair wheelchair;

        /// <summary>
        /// The NavMeshSurface baked for the wheelchair agent type.
        /// </summary>
        [Tooltip("The NavMeshSurface baked for the wheelchair agent type.")]
        [SerializeField]
        private NavMeshSurface wheelchairNavMeshSurface;

        /// <summary>
        /// The skateboard used in the fourth example to show altering agent movement properties while on a moving seat.
        /// </summary>
        [Tooltip("The skateboard used in the fourth example to show altering agent movement properties while on a moving seat.")]
        [SerializeField]
        private Chair skateboard;

        /// <summary>
        /// The item to be picked up by the agent while riding the skateboard.
        /// </summary>
        [Tooltip("The item to be picked up by the agent while riding the skateboard.")]
        [SerializeField]
        private Item item;

        /// <summary>
        /// The target waypoint the agent travels to while seated in the wheelchair.
        /// </summary>
        [Tooltip("The target waypoint the agent travels to while seated in the wheelchair.")]
        [SerializeField]
        private Transform waypoint1;

        /// <summary>
        /// The target waypoint the agent travels to while riding the skateboard.
        /// </summary>
        [Tooltip("The target waypoint the agent travels to while riding the skateboard.")]
        [SerializeField]
        private Transform waypoint2;
        
        /// <summary>
        /// The target waypoint the agent goes to after leaving the skateboard.
        /// </summary>
        [Tooltip("The target waypoint the agent goes to after leaving the skateboard.")]
        [SerializeField]
        private Transform waypoint3;
        
        /// <summary>
        /// Whether the agent should sit on the chair and stool as part of this example.
        /// </summary>
        [Tooltip("Whether the agent should sit on the chair and stool as part of this example.")]
        [SerializeField]
        private bool sitOnChairs = true;
        [Tooltip("Whether the agent should sit on the wheelchair as part of this example.")]
        [SerializeField]
        private bool sitOnWheelchair = true;
        [Tooltip("Whether the agent should sit on the skateboard as part of this example.")]
        [SerializeField]
        private bool sitOnSkateboard = true;

        // Store values to restore the NavMeshAgent's original parameters after riding the wheelchair or skateboard.
        private int originalAgentTypeId;
        private float originalSpeed;
        private float originalAngularSpeed;
        private float originalAcceleration;
        private float originalStoppingDistance;

        protected override void Start()
        {
            base.Start();
            NavMeshAgent navMeshAgent = agent.GetComponent<NavMeshAgent>();

            if (sitOnChairs)
            {
                // First example: Go to and sit on a chair, wait for 3 seconds, and then stand up using parameterless StandUp().
                taskSystem.Tasks.GoToAndSit(chair);
                taskSystem.Tasks.WaitForSeconds(3);
                taskSystem.Tasks.StandUp();

                // Second example: Go to and sit on a stool, wait for 3 seconds, and then stand up.
                taskSystem.Tasks.GoToAndSit(stool);
                taskSystem.Tasks.WaitForSeconds(3);
                taskSystem.Tasks.StandUp();
            }

            if (sitOnWheelchair)
            {
                // Third example: Sit on a wheelchair, move to waypoint 1 while riding it (because CanMove is true), and then stand up.
                AgentBaseTask wheelChairTask = taskSystem.Tasks.GoToAndSit(wheelchair);

                // Once seated, the wheelchair is automatically parented to the agent via AutoParentToAgent.
                // Connect the tire animation script to the agent's NavMeshAgent, disable obstacle,
                // and switch the NavMeshAgent's agentTypeID to match the wheelchair NavMeshSurface (which has a larger radius).
                wheelChairTask.OnTaskFinished += () =>
                {
                    if (wheelChairTask.State != TaskState.Success) return;
                    wheelchair.GetComponent<TireAnimation>().agent = agent.GetComponent<NavMeshAgent>();
                    wheelchair.GetComponent<NavMeshObstacle>().enabled = false;
                    if (navMeshAgent.agentTypeID != wheelchairNavMeshSurface.agentTypeID)
                    {
                        originalAgentTypeId = navMeshAgent.agentTypeID;
                        navMeshAgent.agentTypeID = wheelchairNavMeshSurface.agentTypeID;
                    }
                };

                // Instruct the agent to move to the first waypoint (the agent remains seated and the wheelchair moves along).
                taskSystem.Tasks.GoTo(waypoint1);

                // Stand up from/leave the wheelchair once the destination is reached.
                AgentBaseTask wheelChairTaskEnd = taskSystem.Tasks.StandUp();

                // Once stood up, the wheelchair is automatically deparented via AutoParentToAgent.
                // Stop animating its tires, re-enable obstacle, and restore the agent's original NavMesh agentTypeID.
                wheelChairTaskEnd.OnTaskFinished += () =>
                {
                    if (wheelChairTaskEnd.State != TaskState.Success) return;
                    wheelchair.GetComponent<TireAnimation>().agent = null;
                    wheelchair.GetComponent<NavMeshObstacle>().enabled = true;
                    navMeshAgent.agentTypeID = originalAgentTypeId;
                };
            }

            if (sitOnSkateboard)
            {
                // Fourth example: Ride a skateboard to pick up an item, travel to waypoint 2, and then leave the skateboard.
                AgentBaseTask skateBoardTask = taskSystem.Tasks.GoToAndSit(skateboard);
            
                // Once seated, the skateboard is automatically parented via AutoParentToAgent.
                // Set up tire animation and adjust agent velocity/rotation parameters for skateboarding dynamics.
                skateBoardTask.OnTaskFinished += () =>
                {
                    if (skateBoardTask.State != TaskState.Success) return;
                    skateboard.GetComponent<TireAnimation>().agent = agent.GetComponent<NavMeshAgent>();
                
                    originalSpeed = navMeshAgent.speed;
                    originalAngularSpeed = navMeshAgent.angularSpeed;
                    originalAcceleration = navMeshAgent.acceleration;
                    originalStoppingDistance = navMeshAgent.stoppingDistance;
                    skateboard.GetComponent<NavMeshObstacle>().enabled = false;

                    navMeshAgent.speed = 4; // Increase speed
                    navMeshAgent.angularSpeed = 80; // Decrease turning speed
                    navMeshAgent.acceleration = 80; // Increase acceleration
                    navMeshAgent.stoppingDistance = 0.5f;
                };
            
                // Pick up the item while riding.
                taskSystem.Tasks.GoToAndPickUp(item.gameObject);
            
                // Go to the second waypoint on the skateboard.
                taskSystem.Tasks.GoTo(waypoint2);
            
                // Stand up from/leave the skateboard.
                AgentBaseTask skateBoardTaskEnd = taskSystem.Tasks.StandUp();
            
                // Once stepped off, the skateboard is automatically deparented via AutoParentToAgent.
                // Disable tire animation, enable obstacle, and revert NavMeshAgent parameters.
                skateBoardTaskEnd.OnTaskFinished += () =>
                {
                    if (skateBoardTaskEnd.State != TaskState.Success) return;
                    skateboard.GetComponent<TireAnimation>().agent = null;
                    skateboard.GetComponent<NavMeshObstacle>().enabled = true;
                
                    navMeshAgent.speed = originalSpeed;
                    navMeshAgent.angularSpeed = originalAngularSpeed;
                    navMeshAgent.acceleration = originalAcceleration;
                    navMeshAgent.stoppingDistance = originalStoppingDistance;
                };
                
                // Go away from the skateboard
                taskSystem.Tasks.GoTo(waypoint3);
            }
        }
    }
}
