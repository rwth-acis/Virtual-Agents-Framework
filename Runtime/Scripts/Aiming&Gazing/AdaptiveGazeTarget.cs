using System.Collections.Generic;
using UnityEngine;

namespace i5.VirtualAgents
{
	public class AdaptiveGazeTarget : MonoBehaviour
    {
        /// <summary>
        /// Central registry of all currently active gaze targets in the loaded scene(s).
        /// </summary>
        public static readonly HashSet<AdaptiveGazeTarget> ActiveTargets = new();

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            ActiveTargets.Clear();
        }
#endif

        /// <summary>
        /// The category of this gaze target (e.g. 'Default', 'Item', 'Agent').
        /// </summary>
        [Tooltip("The category of this gaze target (e.g. 'Default', 'Item', 'Agent').")]
        [SerializeField] private string gazeCategory = "Default";

        /// <summary>
        /// Gets or sets the category of this gaze target.
        /// </summary>
        public string GazeCategory
        {
            get => gazeCategory;
            set => gazeCategory = value;
        }

        /// <summary>
        /// The importance of the item for the agent. The higher the value, the more likely it is the agent to look at it. Increases during runtime resets novelty for the agent
        /// </summary>
        [Range(1f, 10f)]
        public float importance = 1f;

        /// <summary>
        /// Can be used to switch the object's perceivability off. This is de/activated by the item component, when the item is dropped/picked up.
        /// </summary>
        public bool canCurrentlyBeLookedAt = true;

        /// <summary>
        /// Optional object to which the gaze should be directed. If not set, this object's transform is used.
        /// </summary>
        [Tooltip("Optional object to which the gaze should be directed. If not set, this object's transform is used.")]
        public Transform targetObject;

        /// <summary>
        /// The transform to which the gaze is directed. Returns targetObject if set, otherwise this object's transform.
        /// </summary>
        public Transform Target => targetObject != null ? targetObject : transform;

        private void OnEnable()
        {
            ActiveTargets.Add(this);
        }

        private void OnDisable()
        {
            ActiveTargets.Remove(this);
        }
    }
}
