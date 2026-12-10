using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-only smoke checks; never modifies or saves the scene asset.
public static class ExperimentVerification
{
    static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Field(object obj, string name, object value) => obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(obj, value);
    static void CompleteSocket(AssemblySocket socket, bool completed = true)
    {
        Field(socket, "<IsCorrectlyCompleted>k__BackingField", completed);
        if (!completed) { Field(socket, "currentPart", null); return; }
        var manager = socket.experimentManager;
        var root = manager.CurrentPhase == ExperimentPhase.SecondAssembly ? manager.secondUnassembledGearbox : manager.unassembledGearbox;
        var part = root.GetComponentsInChildren<AssemblyPart>(true).First(p => p.partID == socket.correctPartID || p.partID == socket.socketID);
        var attach = socket.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>().attachTransform;
        part.transform.SetPositionAndRotation(attach.position, attach.rotation);
        Field(socket, "currentPart", part);
    }
    static object Invoke(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(obj, args);
    static void AcceptReversedGear(AssemblySocket socket)
    {
        CompleteSocket(socket);
        var part = socket.PlacedPart;
        Field(socket, "<IsCorrectlyCompleted>k__BackingField", false);
        var snap = socket.GetComponent<SocketRotationSnap>();
        Assert(snap != null, "Orientation detection configured");
        Field(snap, "<IsCorrectOrientation>k__BackingField", false);
        Field(socket, "rotationSnap", snap);
        Invoke(socket, "EvaluatePlacement", part);
        Assert(socket.IsCorrectlyCompleted && socket.PlacedPart == part, "Reversed gear accepted");
    }
    static void VerifyRecovery(GameObject root)
    {
        foreach (var part in root.GetComponentsInChildren<AssemblyPart>(true))
        {
            var recovery = part.GetComponent<RespawnIfTooFar>();
            Assert(recovery != null && recovery.enabled, "Every part has active recovery");
            var home = part.transform.position;
            var rotation = part.transform.rotation;
            // A floor drop well within the old 3m limit must also recover.
            part.transform.position -= Vector3.up * (recovery.maximumDrop + 0.05f);
            Invoke(recovery, "Update");
            Assert(Vector3.Distance(part.transform.position, home) < 0.0001f, "Dropped part returned home");
            part.transform.position += Vector3.right * (recovery.maxDistance + 1);
            Invoke(recovery, "Update");
            Assert(Vector3.Distance(part.transform.position, home) < 0.0001f && Quaternion.Angle(part.transform.rotation, rotation) < 0.01f, "Thrown part returned home");
        }
    }
    static void VerifyRotation(GearboxCrankController controller, GameObject root, int count)
    {
        Assert(controller != null && controller.IsCrankModeEnabled && controller.AnimatedPartCount == count, "All assembled pieces animated");
        var parts = root.GetComponentsInChildren<AssemblyPart>(true);
        var rotations = parts.Select(p => p.transform.rotation).ToArray();
        var centers = parts.Select(p => p.transform.TransformPoint(p.GetComponent<MeshFilter>().sharedMesh.bounds.center)).ToArray();
        Field(controller, "angle", 90f);
        controller.GetType().GetMethod("ApplyPose", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
        for (int i = 0; i < parts.Length; i++)
        {
            Assert(Quaternion.Angle(rotations[i], parts[i].transform.rotation) > 80, "Part rotated");
            if(parts[i].partType != PartType.Handle)
                Assert(Vector3.Distance(centers[i], parts[i].transform.TransformPoint(parts[i].GetComponent<MeshFilter>().sharedMesh.bounds.center)) < 0.0001f, "Gear/shaft center remains fixed");
            Assert(parts[i].GetComponent<Rigidbody>().isKinematic, "XR cannot drop completed part");
        }
        var saved = parts[0].transform.position;
        parts[0].transform.position += Vector3.up;
        controller.GetType().GetMethod("ApplyPose", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
        Assert(Vector3.Distance(saved, parts[0].transform.position) < 0.0001f, "Late XR movement corrected");
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run verification in batch mode only.");
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            var manager = UnityEngine.Object.FindAnyObjectByType<ExperimentManager>();
            Assert(manager != null && manager.ValidateConfiguration() == null, "Scene configuration");
            Assert(manager.secondGearSockets.Length == 7 && manager.secondShaftSockets.Length == 2, "Part 2 counts");
            Assert(manager.secondGearSockets.All(s => Mathf.Approximately(s.GetComponent<SphereCollider>().radius, 0.002f)), "All Part 2 gear socket radii match");
            var configuredGears = manager.secondGearSockets;
            manager.secondGearSockets = Array.Empty<AssemblySocket>();
            Assert(manager.ValidateConfiguration() != null, "Missing Part 2 configuration is rejected");
            manager.secondGearSockets = configuredGears;
            var parts = manager.secondUnassembledGearbox.GetComponentsInChildren<AssemblyPart>(true);
            foreach (var socket in manager.secondShaftSockets.Concat(new[] { manager.secondHandleSocket }))
                Assert(parts.Any(p => p.partID == socket.correctPartID), "No matching part for " + socket.socketID);
            string root = Path.GetFullPath("Results/Validation/" + Guid.NewGuid().ToString("N"));
            var results = new ExperimentResults(root, "TEST_ONLY", "Validation");
            Field(manager, "results", results);
            Field(manager, "firstParts", manager.unassembledGearbox.GetComponentsInChildren<AssemblyPart>(true));
            Invoke(manager, "PrepareRecovery", manager.unassembledGearbox);
            Invoke(manager, "PrepareRecovery", manager.secondUnassembledGearbox);
            Assert(manager.ResultsRoot == Path.GetFullPath("Results"), "Editor saves inside project");
            manager.HandleAButtonPressed();
            VerifyRecovery(manager.unassembledGearbox);
            Assert(manager.CurrentPhase == ExperimentPhase.FirstAssembly && manager.IsRunning, "Part 1 start");
            float previousScale = Time.timeScale;
            manager.SetPaused(true);
            double frozenTime = manager.Elapsed;
            System.Threading.Thread.Sleep(30);
            Assert(manager.IsPaused && Math.Abs(manager.Elapsed - frozenTime) < 0.001 && !manager.IsCorrectStage(PartType.Gear), "Paused clock and placement gate");
            manager.HandleAButtonPressed();
            Assert(!manager.IsPaused && Time.timeScale == previousScale, "A resumes and restores time scale");
            foreach (var socket in manager.gearSockets) AcceptReversedGear(socket);
            manager.CheckProgress();
            Assert(manager.CurrentStage == AssemblyStage.Shafts, "Advance to shafts");
            CompleteSocket(manager.gearSockets[0], false);
            manager.CheckProgress();
            Assert(manager.CurrentStage == AssemblyStage.Gears, "Removal regresses progress");
            CompleteSocket(manager.gearSockets[0]);
            manager.CheckProgress();
            foreach (var socket in manager.shaftSockets) CompleteSocket(socket);
            manager.CheckProgress();
            CompleteSocket(manager.handleSocket);
            manager.CheckProgress();
            Assert(manager.CurrentPhase == ExperimentPhase.FirstComplete && !manager.IsRunning, "Part 1 completion");
            VerifyRotation(manager.crankController, manager.unassembledGearbox, 8);
            manager.HandleAButtonPressed();
            Assert(manager.CurrentPhase == ExperimentPhase.SecondAssembly && manager.IsRunning, "Part 2 start");
            Assert(!manager.crankController.IsCrankModeEnabled, "First gearbox stops during Part 2");
            Assert(!manager.FeedbackEnabled, "Independent task has no corrective hints by default");
            Assert(!manager.SocketAcceptsType(manager.secondHandleSocket, PartType.Gear), "Gear cannot satisfy handle socket");
            VerifyRecovery(manager.secondUnassembledGearbox);
            foreach (var socket in manager.secondGearSockets) AcceptReversedGear(socket);
            manager.CheckProgress();
            foreach (var socket in manager.secondShaftSockets) CompleteSocket(socket);
            manager.CheckProgress();
            CompleteSocket(manager.secondHandleSocket);
            manager.CheckProgress();
            manager.CheckProgress();
            Assert(manager.CurrentPhase == ExperimentPhase.SecondComplete && !manager.IsRunning, "Part 2 completion");
            VerifyRotation(manager.secondCrankController, manager.secondUnassembledGearbox, 10);
            var rows = File.ReadAllLines(Path.Combine(results.DirectoryPath, "summary.csv"));
            Assert(rows.Length == 3, "Exactly one summary per completed experiment");
            Assert(rows[2].Contains("\"2\",\"Completed\""), "Explicit Part 2 label");
            var events = File.ReadAllLines(Path.Combine(results.DirectoryPath, "events.csv"));
            Assert(events.Count(r => r.Contains("\"OrientationError\"")) == 12, "Every reversed gear records orientation error");
            Assert(events.Count(r => r.Contains("\"ReversedGearAccepted\"")) == 12, "All reversed gears accepted in both tasks");
            Assert(events.Count(r => r.Contains("\"PartRespawned\"")) == 36, "Both tasks log floor drops and distance recovery");
            Debug.Log("GEARBOX VERIFICATION PASSED: project results path, reversed gears, floor and distance recovery, configuration, matching parts, both transitions, removal recovery, wrong socket type, independent feedback, per-trial summary, duplicate completion guard.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
