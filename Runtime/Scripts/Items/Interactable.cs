using UnityEngine;
using UnityEngine.Events;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Defines the IK mode used during agent interaction.
    /// </summary>
    public enum InteractionIKMode
    {
        None,   // No IK targeting, play animation only
        Reach,  // Reach/Touch using TwoBoneIKConstraint (for arms)
        LookAt  // Look/Point using AimAt/gaze
    }

    /// <summary>
    /// Represents an object in the scene that an agent can interact with.
    /// </summary>
    [AddComponentMenu("Virtual Agents/Interactable")]
    public class Interactable : MonoBehaviour
    {
        [Tooltip("The default animation clip for this interaction.")]
        [SerializeField] private AnimationClip interactionClip;

        [Tooltip("The Animator layer to play the animation on.")]
        [SerializeField] private string layerName = "Right Arm";

        [Tooltip("The default duration of the interaction in seconds.")]
        [SerializeField] private float duration = 2.0f;

        [Tooltip("The default speed of the IK reach/touch transition.")]
        [SerializeField] private float animationSpeed = 2.0f;

        [Tooltip("The default IK mode for this interaction.")]
        [SerializeField] private InteractionIKMode ikMode = InteractionIKMode.Reach;

        [Tooltip("Optional position where the agent should stand to interact with this object.")]
        [SerializeField] private Transform approachPosition;

        [Space(3)]
        [Header("IK-Mode Reach Settings")]
        [Tooltip("The precise position/rotation that the agent's hand/head should target during interaction.")]
        [SerializeField] private Transform interactionTarget;
        [Tooltip("The maximum IK weight applied during the interaction (0 to 1).")]
        [Range(0f, 1f)]
        [SerializeField] private float maxWeight = 0.5f;
        [Tooltip("Optional humanoid bone on the agent to use as the IK tip/touch point during Reach (e.g., RightIndexDistal). If set to LastBone, uses touchBoneName, touchBone, or the default arm tip.")]
        [SerializeField] private HumanBodyBones touchHumanBone = HumanBodyBones.LastBone;

        [Tooltip("Optional bone name on the agent hierarchy to use as the IK tip/touch point.")]
        [SerializeField] private string touchBoneName;

        [Tooltip("Optional direct Transform reference to use as the touch bone.")]
        [SerializeField] private Transform touchBone;

        public Transform InteractionTarget => interactionTarget != null ? interactionTarget : transform;
        public AnimationClip InteractionClip { get => interactionClip; set => interactionClip = value; }
        public string LayerName { get => layerName; set => layerName = value; }
        public InteractionIKMode IkMode { get => ikMode; set => ikMode = value; }
        public float Duration { get => duration; set => duration = Mathf.Max(0f, value); }
        public float AnimationSpeed { get => animationSpeed; set => animationSpeed = Mathf.Max(0.01f, value); }
        public float MaxWeight { get => maxWeight; set => maxWeight = Mathf.Clamp01(value); }
        public HumanBodyBones TouchHumanBone => touchHumanBone;
        public string TouchBoneName => touchBoneName;
        public Transform TouchBone => touchBone;
        public Transform ApproachPosition { get => approachPosition; set => approachPosition = value; }

        [Space(3)]
        [Header("Body IK Settings")]
        [Tooltip("Whether to use full-body IK (spine bending, hip drop/lean, and leg pinning) during Reach mode. If false, only arm IK is used.")]
        [SerializeField] private bool useBodyIK = true;

        [Tooltip("Whether this interactable overrides the agent's default body IK parameters (e.g., custom arc height or spine bending).")]
        [SerializeField] private bool overrideBodyIK = false;

        [Tooltip("Custom vertical arc clearance height for reaching towards this interactable.")]
        [SerializeField] private float customArcHeight = 0.12f;

        [Tooltip("Custom spine bending weight for reaching towards this interactable.")]
        [Range(0f, 1f)]
        [SerializeField] private float customSpineWeight = 0.6f;

        public bool UseBodyIK
        {
            get => useBodyIK;
            set => useBodyIK = value;
        }

        public bool OverrideBodyIK
        {
            get => overrideBodyIK;
            set => overrideBodyIK = value;
        }

        public float CustomArcHeight
        {
            get => customArcHeight;
            set => customArcHeight = Mathf.Max(0f, value);
        }

        public float CustomSpineWeight
        {
            get => customSpineWeight;
            set => customSpineWeight = Mathf.Clamp01(value);
        }


        [Space(3)]
        [Header("Events")]
        /// <summary>
        /// Triggered when the agent starts interacting with this object.
        /// </summary>
        public UnityEvent OnInteractionStarted = new();

        /// <summary>
        /// Triggered when the agent reaches peak touch / contact with this object.
        /// </summary>
        public UnityEvent OnInteractionContact = new();

        /// <summary>
        /// Triggered when the agent finishes interacting with this object.
        /// </summary>
        public UnityEvent OnInteractionEnded = new();

        private void Start()
        {
            if (interactionTarget == null)
            {
                interactionTarget = transform;
            }
        }
    }
}
