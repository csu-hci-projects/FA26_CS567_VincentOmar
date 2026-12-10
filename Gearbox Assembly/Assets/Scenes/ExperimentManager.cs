using System;
using System.Linq;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum AssemblyStage { Gears, Shafts, Handle, Complete }
public enum ExperimentPhase { Preview, FirstAssembly, FirstComplete, SecondAssembly, SecondComplete }

public class ExperimentManager : MonoBehaviour
{
    [Header("Participant")]
    public string participantID = "P001";
    [Header("Results")]
    [Tooltip("Windows player output directory. Editor play tests always use this project’s Results folder.")]
    public string playerResultsDirectory = "";
    public static string ProjectResultsRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Results"));
    public string ResultsRoot => Application.isEditor || string.IsNullOrWhiteSpace(playerResultsDirectory) ? ProjectResultsRoot : playerResultsDirectory;
    [Header("Experiment Objects")]
    public GameObject assembledGearbox, unassembledGearbox, secondUnassembledGearbox;
    [Header("UI Panels")]
    public GameObject previewUI, assemblyUI;
    public TMP_Text instructionText, warningText, timerText;
    [Header("Experiment 1 Sockets")]
    public AssemblySocket[] gearSockets, shaftSockets;
    public AssemblySocket handleSocket;
    [Header("Experiment 2 Sockets")]
    public AssemblySocket[] secondGearSockets, secondShaftSockets;
    public AssemblySocket secondHandleSocket;
    [Header("Crank")]
    public GearboxCrankController crankController;
    public GearboxCrankController secondCrankController;
    [Header("Independent task")]
    [Tooltip("Enable only if the study protocol permits corrective hints during Part 2.")]
    public bool secondExperimentFeedback = false;
    public AssemblyStage CurrentStage { get; private set; }
    public ExperimentPhase CurrentPhase { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsPaused { get; private set; }
    public bool FeedbackEnabled => CurrentPhase != ExperimentPhase.SecondAssembly || secondExperimentFeedback;
    public string ResultsPath => results == null ? "" : results.DirectoryPath;
    public string SaveError => results == null ? null : results.LastError;
    public int PendingRows => results == null ? 0 : results.PendingCount;
    public string ConfigurationError { get; private set; }
    public double Elapsed => IsRunning ? Time.realtimeSinceStartupAsDouble - startTime - pausedDuration - (IsPaused ? Time.realtimeSinceStartupAsDouble - pauseStarted : 0) : finalTime;
    ExperimentResults results;
    AssemblyPart[] firstParts;
    double startTime, previewStart, previewDuration, pausedDuration, pauseStarted, finalTime, messageUntil;
    int experiment;
    static string nextParticipant;
    bool aborted;
    float previousTimeScale;
    UnityEngine.XR.Interaction.Toolkit.XRInteractionManager[] pausedManagers;

    void Start()
    {
        if (!string.IsNullOrWhiteSpace(nextParticipant)) { participantID = nextParticipant; nextParticipant = null; }
        participantID = string.IsNullOrWhiteSpace(participantID) ? "P001" : participantID.Trim();
        results = new ExperimentResults(ResultsRoot, participantID);
        firstParts = unassembledGearbox == null ? Array.Empty<AssemblyPart>() : unassembledGearbox.GetComponentsInChildren<AssemblyPart>(true);
        PrepareRecovery(unassembledGearbox);
        PrepareRecovery(secondUnassembledGearbox);
        CurrentPhase = ExperimentPhase.Preview;
        CurrentStage = AssemblyStage.Gears;
        previewStart = Time.realtimeSinceStartupAsDouble;
        SetActive(assembledGearbox, true);
        SetActive(unassembledGearbox, false);
        SetActive(secondUnassembledGearbox, false);
        SetSockets(false, false);
        SetActive(previewUI, true);
        SetActive(assemblyUI, false);
        ConfigurationError = ValidateConfiguration();
        LogEvent("SessionStarted", "", "", ConfigurationError ?? ("Ready; Part2Feedback=" + secondExperimentFeedback));
        if (ConfigurationError != null) Debug.LogError(ConfigurationError, this);
        Debug.Log("Results: " + ResultsPath, this);
    }
    void PrepareRecovery(GameObject root)
    {
        if (root == null) return;
        foreach (var part in root.GetComponentsInChildren<AssemblyPart>(true))
        {
            var recovery = part.GetComponent<RespawnIfTooFar>();
            if (recovery == null) recovery = part.gameObject.AddComponent<RespawnIfTooFar>();
            recovery.experimentManager = this;
            recovery.InitializeHome();
            recovery.enabled = true;
        }
    }
    public string ValidateConfiguration()
    {
        if (assembledGearbox == null || unassembledGearbox == null || secondUnassembledGearbox == null)
            return "Assign the preview and both assembly roots.";
        if (!Valid(gearSockets) || !Valid(shaftSockets) || handleSocket == null || !Valid(secondGearSockets) || !Valid(secondShaftSockets) || secondHandleSocket == null)
            return "Assign all gear, shaft, and handle sockets for BOTH experiments.";
        var all = Sockets(false).Concat(Sockets(true)).ToArray();
        if (all.Distinct().Count() != all.Length) return "A socket is assigned more than once.";
        foreach (var s in all)
        {
            if (s.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>() == null)
                return "Missing XR socket on " + s.name;
            s.experimentManager = this;
        }
        return null;
    }
    static bool Valid(AssemblySocket[] sockets) => sockets != null && sockets.Length > 0 && sockets.All(s => s != null);
    AssemblySocket[] Sockets(bool second) => ((second ? secondGearSockets : gearSockets) ?? Array.Empty<AssemblySocket>())
        .Concat((second ? secondShaftSockets : shaftSockets) ?? Array.Empty<AssemblySocket>()).Concat(new[] { second ? secondHandleSocket : handleSocket }).Where(s => s != null).ToArray();
    void SetSockets(bool first, bool second)
    {
        foreach (var s in Sockets(false)) s.gameObject.SetActive(first);
        foreach (var s in Sockets(true)) s.gameObject.SetActive(second);
    }
    static void SetActive(GameObject obj, bool active) { if (obj != null) obj.SetActive(active); }
    void Update()
    {
        if (timerText != null) timerText.text = $"Part {Math.Max(1, experiment)}  |  {(IsPaused ? "PAUSED" : "Time")}: {TimeSpan.FromSeconds(Elapsed):mm\\:ss}";
        if (SaveError != null) { if (warningText != null) warningText.text = "Results could not be saved. Tell the researcher before closing."; }
        else if (messageUntil > 0 && Time.realtimeSinceStartupAsDouble > messageUntil) ClearMessage();
    }
    public void HandleAButtonPressed()
    {
        if (IsPaused) { SetPaused(false); return; }
        if (aborted) return;
        if (CurrentPhase == ExperimentPhase.Preview) StartAssembly(false);
        else if (CurrentPhase == ExperimentPhase.FirstComplete) StartAssembly(true);
    }
    void StartAssembly(bool second)
    {
        ConfigurationError = ValidateConfiguration();
        if (ConfigurationError != null) { Debug.LogError(ConfigurationError, this); ShowWarning(ConfigurationError); return; }
        if (!RetrySave()) return;
        if (!second) previewDuration = Time.realtimeSinceStartupAsDouble - previewStart;
        IsRunning = false;
        if (second)
        {
            if (crankController != null) crankController.StopCrankMode();
            foreach (var part in firstParts) if (part != null) part.gameObject.SetActive(false);
        }
        SetSockets(false, false);
        SetActive(assembledGearbox, false);
        SetActive(unassembledGearbox, !second);
        SetActive(secondUnassembledGearbox, second);
        SetActive(previewUI, false);
        SetActive(assemblyUI, true);
        CurrentPhase = second ? ExperimentPhase.SecondAssembly : ExperimentPhase.FirstAssembly;
        CurrentStage = AssemblyStage.Gears;
        experiment = second ? 2 : 1;
        pausedDuration = finalTime = 0;
        startTime = Time.realtimeSinceStartupAsDouble;
        results.BeginTrial();
        IsRunning = true;
        SetSockets(!second, second);
        ClearMessage();
        UpdateInstruction();
        LogEvent("Experiment" + experiment + "Start", "", "", second ? "Independent assembly" : "Guided assembly");
    }
    public bool AcceptsInteraction(AssemblySocket socket) => IsRunning && !IsPaused && Sockets(experiment == 2).Contains(socket);
    public bool IsCorrectStage(PartType type) => IsRunning && !IsPaused && (int)type == (int)CurrentStage;
    public bool SocketAcceptsType(AssemblySocket socket, PartType type)
    {
        var gears = experiment == 2 ? secondGearSockets : gearSockets;
        var shafts = experiment == 2 ? secondShaftSockets : shaftSockets;
        return type == PartType.Gear ? gears.Contains(socket) : type == PartType.Shaft ? shafts.Contains(socket) : socket == (experiment == 2 ? secondHandleSocket : handleSocket);
    }
    public void CheckProgress()
    {
        if (!IsRunning || IsPaused) return;
        var gears = experiment == 2 ? secondGearSockets : gearSockets;
        var shafts = experiment == 2 ? secondShaftSockets : shaftSockets;
        var handle = experiment == 2 ? secondHandleSocket : handleSocket;
        var stage = !gears.All(s => s.IsCorrectlyCompleted) ? AssemblyStage.Gears :
            !shafts.All(s => s.IsCorrectlyCompleted) ? AssemblyStage.Shafts :
            !handle.IsCorrectlyCompleted ? AssemblyStage.Handle : AssemblyStage.Complete;
        if (stage != CurrentStage)
        {
            CurrentStage = stage;
            LogEvent("StageChanged", "", "", stage.ToString());
            UpdateInstruction();
        }
        if (stage == AssemblyStage.Complete) Complete();
    }
    void Complete()
    {
        finalTime = Elapsed;
        LogEvent("Experiment" + experiment + "Complete", "", "", "Assembly completed");
        results.Finish(experiment, "Completed", finalTime, previewDuration);
        IsRunning = false;
        CurrentPhase = experiment == 1 ? ExperimentPhase.FirstComplete : ExperimentPhase.SecondComplete;
        var controller = experiment == 1 ? crankController : secondCrankController;
        bool canRotate = controller != null && controller.EnableCrankMode(
            experiment == 1 ? gearSockets : secondGearSockets,
            experiment == 1 ? shaftSockets : secondShaftSockets,
            experiment == 1 ? handleSocket : secondHandleSocket);
        string crankHint = canRotate ? "Hold B to operate the gearbox.\n\n" : "";
        if (instructionText != null) instructionText.text = experiment == 1 ? "Part 1 complete!\n\n" + crankHint + "Press A to begin Part 2." : "Part 2 complete!\n\n" + crankHint + "Thank you for participating.";
        ShowMessage($"Final time: {finalTime:F1} seconds");
    }
    void UpdateInstruction()
    {
        if (instructionText == null) return;
        if (experiment == 2) { instructionText.text = "Part 2\n\nAssemble the new gearbox on your own."; return; }
        switch (CurrentStage)
        {
            case AssemblyStage.Gears: instructionText.text = "Step 1 - Gears\n\nPlace all gears in the black placement box. Face them toward the right, where the shafts will enter."; break;
            case AssemblyStage.Shafts: instructionText.text = "Step 2 - Shafts\n\nInsert both shafts from the right side of the black box, short end first."; break;
            case AssemblyStage.Handle: instructionText.text = "Step 3 - Handle\n\nAttach the crank handle to the shaft."; break;
        }
    }
    public void ShowWarning(string message) { if (FeedbackEnabled) ShowMessage("Warning: " + message); }
    public void ShowMessage(string message) { if (warningText != null) warningText.text = message; messageUntil = Time.realtimeSinceStartupAsDouble + 6; }
    public void ClearMessage() { if (warningText != null) warningText.text = ""; messageUntil = 0; }
    public void LogEvent(string type, string part, string socket, string details)
    {
        results?.Event(experiment, CurrentStage.ToString(), Elapsed, type, part, socket, details, IsRunning && !IsPaused);
    }
    public bool RetrySave()
    {
        bool ok = results != null && results.Flush();
        if (ok) ClearMessage();
        return ok;
    }
    public void SetPaused(bool pause)
    {
        if (!IsRunning || IsPaused == pause) return;
        if (pause)
        {
            pauseStarted = Time.realtimeSinceStartupAsDouble;
            IsPaused = true;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0;
            pausedManagers = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>().Where(m => m.enabled).ToArray();
            foreach (var m in pausedManagers) m.enabled = false;
            LogEvent("Paused", "", "", "Press A or use researcher controls to resume");
        }
        else
        {
            pausedDuration += Time.realtimeSinceStartupAsDouble - pauseStarted;
            RestorePause();
            LogEvent("Resumed", "", "", "Trial resumed");
        }
    }
    void RestorePause()
    {
        if (!IsPaused) return;
        Time.timeScale = previousTimeScale;
        if (pausedManagers != null) foreach (var m in pausedManagers) if (m != null) m.enabled = true;
        IsPaused = false;
    }
    void OnApplicationPause(bool pause) { if (pause) SetPaused(true); }
    public void AbortSession()
    {
        if (!IsRunning) return;
        finalTime = Elapsed;
        LogEvent("ExperimentAborted", "", "", "Session stopped before completion");
        results.Finish(experiment, "Aborted", finalTime, previewDuration);
        RestorePause();
        IsRunning = false;
        aborted = true;
        SetSockets(false, false);
        ShowMessage("Session stopped. Results retained as Aborted.");
    }
    public void StartNextParticipant(string id)
    {
        if (IsRunning || string.IsNullOrWhiteSpace(id) || !RetrySave()) return;
        nextParticipant = id.Trim();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
    void OnApplicationQuit() { AbortSession(); results?.Flush(); }
    void OnDestroy() { AbortSession(); RestorePause(); results?.Flush(); }
}
