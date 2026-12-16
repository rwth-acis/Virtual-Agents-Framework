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

        private Chair CreateWheelchair(Vector3 position)
        {
            GameObject chairObject = TestSceneBuilder.InstantiatePrefab(WheelchairPath, position, sceneObjects);
            Chair chair = chairObject.GetComponent<Chair>();
            Assert.That(chair, Is.Not.Null);
            return chair;
        }

        private IEnumerator SitOn(Chair chair)
        {
            taskActions.GoToAndSit(chair);
            yield return TestSceneBuilder.WaitUntil(() => agent.CurrentChair == chair && chair.transform.parent == agent.transform, 30f);
            Assert.That(agent.CurrentChair, Is.EqualTo(chair), "The agent did not sit down on the chair in time.");
        }

        /// <summary>
        /// Standing up from a chair that the agent doesn't sit on fails and changes nothing
        /// </summary>
        [UnityTest]
        public IEnumerator StandUp_FromOtherChair_FailsAndChangesNothing()
        {
            Chair chair = CreateWheelchair(new Vector3(0f, 0f, 3f));
            Chair otherChair = CreateWheelchair(new Vector3(3f, 0f, 3f));
            yield return new WaitForSeconds(0.5f);
            yield return SitOn(chair);

            LogAssert.ignoreFailingMessages = true;
            AgentBaseTask standUp = taskActions.StandUp(otherChair);
            yield return TestSceneBuilder.WaitUntil(() => standUp.IsFinished, 5f);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(standUp.State, Is.EqualTo(TaskState.Failure));
            Assert.That(agent.CurrentChair, Is.EqualTo(chair));
            Assert.That(chair.CurrentOccupant, Is.EqualTo(agent));
            Assert.That(chair.transform.parent, Is.EqualTo(agent.transform));
            Assert.That(agent.GetComponent<Animator>().GetBool("Sitting"), Is.True);
        }

        /// <summary>
        /// Standing up while already standing succeeds, also without a chair
        /// </summary>
        [UnityTest]
        public IEnumerator StandUp_WhileStanding_WithoutChair_Succeeds()
        {
            yield return new WaitForSeconds(0.5f);

            AgentBaseTask standUp = taskActions.StandUp();
            yield return TestSceneBuilder.WaitUntil(() => standUp.IsFinished, 5f);

            Assert.That(standUp.State, Is.EqualTo(TaskState.Success));
        }

        /// <summary>
        /// A task without an explicit chair resolves the chair again each time it runs
        /// </summary>
        [UnityTest]
        public IEnumerator StandUp_ReusedTaskWithoutChair_WorksOnSecondChair()
        {
            Chair chairA = CreateWheelchair(new Vector3(0f, 0f, 3f));
            Chair chairB = CreateWheelchair(new Vector3(3f, 0f, 3f));
            yield return new WaitForSeconds(0.5f);
            AgentSittingTask standUp = new AgentSittingTask(null, SittingDirection.STANDUP);

            yield return SitOn(chairA);
            taskSystem.ScheduleTask(standUp, 0);
            yield return TestSceneBuilder.WaitUntil(() => standUp.IsFinished, 10f);
            Assert.That(standUp.State, Is.EqualTo(TaskState.Success));
            Assert.That(agent.CurrentChair, Is.Null);

            yield return SitOn(chairB);
            standUp.Reset();
            taskSystem.ScheduleTask(standUp, 0);
            yield return TestSceneBuilder.WaitUntil(() => standUp.IsFinished, 10f);

            Assert.That(standUp.State, Is.EqualTo(TaskState.Success), "The reused task kept the first chair.");
            Assert.That(agent.CurrentChair, Is.Null);
            Assert.That(chairB.CurrentOccupant, Is.Null);
        }

        /// <summary>
        /// The chair of a StandUp without chair is resolved when the task starts, not when it is scheduled
        /// </summary>
        [UnityTest]
        public IEnumerator StandUp_SitOnOtherChairAndStandUp_ScheduledTogether_AllSucceed()
        {
            Chair chairA = CreateWheelchair(new Vector3(0f, 0f, 3f));
            Chair chairB = CreateWheelchair(new Vector3(3f, 0f, 3f));
            yield return new WaitForSeconds(0.5f);
            yield return SitOn(chairA);

            AgentBaseTask firstStandUp = taskActions.StandUp();
            AgentBaseTask sitOnB = taskActions.GoToAndSit(chairB);
            AgentBaseTask secondStandUp = taskActions.StandUp();
            yield return TestSceneBuilder.WaitUntil(() => secondStandUp.IsFinished, 60f);

            Assert.That(firstStandUp.State, Is.EqualTo(TaskState.Success));
            Assert.That(sitOnB.State, Is.EqualTo(TaskState.Success));
            Assert.That(secondStandUp.State, Is.EqualTo(TaskState.Success));
            Assert.That(agent.CurrentChair, Is.Null);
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
