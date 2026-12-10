using System.IO;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ExperimentManager))]
public class ExperimentManagerEditor : Editor
{
    string nextID = "P002";
    public override void OnInspectorGUI()
    {
        var manager = (ExperimentManager)target;
        EditorGUILayout.HelpBox("Part 1: guided assembly. Part 2: independent assembly. Recorded sessions have unique folders; restarting never replaces a previous result.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying)) DrawDefaultInspector();
        if (!Application.isPlaying)
        {
            if (GUILayout.Button("Validate experiment setup"))
            {
                string error = manager.ValidateConfiguration();
                EditorUtility.DisplayDialog("Experiment setup", error ?? "Both experiment socket sets are assigned.", "OK");
            }
            return;
        }
        EditorGUILayout.LabelField("Participant", manager.participantID);
        EditorGUILayout.LabelField("Phase", manager.CurrentPhase.ToString());
        EditorGUILayout.LabelField("Stage", manager.CurrentStage.ToString());
        EditorGUILayout.LabelField("Time", manager.Elapsed.ToString("F1") + " s");
        EditorGUILayout.SelectableLabel(manager.ResultsPath, GUILayout.Height(38));
        if (manager.ConfigurationError != null) EditorGUILayout.HelpBox(manager.ConfigurationError, MessageType.Error);
        if (manager.SaveError != null) EditorGUILayout.HelpBox(manager.SaveError + "\nUnsaved rows: " + manager.PendingRows, MessageType.Error);
        if (GUILayout.Button("Start / Continue (A)")) manager.HandleAButtonPressed();
        using (new EditorGUI.DisabledScope(!manager.IsRunning))
        {
            if (GUILayout.Button(manager.IsPaused ? "Resume" : "Pause")) manager.SetPaused(!manager.IsPaused);
            if (GUILayout.Button("Abort session...") && EditorUtility.DisplayDialog("Abort session?", "Retain this attempt as Aborted and stop the experiment?", "Abort", "Cancel")) manager.AbortSession();
        }
        if (GUILayout.Button("Retry pending saves")) manager.RetrySave();
        if (GUILayout.Button("Open this session's results") && Directory.Exists(manager.ResultsPath)) EditorUtility.RevealInFinder(manager.ResultsPath);
        nextID = EditorGUILayout.TextField("Next participant ID", nextID);
        using (new EditorGUI.DisabledScope(manager.IsRunning || string.IsNullOrWhiteSpace(nextID)))
            if (GUILayout.Button("Reset scene for next participant...") && EditorUtility.DisplayDialog("New participant", "Save pending results and reset both gearboxes for " + nextID + "?", "Reset", "Cancel")) manager.StartNextParticipant(nextID);
        Repaint();
    }
}
