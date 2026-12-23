using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace i5.VirtualAgents.Tests
{
    /// <summary>
    /// Builds the common scene of the PlayMode tests: light, floor with a runtime NavMesh, camera and a standard agent
    /// </summary>
    internal static class TestSceneBuilder
    {
        public const string AgentPrefabPath = "Assets/Virtual Agents Framework/Runtime/Prefabs/AgentStandard.prefab";

        /// <summary>
        /// Creates a light, a floor with a NavMesh and a camera. Everything that is created is added to <paramref name="sceneObjects"/>.
        /// </summary>
        /// <returns>The NavMesh instance, which the caller has to remove in the tear down</returns>
        public static NavMeshDataInstance CreateEnvironment(List<GameObject> sceneObjects)
        {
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
            NavMeshDataInstance navMeshDataInstance = NavMesh.AddNavMeshData(navMeshData);

            GameObject cameraGameObject = new GameObject("TestCamera");
            cameraGameObject.AddComponent<Camera>();
            cameraGameObject.transform.position = new Vector3(0f, 2f, -4f);
            cameraGameObject.transform.LookAt(new Vector3(0f, 1f, 0f));
            sceneObjects.Add(cameraGameObject);

            return navMeshDataInstance;
        }

        /// <summary>
        /// Instantiates a prefab from the asset database (Editor only)
        /// </summary>
        public static GameObject InstantiatePrefab(string assetPath, Vector3 position, List<GameObject> sceneObjects)
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.That(prefab, Is.Not.Null, $"Prefab not found at {assetPath}.");
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            sceneObjects.Add(instance);
            return instance;
#else
            Assert.Ignore("Skipping test: Loading prefabs via AssetDatabase is only supported in the Unity Editor.");
            return null;
#endif
        }

        /// <summary>
        /// Instantiates the standard agent at the origin
        /// </summary>
        public static GameObject InstantiateAgent(List<GameObject> sceneObjects)
        {
            return InstantiatePrefab(AgentPrefabPath, Vector3.zero, sceneObjects);
        }

        /// <summary>
        /// Destroys all given objects and removes the NavMesh
        /// </summary>
        public static void TearDown(List<GameObject> sceneObjects, NavMeshDataInstance navMeshDataInstance)
        {
            Time.timeScale = 1f;
            foreach (GameObject obj in sceneObjects)
            {
                if (obj != null)
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }
            sceneObjects.Clear();

            if (navMeshDataInstance.valid)
            {
                navMeshDataInstance.Remove();
            }
        }

        /// <summary>
        /// Waits until the condition is true or the timeout (in seconds) is over
        /// </summary>
        public static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float elapsed = 0f;
            while (!condition() && elapsed < timeout)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }
        }
    }
}
