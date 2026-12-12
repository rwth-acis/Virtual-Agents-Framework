using i5.Toolkit.Core.Utilities;
using UnityEngine;
using UnityEngine.AI;

namespace i5.VirtualAgents.AgentTasks
{
	/// <summary>
	/// Defines movement tasks for walking and running
	/// Uses the NavMeshAgent component
	/// </summary>
	public class AgentMovementTask : AgentBaseTask, ISerializable
	{
		/// <summary>
		/// Reference to the NavMeshAgent component
		/// </summary>
		protected NavMeshAgent navMeshAgent;

		/// <summary>
		/// Minimum distance of the agent to the target so that the task is considered finished
		/// </summary>
		public float MinDistance { get; set; } = 0.01f;

		/// <summary>
		/// Number of seconds spent on current path
		/// </summary>
		private float timeOnCurrentPath = 0;

		/// <summary>
		/// Determines if the agent should follow the DestinationObject automatically, even when path is noncomplete 
		/// </summary>
		private bool followGameObject;

		/// <summary>
		/// Destination coordinates of the movement task
		/// </summary>
		public Vector3 Destination { get; protected set; }

		/// <summary>
		/// Destination Object of the movement task
		/// </summary>
		public GameObject DestinationObject { get; protected set; }

		/// <summary>
		/// Optional offset that is applied to the destination object position.
		/// </summary>
		public Vector3 DestinationOffset { get; protected set; }

		/// <summary>
		/// The target movement speed of the agent
		/// If negative, the default value set in the NavMeshAgent is taken
		/// </summary>
		public float TargetSpeed { get; protected set; }

		/// <summary>
		/// Number of seconds after which the path will be recalculated
		/// </summary>
		public float PathUpdateInterval { get; set; } = 1f;

		/// <summary>
		/// Minimum positional delta required before a follow target triggers a new SetDestination call in the next PathUpdateInterval
		/// </summary>
		public float FollowRepathDistanceThreshold { get; set; } = 0.1f;

		/// <summary>
		/// Determines whether the agent should automatically stand up from a non-mobile chair before beginning movement.
		/// </summary>
		public bool AutoStandUpIfSeated { get; set; } = true;

		private bool isStandingUp;
		private AgentSittingTask standUpTask;

		private Vector3 lastFollowDestination;
		private bool hasLastFollowDestination;

		public AgentMovementTask()
		{
			TargetSpeed = -1;
		}

		/// <summary>
		/// Create an AgentMovementTask using destination coordinates
		/// </summary>
		/// <param name="destinationCoordinates">The position to which the agent should move</param>
		/// <param name="targetSpeed">The target speed of the agent, e.g. to set running or walking; if not set, the default value in the NavMeshAgent is taken</param>
		public AgentMovementTask(Vector3 destinationCoordinates, float targetSpeed = -1)
		{
			Destination = destinationCoordinates;
			TargetSpeed = targetSpeed;
			followGameObject = false;
		}

		/// <summary>
		/// Create an AgentMovementTask using a destination object
		/// </summary>
		/// <param name="destinationObject">The object that the agent should move to or follow</param>
		/// <param name="targetSpeed">The target speed of the agent, e.g. to set running or walking; if not set, the default value in the NavMeshAgent is taken</param>
		/// <param name="followGameObject">Determines if the agent should follow the DestinationObject automatically, even when path is noncomplete</param>
		public AgentMovementTask(GameObject destinationObject, float targetSpeed = -1, bool followGameObject = false)
		{
			DestinationObject = destinationObject;
			TargetSpeed = targetSpeed;
			this.followGameObject = followGameObject;
		}

		/// <summary>
		/// Create an AgentMovementTask using a destination object and offset
		/// </summary>
		/// <param name="destinationObject">The object that the agent should move to or follow</param>
		/// <param name="destinationOffset">Offset to apply to the object position</param>
		/// <param name="targetSpeed">The target speed of the agent, e.g. to set running or walking; if not set, the default value in the NavMeshAgent is taken</param>
		/// <param name="followGameObject">Determines if the agent should follow the DestinationObject automatically, even when path is noncomplete</param>
		public AgentMovementTask(GameObject destinationObject, Vector3 destinationOffset, float targetSpeed = -1, bool followGameObject = false)
			: this(destinationObject, targetSpeed, followGameObject)
		{
			DestinationOffset = destinationOffset;
		}

		/// <summary>
		/// Starts the movement task
		/// </summary>
		/// <param name="agent">The agent which should execute the movement task</param>
		public override void StartExecution(Agent agent)
		{
			base.StartExecution(agent);
            
			// only proceed on agents with a NavMeshAgent
			if (!agent.TryGetComponent<NavMeshAgent>(out navMeshAgent))
			{
				i5Debug.LogError($"The agent {agent.name} does not have a NavMeshAgent component. " +
					$"Therefore, it cannot move. Skipping this task.",
					this);
				FinishTaskAsFailed();
				return;
			}

			if (AutoStandUpIfSeated && agent.CurrentChair != null && !agent.CurrentChair.CanMove)
			{
				isStandingUp = true;
				standUpTask = new AgentSittingTask(agent.CurrentChair, SittingDirection.STANDUP);
				standUpTask.Tick(agent);
				return;
			}

			StartMovement();
		}

