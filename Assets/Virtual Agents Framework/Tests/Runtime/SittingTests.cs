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
    public class SittingTests
    {
        private const string WheelchairPath = "Assets/Virtual Agents Framework/Runtime/SampleAssets/Models/Wheelchair.prefab";

        private readonly List<GameObject> sceneObjects = new List<GameObject>();
        private NavMeshDataInstance navMeshDataInstance;
        private Agent agent;
        private ScheduleBasedTaskSystem taskSystem;
        private TaskActions taskActions;

        [SetUp]
        public void SetUp()
        {
#if !UNITY_EDITOR
            Assert.Ignore("Skipping test: Loading prefabs via AssetDatabase is only supported in the Unity Editor.");
#else
            navMeshDataInstance = TestSceneBuilder.CreateEnvironment(sceneObjects);
            GameObject agentGameObject = TestSceneBuilder.InstantiateAgent(sceneObjects);
            agent = agentGameObject.GetComponent<Agent>();
            taskSystem = agentGameObject.GetComponent<ScheduleBasedTaskSystem>();
            taskActions = new TaskActions(taskSystem);
#endif
        }

        [TearDown]
        public void TearDown()
        {
            TestSceneBuilder.TearDown(sceneObjects, navMeshDataInstance);
        }

        /// <summary>
        /// A movable chair that is parented to the agent while sitting has to be unparented when the stand up is aborted
        /// </summary>
        [UnityTest]
        public IEnumerator AbortStandUp_MovableChair_UnparentsChair()
        {
            GameObject chairObject = TestSceneBuilder.InstantiatePrefab(WheelchairPath, new Vector3(0f, 0f, 3f), sceneObjects);
            Chair chair = chairObject.GetComponent<Chair>();
            Assert.That(chair, Is.Not.Null);
            Assert.That(chair.CanMove && chair.AutoParentToAgent, Is.True, "The test needs a movable chair that parents to the agent.");

            yield return new WaitForSeconds(0.5f);
            taskActions.GoToAndSit(chair);
            yield return TestSceneBuilder.WaitUntil(() => agent.CurrentChair == chair && chair.transform.parent == agent.transform, 30f);
            Assert.That(chair.transform.parent, Is.EqualTo(agent.transform), "The agent did not sit down on the chair in time.");

            AgentBaseTask standUp = taskActions.StandUp(chair);
            yield return TestSceneBuilder.WaitUntil(() => standUp.State == TaskState.Running, 5f);
            Assert.That(standUp.State, Is.EqualTo(TaskState.Running));
            yield return new WaitForSeconds(0.2f);
            Assert.That(chair.transform.parent, Is.EqualTo(agent.transform), "The chair should still be parented while standing up.");

            taskSystem.ClearAllLayers();
            yield return null;

            Assert.That(standUp.State, Is.EqualTo(TaskState.Aborted));
            Assert.That(chair.transform.parent, Is.Null, "The chair stayed parented to the agent after the stand up was aborted.");
            Assert.That(chair.CurrentOccupant, Is.Null);
            Assert.That(agent.CurrentChair, Is.Null);
        }
    }
}
