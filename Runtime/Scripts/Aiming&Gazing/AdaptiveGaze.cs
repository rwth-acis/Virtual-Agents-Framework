using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Defines a gaze behaviour that looks at gaze targets in the scene dynamically
    /// </summary>
    public class AdaptiveGaze : MonoBehaviour
    {
        private class AdaptiveGazeTargetInfo
        {
            /// <summary>
            /// The gaze target that is looked at
            /// </summary>
            public AdaptiveGazeTarget lookAtTarget = null;

            /// <summary>
            /// Distance to the target
            /// </summary>
            public float distance = 0;

            /// <summary>
            /// The importance of the item for the agent. The higher the value, the more likely it is the agent to look at it. Increases during runtime resets novelty for the agent
            /// </summary>
            public float importance = 0;

            /// <summary>
            /// The time the agent looked at the target
            /// </summary>
            public float timeLookedAt = 0;

            /// <summary>
            /// The novelty of the target
            /// </summary>
            public float novelty = 0;

            /// <summary>
            /// This value is calculated based on the importance, distance, time looked at and novelty
            /// </summary>
            public float calcValueOfInterest = 0;

            /// <summary>
            /// Specifies if the target is currently nearby
            /// </summary>
            public bool isCurrentlyNearby = false;
        }
        /// <summary>
        /// When this transform is set, the gaze target is overwritten and the agent looks at this transform constantly without interruption (within the boundaries specified by the AimAt Script, e.g. distanceLimit and angleLimit)
        /// </summary>
        [Tooltip("When this transform is set, the gaze target is overwritten and the agent looks at this transform constantly without interruption (within the boundaries specified by the AimAt Script, e.g. distanceLimit and angleLimit)")]
        public Transform OverwriteGazeTarget = null;

        /// <summary>
        /// Enables or disables debug console logs and visual debugging (gizmos) for the adaptive gaze component
        /// </summary>
        [Tooltip("Enables or disables debug console logs and visual debugging (gizmos) for the adaptive gaze component")]
        [SerializeField] private bool debugMode = false;

        /// <summary>
        /// Enables or disables debug console logs and visual debugging (gizmos) for the adaptive gaze component
        /// </summary>
        public bool DebugMode
        {
            get => debugMode;
            set
            {
                debugMode = value;
                if (aimScript != null)
                    aimScript.DebugMode = value;
            }
        }

        /// <summary>
        /// The radius in which the agent looks for gaze targets
        /// </summary>
        [Tooltip("The radius in which the agent looks for gaze targets")]
        [SerializeField] private float detectionRadius = 10f;

        /// <summary>
        /// Gets or sets the radius in which the agent looks for gaze targets.
        /// </summary>
        public float DetectionRadius
        {
            get => detectionRadius;
            set => detectionRadius = Mathf.Max(0.1f, value);
        }

        /// <summary>
        /// The field of view angle in degrees for the gaze cone
        /// </summary>
        [Tooltip("The field of view angle in degrees for the gaze cone")]
        [Range(10f, 180f)]
        [SerializeField] private float detectionAngle = 90f;

        /// <summary>
        /// Gets or sets the field of view angle in degrees for the gaze cone.
        /// </summary>
        public float DetectionAngle
        {
            get => detectionAngle;
            set => detectionAngle = Mathf.Clamp(value, 10f, 180f);
        }

        /// <summary>
        /// The maximum number of targets in range that are considered for the gaze
        /// </summary>
        [Tooltip("The maximum number of targets in range that are considered for the gaze")]
        [Min(1)]
        [SerializeField] private int maxNumberOfTargetsInRange = 50;

        /// <summary>
        /// The interval in seconds in which the agent looks for new targets when not moving
        /// </summary>
        [Tooltip("The interval in seconds in which the agent looks for new targets when not moving")]
        [Min(0.01f)]
        [SerializeField] private float detectionIntervalWhenIdle = 3f;

        /// <summary>
        /// The interval in seconds in which the agent looks for new targets when moving
        /// </summary>
        [Tooltip("The interval in seconds in which the agent looks for new targets when moving")]
        [Min(0.01f)]
        [SerializeField] private float detectionIntervalWhenWalking = 0.5f;

        private float detectionInterval = 3f;

        // Define the chances for target selection, e.g. chance for the second most interesting target in the list to be looked at
        /// <summary>
        /// The chance that the agent looks at the highest ranked target based on the algorithm, see documentation
        /// </summary>
        [Tooltip("The chance that the agent looks at the highest ranked target based on the algorithm, see documentation")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceHighestRankedTarget = 0.5f;

        /// <summary>
        /// The chance that the agent looks at the second-highest ranked target based on the algorithm, see documentation
        /// </summary>
        [Tooltip("The chance that the agent looks at the second-highest ranked target based on the algorithm, see documentation")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceSecondHighestTarget = 0.1f;

        /// <summary>
        /// The chance that the agent looks at the third-highest ranked target based on the algorithm, see documentation
        /// </summary>
        [Tooltip("The chance that the agent looks at the third highest ranked target based on the algorithm, see documentation")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceThirdHighestTarget = 0.1f;

        /// <summary>
        /// The chance that the agent looks at a random target
        /// </summary>
        [Tooltip("The chance that the agent looks at a random target")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceRandomTarget = 0.05f;

        /// <summary>
        /// The chance that the agent does not look at any target and looks ahead
        /// </summary>
        [Tooltip("The chance that the agent does not look at any target and looks ahead")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceIdleTarget = 0.25f;

        /// <summary>
        /// The speed at which the agent looks and switches between targets
        /// </summary>
        [Tooltip("The speed at which the agent looks and switches between targets")]
        [SerializeField] private float lookSpeed = 2f;

        private AdaptiveGazeTargetInfo currentTargetOfInterest;

        /// <summary>
        /// The gaze categories that are checked for gaze targets. If empty, all categories are considered.
        /// </summary>
        [Tooltip("The gaze categories that are checked for gaze targets. If empty, all categories are considered.")]
        [SerializeField] private List<string> seeCategories = new();

        /// <summary>
        /// Gets the list of gaze categories that are checked for gaze targets.
        /// </summary>
        public List<string> SeeCategories => seeCategories;

        /// <summary>	
        /// The layers that can block the view between a gaze target and the agent
        /// The default is the default layer mask
        /// </summary>
        [Tooltip("The layers that can block the view between a gaze target and the agent")]
        public LayerMask occlusionLayers = 1;

        /// <summary>
        /// No longer used. Only kept so that existing code and serialized data still compile and load.
        /// </summary>
        [System.Obsolete("seeLayers is no longer used: gaze targets are found via the AdaptiveGazeTarget registry. Use occlusionLayers for occlusion.")]
        [HideInInspector]
        public LayerMask seeLayers = -1;

        private List<AdaptiveGazeTargetInfo> nearbyLookAtTargets = new();
#if UNITY_EDITOR
        private Mesh planarVisionMesh;
#endif
        private float timer = 0f;
        private float maxWeight = 0.8f;

        private AimAt aimScript;
        private UnityEngine.AI.NavMeshAgent navMeshAgent;
        private float cumulativeHighestChance;
        private float cumulativeSecondChance;
        private float cumulativeThirdChance;
        private float cumulativeRandomChance;
        private float cumulativeIdleChance;

        private void Awake()
        {
            maxNumberOfTargetsInRange = Mathf.Max(1, maxNumberOfTargetsInRange);
            detectionIntervalWhenIdle = Mathf.Max(0.01f, detectionIntervalWhenIdle);
            detectionIntervalWhenWalking = Mathf.Max(0.01f, detectionIntervalWhenWalking);
            detectionInterval = detectionIntervalWhenIdle;
            navMeshAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        }

        // initialization of the script
        private void Start()
        {
            aimScript = this.gameObject.AddComponent<HeadPreset>();
            aimScript.Setup(false, lookSpeed, debugMode);
            
            // Normalize chances into runtime cumulative thresholds without mutating Inspector values
            float sum = chanceHighestRankedTarget + chanceSecondHighestTarget + chanceThirdHighestTarget + chanceRandomTarget + chanceIdleTarget;
            if (sum <= 0f)
            {
                Debug.LogWarning($"[Adaptive Gaze] Total selection chance is <= 0 on {gameObject.name}. Defaulting to idle gaze.", this);
                cumulativeHighestChance = 0f;
                cumulativeSecondChance = 0f;
                cumulativeThirdChance = 0f;
                cumulativeRandomChance = 0f;
                cumulativeIdleChance = 1f;
            }
            else
            {
                cumulativeHighestChance = chanceHighestRankedTarget / sum;
                cumulativeSecondChance = cumulativeHighestChance + (chanceSecondHighestTarget / sum);
                cumulativeThirdChance = cumulativeSecondChance + (chanceThirdHighestTarget / sum);
                cumulativeRandomChance = cumulativeThirdChance + (chanceRandomTarget / sum);
                cumulativeIdleChance = cumulativeRandomChance + (chanceIdleTarget / sum);
                if (!Mathf.Approximately(cumulativeIdleChance, 1f))
                {
                    Debug.LogWarning("[Adaptive Gaze] Normalisation of gaze chances went wrong");
                }
            }
        }
        /// <summary>
        /// This function has to be called to start the adaptive gaze, after has been stopped with the deactivate function
        /// </summary>
        public void Activate()
        {
            if (aimScript)
                aimScript.enabled = true;

            this.enabled = true;
        }

        /// <summary>
        /// This function has to be called to stop the adaptive gaze
        /// </summary>
        public void Deactivate()
        {
            if (aimScript)
                aimScript.Stop();

            this.enabled = false;
        }

        // If changes are made to the lookSpeed or maxNumberOfTargetsInRange in the inspector, update the aim script
        private void OnValidate()
        {
            maxNumberOfTargetsInRange = Mathf.Max(1, maxNumberOfTargetsInRange);
            detectionIntervalWhenIdle = Mathf.Max(0.01f, detectionIntervalWhenIdle);
            detectionIntervalWhenWalking = Mathf.Max(0.01f, detectionIntervalWhenWalking);

            if (aimScript != null)
            {
                aimScript.LookSpeed = lookSpeed;
                aimScript.DebugMode = debugMode;
            }
        }

        private Vector3 GetGazeOrigin()
        {
            return transform.position + Vector3.up * 1.5f;
        }

        private bool CanSeeCategory(AdaptiveGazeTarget target)
        {
            if (seeCategories == null || seeCategories.Count == 0)
            {
                return true;
            }
            return seeCategories.Contains(target.GazeCategory);
        }

        private void Update()
        {
            // Check if the agent is walking
            AdjustIntervalBasedOnWalkingSpeed();

            // Dynamically check which targets are nearby and invoke the function to calculate the most interesting target
            CheckWhichTargetsAreNearbyAndVisible();

            // Position of the currently looked at target is updated every frame in case it moves 
            UpdatePositionOfTarget();
        }

        private void AdjustIntervalBasedOnWalkingSpeed()
        {
            detectionInterval = Mathf.Max(
                0.01f,
                navMeshAgent != null && navMeshAgent.velocity.magnitude > 0.1f
                    ? detectionIntervalWhenWalking
                    : detectionIntervalWhenIdle
            );
        }

        private static bool IsStillLookableAt(AdaptiveGazeTarget target)
        {
            return target != null && target.isActiveAndEnabled && target.canCurrentlyBeLookedAt;
        }

        private void UpdatePositionOfTarget()
        {
            if (OverwriteGazeTarget)
            {
                aimScript.SetTargetTransform(OverwriteGazeTarget);
            }
            else if (currentTargetOfInterest != null && IsStillLookableAt(currentTargetOfInterest.lookAtTarget))
            {
                aimScript.SetTargetTransform(currentTargetOfInterest.lookAtTarget.Target);
            }
            else
            {
                // The target was destroyed, disabled or picked up since the last detection
                currentTargetOfInterest = null;
                aimScript.Stop();
            }
        }
        
        private void CheckWhichTargetsAreNearbyAndVisible()
        {
            timer += Time.deltaTime;
            if (timer < detectionInterval)
            {
                return;
            }
            timer = 0f;

            // Old nearby targets are marked as not nearby
            foreach (AdaptiveGazeTargetInfo targetInfo in nearbyLookAtTargets)
            {
                targetInfo.isCurrentlyNearby = false;
            }

            Vector3 eyeOrigin = GetGazeOrigin();
            float sqrRadius = detectionRadius * detectionRadius;
            float halfAngle = detectionAngle * 0.5f;
            int count = 0;

            foreach (AdaptiveGazeTarget target in AdaptiveGazeTarget.ActiveTargets)
            {
                if (count >= maxNumberOfTargetsInRange)
                {
                    break;
                }

                if (target == null || !target.canCurrentlyBeLookedAt || IsSelf(target))
                {
                    continue;
                }

                if (!CanSeeCategory(target))
                {
                    continue;
                }

                Vector3 targetPos = target.Target.position;
                Vector3 toTarget = targetPos - eyeOrigin;
                float sqrDist = toTarget.sqrMagnitude;

                if (sqrDist > sqrRadius || sqrDist < 0.0001f)
                {
                    continue;
                }

                float angle = Vector3.Angle(transform.forward, toTarget);
                if (angle > halfAngle)
                {
                    continue;
                }

                if (!IsInSight(target.Target.gameObject))
                {
                    continue;
                }

                count++;

                AdaptiveGazeTargetInfo existingInfo = nearbyLookAtTargets.Find(x => x.lookAtTarget == target);
                if (existingInfo == null)
                {
                    AdaptiveGazeTargetInfo targetInfo = new AdaptiveGazeTargetInfo
                    {
                        lookAtTarget = target,
                        distance = Mathf.Sqrt(sqrDist),
                        importance = target.importance,
                        timeLookedAt = 0f,
                        novelty = 0f,
                        calcValueOfInterest = 0f,
                        isCurrentlyNearby = true
                    };
                    nearbyLookAtTargets.Add(targetInfo);
                }
                else
                {
                    existingInfo.distance = Mathf.Sqrt(sqrDist);

                    // If importance of the target increased, reset time looked at
                    if (existingInfo.importance < target.importance)
                    {
                        existingInfo.novelty += (10 / detectionInterval);
                    }
                    existingInfo.importance = target.importance;
                    existingInfo.isCurrentlyNearby = true;
                    // Decrease time looked at by the detection interval
                    existingInfo.timeLookedAt = Mathf.Max(0f, existingInfo.timeLookedAt - detectionInterval);
                }
            }

            // Remove targets that are no longer within the detection radius
            nearbyLookAtTargets.RemoveAll(targetInfo => targetInfo.isCurrentlyNearby == false);
            
            // Calculate the most interesting target and select one by chance from the list
            CalculateInterestInTargetAndSelectOne();
        }


        private void CalculateInterestInTargetAndSelectOne()
        {
            foreach (AdaptiveGazeTargetInfo targetInfo in nearbyLookAtTargets)
            {
                targetInfo.calcValueOfInterest = targetInfo.importance - targetInfo.distance - targetInfo.timeLookedAt + targetInfo.novelty;
            }
            nearbyLookAtTargets.Sort((x, y) => y.calcValueOfInterest.CompareTo(x.calcValueOfInterest));

            AdaptiveGazeTargetInfo newTargetOfInterest = SelectFromListWithProbability();

            if (newTargetOfInterest != null)
            {
                aimScript.Weight = maxWeight;
                // Increase time looked at by the detection interval
                newTargetOfInterest.timeLookedAt += detectionInterval * 2;
                // Decrease novelty over time
                newTargetOfInterest.novelty = Mathf.Max(0f, newTargetOfInterest.novelty - (1 / detectionInterval));
                // Increase novelty if the target changed
                if (currentTargetOfInterest != newTargetOfInterest)
                {
                    newTargetOfInterest.novelty += (5 / detectionInterval);
                }
            }

            currentTargetOfInterest = newTargetOfInterest;
        }

        private bool IsInSight(GameObject obj)
        {
            Vector3 origin = GetGazeOrigin();
            Vector3 dest = obj.transform.position;
            if (Physics.Linecast(origin, dest, out RaycastHit hit, occlusionLayers))
            {
                // If the collider hit is the agent itself, the target itself, or a child of the target, it's not occluded
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.gameObject == obj || hit.collider.transform.IsChildOf(obj.transform))
                {
#if UNITY_EDITOR
                    if (debugMode)
                    {
                        Debug.DrawLine(origin, dest, Color.green, 2f);
                    }
#endif
                    return true;
                }

#if UNITY_EDITOR
                if (debugMode)
                {
                    Debug.DrawLine(origin, dest, Color.red, 2f);
                    Debug.Log($"Gaze target is occluded: {obj.name} blocked by {hit.collider.name}", hit.collider);
                }
#endif
                return false;
            }
#if UNITY_EDITOR
            if (debugMode)
            {
                Debug.DrawLine(origin, dest, Color.green, 2f);
            }
#endif
            return true;
        }

        private bool IsSelf(AdaptiveGazeTarget target)
        {
            return target.transform.IsChildOf(transform) || (target.Target != null && target.Target.IsChildOf(transform));
        }

        private AdaptiveGazeTargetInfo SelectFromListWithProbability()
        {
            if (nearbyLookAtTargets.Count == 0)
            {
                // No objects available
                return null;
            }

            double randomValue = Random.value;

            if (randomValue <= cumulativeHighestChance)
            {
                // Select the first target
                return nearbyLookAtTargets[0];
            }

            if (cumulativeHighestChance < randomValue && randomValue <= cumulativeSecondChance)
            {
                // Select the second target or first target when second target is not available
                if (nearbyLookAtTargets.Count > 1)
                    return nearbyLookAtTargets[1];
                return nearbyLookAtTargets[0];
            }

            if (cumulativeSecondChance < randomValue && randomValue <= cumulativeThirdChance)
            {
                // Select the third target or first target when second target is not available
                if (nearbyLookAtTargets.Count > 2)
                    return nearbyLookAtTargets[2];
                return nearbyLookAtTargets[0];
            }

            if (cumulativeThirdChance < randomValue && randomValue <= cumulativeRandomChance)
            {
                // Select a random target
                int randomIndex = Random.Range(0, nearbyLookAtTargets.Count);
                return nearbyLookAtTargets[randomIndex];
            }

            if (cumulativeRandomChance < randomValue && randomValue <= cumulativeIdleChance)
            {
                // Select no target and idle
                return null;
            }
            return null;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (debugMode)
            {
                DrawGazeConeGizmo();
            }
        }

        private void DrawGazeConeGizmo()
        {
            Vector3 origin = GetGazeOrigin();
            float halfAngleRad = detectionAngle * 0.5f * Mathf.Deg2Rad;
            float sinHalf = Mathf.Sin(halfAngleRad);
            float cosHalf = Mathf.Cos(halfAngleRad);

            // Draw 3D wireframe cone
            Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.4f);

            // Draw rays from eye origin along the cone boundary
            const int numRays = 8;
            for (int i = 0; i < numRays; i++)
            {
                float phi = i * 2f * Mathf.PI / numRays;
                Vector3 localDir = new Vector3(Mathf.Cos(phi) * sinHalf, Mathf.Sin(phi) * sinHalf, cosHalf);
                Vector3 worldDir = transform.rotation * localDir;
                Gizmos.DrawLine(origin, origin + worldDir * detectionRadius);
            }

            // Draw circular base at detectionRadius
            const int numCircleSegments = 24;
            Vector3 prevPoint = Vector3.zero;
            for (int i = 0; i <= numCircleSegments; i++)
            {
                float phi = i * 2f * Mathf.PI / numCircleSegments;
                Vector3 localDir = new Vector3(Mathf.Cos(phi) * sinHalf, Mathf.Sin(phi) * sinHalf, cosHalf);
                Vector3 worldPoint = origin + transform.rotation * localDir * detectionRadius;

                if (i > 0)
                {
                    Gizmos.DrawLine(prevPoint, worldPoint);
                }
                prevPoint = worldPoint;
            }

            // Draw planar visualization reflecting occlusions
            DrawPlanarVisionGizmo(origin);

            // Draw current target indicator in play mode
            if (Application.isPlaying && currentTargetOfInterest != null && currentTargetOfInterest.lookAtTarget != null && currentTargetOfInterest.lookAtTarget.Target != null)
            {
                Gizmos.color = Color.cyan;
                Vector3 targetPos = currentTargetOfInterest.lookAtTarget.Target.position;
                Gizmos.DrawLine(origin, targetPos);
                Gizmos.DrawWireSphere(targetPos, 0.2f);
            }
        }

        private void DrawPlanarVisionGizmo(Vector3 origin)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
            {
                forward = transform.forward;
            }

            const int rayCount = 60;
            float halfAngle = detectionAngle * 0.5f;
            float stepAngle = detectionAngle / rayCount;

            Vector3[] points = new Vector3[rayCount + 1];
            bool[] hitObstacle = new bool[rayCount + 1];

            for (int i = 0; i <= rayCount; i++)
            {
                float angle = -halfAngle + i * stepAngle;
                Vector3 rayDir = Quaternion.AngleAxis(angle, Vector3.up) * forward;

                if (occlusionLayers != 0 && Physics.Raycast(origin, rayDir, out RaycastHit hit, detectionRadius, occlusionLayers))
                {
                    if (!hit.collider.transform.IsChildOf(transform))
                    {
                        points[i] = hit.point;
                        hitObstacle[i] = true;
                        continue;
                    }
                }

                points[i] = origin + rayDir * detectionRadius;
                hitObstacle[i] = false;
            }

            // Build or update planar mesh for translucent fill
            if (planarVisionMesh == null)
            {
                planarVisionMesh = new Mesh
                {
                    name = "AdaptiveGazePlanarMesh",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            Vector3[] vertices = new Vector3[rayCount + 2];
            vertices[0] = origin;
            for (int i = 0; i <= rayCount; i++)
            {
                vertices[i + 1] = points[i];
            }

            int[] triangles = new int[rayCount * 6];
            for (int i = 0; i < rayCount; i++)
            {
                int baseIdx = i * 6;
                // Front face
                triangles[baseIdx] = 0;
                triangles[baseIdx + 1] = i + 1;
                triangles[baseIdx + 2] = i + 2;
                // Back face (so it renders from both top and bottom)
                triangles[baseIdx + 3] = 0;
                triangles[baseIdx + 4] = i + 2;
                triangles[baseIdx + 5] = i + 1;
            }

            planarVisionMesh.Clear();
            planarVisionMesh.vertices = vertices;
            planarVisionMesh.triangles = triangles;
            planarVisionMesh.RecalculateNormals();

            Gizmos.color = new Color(0f, 1f, 0.4f, 0.15f);
            Gizmos.DrawMesh(planarVisionMesh);

            // Draw outer perimeter lines (green for open sight, red for obstacle hit, yellow for shadow transition)
            for (int i = 0; i < rayCount; i++)
            {
                if (hitObstacle[i] && hitObstacle[i + 1])
                {
                    Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
                }
                else if (!hitObstacle[i] && !hitObstacle[i + 1])
                {
                    Gizmos.color = new Color(0f, 1f, 0.5f, 0.8f);
                }
                else
                {
                    Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.8f);
                }

                Gizmos.DrawLine(points[i], points[i + 1]);
            }

            // Draw side boundary rays
            Gizmos.color = hitObstacle[0] ? new Color(1f, 0.2f, 0.2f, 0.8f) : new Color(0f, 1f, 0.5f, 0.8f);
            Gizmos.DrawLine(origin, points[0]);

            Gizmos.color = hitObstacle[rayCount] ? new Color(1f, 0.2f, 0.2f, 0.8f) : new Color(0f, 1f, 0.5f, 0.8f);
            Gizmos.DrawLine(origin, points[rayCount]);

            // Subtle interior rays
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.1f);
            for (int i = 10; i < rayCount; i += 10)
            {
                Gizmos.DrawLine(origin, points[i]);
            }
        }

        private void OnDestroy()
        {
            if (planarVisionMesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(planarVisionMesh);
                }
                else
                {
                    DestroyImmediate(planarVisionMesh);
                }
            }
        }
#endif
    }
}
