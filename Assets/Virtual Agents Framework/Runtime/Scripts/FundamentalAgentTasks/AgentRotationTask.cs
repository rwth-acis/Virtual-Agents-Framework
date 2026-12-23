using UnityEngine;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Defines rotation tasks for rotating the agent to a specific direction.
    /// The direction can be given as a target, coordinates or angle.
    /// </summary>
    public class AgentRotationTask : AgentBaseTask, ISerializable
    {
        /// <summary>
        /// The rotation as a quaternion which the agent should rotate to
        /// </summary>
        public Quaternion TargetRotation { get; protected set; }

        /// <summary>
        /// Used to determine if the agent should rotate by a specific angle
        /// </summary>
        public bool IsRotationByAngle { get; protected set; }

        /// <summary>
        /// Used to determine if the agent should rotate towards a specific angle.
        /// </summary>
        public bool IsRotationTowardsAngle { get; protected set; }

        /// <summary>
        /// The angle the agent should rotate by or towards
        /// </summary>
        public float Angle { get; protected set; }

        /// <summary>
        /// The transform the agent should rotate towards
        /// </summary>
        public Transform TargetTransform { get; protected set; }

        /// <summary>
        /// The coordinates the agent should rotate towards
        /// </summary>
        public Vector3? TargetPosition { get; protected set; }

        /// <summary>
        /// The angular speed at which the agent should rotate (degrees per second)
        /// </summary>
        public float AngularSpeed { get; protected set; } = 110f;

        /// <summary>
        /// The angle difference (in degrees) at which the task is considered finished
        /// </summary>
        public float AngleThresholdDeg { get; set; } = 0.5f;

        /// <summary>
        /// Determines whether the agent should automatically stand up from a non-mobile chair before beginning rotation.
        /// </summary>
        public bool AutoStandUpIfSeated { get; set; } = true;

        private bool isStandingUp;
        private AgentSittingTask standUpTask;
        private Coroutine rotateCoroutine;

        // Only used for serialization purposes
        public AgentRotationTask()
        {

        }

        /// <summary>
        /// Create an AgentRotationTask using a target object to turn towards, position will be evaluated when task is started
        /// </summary>
        /// <param name="target">Target object of the rotation task</param>
        /// <param name="angularSpeed">Angular speed in degrees per second</param>
        public AgentRotationTask(GameObject target, float angularSpeed = 110f)
        {
            TargetTransform = target != null ? target.transform : null;
            IsRotationByAngle = false;
            AngularSpeed = angularSpeed;
            TargetPosition = null;
        }

        /// <summary>
        /// Create an AgentRotationTask using a target transform to turn towards, position will be evaluated when task is started
        /// </summary>
        /// <param name="target">Target transform of the rotation task</param>
        /// <param name="angularSpeed">Angular speed in degrees per second</param>
        public AgentRotationTask(Transform target, float angularSpeed = 110f)
        {
            TargetTransform = target;
            IsRotationByAngle = false;
            AngularSpeed = angularSpeed;
            TargetPosition = null;
        }

        /// <summary>
        /// Create an AgentRotationTask using the destination coordinates
        /// </summary>
        /// <param name="coordinates">Coordinates of the rotation task</param>
        /// <param name="angularSpeed">Angular speed in degrees per second</param>
        public AgentRotationTask(Vector3 coordinates, float angularSpeed = 110f)
        {
            TargetPosition = coordinates;
            IsRotationByAngle = false;
            AngularSpeed = angularSpeed;
            TargetTransform = null;
        }

        /// <summary>
        /// Create an AgentRotationTask using the angle that the agent should rotate by.
        /// Positive angle turns right, negative angle turns left.
        /// When isRotationByAngle is set to false, the agents rotation attribute will be set to the angle specified instead.
        /// In this case the agent rotates in the direction that minimizes the distance.
        /// </summary>
        /// <param name="angle">The angle to rotate by or towards, in degrees</param>
        /// <param name="isRotationByAngle">True if agent should rotate by "angle" degrees, false if the rotation value of the agent should be set to "angle" (default true)</param>
        /// <param name="angularSpeed">Angular speed in degrees per second</param>
        public AgentRotationTask(float angle, bool isRotationByAngle = true, float angularSpeed = 110f)
        {
            IsRotationByAngle = isRotationByAngle;
            if (!isRotationByAngle)
            {
                TargetRotation = Quaternion.Euler(0, angle, 0);
                IsRotationTowardsAngle = true;
            }
            else
            {
                Angle = angle;
            }
            AngularSpeed = angularSpeed;
        }

        /// <summary>
        /// Start the rotation
        /// Called by the agent
        /// </summary>
        /// <param name="agent">The agent which executes this task</param>
        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);

            if (AutoStandUpIfSeated && agent.CurrentChair != null && !agent.CurrentChair.CanMove)
            {
                isStandingUp = true;
                standUpTask = new AgentSittingTask(agent.CurrentChair, SittingDirection.STANDUP);
                standUpTask.Tick(agent);
                return;
            }

            StartRotation();
        }

        private void StartRotation()
        {
            if (executingAgent == null)
            {
                return;
            }

            // Calculate target rotation based on task parameters
            if (!IsRotationTowardsAngle && !IsRotationByAngle)
            {
                if (TargetPosition == null && TargetTransform == null)
                {
                    Debug.LogWarning($"[AgentRotationTask] No valid rotation target assigned on agent {executingAgent.name}. Aborting task.");
                    FinishTaskAsFailed();
                    return;
                }

                Vector3 targetPos = TargetPosition ?? TargetTransform.position;
                Vector3 newTargetPosition = new Vector3(targetPos.x, 0, targetPos.z);
                Vector3 newAgentPosition = new Vector3(executingAgent.transform.position.x, 0, executingAgent.transform.position.z);
                float angle = Vector3.SignedAngle(executingAgent.transform.forward, newTargetPosition - newAgentPosition, Vector3.up);
                TargetRotation = executingAgent.transform.rotation * Quaternion.Euler(0, angle, 0);
            }

            if (IsRotationByAngle)
            {
                TargetRotation = executingAgent.transform.rotation * Quaternion.Euler(0, Angle, 0);
            }

            // Delegate execution to the AgentAnimationUpdater
            if (executingAgent.TryGetComponent(out AgentAnimationUpdater updater))
            {
                // Pass FinishTask as an Action delegate so the task resolves when the Coroutine ends
                rotateCoroutine = executingAgent.StartCoroutine(updater.RotateTowardsTarget(TargetRotation, AngularSpeed, AngleThresholdDeg, FinishTask));
            }
            else
            {
                Debug.LogWarning($"[AgentRotationTask] AgentAnimationUpdater missing on agent {executingAgent.name}. Snapping to target rotation instantly.");
                executingAgent.transform.rotation = TargetRotation;
                FinishTask();
            }
        }

        public override TaskState EvaluateTaskState()
        {
            if (isStandingUp)
            {
                TaskState standUpState = standUpTask.Tick(executingAgent);
                if (standUpState == TaskState.Running)
                {
                    return TaskState.Running;
                }

                if (standUpState == TaskState.Failure || standUpState == TaskState.Aborted)
                {
                    Debug.LogWarning($"[AgentRotationTask] Automatic stand-up failed on agent {executingAgent.name}. Rotation task aborted.");
                    FinishTaskAsFailed();
                    return TaskState.Failure;
                }

                isStandingUp = false;
                standUpTask = null;
                StartRotation();
                return State;
            }

            return base.EvaluateTaskState();
        }

        public override void StopExecution()
        {
            base.StopExecution();
            if (rotateCoroutine != null && executingAgent != null)
            {
                executingAgent.StopCoroutine(rotateCoroutine);
                rotateCoroutine = null;
                if (executingAgent.TryGetComponent(out AgentAnimationUpdater updater))
                {
                    updater.StopRotation();
                }
            }
        }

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

        public override void Reset()
        {
            base.Reset();
            isStandingUp = false;
            standUpTask = null;
            rotateCoroutine = null;
        }

        public void Serialize(SerializationDataContainer serializer)
        {
            if (TargetPosition != null)
            {
                serializer.AddSerializedData("Target Position", (Vector3)TargetPosition);
            }
            serializer.AddSerializedData("Target Rotation", TargetRotation);
            serializer.AddSerializedData("Is Rotation By Angle", IsRotationByAngle);
            serializer.AddSerializedData("Is Rotation Towards Angle", IsRotationTowardsAngle);
            serializer.AddSerializedData("Angle", Angle);
            serializer.AddSerializedData("Speed", AngularSpeed);
            serializer.AddSerializedData("Target Transform", TargetTransform);
            serializer.AddSerializedData("Angle Threshold Deg", AngleThresholdDeg);
        }

        public void Deserialize(SerializationDataContainer serializer)
        {
            if (serializer.serializedVectors.KeyExists("Target Position"))
            {
                TargetPosition = serializer.GetSerializedVector("Target Position");
            }
            TargetRotation = serializer.GetSerializedQuaternion("Target Rotation");
            IsRotationByAngle = serializer.GetSerializedBool("Is Rotation By Angle");
            IsRotationTowardsAngle = serializer.GetSerializedBool("Is Rotation Towards Angle");
            Angle = serializer.GetSerializedFloat("Angle");
            AngularSpeed = serializer.GetSerializedFloat("Speed");
            TargetTransform = serializer.GetSerializedTransform("Target Transform");
            AngleThresholdDeg = serializer.GetSerializedFloat("Angle Threshold Deg");
        }
    }
}
