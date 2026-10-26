#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using i5.VirtualAgents.AgentTasks;

namespace i5.VirtualAgents.Editor
{
    /// <summary>
    /// Custom Inspector editor for AgentPutItemDownDebugger (and AgentPutItemDownTest).
    /// Provides live status feedback and interactive control buttons (Execute, Unfreeze, Stop, Restart)
    /// for debugging and tweaking IK animation settings at peak in real time.
    /// </summary>
    [CustomEditor(typeof(AgentPutItemDownDebugger), true)]
    [CanEditMultipleObjects]
    public class AgentPutItemDownDebuggerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            AgentPutItemDownDebugger debugger = (AgentPutItemDownDebugger)target;

            DrawStatusHeader(debugger);

            DrawDefaultInspector();

            EditorGUILayout.Space(12);
            DrawControlButtons(debugger);
        }

        private void DrawStatusHeader(AgentPutItemDownDebugger debugger)
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to test and interactively adjust AgentPutItemDownTask.", MessageType.Info);
                return;
            }

            switch (debugger.TaskStatus)
            {
                case AgentPutItemDownDebugger.TaskDebugState.FrozenAtPeak:
                    EditorGUILayout.HelpBox("FROZEN AT PEAK: Modify settings above (Hip Drop/Shift, Spine Weight, Arm Reach, Trajectory Arc) or move the Target Transform in Scene View to adjust the peak IK pose in real time.", MessageType.Warning);
                    break;
                case AgentPutItemDownDebugger.TaskDebugState.ReachingTarget:
                    EditorGUILayout.HelpBox("Task running: Agent reaching towards target...", MessageType.Info);
                    break;
                case AgentPutItemDownDebugger.TaskDebugState.Retracting:
                    EditorGUILayout.HelpBox("Task running: Agent retracting back to idle pose...", MessageType.Info);
                    break;
                case AgentPutItemDownDebugger.TaskDebugState.Completed:
                    EditorGUILayout.HelpBox("Task completed successfully.", MessageType.Info);
                    break;
                case AgentPutItemDownDebugger.TaskDebugState.Failed:
                    EditorGUILayout.HelpBox("Task failed.", MessageType.Error);
                    break;
                default:
                    EditorGUILayout.HelpBox("Debugger idle. Click 'Execute Put Down Task' below to test.", MessageType.None);
                    break;
            }
        }

        private void DrawControlButtons(AgentPutItemDownDebugger debugger)
        {
            EditorGUILayout.LabelField("Interactive Debug Controls", EditorStyles.boldLabel);

            if (!EditorApplication.isPlaying)
            {
                GUI.enabled = false;
            }

            if (debugger.TaskStatus == AgentPutItemDownDebugger.TaskDebugState.FrozenAtPeak)
            {
                GUI.backgroundColor = new Color(0.4f, 1f, 0.4f);
                if (GUILayout.Button("Unfreeze & Complete Task", GUILayout.Height(30)))
                {
                    debugger.Unfreeze();
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                if (GUILayout.Button("Execute Put Down Task", GUILayout.Height(30)))
                {
                    debugger.ExecuteTask();
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (debugger.TaskStatus == AgentPutItemDownDebugger.TaskDebugState.FrozenAtPeak)
            {
                if (GUILayout.Button("Stop Task"))
                {
                    debugger.StopTask();
                }
            }
            else if (debugger.TaskStatus == AgentPutItemDownDebugger.TaskDebugState.ReachingTarget)
            {
                if (GUILayout.Button("Freeze at Peak"))
                {
                    debugger.Freeze();
                }
                if (GUILayout.Button("Stop Task"))
                {
                    debugger.StopTask();
                }
            }

            if (GUILayout.Button("Restart Task"))
            {
                debugger.RestartTask();
            }
            EditorGUILayout.EndHorizontal();

            GUI.enabled = true;
        }
    }
}
#endif
