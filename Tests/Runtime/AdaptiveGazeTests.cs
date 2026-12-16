using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace i5.VirtualAgents.Tests
{
    public class AdaptiveGazeTests
    {
        private readonly List<GameObject> sceneObjects = new List<GameObject>();
        private NavMeshDataInstance navMeshDataInstance;
        private AdaptiveGaze gaze;
        private AdaptiveGazeTarget gazeTarget;

        [SetUp]
        public void SetUp()
        {
#if !UNITY_EDITOR
            Assert.Ignore("Skipping test: Loading prefabs via AssetDatabase is only supported in the Unity Editor.");
#else
            navMeshDataInstance = TestSceneBuilder.CreateEnvironment(sceneObjects);
            GameObject agentGameObject = TestSceneBuilder.InstantiateAgent(sceneObjects);
            gaze = agentGameObject.GetComponent<AdaptiveGaze>();
            Assert.That(gaze, Is.Not.Null, "The standard agent has no AdaptiveGaze component.");

            GameObject targetObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            targetObject.name = "GazeTarget";
            targetObject.transform.localScale = Vector3.one * 0.3f;
            targetObject.transform.position = new Vector3(0f, 1.5f, 2f);
            gazeTarget = targetObject.AddComponent<AdaptiveGazeTarget>();
            sceneObjects.Add(targetObject);
#endif
        }

        [TearDown]
        public void TearDown()
        {
            TestSceneBuilder.TearDown(sceneObjects, navMeshDataInstance);
        }

        private static FieldInfo Field(object instance, string name, System.Type type = null)
        {
            FieldInfo field = (type ?? instance.GetType()).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(field, Is.Not.Null, $"Field {name} not found.");
            return field;
        }

        // The transform that the gaze currently aims at (null if it doesn't aim at anything)
        private Transform AimedAtTransform()
        {
            object aimScript = Field(gaze, "aimScript").GetValue(gaze);
            if (aimScript == null)
            {
                return null;
            }
            return (Transform)Field(aimScript, "targetTransform", typeof(AimAt)).GetValue(aimScript);
        }

        // Makes the gaze pick the target at once and then prevents any further regular detection
        private IEnumerator LetGazeLookAtTargetAndStopDetection()
        {
            gaze.Activate();
            yield return null;
            Field(gaze, "cumulativeHighestChance").SetValue(gaze, 1f);
            Field(gaze, "cumulativeSecondChance").SetValue(gaze, 1f);
            Field(gaze, "cumulativeThirdChance").SetValue(gaze, 1f);
            Field(gaze, "cumulativeRandomChance").SetValue(gaze, 1f);
            Field(gaze, "cumulativeIdleChance").SetValue(gaze, 1f);
            Field(gaze, "detectionIntervalWhenIdle").SetValue(gaze, 0.05f);

            yield return TestSceneBuilder.WaitUntil(() => AimedAtTransform() == gazeTarget.Target, 3f);
            Assert.That(AimedAtTransform(), Is.EqualTo(gazeTarget.Target), "The gaze did not pick the target.");

            // A very long interval, so that the regular detection can't be the reason why the gaze stops
            Field(gaze, "detectionIntervalWhenIdle").SetValue(gaze, 1000f);
            Field(gaze, "detectionIntervalWhenWalking").SetValue(gaze, 1000f);
            Field(gaze, "detectionInterval").SetValue(gaze, 1000f);
            Field(gaze, "timer").SetValue(gaze, 0f);
        }

        [UnityTest]
        public IEnumerator DisabledTarget_StopsAiming()
        {
            yield return LetGazeLookAtTargetAndStopDetection();

            gazeTarget.enabled = false;
            yield return TestSceneBuilder.WaitUntil(() => AimedAtTransform() == null, 0.5f);

            Assert.That(AimedAtTransform(), Is.Null, "The gaze still aims at a disabled target.");
        }

        [UnityTest]
        public IEnumerator TargetThatCannotBeLookedAtAnymore_StopsAiming()
        {
            yield return LetGazeLookAtTargetAndStopDetection();

            gazeTarget.canCurrentlyBeLookedAt = false;
            yield return TestSceneBuilder.WaitUntil(() => AimedAtTransform() == null, 0.5f);

            Assert.That(AimedAtTransform(), Is.Null, "The gaze still aims at a target that can't be looked at.");
        }
    }
}
