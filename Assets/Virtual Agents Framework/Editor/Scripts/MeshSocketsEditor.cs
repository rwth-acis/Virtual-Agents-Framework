using System;
using System.Collections.Generic;
using i5.VirtualAgents.AgentTasks;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace i5.VirtualAgents.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="MeshSockets"/> that provides a live Edit Mode
    /// Body IK pose preview using <see cref="RigBuilder"/> and <see cref="AnimationMode"/>
    /// matching <see cref="AgentPickUpTask"/> and <see cref="AgentPutItemDownTask"/> behavior.
    /// </summary>
    [CustomEditor(typeof(MeshSockets))]
    [CanEditMultipleObjects]
    public class MeshSocketsEditor : UnityEditor.Editor
    {
        private static readonly Vector3 floorPresetOffset = new Vector3(0.2f, 0.1f, 0.5f);
        private static readonly Vector3 tablePresetOffset = new Vector3(0.2f, 0.75f, 0.55f);
        private static readonly Vector3 farPresetOffset = new Vector3(0.2f, 0.45f, 0.9f);

        private static MeshSocketsEditor activePreviewEditor;
        private static bool ownsAnimationMode;
        private static Action pendingDeferredCleanup;

        private enum PreviewArm
        {
            RightHand,
            LeftHand
        }

        private enum PreviewTask
        {
            PickUp,
            PutDown
        }

        private readonly struct SavedTransformPose
        {
            public readonly Transform Transform;
            public readonly Vector3 LocalPosition;
            public readonly Quaternion LocalRotation;

            public SavedTransformPose(Transform transform, Vector3 localPosition, Quaternion localRotation)
            {
                Transform = transform;
                LocalPosition = localPosition;
                LocalRotation = localRotation;
            }
        }

        private readonly struct SavedConstraintWeight
        {
            public readonly IRigConstraint Constraint;
            public readonly float Weight;

            public SavedConstraintWeight(IRigConstraint constraint, float weight)
            {
                Constraint = constraint;
                Weight = weight;
            }
        }

        private PreviewTask previewTask = PreviewTask.PickUp;
        private PreviewArm previewArm = PreviewArm.RightHand;
        private float reachProgress = 1f;
        private Transform customPreviewTarget;
        private string targetValidationMessage;
        private Vector3 previewTargetWorldPos;
        private bool isPreviewing;

        private MeshSockets previewSockets;
        private Animator previewAnimator;
        private RigBuilder previewRigBuilder;
        private PlayableGraph previewGraph;
        private TwoBoneIKConstraint activeArmConstraint;
        private TwoBoneIKConstraint leftLegIK;
        private TwoBoneIKConstraint rightLegIK;
        private MultiParentConstraint hipConstraint;
        private MultiAimConstraint spineConstraint;
        private Transform hipIKTarget;
        private Transform spineAimTarget;

        private Vector3 initialHipLocalPos;
        private Quaternion initialHipLocalRot;
        private Vector3 leftFootPinnedLocalPos;
        private Quaternion leftFootPinnedLocalRot;
        private Vector3 rightFootPinnedLocalPos;
        private Quaternion rightFootPinnedLocalRot;
        private Vector3 restingHandLocalPos;
        private Quaternion restingHandLocalRot = Quaternion.identity;
        private bool hasRestingHandPose;
        private Vector3 putDownHandOffsetInSocket;
        private Quaternion putDownHandRotInSocket = Quaternion.identity;
        private bool hasSocketHandOffset;
        private Vector3 armHintShoulderOffsetLocal;
        private bool hasArmHintOffset;

        private Vector3 lastEvaluatedTargetPos;
        private Quaternion lastEvaluatedTargetRot;
        private Vector3 lastEvaluatedAgentPos;
        private Quaternion lastEvaluatedAgentRot;
        private Vector3 lastEvaluatedAgentScale;

        private readonly List<SavedTransformPose> savedTransforms = new();
        private readonly List<SavedConstraintWeight> savedWeights = new();

        private void OnDisable()
        {
            // Defer StopAnimationMode out of OnDisable so UIElements doesn't refresh disposed Inspector bindings mid-selection change
            StopPreview(deferAnimationModeStop: true);
        }

        public override void OnInspectorGUI()
        {
            MeshSockets sockets = (MeshSockets)target;

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            bool inspectorChanged = EditorGUI.EndChangeCheck();

            if (inspectorChanged && isPreviewing)
            {
                if (HaveConstraintReferencesChanged(sockets))
                {
                    if (GetPreviewBlockingIssue(sockets) != null)
                    {
                        StopPreview();
                    }
                    else
                    {
                        Vector3 preservedTargetPos = GetCurrentTargetPosition();
                        StopPreview();
                        StartPreview(sockets, preservedTargetPos);
                    }
                }
                else
                {
                    EvaluatePreview();
                }
            }

            EditorGUILayout.Space(10);
            DrawBodyIKPreviewSection(sockets);
        }

        private void DrawBodyIKPreviewSection(MeshSockets sockets)
        {
            EditorGUILayout.LabelField("Body IK Edit Mode Preview", EditorStyles.boldLabel);

            if (targets.Length > 1)
            {
                EditorGUILayout.HelpBox(
                    "Select a single agent to use Edit Mode Body IK Preview.",
                    MessageType.Info);
                return;
            }

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Exit Play Mode to use the Edit Mode Body IK Preview.",
                    MessageType.Info);
                return;
            }

            if (EditorUtility.IsPersistent(sockets))
            {
                EditorGUILayout.HelpBox(
                    "Open this prefab in Prefab Mode or select an instance in a Scene to preview Body IK.",
                    MessageType.Info);
                return;
            }

            if (isPreviewing)
            {
                EditorGUILayout.HelpBox(
                    "EDIT MODE PREVIEW ACTIVE: Adjust Default Body IK Settings above or drag the cyan Body IK Target handle in Scene View. Bones and rig weights automatically reset when stopping preview or saving.",
                    MessageType.Warning);
            }

            PreviewTask nextTask = (PreviewTask)EditorGUILayout.EnumPopup(
                new GUIContent("Preview Task", "Simulates either AgentPickUpTask (approach orientation) or AgentPutItemDownTask (socket-aligned placement orientation)."),
                previewTask);
            if (nextTask != previewTask)
            {
                previewTask = nextTask;
                if (isPreviewing)
                {
                    EvaluatePreview();
                }
            }

            PreviewArm nextArm = (PreviewArm)EditorGUILayout.EnumPopup("Preview Arm", previewArm);
            if (nextArm != previewArm)
            {
                previewArm = nextArm;
                if (isPreviewing)
                {
                    if (GetPreviewBlockingIssue(sockets) != null)
                    {
                        StopPreview();
                    }
                    else
                    {
                        Vector3 preservedTargetPos = GetCurrentTargetPosition();
                        StopPreview();
                        StartPreview(sockets, preservedTargetPos);
                    }
                }
            }

            Transform nextCustomTarget = (Transform)EditorGUILayout.ObjectField(
                new GUIContent("Preview Target", "Optional scene Transform (or Item) to reach towards. If empty, drag the Scene View handle or use the presets below."),
                customPreviewTarget,
                typeof(Transform),
                true);

            if (nextCustomTarget != customPreviewTarget)
            {
                if (nextCustomTarget != null && EditorUtility.IsPersistent(nextCustomTarget))
                {
                    targetValidationMessage = "Preview Target must be a scene Transform, not a Prefab asset.";
                }
                else if (nextCustomTarget != null && nextCustomTarget.IsChildOf(sockets.transform))
                {
                    targetValidationMessage = "Preview Target cannot be part of the agent's own hierarchy.";
                }
                else
                {
                    targetValidationMessage = null;
                    customPreviewTarget = nextCustomTarget;
                    if (isPreviewing)
                    {
                        EvaluatePreview();
                    }
                }
            }

            if (!string.IsNullOrEmpty(targetValidationMessage))
            {
                EditorGUILayout.HelpBox(targetValidationMessage, MessageType.Warning);
            }

            string blockingIssue = GetPreviewBlockingIssue(sockets);
            if (blockingIssue != null)
            {
                EditorGUILayout.HelpBox(blockingIssue, MessageType.Warning);
            }

            if (isPreviewing)
            {
                float nextProgress = EditorGUILayout.Slider(
                    new GUIContent("Reach Progress", "Scrub between the resting pose (0) and peak reach pose (1) to inspect the transition."),
                    reachProgress,
                    0f,
                    1f);
                if (!Mathf.Approximately(nextProgress, reachProgress))
                {
                    reachProgress = nextProgress;
                    EvaluatePreview();
                }

                if (customPreviewTarget == null)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PrefixLabel("Target Presets");
                    if (GUILayout.Button("Floor"))
                    {
                        previewTargetWorldPos = sockets.transform.TransformPoint(floorPresetOffset);
                        EvaluatePreview();
                    }
                    if (GUILayout.Button("Table"))
                    {
                        previewTargetWorldPos = sockets.transform.TransformPoint(tablePresetOffset);
                        EvaluatePreview();
                    }
                    if (GUILayout.Button("Far"))
                    {
                        previewTargetWorldPos = sockets.transform.TransformPoint(farPresetOffset);
                        EvaluatePreview();
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.Space(4);
                Color prevColor = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.55f, 0.45f);
                if (GUILayout.Button("Stop Preview", GUILayout.Height(28)))
                {
                    StopPreview();
                }
                GUI.backgroundColor = prevColor;
            }
            else
            {
                EditorGUILayout.Space(4);
                using (new EditorGUI.DisabledScope(blockingIssue != null))
                {
                    if (GUILayout.Button("Start Edit Mode Preview", GUILayout.Height(28)))
                    {
                        StartPreview(sockets, sockets.transform.TransformPoint(floorPresetOffset));
                    }
                }
            }
        }

        private void OnSceneGUI()
        {
            if (!isPreviewing || EditorApplication.isPlaying || previewSockets == null)
            {
                return;
            }

            Vector3 targetPos = GetCurrentTargetPosition();
            Quaternion targetRot = GetCurrentTargetRotation();

            Handles.color = Color.cyan;
            Handles.DrawWireDisc(targetPos, Vector3.up, 0.08f);
            Handles.DrawWireDisc(targetPos, Vector3.right, 0.08f);
            Handles.Label(targetPos + Vector3.up * 0.12f, $"Body IK Target ({previewTask})");

            EditorGUI.BeginChangeCheck();
            Vector3 newPos = Handles.PositionHandle(targetPos, previewTask == PreviewTask.PutDown ? targetRot : Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                if (customPreviewTarget != null
                    && !EditorUtility.IsPersistent(customPreviewTarget)
                    && !customPreviewTarget.IsChildOf(previewSockets.transform))
                {
                    Undo.RecordObject(customPreviewTarget, "Move Body IK Preview Target");
                    customPreviewTarget.position += newPos - targetPos;
                }
                else
                {
                    previewTargetWorldPos = newPos;
                }
                EvaluatePreview();
            }
        }

        private void StartPreview(MeshSockets sockets, Vector3 initialTargetPos)
        {
            FlushPendingCleanup();
            if (activePreviewEditor != null && activePreviewEditor != this)
            {
                activePreviewEditor.StopPreview();
            }
            StopPreview();

            if (sockets == null || EditorApplication.isPlaying)
            {
                return;
            }

            string blockingIssue = GetPreviewBlockingIssue(sockets);
            if (blockingIssue != null)
            {
                Debug.LogWarning($"[MeshSocketsEditor] {blockingIssue}");
                return;
            }

            Animator animator = sockets.GetComponent<Animator>();
            RigBuilder rigBuilder = sockets.GetComponent<RigBuilder>();
            TwoBoneIKConstraint armConstraint = GetSelectedArmConstraint(sockets);

            previewSockets = sockets;
            previewAnimator = animator;
            previewRigBuilder = rigBuilder;
            activeArmConstraint = armConstraint;
            leftLegIK = sockets.TwoBoneIKConstraintLeftLeg;
            rightLegIK = sockets.TwoBoneIKConstraintRightLeg;
            hipConstraint = sockets.MultiParentConstraintHip;
            spineConstraint = sockets.MultiAimConstraintSpine;
            hipIKTarget = GetFirstSourceTransform(hipConstraint);
            spineAimTarget = GetFirstSourceTransform(spineConstraint);

            CacheOriginalRigState();
            activePreviewEditor = this;

            try
            {
                if (!AnimationMode.InAnimationMode())
                {
                    AnimationMode.StartAnimationMode();
                    ownsAnimationMode = true;
                }

                previewGraph = PlayableGraph.Create("BodyIKPreviewGraph");
                previewGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

                AnimationClip idleClip = FindIdleClip(animator);
                Playable basePlayable = idleClip != null
                    ? (Playable)AnimationClipPlayable.Create(previewGraph, idleClip)
                    : (Playable)AnimationMixerPlayable.Create(previewGraph, 0);

                previewRigBuilder.StartPreview();
                Playable outputPlayable = previewRigBuilder.BuildPreviewGraph(previewGraph, basePlayable);
                AnimationPlayableOutput output = AnimationPlayableOutput.Create(previewGraph, "BodyIKPreviewOutput", animator);
                output.SetSourcePlayable(outputPlayable);

                // Sample resting idle pose first (constraints at 0) to capture exact resting hip, foot, hand, and shoulder poses
                SetAllPreviewConstraintWeights(0f);
                SampleGraph();
                CaptureRestingReferencePoses();

                previewTargetWorldPos = initialTargetPos;
                isPreviewing = true;

                RegisterLifecycleCallbacks();
                EvaluatePreview();
            }
            catch
            {
                StopPreview();
                throw;
            }
        }

        private void EvaluatePreview()
        {
            if (!isPreviewing || previewSockets == null || !previewGraph.IsValid() || !AnimationMode.InAnimationMode())
            {
                return;
            }

            Transform agentTransform = previewSockets.transform;
            Vector3 agentPos = agentTransform.position;
            Vector3 targetPos = GetCurrentTargetPosition();
            Quaternion targetRot = GetCurrentTargetRotation();

            Vector3 restingHandWorldPos = hasRestingHandPose
                ? agentTransform.TransformPoint(restingHandLocalPos)
                : activeArmConstraint != null && activeArmConstraint.data.root != null
                    ? activeArmConstraint.data.root.position
                    : agentPos;
            Quaternion restingHandWorldRot = hasRestingHandPose
                ? agentTransform.rotation * restingHandLocalRot
                : agentTransform.rotation;

            Vector3 finalHandPos;
            Quaternion finalHandRot;
            if (previewTask == PreviewTask.PutDown)
            {
                finalHandPos = hasSocketHandOffset
                    ? targetPos + (targetRot * putDownHandOffsetInSocket)
                    : targetPos;
                finalHandRot = hasSocketHandOffset
                    ? targetRot * putDownHandRotInSocket
                    : hasRestingHandPose
                        ? targetRot * restingHandLocalRot
                        : targetRot;
            }
            else
            {
                finalHandPos = targetPos;
                finalHandRot = AgentBodyIKTask.CalculatePickupHandRotation(
                    restingHandWorldPos,
                    targetPos,
                    restingHandWorldRot);
            }

            AgentBodyIKTask.CalculateBodyIKFactors(
                agentPos,
                finalHandPos,
                previewSockets.DefaultMaxHipDrop,
                previewSockets.DefaultMaxSpineWeight,
                previewSockets.DefaultGroundReachThreshold,
                previewSockets.DefaultMaxHipForwardShift,
                previewSockets.DefaultMaxHipBackwardShift,
                previewSockets.DefaultComfortableArmReach,
                isSitting: false,
                initialHipWeight: 0f,
                out Vector3 desiredHipOffset,
                out float desiredHipWeight,
                out float desiredSpineWeight);

            if (leftLegIK != null && leftLegIK.data.target != null)
            {
                leftLegIK.data.target.SetPositionAndRotation(
                    agentTransform.TransformPoint(leftFootPinnedLocalPos),
                    agentTransform.rotation * leftFootPinnedLocalRot);
                leftLegIK.weight = 1f;
            }

            if (rightLegIK != null && rightLegIK.data.target != null)
            {
                rightLegIK.data.target.SetPositionAndRotation(
                    agentTransform.TransformPoint(rightFootPinnedLocalPos),
                    agentTransform.rotation * rightFootPinnedLocalRot);
                rightLegIK.weight = 1f;
            }

            if (hipConstraint != null)
            {
                if (hipIKTarget != null)
                {
                    Vector3 worldHipPos = agentTransform.TransformPoint(initialHipLocalPos);
                    Quaternion worldHipRot = agentTransform.rotation * initialHipLocalRot;
                    hipIKTarget.SetPositionAndRotation(worldHipPos + desiredHipOffset, worldHipRot);
                }
                hipConstraint.weight = desiredHipWeight * reachProgress;
            }

            if (spineConstraint != null)
            {
                if (spineAimTarget != null)
                {
                    spineAimTarget.position = targetPos;
                }
                spineConstraint.weight = desiredSpineWeight * reachProgress;
            }

            if (activeArmConstraint != null && activeArmConstraint.data.target != null)
            {
                Vector3 currentHandPos = Vector3.Lerp(restingHandWorldPos, finalHandPos, reachProgress);
                Quaternion currentHandRot = Quaternion.Slerp(restingHandWorldRot, finalHandRot, reachProgress);
                activeArmConstraint.data.target.SetPositionAndRotation(currentHandPos, currentHandRot);
                activeArmConstraint.weight = 1f;
            }

            SampleGraph();

            // Update elbow hint relative to the crouched shoulder and re-sample once for accurate arm bend
            if (hasArmHintOffset && activeArmConstraint != null && activeArmConstraint.data.hint != null && activeArmConstraint.data.root != null)
            {
                Vector3 currentShoulderLocal = agentTransform.InverseTransformPoint(activeArmConstraint.data.root.position);
                activeArmConstraint.data.hint.position = agentTransform.TransformPoint(currentShoulderLocal + armHintShoulderOffsetLocal);
                SampleGraph();
            }

            lastEvaluatedTargetPos = targetPos;
            lastEvaluatedTargetRot = targetRot;
            lastEvaluatedAgentPos = agentPos;
            lastEvaluatedAgentRot = agentTransform.rotation;
            lastEvaluatedAgentScale = agentTransform.lossyScale;

            SceneView.RepaintAll();
        }

        private void SampleGraph()
        {
            if (previewRigBuilder == null || !previewGraph.IsValid() || !AnimationMode.InAnimationMode())
            {
                return;
            }

            previewRigBuilder.UpdatePreviewGraph(previewGraph);
            AnimationMode.BeginSampling();
            AnimationMode.SamplePlayableGraph(previewGraph, 0, 0f);
            AnimationMode.EndSampling();
        }

        private void CaptureRestingReferencePoses()
        {
            Transform agentTransform = previewSockets.transform;
            Quaternion invAgentRot = Quaternion.Inverse(agentTransform.rotation);

            Transform hipsBone = hipConstraint != null && hipConstraint.data.constrainedObject != null
                ? hipConstraint.data.constrainedObject
                : previewAnimator.GetBoneTransform(HumanBodyBones.Hips);

            if (hipsBone != null)
            {
                initialHipLocalPos = agentTransform.InverseTransformPoint(hipsBone.position);
                initialHipLocalRot = invAgentRot * hipsBone.rotation;
            }
            else if (hipIKTarget != null)
            {
                initialHipLocalPos = agentTransform.InverseTransformPoint(hipIKTarget.position);
                initialHipLocalRot = invAgentRot * hipIKTarget.rotation;
            }

            if (leftLegIK != null && leftLegIK.data.target != null)
            {
                Transform leftFoot = leftLegIK.data.tip != null
                    ? leftLegIK.data.tip
                    : previewAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Vector3 pos = leftFoot != null ? leftFoot.position : leftLegIK.data.target.position;
                Quaternion rot = leftFoot != null ? leftFoot.rotation : leftLegIK.data.target.rotation;
                leftFootPinnedLocalPos = agentTransform.InverseTransformPoint(pos);
                leftFootPinnedLocalRot = invAgentRot * rot;
            }

            if (rightLegIK != null && rightLegIK.data.target != null)
            {
                Transform rightFoot = rightLegIK.data.tip != null
                    ? rightLegIK.data.tip
                    : previewAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
                Vector3 pos = rightFoot != null ? rightFoot.position : rightLegIK.data.target.position;
                Quaternion rot = rightFoot != null ? rightFoot.rotation : rightLegIK.data.target.rotation;
                rightFootPinnedLocalPos = agentTransform.InverseTransformPoint(pos);
                rightFootPinnedLocalRot = invAgentRot * rot;
            }

            hasRestingHandPose = false;
            hasSocketHandOffset = false;
            if (activeArmConstraint != null && activeArmConstraint.data.tip != null)
            {
                Transform handTip = activeArmConstraint.data.tip;
                restingHandLocalPos = agentTransform.InverseTransformPoint(handTip.position);
                restingHandLocalRot = invAgentRot * handTip.rotation;
                hasRestingHandPose = true;

                MeshSockets.SocketId expectedSocketId = previewArm == PreviewArm.LeftHand
                    ? MeshSockets.SocketId.LeftHand
                    : MeshSockets.SocketId.RightHand;
                MeshSocket handSocket = FindHandSocket(previewSockets, expectedSocketId);
                if (handSocket != null)
                {
                    Quaternion invSocketRot = Quaternion.Inverse(handSocket.transform.rotation);
                    putDownHandOffsetInSocket = invSocketRot * (handTip.position - handSocket.transform.position);
                    putDownHandRotInSocket = invSocketRot * handTip.rotation;
                    hasSocketHandOffset = true;
                }
            }

            hasArmHintOffset = false;
            if (activeArmConstraint != null && activeArmConstraint.data.hint != null && activeArmConstraint.data.root != null)
            {
                Vector3 shoulderLocal = agentTransform.InverseTransformPoint(activeArmConstraint.data.root.position);
                Vector3 hintLocal = agentTransform.InverseTransformPoint(activeArmConstraint.data.hint.position);
                armHintShoulderOffsetLocal = hintLocal - shoulderLocal;
                hasArmHintOffset = true;
            }
        }

        private void SetAllPreviewConstraintWeights(float weight)
        {
            if (activeArmConstraint != null) activeArmConstraint.weight = weight;
            if (leftLegIK != null) leftLegIK.weight = weight;
            if (rightLegIK != null) rightLegIK.weight = weight;
            if (hipConstraint != null) hipConstraint.weight = weight;
            if (spineConstraint != null) spineConstraint.weight = weight;
        }

        private void CacheOriginalRigState()
        {
            savedTransforms.Clear();
            savedWeights.Clear();
            HashSet<Transform> seenTransforms = new();

            SaveConstraint(activeArmConstraint);
            SaveConstraint(leftLegIK);
            SaveConstraint(rightLegIK);
            SaveConstraint(hipConstraint);
            SaveConstraint(spineConstraint);

            // Cache every Transform under each Rig layer (including all MeshSockets, IK targets, and hints)
            if (previewRigBuilder != null)
            {
                foreach (RigLayer layer in previewRigBuilder.layers)
                {
                    if (layer?.rig != null)
                    {
                        foreach (Transform t in layer.rig.GetComponentsInChildren<Transform>(true))
                        {
                            SaveTransform(t, seenTransforms);
                        }
                    }
                }
            }

            if (previewSockets != null)
            {
                foreach (MeshSocket socket in previewSockets.GetComponentsInChildren<MeshSocket>(true))
                {
                    SaveTransform(socket.transform, seenTransforms);
                }
            }

            if (activeArmConstraint != null)
            {
                SaveTransform(activeArmConstraint.data.target, seenTransforms);
                SaveTransform(activeArmConstraint.data.hint, seenTransforms);
            }
            if (leftLegIK != null) SaveTransform(leftLegIK.data.target, seenTransforms);
            if (rightLegIK != null) SaveTransform(rightLegIK.data.target, seenTransforms);
            SaveTransform(hipIKTarget, seenTransforms);
            SaveTransform(spineAimTarget, seenTransforms);
        }

        private void SaveConstraint(IRigConstraint constraint)
        {
            if (constraint != null)
            {
                savedWeights.Add(new SavedConstraintWeight(constraint, constraint.weight));
            }
        }

        private void SaveTransform(Transform t, HashSet<Transform> seenTransforms)
        {
            if (t != null && seenTransforms.Add(t))
            {
                savedTransforms.Add(new SavedTransformPose(t, t.localPosition, t.localRotation));
            }
        }

        private static void RestoreRigState(List<SavedConstraintWeight> weights, List<SavedTransformPose> transforms)
        {
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i].Constraint is Component comp && comp != null)
                {
                    weights[i].Constraint.weight = weights[i].Weight;
                }
            }

            for (int i = 0; i < transforms.Count; i++)
            {
                if (transforms[i].Transform != null)
                {
                    transforms[i].Transform.SetLocalPositionAndRotation(
                        transforms[i].LocalPosition,
                        transforms[i].LocalRotation);
                }
            }
        }

        private static void FlushPendingCleanup()
        {
            Action cleanup = pendingDeferredCleanup;
            pendingDeferredCleanup = null;
            cleanup?.Invoke();
        }

        private void StopPreview()
        {
            StopPreview(deferAnimationModeStop: false);
        }

        private void StopPreview(bool deferAnimationModeStop)
        {
            UnregisterLifecycleCallbacks();

            if (!isPreviewing && !previewGraph.IsValid() && activePreviewEditor != this)
            {
                return;
            }

            isPreviewing = false;
            if (activePreviewEditor == this)
            {
                activePreviewEditor = null;
            }

            if (previewGraph.IsValid())
            {
                previewGraph.Destroy();
            }

            if (previewRigBuilder != null)
            {
                previewRigBuilder.StopPreview();
            }

            List<SavedConstraintWeight> weightsToRestore = new(savedWeights);
            List<SavedTransformPose> transformsToRestore = new(savedTransforms);
            savedWeights.Clear();
            savedTransforms.Clear();

            previewSockets = null;
            previewAnimator = null;
            previewRigBuilder = null;
            activeArmConstraint = null;
            leftLegIK = null;
            rightLegIK = null;
            hipConstraint = null;
            spineConstraint = null;
            hipIKTarget = null;
            spineAimTarget = null;

            void Cleanup()
            {
                if (ownsAnimationMode && activePreviewEditor == null)
                {
                    if (AnimationMode.InAnimationMode())
                    {
                        AnimationMode.StopAnimationMode();
                    }
                    ownsAnimationMode = false;
                }
                RestoreRigState(weightsToRestore, transformsToRestore);
                SceneView.RepaintAll();
            }

            if (deferAnimationModeStop)
            {
                pendingDeferredCleanup = Cleanup;
                EditorApplication.delayCall += FlushPendingCleanup;
            }
            else
            {
                Cleanup();
                Repaint();
            }
        }

        private void RegisterLifecycleCallbacks()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            PrefabStage.prefabSaving -= OnPrefabSaving;
            PrefabStage.prefabSaving += OnPrefabSaving;
            PrefabStage.prefabStageClosing -= OnPrefabStageClosing;
            PrefabStage.prefabStageClosing += OnPrefabStageClosing;
            Undo.undoRedoPerformed -= EvaluatePreview;
            Undo.undoRedoPerformed += EvaluatePreview;
        }

        private void UnregisterLifecycleCallbacks()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            PrefabStage.prefabSaving -= OnPrefabSaving;
            PrefabStage.prefabStageClosing -= OnPrefabStageClosing;
            Undo.undoRedoPerformed -= EvaluatePreview;
        }

        private void OnEditorUpdate()
        {
            if (!isPreviewing)
            {
                return;
            }

            if (previewSockets == null || !AnimationMode.InAnimationMode())
            {
                StopPreview();
                return;
            }

            Transform agentTransform = previewSockets.transform;
            Vector3 currentTargetPos = GetCurrentTargetPosition();
            Quaternion currentTargetRot = GetCurrentTargetRotation();
            if (currentTargetPos != lastEvaluatedTargetPos
                || currentTargetRot != lastEvaluatedTargetRot
                || agentTransform.position != lastEvaluatedAgentPos
                || agentTransform.rotation != lastEvaluatedAgentRot
                || agentTransform.lossyScale != lastEvaluatedAgentScale)
            {
                EvaluatePreview();
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                StopPreview();
            }
        }

        private void OnSceneSaving(Scene scene, string path)
        {
            StopPreview();
        }

        private void OnSceneClosing(Scene scene, bool removingScene)
        {
            StopPreview();
        }

        private void OnPrefabSaving(GameObject prefabRoot)
        {
            StopPreview();
        }

        private void OnPrefabStageClosing(PrefabStage stage)
        {
            StopPreview();
        }

        private TwoBoneIKConstraint GetSelectedArmConstraint(MeshSockets sockets)
        {
            return previewArm == PreviewArm.LeftHand
                ? sockets.TwoBoneIKConstraintLeftArm
                : sockets.TwoBoneIKConstraintRightArm;
        }

        private string GetPreviewBlockingIssue(MeshSockets sockets)
        {
            if (sockets == null)
            {
                return "MeshSockets component is missing.";
            }

            if (sockets.GetComponent<Animator>() == null || sockets.GetComponent<RigBuilder>() == null)
            {
                return $"Agent '{sockets.name}' requires both Animator and RigBuilder components for Edit Mode Body IK preview.";
            }

            TwoBoneIKConstraint armConstraint = GetSelectedArmConstraint(sockets);
            if (armConstraint == null || armConstraint.data.target == null)
            {
                return $"Assign the {previewArm} TwoBoneIKConstraint and its IK target on '{sockets.name}' to preview Body IK.";
            }

            if (armConstraint.data.root == null || armConstraint.data.mid == null || armConstraint.data.tip == null)
            {
                return $"Assign Root, Mid, and Tip bones on the {previewArm} TwoBoneIKConstraint to preview Body IK.";
            }

            return null;
        }

        private bool HaveConstraintReferencesChanged(MeshSockets sockets)
        {
            return GetSelectedArmConstraint(sockets) != activeArmConstraint
                || sockets.TwoBoneIKConstraintLeftLeg != leftLegIK
                || sockets.TwoBoneIKConstraintRightLeg != rightLegIK
                || sockets.MultiParentConstraintHip != hipConstraint
                || sockets.MultiAimConstraintSpine != spineConstraint
                || GetFirstSourceTransform(sockets.MultiParentConstraintHip) != hipIKTarget
                || GetFirstSourceTransform(sockets.MultiAimConstraintSpine) != spineAimTarget;
        }

        private static Transform GetFirstSourceTransform(MultiParentConstraint constraint)
        {
            return constraint != null && constraint.data.sourceObjects.Count > 0
                ? constraint.data.sourceObjects.GetTransform(0)
                : null;
        }

        private static Transform GetFirstSourceTransform(MultiAimConstraint constraint)
        {
            return constraint != null && constraint.data.sourceObjects.Count > 0
                ? constraint.data.sourceObjects.GetTransform(0)
                : null;
        }

        private static MeshSocket FindHandSocket(MeshSockets sockets, MeshSockets.SocketId socketId)
        {
            if (sockets == null)
            {
                return null;
            }

            foreach (MeshSocket socket in sockets.GetComponentsInChildren<MeshSocket>(true))
            {
                if (socket.SocketId == socketId)
                {
                    return socket;
                }
            }

            return null;
        }

        private Vector3 GetCurrentTargetPosition()
        {
            if (customPreviewTarget != null)
            {
                if (previewTask == PreviewTask.PickUp
                    && customPreviewTarget.TryGetComponent<Item>(out Item item)
                    && item.GrabTarget != null)
                {
                    return item.GrabTarget.position;
                }

                return customPreviewTarget.position;
            }

            return previewTargetWorldPos;
        }

        private Quaternion GetCurrentTargetRotation()
        {
            if (customPreviewTarget != null)
            {
                return customPreviewTarget.rotation;
            }

            return previewSockets != null ? previewSockets.transform.rotation : Quaternion.identity;
        }

        private static AnimationClip FindIdleClip(Animator animator)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return null;
            }

            RuntimeAnimatorController runtimeController = animator.runtimeAnimatorController;
            AnimatorOverrideController overrideController = runtimeController as AnimatorOverrideController;
            AnimatorController editorController = (overrideController != null
                ? overrideController.runtimeAnimatorController
                : runtimeController) as AnimatorController;

            if (editorController != null && editorController.layers.Length > 0)
            {
                AnimatorState defaultState = editorController.layers[0].stateMachine?.defaultState;
                AnimationClip defaultClip = ExtractStandingClipFromMotion(defaultState?.motion);
                if (defaultClip != null)
                {
                    if (overrideController != null)
                    {
                        AnimationClip overridden = overrideController[defaultClip];
                        if (overridden != null)
                        {
                            return overridden;
                        }
                    }
                    return defaultClip;
                }
            }

            AnimationClip[] clips = runtimeController.animationClips;
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            AnimationClip fallbackIdle = null;
            AnimationClip firstNonPlaceholder = null;

            foreach (AnimationClip clip in clips)
            {
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string lower = clip.name.ToLowerInvariant();
                if (lower.Contains("idle") && !lower.Contains("sit"))
                {
                    return clip;
                }

                if (fallbackIdle == null && lower.Contains("idle"))
                {
                    fallbackIdle = clip;
                }

                if (firstNonPlaceholder == null && !lower.Contains("placeholder"))
                {
                    firstNonPlaceholder = clip;
                }
            }

            return fallbackIdle != null ? fallbackIdle : firstNonPlaceholder;
        }

        private static AnimationClip ExtractStandingClipFromMotion(Motion motion)
        {
            if (motion is AnimationClip clip)
            {
                return clip;
            }

            if (motion is BlendTree blendTree && blendTree.children != null && blendTree.children.Length > 0)
            {
                ChildMotion[] children = blendTree.children;
                int bestIndex = -1;
                float bestScore = float.PositiveInfinity;

                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i].motion == null)
                    {
                        continue;
                    }

                    float score = blendTree.blendType == BlendTreeType.Simple1D
                        ? Mathf.Abs(children[i].threshold)
                        : children[i].position.sqrMagnitude;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIndex = i;
                    }
                }

                if (bestIndex >= 0)
                {
                    return ExtractStandingClipFromMotion(children[bestIndex].motion);
                }
            }

            return null;
        }
    }
}
