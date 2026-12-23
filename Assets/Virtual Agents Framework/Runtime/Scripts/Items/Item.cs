using UnityEngine;
using UnityEngine.Events;

namespace i5.VirtualAgents
{
	/// <summary>
	/// Represents an item which can be picked up by an agent
	/// </summary>
	public class Item : MonoBehaviour
	{
		private bool isPickedUp = false;

		public bool IsPickedUp
		{
			get => isPickedUp;
			set
			{
				bool wasPickedUp = isPickedUp;
				isPickedUp = value;

				if (adaptiveGazeTarget)
				{
					adaptiveGazeTarget.canCurrentlyBeLookedAt = !isPickedUp;
				}
				
				// Trigger pickUpEvent when transitioning from not picked up to picked up (as soon as an agent reaches for the item, it is considered picked up)
				if (!wasPickedUp && isPickedUp)
				{
					pickUpEvent.Invoke();
				}
				
				// Trigger dropEvent when transitioning from picked up to not picked up
				if (wasPickedUp && !isPickedUp)
				{
					dropEvent.Invoke();
				}
			}
		}

		/// <summary>
		/// Determines if the item can be picked up
		/// </summary>
		[Tooltip("Determines if the item can be picked up")]
		[field: SerializeField]
		public bool CanBePickedUp { get; set; } = false;

		/// <summary>
		/// This event can be listened to, to get notified when the item is picked up
		/// </summary>
		[Tooltip("This event can be listened to, to get notified when the item is picked up")]
		public UnityEvent pickUpEvent = new();
		
		/// <summary>
		/// This event can be listened to, to get notified when the item is dropped
		/// </summary>
		[Tooltip("This event can be listened to, to get notified when the item is dropped")]
		public UnityEvent dropEvent = new();

		/// <summary>
		/// Grab target is where IK of the Hand will be applied to, for example a handle of a cup. Initially it is the same as the object itself.
		/// </summary>
		[field: Tooltip("Grab target is where IK of the Hand will be applied to, for example a handle of a cup. Initially it is the same as the object itself.")]
		[field: SerializeField]
		public Transform GrabTarget { get; set; }

		/// <summary>
		/// Optional position where the agent should stand to interact with this item.
		/// </summary>
		[field: Tooltip("Optional position where the agent should stand to interact with this item.")]
		[field: SerializeField]
		public Transform ApproachPosition { get; set; }

		private AdaptiveGazeTarget adaptiveGazeTarget;

		private void Start()
		{
			if (GrabTarget == null)
			{
				GrabTarget = transform;
			}

			isPickedUp = false;

			adaptiveGazeTarget = GetComponent<AdaptiveGazeTarget>();
		}

		public void IsDropped()
		{
			IsPickedUp = false;
		}
	}
}
