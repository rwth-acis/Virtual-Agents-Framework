using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Animates the tires of a vehicle or wheelchair based on the movement of a NavMeshAgent.
    /// Uses differential drive math to rotate the left and right rear wheels independently during turns,
    /// and animates the front caster wheels according to linear speed.
    /// 
    /// Note: The script is not completely accurate and only for demonstration purposes.
    /// </summary>
    public class TireAnimation : MonoBehaviour
    {
        [Header("Wheel Transforms")]
        [FormerlySerializedAs("LeftTire")]
        [SerializeField] private Transform leftTire;
        [FormerlySerializedAs("RightTire")]
        [SerializeField] private Transform rightTire;
        [FormerlySerializedAs("LeftFrontTire")]
        [SerializeField] private Transform leftFrontTire;
        [FormerlySerializedAs("RightFrontTire")]
        [SerializeField] private Transform rightFrontTire;
        
        [NonSerialized] public NavMeshAgent agent;

        [Header("Wheel Settings")]
        [Tooltip("Check this if the wheels are spinning backwards")]
        [SerializeField] private bool invertRotation = true;

        // Radius of the large rear wheels
        private float rearWheelRadius;
        // Radius of the small front caster wheels
        private float frontWheelRadius;
        // Distance between the left and right rear wheels
        private float trackWidth;

        // Variable to track rotation delta
        private float lastRotationY;

        private void Start()
        {
            // Calculate Track Width and Rear Radius
            if (leftTire != null && rightTire != null)
            {
                trackWidth = Vector3.Distance(leftTire.position, rightTire.position);
                rearWheelRadius = GetWheelRadius(leftTire);
            }
            else
            {
                Debug.LogWarning("Left or Right rear tire is unassigned. Cannot calculate Track Width.");
            }

            // Calculate Front Caster Radius
            if (leftFrontTire != null)
            {
                frontWheelRadius = GetWheelRadius(leftFrontTire);
            }
            else if (rightFrontTire != null)
            {
                frontWheelRadius = GetWheelRadius(rightFrontTire);
            }
            
            // Initialize tracking variable
            lastRotationY = transform.eulerAngles.y;
        }
        
        private float GetWheelRadius(Transform wheel)
        {
            Renderer renderer = wheel.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                Vector3 extents = renderer.bounds.extents;
                return Mathf.Max(extents.x, extents.y, extents.z);
            }
            
            Debug.LogWarning($"No Renderer found on {wheel.name}. Defaulting radius to 0.3f");
            return 0.3f;
        }

        private void LateUpdate()
        {
            if (agent != null && agent.isActiveAndEnabled)
            {
                // Determine direction multiplier based on the inspector toggle
                float dir = invertRotation ? -1f : 1f;

                // Calculate linear speed directly from the agent's velocity
                float forwardDistance = agent.velocity.magnitude * Time.deltaTime;

                // Calculate angular movement (turning)
                float deltaAngle = Mathf.DeltaAngle(lastRotationY, transform.eulerAngles.y);
                float deltaAngleRad = deltaAngle * Mathf.Deg2Rad; 

                // Differential drive math for rear wheels
                if (rearWheelRadius > 0f)
                {
                    float turnDistanceOffset = (deltaAngleRad * trackWidth) / 2f;

                    float leftDistance = forwardDistance + turnDistanceOffset;
                    float rightDistance = forwardDistance - turnDistanceOffset;

                    float leftRotationDegrees = (leftDistance / rearWheelRadius) * Mathf.Rad2Deg;
                    float rightRotationDegrees = (rightDistance / rearWheelRadius) * Mathf.Rad2Deg;

                    // Apply rotation to rear wheels (multiplied by our direction toggle)
                    if (leftTire) leftTire.Rotate(Vector3.up, leftRotationDegrees * dir, Space.Self);
                    if (rightTire) rightTire.Rotate(Vector3.up, rightRotationDegrees * dir, Space.Self);
                }

                // Apply rotation to front casters
                if (forwardDistance > 0.0001f && frontWheelRadius > 0f)
                {
                    float frontRotationDegrees = (forwardDistance / frontWheelRadius) * Mathf.Rad2Deg;

                    if (leftFrontTire) leftFrontTire.Rotate(Vector3.up, frontRotationDegrees * dir, Space.Self);
                    if (rightFrontTire) rightFrontTire.Rotate(Vector3.up, frontRotationDegrees * dir, Space.Self);
                }
            }

            // Update rotation tracker for the next frame
            lastRotationY = transform.eulerAngles.y;
        }
    }
}