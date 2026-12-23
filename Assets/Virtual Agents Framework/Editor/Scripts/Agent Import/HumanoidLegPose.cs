using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace i5.VirtualAgents.Editor
{
    /// <summary>
    /// Checks and corrects the legs in the T-pose that is stored in humanoid avatars.
    /// Unity treats this pose as the neutral pose when it transfers animations. If the legs are spread in it, e.g. in models
    /// created with MPFB, the model is bowlegged in every animation. Unity's own "Enforce T-Pose" doesn't correct
    /// this, as it tolerates upper legs that are up to 15 degrees off.
    /// </summary>
    public static class HumanoidLegPose
    {
        /// <summary>
        /// Legs that lean further to the side than this angle in degrees should be straightened
        /// </summary>
        public const float MaxSpreadAngle = 3f;

        private const string menuPath = "Virtual Agents Framework/Custom Agent Model Import/Straighten Legs of Humanoid Model";
        private const string dialogTitle = "Straighten Legs";

        [MenuItem(menuPath, true)]
        private static bool CanStraightenSelected()
        {
            return Selection.activeGameObject != null;
        }

        [MenuItem(menuPath)]
        private static void StraightenSelected()
        {
            GameObject selected = Selection.activeGameObject;
            Animator animator = selected.GetComponentInChildren<Animator>();
            Avatar avatar = animator != null ? animator.avatar : null;

            string message;
            if (!TryGetSpreadAngle(avatar, out float angle))
            {
                message = $"\"{selected.name}\" has no humanoid avatar with legs. Set Rig > Animation Type to Humanoid in the import settings of the model first.";
            }
            else if (angle <= MaxSpreadAngle)
            {
                message = $"The legs of \"{selected.name}\" are already straight.";
            }
            else if (TryStraighten(avatar, out string error))
            {
                message = $"The legs of \"{selected.name}\" were spread by {angle:F1} degrees and are straight now. This applies to all agents that use this model.";
            }
            else
            {
                message = error;
            }

            EditorUtility.DisplayDialog(dialogTitle, message, "OK");
        }

        /// <summary>
        /// Asks the user whether the legs should be straightened if the avatar needs it. Does nothing for other avatars.
        /// </summary>
        /// <param name="avatar">The avatar to check</param>
        public static void OfferToStraighten(Avatar avatar)
        {
            if (!TryGetSpreadAngle(avatar, out float angle) || angle <= MaxSpreadAngle || !TryGetImporter(avatar, out _, out _))
            {
                return;
            }

            string message = $"The legs are spread by {angle:F1} degrees in the T-pose of this model. This makes the agent bowlegged in all animations.\n\n" +
                             "Do you want to straighten them? This changes the import settings of the model, not the model file.";
            if (EditorUtility.DisplayDialog(dialogTitle, message, "Straighten (recommended)", "Keep as is")
                && !TryStraighten(avatar, out string error))
            {
                Debug.LogWarning(error);
            }
        }

        /// <summary>
        /// Measures how far the legs lean to the side in the T-pose of an avatar
        /// </summary>
        /// <param name="avatar">The avatar to check</param>
        /// <param name="angle">The largest sideways angle of an upper or lower leg in degrees</param>
        /// <returns>False if the avatar isn't humanoid or its model can't be loaded</returns>
        public static bool TryGetSpreadAngle(Avatar avatar, out float angle)
        {
            angle = 0f;
            GameObject instance = InstantiateInTPose(avatar);
            if (instance == null)
            {
                return false;
            }

            try
            {
                return TryGetSpreadAngle(instance.transform, avatar.humanDescription, out angle);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// Straightens the legs in the T-pose of an avatar and saves the result in the import settings of its model
        /// </summary>
        /// <param name="avatar">The avatar to correct. It must have been created by the import of a model.</param>
        /// <param name="error">Describes the problem if the method returns false</param>
        /// <returns>True if the model was changed and imported again</returns>
        public static bool TryStraighten(Avatar avatar, out string error)
        {
            if (!TryGetImporter(avatar, out ModelImporter importer, out error))
            {
                return false;
            }

            GameObject instance = InstantiateInTPose(avatar);
            if (instance == null)
            {
                error = $"The T-pose of \"{importer.assetPath}\" can't be read.";
                return false;
            }

            try
            {
                // Models that were only switched to Humanoid have no pose in their import settings, so use the avatar's
                HumanDescription description = avatar.humanDescription;
                if (!TryStraighten(instance.transform, ref description))
                {
                    error = $"The legs of \"{importer.assetPath}\" can't be straightened because leg bones are missing.";
                    return false;
                }

                importer.humanDescription = description;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            importer.SaveAndReimport();
            return true;
        }

        /// <summary>
        /// Measures how far the legs of a character that stands in its T-pose lean to the side
        /// </summary>
        /// <param name="root">The root of the character</param>
        /// <param name="description">Maps the bones of the character</param>
        /// <param name="angle">The largest sideways angle of an upper or lower leg in degrees</param>
        /// <returns>False if leg bones are missing</returns>
        public static bool TryGetSpreadAngle(Transform root, HumanDescription description, out float angle)
        {
            angle = 0f;
            if (!TryGetLegs(root, description, out _, out Transform[] left, out Transform[] right, out Vector3 sideways))
            {
                return false;
            }

            foreach (Transform[] leg in new[] { left, right })
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector3 segment = leg[i + 1].position - leg[i].position;
                    float segmentAngle = Mathf.Atan2(Mathf.Abs(Vector3.Dot(segment, sideways)), -segment.y) * Mathf.Rad2Deg;
                    angle = Mathf.Max(angle, segmentAngle);
                }
            }

            return true;
        }

        /// <summary>
        /// Straightens the legs of a character that stands in its T-pose and writes the new pose into the description.
        /// The direction of the feet, the height of the ankles and the bend of the legs to the front or back are kept.
        /// </summary>
        /// <param name="root">The root of the character</param>
        /// <param name="description">Maps the bones of the character and receives the new pose</param>
        /// <returns>False if leg bones are missing. Nothing is changed then.</returns>
        public static bool TryStraighten(Transform root, ref HumanDescription description)
        {
            if (!TryGetLegs(root, description, out Transform hips, out Transform[] left, out Transform[] right, out Vector3 sideways))
            {
                return false;
            }

            float ankleHeight = (left[2].position.y + right[2].position.y) / 2f;
            foreach (Transform[] leg in new[] { left, right })
            {
                Quaternion footRotation = leg[2].rotation;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 segment = leg[i + 1].position - leg[i].position;
                    Vector3 forwardPart = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(segment, sideways), Vector3.up);
                    Vector3 target = forwardPart + Vector3.down * Mathf.Sqrt(segment.sqrMagnitude - forwardPart.sqrMagnitude);
                    leg[i].rotation = Quaternion.FromToRotation(segment, target) * leg[i].rotation;
                }
                leg[2].rotation = footRotation;
            }

            // Straight legs reach further down, so lift the hips to keep the feet on the ground
            hips.position += Vector3.up * (ankleHeight - (left[2].position.y + right[2].position.y) / 2f);

            Dictionary<string, Transform> changedBones = left.Concat(right).Append(hips).ToDictionary(bone => bone.name);
            SkeletonBone[] skeleton = (SkeletonBone[])description.skeleton.Clone();
            for (int i = 0; i < skeleton.Length; i++)
            {
                if (changedBones.TryGetValue(skeleton[i].name, out Transform bone))
                {
                    skeleton[i].position = bone.localPosition;
                    skeleton[i].rotation = bone.localRotation;
                }
            }
            description.skeleton = skeleton;
            return true;
        }

        private static bool TryGetLegs(Transform root, HumanDescription description, out Transform hips, out Transform[] left,
            out Transform[] right, out Vector3 sideways)
        {
            Dictionary<string, Transform> transforms = GetTransformsByName(root);
            Transform GetBone(string humanName)
            {
                string boneName = description.human.FirstOrDefault(bone => bone.humanName == humanName).boneName;
                return boneName != null && transforms.TryGetValue(boneName, out Transform bone) ? bone : null;
            }

            hips = GetBone("Hips");
            left = new[] { GetBone("LeftUpperLeg"), GetBone("LeftLowerLeg"), GetBone("LeftFoot") };
            right = new[] { GetBone("RightUpperLeg"), GetBone("RightLowerLeg"), GetBone("RightFoot") };
            sideways = Vector3.zero;
            if (hips == null || left.Concat(right).Any(bone => bone == null))
            {
                return false;
            }

            sideways = Vector3.ProjectOnPlane(right[0].position - left[0].position, Vector3.up).normalized;
            return sideways != Vector3.zero;
        }

        private static bool TryGetImporter(Avatar avatar, out ModelImporter importer, out string error)
        {
            string path = AssetDatabase.GetAssetPath(avatar);
            importer = AssetImporter.GetAtPath(path) as ModelImporter;
            error = null;
            if (importer == null)
            {
                error = "The avatar doesn't belong to an imported model, so its legs can't be straightened.";
            }
            else if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                error = $"\"{path}\" uses the avatar of another model. Straighten the legs of that model instead.";
            }
            else if (!AssetDatabase.IsOpenForEdit(path + ".meta"))
            {
                error = $"The import settings of \"{path}\" are read-only. Copy the model into the Assets folder first.";
            }

            return error == null;
        }

        private static GameObject InstantiateInTPose(Avatar avatar)
        {
            if (avatar == null || !avatar.isHuman)
            {
                return null;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(avatar));
            if (model == null)
            {
                return null;
            }

            GameObject instance = Object.Instantiate(model, Vector3.zero, Quaternion.identity);
            instance.hideFlags = HideFlags.HideAndDontSave;
            Dictionary<string, Transform> transforms = GetTransformsByName(instance.transform);
            // The first entry is the root, which stays at the origin
            foreach (SkeletonBone bone in avatar.humanDescription.skeleton.Skip(1))
            {
                if (transforms.TryGetValue(bone.name, out Transform transform))
                {
                    transform.localPosition = bone.position;
                    transform.localRotation = bone.rotation;
                    transform.localScale = bone.scale;
                }
            }

            return instance;
        }

        private static Dictionary<string, Transform> GetTransformsByName(Transform root)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .GroupBy(transform => transform.name)
                .ToDictionary(group => group.Key, group => group.First());
        }
    }
}
