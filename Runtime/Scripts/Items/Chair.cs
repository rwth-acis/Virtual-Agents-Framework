using UnityEngine;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Represents a chair item with seated and standing alignment points.
    /// </summary>
    public class Chair : Item
    {
        /// <summary>
        /// The horizontal distance between the character's feet while seated.
        /// </summary>
        [Header("Chair Properties")]
        [Space]
        [Tooltip("The horizontal distance between the character's feet while seated.")]
        public float distanceBetweenFeet = 0.16f;

        /// <summary>
        /// The position used to align the feet while standing.
        /// </summary>
        [field: Tooltip("The position used to align the feet while standing.")]
        [field: SerializeField]
        public Transform StandingFeetPosition { get; protected set; }

        /// <summary>
        /// The optional position used to align the feet while seated.
        /// Falls back to <see cref="StandingFeetPosition"/> when not assigned.
        /// </summary>
        [Tooltip("The optional position used to align the feet while seated. Falls back to StandingFeetPosition when not assigned.")]
        [SerializeField]
        private Transform seatedFeetPosition;

        /// <summary>
        /// Gets the feet rest position for this chair.
        /// Returns the seated feet position when available, otherwise the standing feet position.
        /// </summary>
        public Transform SeatedFeetPosition
        {
            get => seatedFeetPosition ? seatedFeetPosition : StandingFeetPosition;
            protected set => seatedFeetPosition = value;
        }

        /// <summary>
        /// The position used to align the character's hips while seated.
        /// </summary>
        [field: Tooltip("The position used to align the character's hips while seated.")]
        [field: SerializeField]
        public Transform SeatedHipPosition { get; protected set; }
        
        /// <summary>
        /// Indicates whether this chair has the required alignment points configured.
        /// </summary>
        public bool HasValidConfiguration => StandingFeetPosition != null && SeatedHipPosition != null;

        /// <summary>
        /// Determines whether the agent can move while seated on this chair (e.g. a wheelchair or skateboard).
        /// If false, the agent will automatically stand up before moving.
        /// </summary>
        [field: Tooltip("Determines whether the agent can move while seated on this chair (e.g. a wheelchair or skateboard). If false, the agent will automatically stand up before moving.")]
        [field: SerializeField]
        public bool CanMove { get; set; } = false;

        /// <summary>
        /// Lowercase alias for <see cref="CanMove"/>.
        /// </summary>
        public bool canMove
        {
            get => CanMove;
            set => CanMove = value;
        }

        /// <summary>
        /// Whether this chair should automatically parent to the agent upon sitting down when CanMove is true.
        /// </summary>
        [field: Tooltip("Whether this chair should automatically parent to the agent upon sitting down when CanMove is true.")]
        [field: SerializeField]
        public bool AutoParentToAgent { get; set; } = true;

        /// <summary>
        /// The agent currently seated on this chair, or null if unoccupied.
        /// </summary>
        public Agent CurrentOccupant { get; set; }

        /// <summary>
        /// Indicates whether this chair is currently occupied by an agent.
        /// </summary>
        public bool IsOccupied => CurrentOccupant != null;

        /// <summary>
        /// The agent that has reserved this chair for an upcoming sitting task, or null if unreserved.
        /// </summary>
        public Agent ReservedBy { get; set; }

        /// <summary>
        /// Indicates whether this chair is currently reserved by an agent.
        /// </summary>
        public bool IsReserved => ReservedBy != null;

        /// <summary>
        /// Checks whether this chair is available for the specified agent.
        /// </summary>
        /// <param name="requester">The agent requesting to use the chair.</param>
        /// <returns>True if the chair is not occupied and either unreserved or reserved by the requester.</returns>
        public bool IsAvailable(Agent requester)
        {
            if (IsOccupied && CurrentOccupant != requester)
            {
                return false;
            }
            if (IsReserved && ReservedBy != requester)
            {
                return false;
            }
            return true;
        }
    }
}
