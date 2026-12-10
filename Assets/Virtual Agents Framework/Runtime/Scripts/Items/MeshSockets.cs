using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Collects and advertises the available mesh sockets to other scripts
    /// </summary>
    public class MeshSockets : MonoBehaviour
    {
        public enum SocketId
        {
            RightHand,
            LeftHand,
            RightLowerArm,
            LeftLowerArm,
            LeftUpperArm,
            RightUpperArm,
            RightBack,
            LeftBack,
            HipsFrontLeft,
            HipsFrontRight,
            HipsBackLeft,
            HipsBackRight,
            AdditionalSocket1,
            AdditionalSocket2,
            AdditionalSocket3,
            AdditionalSocket4,
            AdditionalSocket5,
            AdditionalSocket6,
            AdditionalSocket7,
            AdditionalSocket8,
            AdditionalSocket9,
            AdditionalSocket10
        }

        /// <summary>
        /// Define the two bone IK constraints for the arms that is used in the AgentPickUpTask
        /// </summary>
        [field: Tooltip("Defines the two bone IK constraints for the right arm that is used in the AgentPickUpTask.")]
        [field: SerializeField]
        public TwoBoneIKConstraint TwoBoneIKConstraintRightArm { get; set; }

        /// <summary>
        /// Define the two bone IK constraints for the left arm that is used in the AgentPickUpTask
        /// </summary>
        [field: Tooltip("Defines the two bone IK constraints for the left arm that is used in the AgentPickUpTask")]
        [field: SerializeField]
        public TwoBoneIKConstraint TwoBoneIKConstraintLeftArm { get; set; }

        /// <summary>
        /// Defines the multi-parent constraint used to drive the hips during the sitting task.
        /// </summary>
        [field: Tooltip("Defines the multi-parent constraint used to drive the hips during the sitting task.")]
        [field: SerializeField]
        public MultiParentConstraint MultiParentConstraintHip { get; set; }

        /// <summary>
        /// Defines the two bone IK constraint used to position the left leg during the sitting task.
        /// </summary>
        [field: Tooltip("Defines the two bone IK constraint used to position the left leg during the sitting task.")]
        [field: SerializeField]
        public TwoBoneIKConstraint TwoBoneIKConstraintLeftLeg { get; private set; }

        /// <summary>
        /// Defines the two bone IK constraint used to position the right leg during the sitting task.
        /// </summary>
        [field: Tooltip("Defines the two bone IK constraint used to position the right leg during the sitting task.")]
        [field: SerializeField]
        public TwoBoneIKConstraint TwoBoneIKConstraintRightLeg { get; private set; }

        /// <summary>
        /// Defines the multi-aim constraint used to orient the spine during the sitting task.
        /// </summary>
        [field: Tooltip("Defines the multi-aim constraint used to orient the spine during the sitting task.")]
        [field: SerializeField]
        public MultiAimConstraint MultiAimConstraintSpine { get; private set; }

        [Header("Default Body IK Settings")]
        [Tooltip("Maximum distance in meters the hips can drop to get closer to the ground when reaching down.")]
        [Range(0f, 2f)]
        [SerializeField] private float defaultMaxHipDrop = 0.5f;

        [Tooltip("Maximum weight of the Spine Multi-Aim Constraint when bending down towards the ground.")]
        [Range(0f, 1f)]
        [SerializeField] private float defaultMaxSpineWeight = 0.6f;

        [Tooltip("Height threshold above ground (in meters) below which the agent starts adjusting hips and spine.")]
        [Range(0f, 2.5f)]
        [SerializeField] private float defaultGroundReachThreshold = 1.3f;

        [Tooltip("Maximum distance in meters the hips can shift horizontally forward towards distant targets.")]
        [Range(0f, 1f)]
        [SerializeField] private float defaultMaxHipForwardShift = 0.25f;

        [Tooltip("Maximum distance in meters the hips can shift backward (counterbalance) for close, low targets.")]
        [Range(0f, 1f)]
        [SerializeField] private float defaultMaxHipBackwardShift = 0.15f;

        [Tooltip("Horizontal distance from the agent within which the arm can reach without requiring torso leaning.")]
        [Range(0.05f, 1.5f)]
        [SerializeField] private float defaultComfortableArmReach = 0.5f;

        [Tooltip("Maximum vertical elevation of the reach trajectory arc for horizontal clearance.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float defaultMaxArcHeight = 0.12f;

        public float DefaultMaxHipDrop
        {
            get => defaultMaxHipDrop;
            set => defaultMaxHipDrop = Mathf.Max(0f, value);
        }

        public float DefaultMaxSpineWeight
        {
            get => defaultMaxSpineWeight;
            set => defaultMaxSpineWeight = Mathf.Clamp01(value);
        }

        public float DefaultGroundReachThreshold
        {
            get => defaultGroundReachThreshold;
            set => defaultGroundReachThreshold = Mathf.Max(0f, value);
        }

        public float DefaultMaxHipForwardShift
        {
            get => defaultMaxHipForwardShift;
            set => defaultMaxHipForwardShift = Mathf.Max(0f, value);
        }

        public float DefaultMaxHipBackwardShift
        {
            get => defaultMaxHipBackwardShift;
            set => defaultMaxHipBackwardShift = Mathf.Max(0f, value);
        }

        public float DefaultComfortableArmReach
        {
            get => defaultComfortableArmReach;
            set => defaultComfortableArmReach = Mathf.Max(0.01f, value);
        }

        public float DefaultMaxArcHeight
        {
            get => defaultMaxArcHeight;
            set => defaultMaxArcHeight = Mathf.Max(0f, value);
        }

        private Dictionary<SocketId, MeshSocket> socketMap = new();

        private Dictionary<Item, SocketId> itemSocketMap = new();

        /// <summary>
        /// Returns all items currently attached to sockets and their corresponding socket IDs.
        /// </summary>
        public IReadOnlyDictionary<Item, SocketId> ItemSocketMap => itemSocketMap;

        private void Awake()
        {
            InitializeSocketMap();
        }

        private void OnValidate()
        {
            defaultMaxHipDrop = Mathf.Max(0f, defaultMaxHipDrop);
            defaultMaxSpineWeight = Mathf.Clamp01(defaultMaxSpineWeight);
            defaultGroundReachThreshold = Mathf.Max(0f, defaultGroundReachThreshold);
            defaultMaxHipForwardShift = Mathf.Max(0f, defaultMaxHipForwardShift);
            defaultMaxHipBackwardShift = Mathf.Max(0f, defaultMaxHipBackwardShift);
            defaultComfortableArmReach = Mathf.Max(0.01f, defaultComfortableArmReach);
            defaultMaxArcHeight = Mathf.Max(0f, defaultMaxArcHeight);
        }

        // Initializes the component and collects the MeshSockets
        private void Start()
        {
            InitializeSocketMap();
        }

        /// <summary>
        /// Collects all MeshSocket child components on the agent and maps them by socket ID.
        /// </summary>
        public void InitializeSocketMap()
        {
            if (socketMap.Count > 0)
            {
                return;
            }

            MeshSocket[] sockets = GetComponentsInChildren<MeshSocket>();
            foreach (MeshSocket socket in sockets)
            {
                //Check if the socket is already in the map
                if (socketMap.ContainsKey(socket.SocketId))
                {
                    Debug.LogError("Socket with ID " + socket.SocketId + " is defined multiple times in the agent.");
                }

                socketMap[socket.SocketId] = socket;
            }
        }

        /// <summary>
        /// Checks if the specified item is attached to any socket on this agent.
        /// </summary>
        /// <param name="item">The item to check</param>
        /// <param name="socketId">The socket ID where the item is attached, if found</param>
        /// <returns>True if the item is currently attached; otherwise false</returns>
        public bool TryGetSocket(Item item, out SocketId socketId)
        {
            if (item != null && itemSocketMap.TryGetValue(item, out socketId))
            {
                return true;
            }
            socketId = default;
            return false;
        }

        /// <summary>
        /// Attempts to find any item currently attached to the agent.
        /// Prioritizes hand sockets (RightHand then LeftHand) before checking any other sockets.
        /// </summary>
        /// <param name="item">The attached item found</param>
        /// <param name="socketId">The socket ID where the item is attached</param>
        /// <returns>True if any item is currently attached; otherwise false</returns>
        public bool TryGetAnyAttachedItem(out Item item, out SocketId socketId)
        {
            // First check for items attached to the hands
            foreach (var kvp in itemSocketMap)
            {
                if (kvp.Key != null && (kvp.Value == SocketId.RightHand || kvp.Value == SocketId.LeftHand))
                {
                    item = kvp.Key;
                    socketId = kvp.Value;
                    return true;
                }
            }

            // Fallback to any attached item
            foreach (var kvp in itemSocketMap)
            {
                if (kvp.Key != null)
                {
                    item = kvp.Key;
                    socketId = kvp.Value;
                    return true;
                }
            }

            item = null;
            socketId = default;
            return false;
        }

        /// <summary>
        /// Attaches an item to the socket with the given ID
        /// </summary>
        /// <param name="item">The item to attach</param>
        /// <param name="socketId">The ID by which the socket can be found</param>
        public void Attach(Item item, SocketId socketId)
        {
            if (item == null)
            {
                Debug.LogWarning($"[MeshSockets] Cannot attach null item to socket {socketId}.", this);
                return;
            }

            if (socketMap.TryGetValue(socketId, out MeshSocket targetSocket) && targetSocket != null)
            {
                // Detach from any previous holder or socket before re-attaching
                MeshSockets previousSockets = item.GetComponentInParent<MeshSockets>();
                if (previousSockets != null)
                {
                    previousSockets.Detach(item);
                }
                else if (itemSocketMap.ContainsKey(item))
                {
                    Detach(item);
                }

                // Attach the item to the socket
                targetSocket.Attach(item);
                // Add the item to the itemSocketMap, this is needed because the socketID can have multiple Items attached to it
                itemSocketMap[item] = socketId;
                item.IsPickedUp = true;
            }
            else
            {
                Debug.LogError("Socket with ID " + socketId + " not found or is null.");
            }
        }

        /// <summary>
        /// Detaches an item from its socket
        /// </summary>
        /// <param name="item">The item to detach</param>
        public void Detach(Item item)
        {
            if (item == null || !itemSocketMap.TryGetValue(item, out SocketId socketId))
            {
                return;
            }

            // Null check
            if (socketMap.ContainsKey(socketId) && socketMap[socketId] != null)
            {
                // Detach the item from the socket
                socketMap[socketId].Detach(item);
                // Remove the item from the itemSocketMap
                itemSocketMap.Remove(item);
            }
            else
            {
                Debug.LogError("Socket with ID " + socketId + " not found or is null.");
            }
        }

        /// <summary>
        /// Verifies that the requested IK and rig constraints are properly assigned.
        /// </summary>
        /// <param name="armConstraint">If true, validates both arm two-bone IK constraints and their targets.</param>
        /// <param name="legConstraint">If true, validates both leg two-bone IK constraints and their targets.</param>
        /// <param name="hipAndSpineConstraint">If true, validates the hip multi-parent and spine multi-aim constraints.</param>
        /// <returns>True if all enabled checks pass; otherwise, false.</returns>
        public bool VerifySetUpOfAllConstraints(bool armConstraint = true, bool legConstraint = true, bool hipAndSpineConstraint = true)
        {
            bool result = true;
            if (armConstraint)
            {
                result &= VerifySetUpOfArmConstraints();
            }

            if (legConstraint)
            {
                result &= VerifySetUpOfLegConstraints();
            }

            if (hipAndSpineConstraint)
            {
                result &= VerifySetUpOfHipAndSpineConstraint();
            }

            return result;
        }

        private bool VerifySetUpOfArmConstraints()
        {
            return TwoBoneIKConstraintRightArm &&
                   TwoBoneIKConstraintRightArm.data.target &&
                   TwoBoneIKConstraintLeftArm &&
                   TwoBoneIKConstraintLeftArm.data.target;
        }

        private bool VerifySetUpOfLegConstraints()
        {
            return TwoBoneIKConstraintRightLeg &&
                   TwoBoneIKConstraintRightLeg.data.target &&
                   TwoBoneIKConstraintLeftLeg &&
                   TwoBoneIKConstraintLeftLeg.data.target;
        }

        private bool VerifySetUpOfHipAndSpineConstraint()
        {
            return MultiParentConstraintHip &&
                   MultiParentConstraintHip.data.sourceObjects.Count > 0 &&
                   MultiParentConstraintHip.data.sourceObjects.GetTransform(0) &&
                   MultiAimConstraintSpine;
        }
    }
}