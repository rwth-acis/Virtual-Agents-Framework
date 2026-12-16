using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace i5.VirtualAgents.Editor.Tests
{
    /// <summary>
    /// EditMode tests for straightening the legs in the T-pose of humanoid avatars
    /// </summary>
    public class HumanoidLegPoseTests
    {
        private GameObject root;
        private HumanDescription description;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        private Transform Bone(string name)
        {
            return root.GetComponentsInChildren<Transform>().First(t => t.name == name);
        }

        private Transform AddBone(string name, Transform parent, Vector3 position)
        {
            Transform bone = new GameObject(name).transform;
            bone.SetParent(parent);
            bone.SetPositionAndRotation(position, Quaternion.Euler(10f, 20f, 30f));
            return bone;
        }

        private void CreateCharacter(float spreadAngle)
        {
            root = new GameObject("Root");
            Transform hips = AddBone("Hips", root.transform, Vector3.up);
            foreach (int side in new[] { -1, 1 })
            {
                string prefix = side < 0 ? "Left" : "Right";
                Vector3 hip = new Vector3(side * 0.1f, 0.9f, 0f);
                Quaternion spread = Quaternion.Euler(0f, 0f, side * spreadAngle);
                Vector3 knee = hip + spread * new Vector3(0f, -0.4f, 0.03f);
                Vector3 ankle = knee + spread * new Vector3(0f, -0.4f, -0.05f);
                AddBone(prefix + "Foot", AddBone(prefix + "LowerLeg", AddBone(prefix + "UpperLeg", hips, hip), knee), ankle);
            }

            Transform[] bones = root.GetComponentsInChildren<Transform>();
            description = new HumanDescription
            {
                human = bones.Skip(1).Select(t => new UnityEngine.HumanBone { boneName = t.name, humanName = t.name }).ToArray(),
                skeleton = bones.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray()
            };
        }

        [TestCase(0f)]
        [TestCase(6f)]
        [TestCase(-6f)]
        public void TryGetSpreadAngle_ReturnsSidewaysAngle(float spreadAngle)
        {
            CreateCharacter(spreadAngle);
            Assert.That(HumanoidLegPose.TryGetSpreadAngle(root.transform, description, out float angle), Is.True);
            Assert.That(angle, Is.EqualTo(Mathf.Abs(spreadAngle)).Within(0.01f));
        }

        [Test]
        public void TryStraighten_SpreadLegs_StraightensAndKeepsFeet()
        {
            CreateCharacter(6f);
            Quaternion footRotation = Bone("LeftFoot").rotation;
            float ankleHeight = Bone("LeftFoot").position.y;

            Assert.That(HumanoidLegPose.TryStraighten(root.transform, ref description), Is.True);

            HumanoidLegPose.TryGetSpreadAngle(root.transform, description, out float angle);
            Assert.That(angle, Is.EqualTo(0f).Within(0.01f));
            Assert.That(Quaternion.Angle(Bone("LeftFoot").rotation, footRotation), Is.LessThan(0.1f), "The feet keep their direction.");
            Assert.That(Bone("LeftFoot").position.y, Is.EqualTo(ankleHeight).Within(0.0001f), "The feet stay on the ground.");
            Assert.That(Bone("LeftLowerLeg").position.z - Bone("LeftUpperLeg").position.z, Is.EqualTo(0.03f).Within(0.0001f), "The bend to the front is kept.");
        }

        [Test]
        public void TryStraighten_WritesPoseIntoDescription()
        {
            CreateCharacter(6f);
            HumanoidLegPose.TryStraighten(root.transform, ref description);

            foreach (SkeletonBone bone in description.skeleton.Skip(1))
            {
                Assert.That(Vector3.Distance(bone.position, Bone(bone.name).localPosition), Is.LessThan(0.0001f), bone.name);
                Assert.That(Quaternion.Angle(bone.rotation, Bone(bone.name).localRotation), Is.LessThan(0.1f), bone.name);
            }
        }

        [Test]
        public void TryStraighten_MissingLegBone_ReturnsFalse()
        {
            CreateCharacter(6f);
            description.human = description.human.Where(bone => bone.humanName != "LeftFoot").ToArray();
            Assert.That(HumanoidLegPose.TryStraighten(root.transform, ref description), Is.False);
        }

        // The GUIDs also work if the framework is installed as a package
        [TestCase("10756e802a0e4e04ebc9e4276377045c", TestName = "ShippedModel_human001_HasStraightLegs")]
        [TestCase("202215a518327c145ad063e646529afb", TestName = "ShippedModel_human003_HasStraightLegs")]
        public void ShippedModel_HasStraightLegs(string guid)
        {
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Avatar>().Single();
            Assert.That(HumanoidLegPose.TryGetSpreadAngle(avatar, out float angle), Is.True);
            Assert.That(angle, Is.LessThan(HumanoidLegPose.MaxSpreadAngle));
        }
    }
}
