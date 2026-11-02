using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Serialization;

namespace i5.VirtualAgents
{
    /// <summary>
    /// Socket on the agent to which items can be attached, e.g., for hands or item belts on the agent
    /// </summary>
    public class MeshSocket : MonoBehaviour
    {
        /// <summary>
        /// The id of the socket
        /// </summary>
        [field: Tooltip("The id of the socket")]
        [field: SerializeField]
        public MeshSockets.SocketId SocketId { get; private set; }

        private Dictionary<Item, Transform> offsetMap = new();

        /// <summary>
        /// Attaches an item to the mesh socket based on its GrabTarget definition, accounting for item scale and stabilizing physics.
        /// </summary>
        /// <param name="item">The item to attach to the socket</param>
        public void Attach(Item item)
        {
            if (item == null)
            {
                Debug.LogWarning($"[MeshSocket] Cannot attach null item to socket {SocketId}.", this);
                return;
            }

            // Create new offset for the new item
            Transform attachPointOffset = new GameObject().transform;
            attachPointOffset.name = "AttachPointOffsetBasedOnGrabTargetOf" + item.name;

            offsetMap[item] = attachPointOffset;

            // Parent to socket and reset local pose to socket origin
            attachPointOffset.SetParent(this.transform, false);
            attachPointOffset.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Stabilize physics while attached to avoid physics simulation displacing the held object
            if (item.TryGetComponent<Rigidbody>(out var rb))
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }

            // Parent item to offset anchor and reset local pose
            item.transform.SetParent(attachPointOffset, false);
            item.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Invert GrabTarget's local transform relative to attachPointOffset so GrabTarget aligns with socket origin
            Transform grabTarget = item.GrabTarget != null ? item.GrabTarget : item.transform;
            Vector3 grabPosInOffset = attachPointOffset.InverseTransformPoint(grabTarget.position);
            Quaternion grabRotInOffset = Quaternion.Inverse(attachPointOffset.rotation) * grabTarget.rotation;

            Quaternion invRot = Quaternion.Inverse(grabRotInOffset);
            Vector3 invPos = -(invRot * grabPosInOffset);
            attachPointOffset.SetLocalPositionAndRotation(invPos, invRot);

            StartCoroutine(StopFurtherMovement(item.transform));
        }

        /// <summary>
        /// Detaches the given item from the socket and restores its physics simulation if applicable.
        /// </summary>
        /// <param name="item">The item to detach from the socket</param>
        public void Detach(Item item)
        {
            if (item == null)
            {
                Debug.LogWarning($"[MeshSocket] Cannot detach null item from socket {SocketId}.", this);
                return;
            }

            // Unparent item first before destroying the offset anchor
            item.transform.SetParent(null, true);

            if (offsetMap.TryGetValue(item, out Transform offsetTransform))
            {
                offsetMap.Remove(item);
                if (offsetTransform != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(offsetTransform.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(offsetTransform.gameObject);
                    }
                }
            }

            // Re-enable physics if the item has a Rigidbody
            if (item.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = false;
            }

            item.IsDropped();
        }

        // In case there is any movement that hasn't stopped yet, local position and rotation will be set to zero as long as the object is moving
        private IEnumerator StopFurtherMovement(Transform objectTransform)
        {
            // A wait time of 0.025 seconds is used to avoid edge cases where the object doesn't move on every frame
            yield return new WaitForSeconds(0.025f);
            while (objectTransform != null && objectTransform.localPosition != Vector3.zero)
            {
                objectTransform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                yield return new WaitForSeconds(0.025f);
            }
        }
    }
}