		/// <summary>
		/// Checks every frame whether the agent has reached the target
		/// </summary>
		public override TaskState EvaluateTaskState()
		{
			if (isStandingUp)
			{
				TaskState standUpState = standUpTask.Tick(executingAgent);
				if (standUpState == TaskState.Running)
				{
					return TaskState.Running;
				}

				if (standUpTask.State == TaskState.Failure || standUpTask.State == TaskState.Aborted)
				{
					i5Debug.LogWarning($"[AgentMovementTask] Automatic stand-up failed on agent {executingAgent.name}. Movement task aborted.", this);
					FinishTaskAsFailed();
					return TaskState.Failure;
				}

				isStandingUp = false;
				standUpTask = null;
				StartMovement();
				return State;
			}

			// Only recalculate the path if we are following a GameObject
			if (followGameObject)
			{
				if (timeOnCurrentPath >= PathUpdateInterval)
				{
					UpdateMovement(); // Calculates new path if object is not stationary and follow is activated
					if (State == TaskState.Failure)
					{
						return TaskState.Failure;
					}
					timeOnCurrentPath = 0;
				}
				else
				{
					timeOnCurrentPath += Time.deltaTime;
				}
			}

			if (navMeshAgent == null)
				return TaskState.Failure; // No navmesh agent attached
			if (navMeshAgent.pathPending)
				return TaskState.Running; // The navmesh agent is still generating the path, try again on next update
			if (navMeshAgent.pathStatus == NavMeshPathStatus.PathInvalid)
				return TaskState.Failure; // The navmesh agent couldn't generate a complete and valid path
										  // If the destination is at a stationary location, a partial path will also result in failure. Otherwise the agent will walk as closly to the GameObject as possible
			if (DestinationObject == null || !followGameObject)
			{
				if (navMeshAgent.pathStatus == NavMeshPathStatus.PathPartial)
				{
					Vector3[] corners = navMeshAgent.path.corners;
					string lastCorner = corners[^1].ToString();

					Debug.LogWarning("Path calculation to " + Destination.ToString() + " failed because only a partial path could be generated. Use an DestinationObject instead of Destination coordinates and activate follow to allow partial paths. " +
						"The closest point was: " + lastCorner);
					return TaskState.Failure; // The navmesh agent couldn't generate a complete and valid path
				}
			}
			if (navMeshAgent.remainingDistance < MinDistance)
			{
				FinishTask();
				return TaskState.Success;
			}
			// The agent moves on a valid path and hasn't reached its destination yet. Give all control about movement und rotation to the navmesh agent
			navMeshAgent.isStopped = false;
			return TaskState.Running;
		}

		// Sets the destination on the NavMesh and lets the agent walk on the NavMesh
		private void StartMovement()
		{
			if (executingAgent != null && executingAgent.HasSavedNavMeshSettings)
			{
				executingAgent.RestoreNavMeshAfterSitting();
			}

			// Give all control about the movement to the navmesh agent
			navMeshAgent.enabled = true;
			navMeshAgent.updatePosition = true;
			navMeshAgent.updateRotation = true;
			Vector3 destination = GetCurrentDestination();
			if (!navMeshAgent.SetDestination(destination))
			{
				FinishTaskAsFailed();
				return;
			}
			executingAgent?.SetMovingAvoidancePriority();
			lastFollowDestination = destination;
			hasLastFollowDestination = true;
			navMeshAgent.isStopped = true;
			if (TargetSpeed > 0)
			{
				navMeshAgent.speed = TargetSpeed;
			}
		}

		// Update the destination to the current location of the destination GameObject 
		private void UpdateMovement()
		{
			if (followGameObject && DestinationObject != null)
			{
				Vector3 destination = GetCurrentDestination();
				if (hasLastFollowDestination)
				{
					float thresholdSq = FollowRepathDistanceThreshold * FollowRepathDistanceThreshold;
					if ((destination - lastFollowDestination).sqrMagnitude <= thresholdSq)
					{
						return;
					}
				}

				// Refresh path to the updated target
				if (!navMeshAgent.SetDestination(destination))
				{
					FinishTaskAsFailed();
				}
				else
				{
					lastFollowDestination = destination;
					hasLastFollowDestination = true;
				}
			}
		}

		private Vector3 GetCurrentDestination()
		{
			return DestinationObject != null ? DestinationObject.transform.position + DestinationOffset : Destination;
		}

		/// <summary>
		/// Finish the task
		/// </summary>
		public override void StopExecution()
		{
			if (navMeshAgent != null && navMeshAgent.isOnNavMesh)
			{
				navMeshAgent.isStopped = true;
			}
			if (executingAgent != null)
			{
				executingAgent.SetStationaryAvoidancePriority();
			}
		}

		public void Serialize(SerializationDataContainer serializer)
		{
			// Serialize attributes of the AgentMovementTask that are relevant for the BehaviourTree
			serializer.AddSerializedData("Destination Object", DestinationObject);
			serializer.AddSerializedData("Destination", Destination);
			serializer.AddSerializedData("Target Speed", TargetSpeed);
			serializer.AddSerializedData("Follow GameObject?", followGameObject);
		}

		public void Deserialize(SerializationDataContainer serializer)
		{
			// Deserialize the attributes of the AgentMovementTask
			DestinationObject = serializer.GetSerializedGameobjects("Destination Object");
			Destination = serializer.GetSerializedVector("Destination");
			TargetSpeed = serializer.GetSerializedFloat("Target Speed");
			followGameObject = serializer.GetSerializedBool("Follow GameObject?");
		}

		/// <summary>
		/// Aborts the movement task and sets its state to aborted
		/// </summary>
		public override void Abort()
		{
			if (State != TaskState.Running && State != TaskState.Waiting)
			{
				return;
			}

			if (isStandingUp && standUpTask != null)
			{
				standUpTask.Abort();
			}
			isStandingUp = false;
			standUpTask = null;

			base.Abort();
		}

		/// <summary>
		/// Resets the movement task
		/// </summary>
		public override void Reset()
		{
			base.Reset();
			isStandingUp = false;
			standUpTask = null;
			timeOnCurrentPath = 0;
			hasLastFollowDestination = false;
		}
	}
}
