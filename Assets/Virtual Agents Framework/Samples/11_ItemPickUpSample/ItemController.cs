using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace i5.VirtualAgents.Examples
{
	// controls the item movement and listens to the drop event of the item
	public class ItemController : MonoBehaviour
    {
        //Options related to the movement
        /// <summary>
        /// If true, the item moves. If false, the item stays still.
        /// </summary>
        [Tooltip("If true, the item moves. If false, the item stays still.")]
        [SerializeField] private bool doesMove = true;

        /// <summary>
        /// The time to wait between movements in seconds.
        /// </summary>
        [Tooltip("The time to wait between movements in seconds.")]
        [FormerlySerializedAs("WaitTime")]
        [SerializeField] private float waitTime; // Time to wait before moving again

        /// <summary>
        /// The distance to move in each direction.
        /// </summary>
        [Tooltip("The distance to move in each direction.")]
        [FormerlySerializedAs("MoveDistance")]
        [SerializeField] private float moveDistance = 3.5f; // Distance to move in each direction

        /// <summary>
        /// The duration of each movement in seconds.
        /// </summary>
        [Tooltip("The duration of each movement in seconds.")]
        [SerializeField] private float moveDuration = 1f;

        [Header("Rotation Settings")]
        [Tooltip("GameObjects that should rotate continuously.")]
        [SerializeField] private GameObject[] rotatingObjects;

        [Tooltip("Rotate around the X axis.")]
        [SerializeField] private bool rotateX = false;

        [Tooltip("Rotate around the Y axis.")]
        [SerializeField] private bool rotateY = false;

        [Tooltip("Rotate around the Z axis.")]
        [SerializeField] private bool rotateZ = false;

        [Tooltip("Rotation speed in degrees per second.")]
        [SerializeField] private float rotationSpeed = 90f;

        [Header("Movement Tilt Settings")]
        [Tooltip("Maximum tilt angle towards the movement target.")]
        [SerializeField] private float movementTiltAngle = 8f;
        
        private Item item;
        private Vector3 startPos;
        private int currentMovement = 0;
        private Quaternion initialRotation;

        private void Start()
        {
            // Subscribe to the drop event of the item, so that physics can be activated when dropped
            item = GetComponent<Item>();
            item.dropEvent.AddListener(ItemWasDropped);
            item.pickUpEvent.AddListener(ItemWasPickedUp);

            startPos = transform.position;
            initialRotation = transform.rotation;
            StartCoroutine(MoveLoop(waitTime));
        }

        private void Update()
        {
            if (rotatingObjects != null && (rotateX || rotateY || rotateZ))
            {
                Vector3 rotationAxis = new Vector3(
                    rotateX ? 1f : 0f,
                    rotateY ? 1f : 0f,
                    rotateZ ? 1f : 0f
                );

                Vector3 rotationDelta = rotationAxis * (rotationSpeed * Time.deltaTime);

                for (int i = 0; i < rotatingObjects.Length; i++)
                {
                    GameObject obj = rotatingObjects[i];
                    if (obj != null)
                    {
                        obj.transform.Rotate(rotationDelta, Space.Self);
                    }
                }
            }
        }
        
        private void ItemWasPickedUp()
        {
            // If item has a NavMeshObstacle component, deactivate it
            if (GetComponent<NavMeshObstacle>())
            {
                GetComponent<NavMeshObstacle>().enabled = false;
            }
        }

        private void ItemWasDropped()
        {
            // If item has a rigidbody component, activate it
            if (GetComponent<Rigidbody>())
            {
                GetComponent<Rigidbody>().isKinematic = false;
            }
        }

        private IEnumerator MoveLoop(float waittime)
        {
            while (!item.IsPickedUp)
            {
                if (!doesMove)
                    break;
                yield return MoveInSquare();
                yield return new WaitForSeconds(waittime);
            }
        }

        private IEnumerator MoveInSquare()
        {
            switch (currentMovement)
            {
                case 0:
                    yield return StartCoroutine(MoveLeft());
                    currentMovement++;
                    break;
                case 1:
                    yield return StartCoroutine(MoveForward());
                    currentMovement++;
                    break;
                case 2:
                    yield return StartCoroutine(MoveRight());
                    currentMovement++;
                    break;
                case 3:
                    yield return StartCoroutine(MoveBackward());
                    currentMovement = 0;
                    break;
            }
        }

        private IEnumerator MoveLeft()
        {
            Vector3 targetPosition = new Vector3(startPos.x - moveDistance, transform.position.y, transform.position.z);
            yield return PerformMovement(targetPosition);
        }

        private IEnumerator MoveRight()
        {
            Vector3 targetPosition = new Vector3(startPos.x + moveDistance, transform.position.y, transform.position.z);
            yield return PerformMovement(targetPosition);
        }

        private IEnumerator MoveForward()
        {
            Vector3 targetPosition = new Vector3(transform.position.x, transform.position.y, startPos.z + moveDistance);
            yield return PerformMovement(targetPosition);
        }

        private IEnumerator MoveBackward()
        {
            Vector3 targetPosition = new Vector3(transform.position.x, transform.position.y, startPos.z - moveDistance);
            yield return PerformMovement(targetPosition);
        }

        private IEnumerator PerformMovement(Vector3 targetPosition)
        {
            float elapsedTime = 0f;
            Vector3 startPosition = transform.position;

            Vector3 movementDirection = targetPosition - startPosition;
            movementDirection.y = 0f;
            float movementDistance = movementDirection.magnitude;
            movementDirection = movementDistance > 0f ? movementDirection.normalized : Vector3.zero;

            while (elapsedTime < moveDuration)
            {
                if (item.IsPickedUp) yield break;

                elapsedTime += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsedTime / moveDuration);
                
                transform.position = Vector3.Lerp(startPosition, targetPosition, progress);

                float remainingDistance = Vector3.Distance(transform.position, targetPosition);
                float distanceFactor = movementDistance > 0f
                    ? Mathf.Clamp01(remainingDistance / movementDistance)
                    : 0f;
                float tiltStartFactor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1f));
                float tiltAngle = movementTiltAngle * distanceFactor * tiltStartFactor;

                Vector3 tiltAxis = Vector3.Cross(Vector3.up, movementDirection);
                transform.rotation = Quaternion.AngleAxis(tiltAngle, tiltAxis) * initialRotation;

                yield return null;
            }

            // Snap to exact target values on completion
            transform.position = targetPosition;
            transform.rotation = initialRotation;
        }
    }
}
