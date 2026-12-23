using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;

namespace i5.VirtualAgents.Tests
{
    public class AgentInteractionTests
    {
        private readonly List<GameObject> sceneObjects = new List<GameObject>();
        private GameObject agentGameObject;
        private ScheduleBasedTaskSystem taskSystem;
        private TaskActions taskActions;
        private Animator animator;
        private Transform hips;
        private AnimationClip wateringClip;
        private NavMeshDataInstance navMeshDataInstance;

        [SetUp]
        public void SetUp()
        {
#if !UNITY_EDITOR
            Assert.Ignore("Skipping test: Loading standard prefabs via AssetDatabase is only supported in the Unity Editor.");
#else
            navMeshDataInstance = TestSceneBuilder.CreateEnvironment(sceneObjects);

            agentGameObject = TestSceneBuilder.InstantiateAgent(sceneObjects);
            taskSystem = agentGameObject.GetComponent<ScheduleBasedTaskSystem>();
            taskActions = new TaskActions(taskSystem);
            animator = agentGameObject.GetComponent<Animator>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Assert.That(hips, Is.Not.Null, "Hips bone transform not found on AgentStandard prefab.");

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Virtual Agents Framework/Runtime/Animations/mesh2motion/watering.fbx"))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    wateringClip = clip;
                    break;
                }
            }
            Assert.That(wateringClip, Is.Not.Null, "Watering AnimationClip not found in watering.fbx.");
#endif
        }

        [TearDown]
        public void TearDown()
        {
            TestSceneBuilder.TearDown(sceneObjects, navMeshDataInstance);
        }

        /// <summary>
        /// Reproduces the ~1s ground dip when starting a Base Layer interaction while a rotation transition is active.
        /// </summary>
        [UnityTest]
        public IEnumerator InteractOnBaseLayer_WhileRotating_DoesNotDropIntoGround()
        {
            yield return new WaitForSeconds(0.5f);
            float baselineHipsY = hips.position.y;

            GameObject target = new GameObject("InteractionTarget");
            target.transform.position = new Vector3(0f, 0.5f, 1.5f);
            sceneObjects.Add(target);

            // Start rotating on another layer so Base Layer enters Idle | Walk -> Rotation
            taskSystem.ScheduleTask(new AgentRotationTask(180f, true), 0, "Right Arm");

            float waitTimeout = 0.5f;
            float waitElapsed = 0f;
            while (!animator.IsInTransition(0) && waitElapsed < waitTimeout)
            {
                yield return null;
                waitElapsed += Time.deltaTime;
            }
            Assert.That(animator.IsInTransition(0), Is.True, "Expected Base Layer to be in the Idle | Walk -> Rotation transition.");

            // Interrupting the active Base Layer transition with CrossFade reproduces the drop into the ground
            AgentBaseTask interaction = taskActions.Interact(wateringClip, target, InteractionIKMode.None, "Base Layer", 1.5f);

            float minHipsY = hips.position.y;
            float elapsed = 0f;
            while (elapsed < 1.5f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (hips.position.y < minHipsY)
                {
                    minHipsY = hips.position.y;
                }
            }

            Assert.That(
                minHipsY,
                Is.GreaterThan(baselineHipsY - 0.15f),
                $"Agent hips dipped into the ground during Base Layer interaction while rotating (baseline={baselineHipsY:F3}m, min={minHipsY:F3}m)."
            );
            yield return TestSceneBuilder.WaitUntil(() => interaction.IsFinished, 3f);
            Assert.That(interaction.State, Is.EqualTo(TaskState.Success), "The interaction did not start and end successfully.");
        }

        /// <summary>
        /// Reproduces the ground dip via GoToAndInteract on Base Layer when the pre-interaction rotation is short
        /// and finishes before the Base Layer rotation transition has completed.
        /// </summary>
        [UnityTest]
        public IEnumerator GoToAndInteract_AfterSmallRotation_DoesNotDropIntoGround()
        {
            yield return new WaitForSeconds(0.5f);
            float baselineHipsY = hips.position.y;

            GameObject target = new GameObject("CloseAngledTarget");
            target.transform.position = Quaternion.Euler(0f, -15f, 0f) * Vector3.forward * 1.5f;
            sceneObjects.Add(target);

            AgentBaseTask interaction = taskActions.GoToAndInteract(wateringClip, target, InteractionIKMode.None, "Base Layer", 1.5f, minDistance: 2.0f);

            float minHipsY = hips.position.y;
            float elapsed = 0f;
            while (elapsed < 2.0f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (hips.position.y < minHipsY)
                {
                    minHipsY = hips.position.y;
                }
            }

            Assert.That(
                minHipsY,
                Is.GreaterThan(baselineHipsY - 0.15f),
                $"Agent hips dipped into the ground during GoToAndInteract after a small rotation (baseline={baselineHipsY:F3}m, min={minHipsY:F3}m)."
            );
            yield return TestSceneBuilder.WaitUntil(() => interaction.IsFinished, 3f);
            Assert.That(interaction.State, Is.EqualTo(TaskState.Success), "The interaction did not start and end successfully.");
        }

        /// <summary>
        /// If Reach IK cannot be set up (here: no MeshSockets), the contact event must still fire via the timer fallback.
        /// </summary>
        [UnityTest]
        public IEnumerator ReachWithoutMeshSockets_FiresContactEvent()
        {
            Interactable interactable = CreateInteractable(new Vector3(0f, 1f, 1f), InteractionIKMode.Reach, out EventRecorder events);
            Object.DestroyImmediate(agentGameObject.GetComponent<MeshSockets>());
            yield return null;
            LogAssert.ignoreFailingMessages = true;

            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => task.IsFinished, 8f);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(task.State, Is.EqualTo(TaskState.Success));
            Assert.That(events.Started, Is.True, "OnInteractionStarted did not fire.");
            Assert.That(events.Contact, Is.True, "OnInteractionContact did not fire although Reach IK could not be set up.");
            Assert.That(events.Ended, Is.True, "OnInteractionEnded did not fire.");
        }

        /// <summary>
        /// GoToAndInteract with an explicit clip has to hand the Interactable of the target to the task so its events fire
        /// </summary>
        [UnityTest]
        public IEnumerator GoToAndInteractWithClip_OnInteractable_FiresEvents()
        {
            Interactable interactable = CreateInteractable(new Vector3(0f, 0.5f, 3f), InteractionIKMode.None, out EventRecorder events);
            yield return new WaitForSeconds(0.5f);

            AgentBaseTask bundle = taskActions.GoToAndInteract(wateringClip, interactable.gameObject, InteractionIKMode.None, "Right Arm", 1f, minDistance: 1.5f);
            yield return TestSceneBuilder.WaitUntil(() => bundle.IsFinished, 20f);

            Assert.That(bundle.State, Is.EqualTo(TaskState.Success));
            Assert.That(events.Started, Is.True, "OnInteractionStarted did not fire.");
            Assert.That(events.Contact, Is.True, "OnInteractionContact did not fire.");
            Assert.That(events.Ended, Is.True, "OnInteractionEnded did not fire.");
        }

        private const string RightArmPlaceholder = "RightPlaceholder";

        // A fresh override controller that wraps the base controller of the agent prefab
        private AnimatorOverrideController CreateSharedController()
        {
            RuntimeAnimatorController current = animator.runtimeAnimatorController;
            while (current is AnimatorOverrideController overrideController)
            {
                current = overrideController.runtimeAnimatorController;
            }
            return new AnimatorOverrideController(current);
        }

        /// <summary>
        /// An interaction must never write into an override controller that other agents (or an asset) share
        /// </summary>
        [UnityTest]
        public IEnumerator Interact_WithSharedOverrideController_DoesNotChangeSourceOrOtherAgent()
        {
            GameObject otherAgentGameObject = TestSceneBuilder.InstantiatePrefab(TestSceneBuilder.AgentPrefabPath, new Vector3(3f, 0f, 0f), sceneObjects);
            Agent agent = agentGameObject.GetComponent<Agent>();
            Agent otherAgent = otherAgentGameObject.GetComponent<Agent>();
            yield return null;

            AnimatorOverrideController source = CreateSharedController();
            AnimationClip originalClip = source[RightArmPlaceholder];
            animator.runtimeAnimatorController = source;
            otherAgentGameObject.GetComponent<Animator>().runtimeAnimatorController = source;

            Interactable interactable = CreateInteractable(new Vector3(0f, 1f, 1f), InteractionIKMode.None, out EventRecorder events);
            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => task.IsFinished, 5f);
            AnimatorOverrideController otherController = otherAgent.EnsureOverrideController();

            Assert.That(task.State, Is.EqualTo(TaskState.Success));
            Assert.That(source[RightArmPlaceholder], Is.EqualTo(originalClip), "The shared override controller was changed.");
            Assert.That(agent.OverrideController, Is.Not.Null.And.Not.SameAs(source));
            Assert.That(agent.OverrideController, Is.Not.SameAs(otherController), "Two agents share one override controller.");
            Assert.That(otherController[RightArmPlaceholder], Is.EqualTo(originalClip), "The other agent was affected.");
            Assert.That(animator.runtimeAnimatorController, Is.SameAs(agent.OverrideController));
            Assert.That(agent.OverrideController[RightArmPlaceholder], Is.EqualTo(wateringClip));
        }

        /// <summary>
        /// The agent's own copy is destroyed together with the agent
        /// </summary>
        [UnityTest]
        public IEnumerator Agent_OwnOverrideController_IsDestroyedWithAgent()
        {
            Agent agent = agentGameObject.GetComponent<Agent>();
            yield return null;
            AnimatorOverrideController own = agent.OverrideController;
            Assert.That(own, Is.Not.Null);
            Assert.That(agent.EnsureOverrideController(), Is.SameAs(own), "The existing copy has to be reused.");

            Object.Destroy(agentGameObject);
            yield return null;

            Assert.That(own == null, Is.True, "The override controller copy was leaked.");
        }

        /// <summary>
        /// A user controller that wraps the agent's own copy must keep working when the agent makes its own copy of it
        /// </summary>
        [UnityTest]
        public IEnumerator Interact_WithControllerWrappingAgentsCopy_KeepsAnimatorValid()
        {
            Agent agent = agentGameObject.GetComponent<Agent>();
            yield return null;
            animator.runtimeAnimatorController = new AnimatorOverrideController(agent.OverrideController);

            Interactable interactable = CreateInteractable(new Vector3(0f, 1f, 1f), InteractionIKMode.None, out EventRecorder events);
            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => task.IsFinished, 5f);
            yield return null;
            yield return null;

            Assert.That(task.State, Is.EqualTo(TaskState.Success));
            AnimatorOverrideController current = (AnimatorOverrideController)animator.runtimeAnimatorController;
            Assert.That(current, Is.Not.Null);
            Assert.That(current.runtimeAnimatorController != null, Is.True, "The base controller of the animator was destroyed.");
            Assert.That(animator.layerCount, Is.GreaterThan(0));
        }

        private IEnumerator AbortReachDuringReach(bool useBodyIK)
        {
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            sockets.InitializeSocketMap();
            Interactable interactable = CreateInteractable(new Vector3(0f, 1f, 1f), InteractionIKMode.Reach, out EventRecorder events);
            interactable.Duration = 3f;
            interactable.MaxWeight = 1f;
            interactable.UseBodyIK = useBodyIK;
            yield return new WaitForSeconds(0.5f);

            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => task.State == TaskState.Running, 3f);
            yield return new WaitForSeconds(0.15f);
            Assert.That(events.Contact, Is.False, "The abort has to happen before the peak of the reach.");

            taskSystem.ClearAllLayers();
            yield return null;
            Assert.That(task.State, Is.EqualTo(TaskState.Aborted));

            float maxArmWeight = 0f;
            float maxHipWeight = 0f;
            float elapsed = 0f;
            while (elapsed < 1f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                maxArmWeight = Mathf.Max(maxArmWeight, sockets.TwoBoneIKConstraintRightArm.weight);
                maxHipWeight = Mathf.Max(maxHipWeight, sockets.MultiParentConstraintHip.weight);
            }

            Assert.That(maxArmWeight, Is.EqualTo(0f).Within(0.001f), "The reach routine kept running after the abort.");
            Assert.That(maxHipWeight, Is.EqualTo(0f).Within(0.001f), "The reach routine kept moving the hips after the abort.");
            Assert.That(events.Contact, Is.False, "OnInteractionContact fired after the interaction was aborted.");
        }

        [UnityTest]
        public IEnumerator AbortFullBodyReach_StopsTheReachRoutine()
        {
            yield return AbortReachDuringReach(true);
        }

        [UnityTest]
        public IEnumerator AbortArmOnlyReach_StopsTheReachRoutine()
        {
            yield return AbortReachDuringReach(false);
        }

        private IEnumerator InteractWithoutDuration(InteractionIKMode ikMode, bool useBodyIK, bool removeTip = false)
        {
            Interactable interactable = CreateInteractable(new Vector3(0f, 1f, 1f), ikMode, out EventRecorder events);
            interactable.Duration = 0f;
            interactable.UseBodyIK = useBodyIK;
            if (removeTip)
            {
                agentGameObject.GetComponent<MeshSockets>().TwoBoneIKConstraintRightArm.data.tip = null;
            }
            yield return null;
            LogAssert.ignoreFailingMessages = removeTip;

            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => task.IsFinished, 2f);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(task.State, Is.EqualTo(TaskState.Success), "An interaction without duration did not finish.");
            Assert.That(events.Started, Is.True, "OnInteractionStarted did not fire.");
            Assert.That(events.Contact, Is.True, "OnInteractionContact did not fire.");
            Assert.That(events.Ended, Is.True, "OnInteractionEnded did not fire.");
        }

        [UnityTest]
        public IEnumerator InteractWithDuration0_NoIK_Finishes()
        {
            yield return InteractWithoutDuration(InteractionIKMode.None, true);
        }

        [UnityTest]
        public IEnumerator InteractWithDuration0_ReachFullBody_Finishes()
        {
            yield return InteractWithoutDuration(InteractionIKMode.Reach, true);
        }

        [UnityTest]
        public IEnumerator InteractWithDuration0_ReachArmOnly_Finishes()
        {
            yield return InteractWithoutDuration(InteractionIKMode.Reach, false);
        }

        [UnityTest]
        public IEnumerator InteractReachArmOnly_WithoutTip_FinishesAndFiresContact()
        {
            yield return InteractWithoutDuration(InteractionIKMode.Reach, false, removeTip: true);
        }

        /// <summary>
        /// Legs and hips must not stay pinned while the agent walks away during a full body reach
        /// </summary>
        [UnityTest]
        public IEnumerator GoToAndInteractInSameFrame_ReleasesLegsWhileWalking()
        {
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            sockets.InitializeSocketMap();
            Interactable interactable = CreateInteractable(new Vector3(1.5f, 1f, 2f), InteractionIKMode.Reach, out EventRecorder events);
            interactable.Duration = 4f;
            yield return new WaitForSeconds(0.5f);

            taskActions.GoTo(new Vector3(0f, 0f, 8f));
            AgentBaseTask task = taskActions.Interact(interactable);
            float maxLegWeight = 0f;
            yield return TestSceneBuilder.WaitUntil(() =>
            {
                maxLegWeight = Mathf.Max(maxLegWeight, sockets.TwoBoneIKConstraintLeftLeg.weight);
                return agentGameObject.transform.position.z > 1f;
            }, 5f);
            Assert.That(agentGameObject.transform.position.z, Is.GreaterThan(1f), "The agent didn't walk far enough, so the test checks nothing.");
            yield return new WaitForSeconds(0.4f);

            Assert.That(task.State, Is.EqualTo(TaskState.Running), "The interaction should still run while the agent walks.");
            Assert.That(maxLegWeight, Is.GreaterThan(0.5f), "The legs were never pinned, so the test checks nothing.");
            Assert.That(sockets.TwoBoneIKConstraintLeftLeg.weight, Is.LessThan(0.01f), "The left leg is still pinned although the agent walks.");
            Assert.That(sockets.TwoBoneIKConstraintRightLeg.weight, Is.LessThan(0.01f), "The right leg is still pinned although the agent walks.");
            Assert.That(sockets.MultiParentConstraintHip.weight, Is.LessThan(0.01f), "The hips are still pinned although the agent walks.");
        }

        /// <summary>
        /// Spine and arm must not twist towards a target that the agent has walked past
        /// </summary>
        [UnityTest]
        public IEnumerator WalkingPastTarget_SpineAndArmFadeOutBehindTheAgent_TaskStillSucceeds()
        {
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            sockets.InitializeSocketMap();
            Interactable interactable = CreateInteractable(new Vector3(0.6f, 1f, 2f), InteractionIKMode.Reach, out EventRecorder events);
            interactable.Duration = 7f;
            interactable.MaxWeight = 1f;
            yield return new WaitForSeconds(0.5f);

            taskActions.GoTo(new Vector3(0f, 0f, 8f));
            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => agentGameObject.transform.position.z > 4f, 10f);
            Assert.That(agentGameObject.transform.position.z, Is.GreaterThan(4f), "The agent didn't walk far enough, so the test checks nothing.");
            yield return new WaitForSeconds(0.5f);

            Assert.That(task.State, Is.EqualTo(TaskState.Running), "The interaction should still run.");
            Assert.That(sockets.MultiAimConstraintSpine.weight, Is.LessThan(0.05f), "The spine still twists towards a target behind the agent.");
            Assert.That(sockets.TwoBoneIKConstraintRightArm.weight, Is.LessThan(0.05f), "The arm still reaches towards a target behind the agent.");

            yield return TestSceneBuilder.WaitUntil(() => task.IsFinished, 15f);
            Assert.That(task.State, Is.EqualTo(TaskState.Success));
        }

        /// <summary>
        /// The arm-only retract must start from the faded weight, so the arm doesn't swing back to a target behind the agent
        /// </summary>
        [UnityTest]
        public IEnumerator ArmOnlyReach_WalkingPastTarget_RetractDoesNotSnapArmBack()
        {
            MeshSockets sockets = agentGameObject.GetComponent<MeshSockets>();
            sockets.InitializeSocketMap();
            Interactable interactable = CreateInteractable(new Vector3(0.6f, 1f, 2f), InteractionIKMode.Reach, out EventRecorder events);
            interactable.UseBodyIK = false;
            interactable.Duration = 6f;
            interactable.MaxWeight = 1f;
            yield return new WaitForSeconds(0.5f);

            taskActions.GoTo(new Vector3(0f, 0f, 8f));
            AgentBaseTask task = taskActions.Interact(interactable);
            yield return TestSceneBuilder.WaitUntil(() => agentGameObject.transform.position.z > 4.5f, 10f);
            Assert.That(agentGameObject.transform.position.z, Is.GreaterThan(4.5f), "The agent didn't walk far enough, so the test checks nothing.");

            float maxArmWeight = 0f;
            yield return TestSceneBuilder.WaitUntil(() =>
            {
                maxArmWeight = Mathf.Max(maxArmWeight, sockets.TwoBoneIKConstraintRightArm.weight);
                return task.IsFinished;
            }, 15f);

            Assert.That(task.State, Is.EqualTo(TaskState.Success));
            Assert.That(maxArmWeight, Is.LessThan(0.05f), "The arm swung back towards a target behind the agent while retracting.");
        }

        private Interactable CreateInteractable(Vector3 position, InteractionIKMode ikMode, out EventRecorder events)
        {
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "InteractableTarget";
            target.transform.localScale = Vector3.one * 0.3f;
            target.transform.position = position;
            sceneObjects.Add(target);

            Interactable interactable = target.AddComponent<Interactable>();
            interactable.InteractionClip = wateringClip;
            interactable.LayerName = "Right Arm";
            interactable.IkMode = ikMode;
            interactable.Duration = 1f;

            EventRecorder recorder = new EventRecorder();
            interactable.OnInteractionStarted.AddListener(() => recorder.Started = true);
            interactable.OnInteractionContact.AddListener(() => recorder.Contact = true);
            interactable.OnInteractionEnded.AddListener(() => recorder.Ended = true);
            events = recorder;
            return interactable;
        }

        private class EventRecorder
        {
            public bool Started;
            public bool Contact;
            public bool Ended;
        }
    }
}
