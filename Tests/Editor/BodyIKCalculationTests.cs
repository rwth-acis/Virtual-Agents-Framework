using i5.VirtualAgents.AgentTasks;
using NUnit.Framework;
using UnityEngine;

namespace i5.VirtualAgents.Editor.Tests
{
    /// <summary>
    /// EditMode tests for the pure calculations of the body IK that decide when legs and hips are released and how much
    /// spine and arm reach towards a target
    /// </summary>
    public class BodyIKCalculationTests
    {
        private static Vector3 TargetAtAngle(float degrees, float distance = 1.5f, float height = 0f)
        {
            return Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * distance + Vector3.up * height;
        }

        [TestCase(0f)]
        [TestCase(30f)]
        [TestCase(70f)]
        public void ReachAngleFactor_UpToFullAngle_IsOne(float angle)
        {
            float factor = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(angle));
            Assert.That(factor, Is.EqualTo(1f).Within(0.001f));
        }

        [TestCase(110f)]
        [TestCase(150f)]
        [TestCase(180f)]
        public void ReachAngleFactor_FromZeroAngle_IsZero(float angle)
        {
            float factor = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(angle));
            Assert.That(factor, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void ReachAngleFactor_InBetween_IsBetweenZeroAndOne()
        {
            float factor = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(90f));
            Assert.That(factor, Is.EqualTo(0.5f).Within(0.001f), "The fade is symmetric, so 90 degrees is its middle.");
        }

        [Test]
        public void ReachAngleFactor_IsSymmetricForLeftAndRight()
        {
            float right = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(85f));
            float left = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(-85f));
            Assert.That(left, Is.EqualTo(right).Within(0.0001f));
        }

        [Test]
        public void ReachAngleFactor_IgnoresHeight()
        {
            float low = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(100f, 1.5f, -0.5f));
            float high = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, TargetAtAngle(100f, 1.5f, 1.5f));
            Assert.That(low, Is.EqualTo(high).Within(0.0001f));
        }

        [Test]
        public void ReachAngleFactor_IgnoresHeightOfForward()
        {
            Vector3 tiltedForward = new Vector3(0f, 0.7f, 1f);
            float factor = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, tiltedForward, TargetAtAngle(0f));
            Assert.That(factor, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ReachAngleFactor_TargetDirectlyAboveOrVeryClose_IsOne()
        {
            float above = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, new Vector3(0f, 2f, 0f));
            float close = AgentBodyIKTask.CalculateReachAngleFactor(Vector3.zero, Vector3.forward, new Vector3(0f, 1f, -0.04f));
            Assert.That(above, Is.EqualTo(1f));
            Assert.That(close, Is.EqualTo(1f));
        }

        [Test]
        public void ReachAngleFactor_UsesAgentPositionAndForward()
        {
            Vector3 agentPosition = new Vector3(5f, 0f, 5f);
            float ahead = AgentBodyIKTask.CalculateReachAngleFactor(agentPosition, Vector3.right, agentPosition + Vector3.right * 2f);
            float behind = AgentBodyIKTask.CalculateReachAngleFactor(agentPosition, Vector3.right, agentPosition + Vector3.left * 2f);
            Assert.That(ahead, Is.EqualTo(1f).Within(0.001f));
            Assert.That(behind, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void HasMovedFromStart_BelowBothThresholds_IsFalse()
        {
            bool moved = AgentBodyIKTask.HasMovedFromStart(
                Vector3.zero, Quaternion.identity,
                new Vector3(0.04f, 0f, 0f), Quaternion.Euler(0f, 14f, 0f));
            Assert.That(moved, Is.False);
        }

        [Test]
        public void HasMovedFromStart_ExactlyAtStart_IsFalse()
        {
            Assert.That(AgentBodyIKTask.HasMovedFromStart(Vector3.one, Quaternion.identity, Vector3.one, Quaternion.identity), Is.False);
        }

        [Test]
        public void HasMovedFromStart_AboveDistanceThreshold_IsTrue()
        {
            bool moved = AgentBodyIKTask.HasMovedFromStart(Vector3.zero, Quaternion.identity, new Vector3(0f, 0f, 0.06f), Quaternion.identity);
            Assert.That(moved, Is.True);
        }

        [Test]
        public void HasMovedFromStart_AboveAngleThreshold_IsTrue()
        {
            bool moved = AgentBodyIKTask.HasMovedFromStart(Vector3.zero, Quaternion.identity, Vector3.zero, Quaternion.Euler(0f, -16f, 0f));
            Assert.That(moved, Is.True);
        }
    }
}
