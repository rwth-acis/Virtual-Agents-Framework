using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Tests
{
    public class ItemTaskTests
    {
        private readonly List<GameObject> sceneObjects = new List<GameObject>();
        private NavMeshDataInstance navMeshDataInstance;
        private GameObject agentGameObject;
        private TaskActions taskActions;

        [SetUp]
        public void SetUp()
        {
#if !UNITY_EDITOR
            Assert.Ignore("Skipping test: Loading prefabs via AssetDatabase is only supported in the Unity Editor.");
#else
            navMeshDataInstance = TestSceneBuilder.CreateEnvironment(sceneObjects);
            agentGameObject = TestSceneBuilder.InstantiateAgent(sceneObjects);
            taskActions = new TaskActions(agentGameObject.GetComponent<ScheduleBasedTaskSystem>());
#endif
        }

        [TearDown]
        public void TearDown()
        {
            TestSceneBuilder.TearDown(sceneObjects, navMeshDataInstance);
        }

        // creates a kinematic item in front of the agent
        private Item CreateItem(Vector3 position)
        {
            GameObject itemObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            itemObject.name = "TestItem";
            itemObject.transform.localScale = Vector3.one * 0.2f;
            itemObject.transform.position = position;
            Rigidbody rb = itemObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            Item item = itemObject.AddComponent<Item>();
            item.CanBePickedUp = true;
            sceneObjects.Add(itemObject);
            return item;
        }

        [UnityTest]
        public IEnumerator Drop_ItemNotHeld_KeepsKinematicAndParent()
        {
            Item item = CreateItem(new Vector3(0f, 0.5f, 1f));
            yield return null;

            AgentBaseTask drop = taskActions.DropItem(item.gameObject);
            yield return TestSceneBuilder.WaitUntil(() => drop.IsFinished, 3f);

            Assert.That(drop.State, Is.EqualTo(TaskState.Success));
            Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True, "A drop task must not change items that the agent does not hold.");
            Assert.That(item.transform.parent, Is.Null);
        }

        [UnityTest]
        public IEnumerator Drop_HeldItem_RestoresOriginalKinematic()
        {
            Item item = CreateItem(new Vector3(0f, 0.5f, 1f));
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            sockets.InitializeSocketMap();
            sockets.Attach(item, MeshSockets.SocketId.RightHand);
            yield return null;
            Assert.That(sockets.TryGetSocket(item, out _), Is.True, "The item should be held before it is dropped.");

            AgentBaseTask drop = taskActions.DropItem(item.gameObject);
            yield return TestSceneBuilder.WaitUntil(() => drop.IsFinished, 3f);

            Assert.That(drop.State, Is.EqualTo(TaskState.Success));
            Assert.That(sockets.TryGetSocket(item, out _), Is.False, "The item should have been detached.");
            Assert.That(item.transform.parent, Is.Null);
            Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True, "The original kinematic state of the item should be restored.");
            Assert.That(item.IsPickedUp, Is.False);
        }

        /// <summary>
        /// The hand target follows the item over any distance, so an item that was moved away during the reach must not be attached
        /// </summary>
        [UnityTest]
        public IEnumerator PickUp_ItemMovedAwayDuringReach_FailsWithoutAttaching()
        {
            Item item = CreateItem(new Vector3(0f, 0.5f, 0.4f));
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            yield return null;
            LogAssert.ignoreFailingMessages = true;

            AgentBaseTask pickUp = taskActions.PickUp(item.gameObject);
            yield return TestSceneBuilder.WaitUntil(() => pickUp.State == TaskState.Running, 3f);
            yield return new WaitForSeconds(0.2f);
            Assert.That(pickUp.State, Is.EqualTo(TaskState.Running), "The pickup should still be reaching.");
            item.transform.position = new Vector3(5f, 0.5f, 0.4f);
            yield return TestSceneBuilder.WaitUntil(() => pickUp.IsFinished, 20f);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(pickUp.State, Is.EqualTo(TaskState.Failure));
            Assert.That(sockets.TryGetSocket(item, out _), Is.False, "The item was attached although it was out of range.");
            Assert.That(item.IsPickedUp, Is.False);
        }

        [UnityTest]
        public IEnumerator PickUp_WithoutMeshSockets_Fails()
        {
            Item item = CreateItem(new Vector3(0f, 0.5f, 0.4f));
            Object.DestroyImmediate(agentGameObject.GetComponent<MeshSockets>());
            yield return null;
            LogAssert.ignoreFailingMessages = true;

            AgentBaseTask pickUp = taskActions.PickUp(item.gameObject);
            yield return TestSceneBuilder.WaitUntil(() => pickUp.IsFinished, 3f);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(pickUp.State, Is.EqualTo(TaskState.Failure));
            Assert.That(item.IsPickedUp, Is.False);
        }
    }
}
