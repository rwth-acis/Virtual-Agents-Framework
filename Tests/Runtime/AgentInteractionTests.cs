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
            taskActions.Interact(wateringClip, target, InteractionIKMode.None, "Base Layer", 1.5f);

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

            taskActions.GoToAndInteract(wateringClip, target, InteractionIKMode.None, "Base Layer", 1.5f, minDistance: 2.0f);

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
