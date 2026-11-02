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
        /// Initialize the agent
        /// </summary>
        private void Awake()
        {
            Animator = GetComponent<Animator>();
            // Override the standard animator controller with an override controller to allow dynamic clip overrides without resetting the animator
            if (Animator != null && Animator.runtimeAnimatorController != null)
            {
                if (Animator.runtimeAnimatorController is AnimatorOverrideController existingOverride)
                {
                    OverrideController = existingOverride;
                }
                else
                {
                    OverrideController = new AnimatorOverrideController(Animator.runtimeAnimatorController);
                    Animator.runtimeAnimatorController = OverrideController;
                }
            }
            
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
        /// Update the task system
        /// </summary>
        private void Update()
        {
            TaskSystem.UpdateTaskSystem();
        }
    }
}
