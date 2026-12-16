using i5.Toolkit.Core.Utilities;
using UnityEngine;

namespace i5.VirtualAgents.AgentTasks
{
	/// <summary>
	/// Defines tasks for dropping one carried object or all objects carried by the agent.
	/// </summary>
	public class AgentDropTask : AgentBaseTask, ISerializable
    {
        /// <summary>
        /// The specific object that should be dropped. If this is null, all objects
        /// carried by the agent are dropped.
        /// </summary>
        public GameObject DropObject { get; private set; }

        public AgentDropTask()
        {
        }

        /// <summary>
        /// Creates an AgentDropTask using the object that should be dropped.
        /// If no object is given, the agent drops all objects that it is carrying.
        /// </summary>
        /// <param name="dropObject">The object that the agent should drop. If null, all carried objects are dropped.</param>
        public AgentDropTask(GameObject dropObject = null)
        {
            DropObject = dropObject;
        }

        /// <summary>
        /// Starts the drop task
        /// </summary>
        /// <param name="agent">The agent which should execute the drop task</param>
        public override void StartExecution(Agent agent)
        {
            base.StartExecution(agent);
            if (DropObject == null)
            {
                DropAllItems(agent, agent.transform);
            }
            else
            {
                if (!DropObject.TryGetComponent<Item>(out var item))
                {
                    i5Debug.LogError($"The drop object {DropObject.name} does not have a Item component. " +
                        "Therefore, it cannot be dropped. Skipping this task.",
                        this);
                    FinishTaskAsFailed();
                    return;
                }
                DropOneItem(agent, item);
            }

            FinishTask();
        }


        private void DropAllItems(Agent agent, Transform currentTransform)
        {
            // Check if the current transform has the "ItemComponent"
            if (currentTransform.TryGetComponent<Item>(out var item))
            {
                DropOneItem(agent, item);
            }

            // Recursively check each child
            foreach (Transform child in currentTransform)
            {
                DropAllItems(agent, child);
            }
        }

        private void DropOneItem(Agent agent, Item item)
        {
            if (item == null)
            {
                return;
            }

            // only drop items that this agent is holding; Detach restores the item's original physics state
            MeshSockets meshSockets = agent.GetComponent<MeshSockets>();
            if (meshSockets == null || !meshSockets.TryGetSocket(item, out _))
            {
                return;
            }

            meshSockets.Detach(item);
        }

        public void Serialize(SerializationDataContainer serializer)
        {
            serializer.AddSerializedData("Drop Object", DropObject);
        }

        public void Deserialize(SerializationDataContainer serializer)
        {
            DropObject = serializer.GetSerializedGameobjects("Drop Object");
        }
    }
}