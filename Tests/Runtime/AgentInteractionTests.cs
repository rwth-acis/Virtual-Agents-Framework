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
            Time.timeScale = 1f;

            GameObject lightGameObject = new GameObject("Directional Light");
            Light lightComp = lightGameObject.AddComponent<Light>();
            lightComp.type = LightType.Directional;
            lightGameObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sceneObjects.Add(lightGameObject);

            GameObject floorGameObject = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floorGameObject.name = "TestFloor";
            floorGameObject.transform.position = Vector3.zero;
            floorGameObject.transform.localScale = new Vector3(3f, 1f, 3f);
            sceneObjects.Add(floorGameObject);

            NavMeshBuildSettings buildSettings = NavMesh.GetSettingsByID(0);
            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
            NavMeshBuilder.CollectSources(floorGameObject.transform, LayerMask.GetMask("Default"), NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            Bounds bounds = new Bounds(Vector3.zero, new Vector3(100f, 10f, 100f));
            NavMeshData navMeshData = NavMeshBuilder.BuildNavMeshData(buildSettings, sources, bounds, Vector3.zero, Quaternion.identity);
            navMeshDataInstance = NavMesh.AddNavMeshData(navMeshData);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Virtual Agents Framework/Runtime/Prefabs/AgentStandard.prefab");
            Assert.That(prefab, Is.Not.Null, "AgentStandard prefab not found at the specified path.");

            agentGameObject = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            taskSystem = agentGameObject.GetComponent<ScheduleBasedTaskSystem>();
            taskActions = new TaskActions(taskSystem);
            animator = agentGameObject.GetComponent<Animator>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Assert.That(hips, Is.Not.Null, "Hips bone transform not found on AgentStandard prefab.");
            sceneObjects.Add(agentGameObject);

            GameObject cameraGameObject = new GameObject("TestCamera");
            cameraGameObject.AddComponent<Camera>();
            cameraGameObject.transform.position = new Vector3(0f, 2f, -4f);
            cameraGameObject.transform.LookAt(new Vector3(0f, 1f, 0f));
            sceneObjects.Add(cameraGameObject);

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
            Time.timeScale = 1f;

            foreach (GameObject obj in sceneObjects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }
            sceneObjects.Clear();

            if (navMeshDataInstance.valid)
            {
                navMeshDataInstance.Remove();
            }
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
    }
}
