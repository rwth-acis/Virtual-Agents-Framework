using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using i5.VirtualAgents.Examples;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace i5.VirtualAgents
{
    public class TestAllSamples
#if !SAMPLES_PACKAGED
: IPrebuildSetup, IPostBuildCleanup
#endif
    {
#if !SAMPLES_PACKAGED

        // Paths to the scenes that are included in the samples
        private readonly Dictionary<string, string> pathToScenes = new()
        {
            { "Navigation", "Assets/Virtual Agents Framework/Samples/1_Navigation Sample/Navigation Sample.unity" },
            { "Dynamic Navigation", "Assets/Virtual Agents Framework/Samples/3_DynamicNavigation/Dynamic Navigation Sample.unity" },
            { "Item Pick Up", "Assets/Virtual Agents Framework/Samples/11_ItemPickUpSample/Item Pick Up Sample.unity" },
            { "Adaptive Gaze", "Assets/Virtual Agents Framework/Samples/10_AdaptiveGazeSample/Adaptive Gaze Sample.unity" },
            { "Aiming", "Assets/Virtual Agents Framework/Samples/8_Aiming Sample/Aiming Sample.unity" },
            { "Independent Tasks", "Assets/Virtual Agents Framework/Samples/7_Parallel Tasks Sample/Independent Tasks/Independent Tasks Sample.unity" },
            { "Synchronized Tasks", "Assets/Virtual Agents Framework/Samples/7_Parallel Tasks Sample/Synchronized Tasks/Synchronized Tasks Sample.unity" },
            { "Wait", "Assets/Virtual Agents Framework/Samples/2_Wait Sample/Wait Sample.unity" },
            { "TaskBundle", "Assets/Virtual Agents Framework/Samples/6_TaskBundle Sample/TaskBundle Sample.unity" },
            { "Rotation", "Assets/Virtual Agents Framework/Samples/4_Rotation Sample/Rotation Sample.unity" },
            { "Behaviour", "Assets/Virtual Agents Framework/Tests/Runtime/BehaviourTreeTestScene/BehaviourTreeSampleScene.unity" },
            { "Sitting", "Assets/Virtual Agents Framework/Samples/9_Sitting Sample/Sitting Sample.unity" },
            { "Multiple Agents", "Assets/Virtual Agents Framework/Samples/12_MultipleAgentsSample/Multiple Agents Sample.unity" }
        };

        //Method to set up the test, is called once before building the tests (IPrebuildSetup)
        public void Setup()
        {
#if UNITY_EDITOR // This is still executed for the build tests

            //Include all scenes in the build settings

            //Get the current build settings
            var includedScenes = EditorBuildSettings.scenes.ToList();

            //Add the scenes to the build settings if they are not already included
            foreach (var scene in pathToScenes)
            {
                bool alreadyIncluded = false;
                foreach (var sceneInBuildSettings in EditorBuildSettings.scenes)
                {
                    if (sceneInBuildSettings.path == scene.Value && sceneInBuildSettings.enabled == true)
                    {
                        alreadyIncluded = true;
                    }

                }
                if (alreadyIncluded == false)
                {
                    includedScenes.Add(new EditorBuildSettingsScene(scene.Value, true));
                }
            }



            EditorBuildSettings.scenes = includedScenes.ToArray();
#endif
        }
        //Method to cleanup the test, is called once after all tests have been run (IPostBuildCleanup)
        public void Cleanup()
        {
#if UNITY_EDITOR // This is still executed for the build tests
            // Remove the scenes that were added to the build settings
            var includedScenes = EditorBuildSettings.scenes.ToList();
            foreach (var scene in pathToScenes)
            {
                includedScenes.RemoveAll(x => x.path == scene.Value);
            }
            EditorBuildSettings.scenes = includedScenes.ToArray();

#endif
        }

        //Method to setup the test, is called once before each test (SetUp)
        [SetUp]
        public void SetUpTest()
        {
            // Set the time scale to speed up the simulation
            // Also ensures that the simulation can handle frame drops
            Time.timeScale = 10f;
        }
        [TearDown]
        public void TearDownTest()
        {
            // Reset the time scale
            Time.timeScale = 1f;
        }

        /// <summary>
        /// Unloads the sample scene, so that its NavMesh and objects don't affect the tests that run afterwards
        /// </summary>
        [UnityTearDown]
        public IEnumerator UnloadSampleScene()
        {
            // Unity can't unload the last scene, so an empty one takes its place. Scene names have to be unique
            Scene emptyScene = SceneManager.CreateScene($"Empty Test Scene {System.Guid.NewGuid()}");
            SceneManager.SetActiveScene(emptyScene);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != emptyScene && scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
        }

        private static GameObject FindControlledAgent<TController>(string sampleName) where TController : SampleScheduleController
        {
            var controller = Object.FindAnyObjectByType<TController>();
            Assert.That(controller, Is.Not.Null, $"No {typeof(TController).Name} found in the '{sampleName}' sample scene.");
            var agent = controller.agent?.gameObject;
            Assert.That(agent, Is.Not.Null, $"No Agent assigned on {typeof(TController).Name} in the '{sampleName}' sample scene.");
            return agent;
        }

        [UnityTest]
        public IEnumerator VerifySceneNavigation()
        {
            pathToScenes.TryGetValue("Navigation", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AgentNavigationController>("Navigation");
            yield return new WaitForSeconds(65);

            var Waypoint = GameObject.Find("Waypoint3");

            var vector3 = Agent.transform.position;
            var expected = Waypoint.transform.position;
            Assert.That(vector3, Is.EqualTo(expected).Using(new Vector3EqualityComparer(1f)),
                $"Agent in 'Navigation' sample did not reach Waypoint3 within 65s (position={vector3}, expected={expected}).");

        }
        [UnityTest]
        public IEnumerator VerifySceneDynamicNavigation()
        {
            pathToScenes.TryGetValue("Dynamic Navigation", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);

            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AgentDynamicNavigationController>("Dynamic Navigation");

            yield return new WaitForSeconds(50);

            //TODO: Add more sample specific asserts 
        }
        /// <summary>
        /// Verify that the agent dynamically walks around obstacles when set to follow the target object
        /// </summary>
        /// <returns></returns>
        [UnityTest]
        public IEnumerator VerifySceneDynamicNavigationWithMovingObstacles()
        {
            pathToScenes.TryGetValue("Dynamic Navigation", out string path);
            
            SceneManager.sceneLoaded -= OnSceneLoaded; // In case something went wrong before
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.LoadScene(path);
            void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                // Remove second waypoint from controller before it is scheduled in start method
                AgentDynamicNavigationController controller = GameObject.Find("Controller")?.GetComponent<AgentDynamicNavigationController>();
                Assert.That(controller, Is.Not.Null, "GameObject 'Controller' with AgentDynamicNavigationController component not found in 'Dynamic Navigation' scene.");
                controller.waypoints.RemoveAt(1);
                SceneManager.sceneLoaded -= OnSceneLoaded;
            }

            yield return null;
            var Agent = FindControlledAgent<AgentDynamicNavigationController>("Dynamic Navigation");
            var obstacle = GameObject.Find("Cube (7)");
            var waypoint = GameObject.Find("Waypoint1");
            Object.Destroy(GameObject.Find("Waypoint2"));
            Camera camera = GameObject.FindAnyObjectByType<Camera>();
            
            Assert.That(obstacle, Is.Not.Null, "GameObject 'Cube (7)' not found in 'Dynamic Navigation' scene.");
            Assert.That(waypoint, Is.Not.Null, "GameObject 'Waypoint1' not found in 'Dynamic Navigation' scene.");
            Assert.That(camera, Is.Not.Null, "No Camera found in 'Dynamic Navigation' scene.");

            // Top-down view to see the agent navigate past the obstacle
            camera.transform.position = new Vector3(-14, 20, 6);
            camera.transform.rotation = Quaternion.Euler(90, 0, 0);

            // Disable movement on the target, so that paths are not recalculated by the Movement Task
            waypoint.GetComponent<WaypointController>().enabled = false;
            waypoint.GetComponent<WaypointController>().StopAllCoroutines();


            // Obstacle setup: Make it a dynamic obstacle in the NevMesh and make it move
            obstacle.transform.position = new Vector3(-8,0.50f,3);
            Vector3 obstacleScale = obstacle.transform.localScale;
            obstacleScale.x = 14f;
            obstacle.transform.localScale = obstacleScale;
            NavMeshObstacle obsNevMesh = obstacle.AddComponent<NavMeshObstacle>();
            obsNevMesh.carving = true;
            obsNevMesh.carvingMoveThreshold = 0.1f;
            obsNevMesh.carvingTimeToStationary = 0.5f;
            obsNevMesh.carveOnlyStationary = false;

            WaypointController obsController = obstacle.AddComponent<WaypointController>();
            obsController.WaitTime = 1f;
            obsController.MoveDistance = 6;
            obsController.MoveLeft = false;
            obsController.MoveRight = false;
            
            // Check that the obstacle was not completely ignored and the target is already reached
            yield return new WaitForSeconds(12);
            float distanceToWaypoint = Vector3.Distance(Agent.transform.position, waypoint.transform.position);
            Assert.That(distanceToWaypoint, Is.GreaterThan(2f),
                $"Agent appears to have ignored the moving obstacle and reached Waypoint1 too early (distance={distanceToWaypoint:F2}m, expected > 2.0m).");
            
            // Check that the target was reached
            // Poll until the waypoint is reached instead of relying on a fixed delay, to avoid timing flakiness
            float timeout = 40f;
            float elapsed = 0f;
            distanceToWaypoint = Vector3.Distance(Agent.transform.position, waypoint.transform.position);
            while (distanceToWaypoint >= 0.75f && elapsed < timeout)
            {
                yield return new WaitForSeconds(0.5f);
                elapsed += 0.5f;
                distanceToWaypoint = Vector3.Distance(Agent.transform.position, waypoint.transform.position);
            }
            Assert.That(distanceToWaypoint, Is.LessThan(0.75f),
                $"Agent did not reach Waypoint1 after navigating past the moving obstacle (distance={distanceToWaypoint:F2}m, expected < 0.75m).");
        }
        
        [UnityTest]
        public IEnumerator VerifySceneItem()
        {
            pathToScenes.TryGetValue("Item Pick Up", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<ItemPickUpSampleController>("Item Pick Up");



            //Check if the agent is moving after 3 seconds
            yield return new WaitForSeconds(3);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Item Pick Up' sample to be moving after 3s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(45);
            //TODO: Add more sample specific asserts 
        }
        [UnityTest]
        public IEnumerator VerifySceneAdaptiveGaze()
        {
            pathToScenes.TryGetValue("Adaptive Gaze", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AdaptiveGazeSampleController>("Adaptive Gaze");

            //Check if the agent is moving after 5 seconds
            yield return new WaitForSeconds(8);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Adaptive Gaze' sample to be moving after 8s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(45);

            //TODO: Add more sample specific asserts 
        }
        [UnityTest]
        public IEnumerator VerifySceneAiming()
        {
            pathToScenes.TryGetValue("Aiming", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AimingSampleController>("Aiming");

            yield return new WaitForSeconds(20);

            //TODO: Add more sample specific asserts 
        }
        [UnityTest]
        public IEnumerator VerifySceneIndependentTasks()
        {
            pathToScenes.TryGetValue("Independent Tasks", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<IndependentTasksSampleController>("Independent Tasks");

            //Check if the agent is moving after 5 seconds
            yield return new WaitForSeconds(5);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Independent Tasks' sample to be moving after 5s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(45);

            //TODO: Add more sample specific asserts 
        }
        [UnityTest]
        public IEnumerator VerifySceneSynchronizedTasks()
        {
            pathToScenes.TryGetValue("Synchronized Tasks", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<SynchronizedTasksSampleController>("Synchronized Tasks");

            //Check if the agent is moving after 5 seconds
            yield return new WaitForSeconds(5);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Synchronized Tasks' sample to be moving after 5s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(45);

            //TODO: Add more sample specific asserts 
        }
        [UnityTest]
        public IEnumerator VerifySceneWait()
        {
            pathToScenes.TryGetValue("Wait", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<WaitSampleController>("Wait");

            yield return new WaitForSeconds(3);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Wait' sample to be moving after 3s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(5);

            //Check if the agent has stopped moving
            Vector3 velocityAfterWait = Agent.GetComponent<NavMeshAgent>().velocity;
            isMoving = velocityAfterWait != Vector3.zero;
            Assert.That(isMoving, Is.False, $"Expected agent in 'Wait' sample to have stopped moving after 8s, but NavMeshAgent.velocity was {velocityAfterWait}.");
            //TODO: Add more sample specific asserts
        }

        [UnityTest]
        public IEnumerator VerifyTaskBundle()
        {
            pathToScenes.TryGetValue("TaskBundle", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<TaskBundleController>("TaskBundle");

            yield return new WaitForSeconds(5);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'TaskBundle' sample to be moving after 5s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(30);

            //TODO: Add more sample specific asserts
        }


        [UnityTest]
        public IEnumerator VerifyBehaviourTree()
        {
            pathToScenes.TryGetValue("Behaviour", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = Object.FindAnyObjectByType<Agent>()?.gameObject;
            Assert.That(Agent, Is.Not.Null, "No Agent found in the 'Behaviour' sample scene.");

            //Check if the agent is moving after 5 seconds
            yield return new WaitForSeconds(5);
            bool isMoving = Agent.GetComponent<NavMeshAgent>().velocity != Vector3.zero;
            Assert.That(isMoving, Is.True, "Expected agent in 'Behaviour' sample to be moving after 5s (NavMeshAgent.velocity is zero).");

            yield return new WaitForSeconds(45);

            //TODO: Add more sample specific asserts
        }
        
        [UnityTest]
        public IEnumerator VerifyRotationTask()
        {
            pathToScenes.TryGetValue("Rotation", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AgentRotationController>("Rotation");

            yield return new WaitForSeconds(45);

            // Assert that rotation Y of agent is 7.044
            float rotationY = Agent.transform.rotation.eulerAngles.y;
            Assert.That(rotationY, Is.EqualTo(7.044f).Within(0.5f),
                $"Agent in 'Rotation' sample did not reach expected Y rotation after 45s (expected=7.044±0.5 deg, actual={rotationY:F3} deg).");

            //TODO: Add more sample specific asserts 
        }
        
        [UnityTest]
        public IEnumerator VerifySittingTask()
        {
            pathToScenes.TryGetValue("Sitting", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<AgentSittingController>("Sitting");

            yield return new WaitForSeconds(75);

            //TODO: Add more sample specific asserts
        }

        [UnityTest]
        public IEnumerator VerifyMultipleAgents()
        {
            pathToScenes.TryGetValue("Multiple Agents", out string path);
            AsyncOperation sceneLoaded = SceneManager.LoadSceneAsync(path);
            while (!sceneLoaded.isDone)
            {
                yield return null;
            }
            var Agent = FindControlledAgent<MultipleAgentsSampleController>("Multiple Agents");
            var controller = Object.FindAnyObjectByType<MultipleAgentsSampleController>();
            Assert.That(controller.agentTwo, Is.Not.Null, "No second Agent assigned in the 'Multiple Agents' sample scene.");

            yield return new WaitForSeconds(3);
            Assert.That(Agent.GetComponent<NavMeshAgent>().velocity, Is.Not.EqualTo(Vector3.zero),
                "Expected first agent in 'Multiple Agents' sample to be moving after 3s.");
            Assert.That(controller.agentTwo.GetComponent<NavMeshAgent>().velocity, Is.Not.EqualTo(Vector3.zero),
                "Expected second agent in 'Multiple Agents' sample to be moving after 3s.");

            yield return new WaitForSeconds(30);
        }
#endif
    }
}
