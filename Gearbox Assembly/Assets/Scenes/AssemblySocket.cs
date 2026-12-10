using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using System.Collections;

public class AssemblySocket : MonoBehaviour
{
    [Header("Socket Identity")]
    public string socketID;

    [Tooltip("Part ID that correctly belongs in this socket.")]
    public string correctPartID;

    [Header("Placement Rules")]
    [Tooltip("Used for non-gear parts such as shafts and handle.")]
    public bool requireExactPart = true;

    [Header("References")]
    public ExperimentManager experimentManager;

    public bool IsCorrectlyCompleted
    {
        get;
        private set;
    }

    private XRSocketInteractor socket;
    private SocketRotationSnap rotationSnap;
    private AssemblyPart currentPart;
    public AssemblyPart PlacedPart => IsCorrectlyCompleted ? currentPart : null;
    private int placementVersion;

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
        rotationSnap = GetComponent<SocketRotationSnap>();

        if (socket == null)
        {
            Debug.LogError(
                name + " does not have an XR Socket Interactor."
            );

            enabled = false;
            return;
        }

        if (experimentManager == null)
        {
            experimentManager =
                FindAnyObjectByType<ExperimentManager>();
        }

        if (experimentManager == null)
        {
            Debug.LogError(
                name + " could not find an ExperimentManager."
            );
        }
    }

    private void OnEnable()
    {
        if (socket == null)
            return;

        socket.selectEntered.AddListener(OnPartPlaced);
        socket.selectExited.AddListener(OnPartRemoved);
    }

    private void OnDisable()
    {
        placementVersion++;
        StopAllCoroutines();
        currentPart = null;
        IsCorrectlyCompleted = false;
        if (socket == null)
            return;

        socket.selectEntered.RemoveListener(OnPartPlaced);
        socket.selectExited.RemoveListener(OnPartRemoved);
    }

    private void OnPartPlaced(SelectEnterEventArgs args)
    {
        if (experimentManager == null || !experimentManager.AcceptsInteraction(this)) return;
        if (args == null)
            return;

        Component interactable =
            args.interactableObject as Component;

        if (interactable == null)
            return;

        currentPart =
            interactable.GetComponent<AssemblyPart>();

        if (currentPart == null)
        {
            Debug.LogWarning(
                interactable.name +
                " does not have AssemblyPart."
            );

            return;
        }

        StartCoroutine(
            CheckPlacementAfterSnap(currentPart, ++placementVersion)
        );
    }

    private IEnumerator CheckPlacementAfterSnap(
        AssemblyPart part, int version)
    {
        // Wait one frame so XR Socket finishes snapping.
        yield return null;
        while (experimentManager != null && experimentManager.IsPaused && version == placementVersion)
            yield return null;

        if (part == null ||
            experimentManager == null ||
            socket == null || version != placementVersion || part != currentPart ||
            !socket.hasSelection || !experimentManager.AcceptsInteraction(this))
        {
            yield break;
        }

        EvaluatePlacement(part);
    }

    private void EvaluatePlacement(AssemblyPart part)
    {
        IsCorrectlyCompleted = false;

        experimentManager.LogEvent(
            "PartPlaced",
            part.partID,
            socketID,
            "Part snapped into socket"
        );

        // ========================================
        // 1. CHECK ASSEMBLY ORDER
        // ========================================

        if (!experimentManager.IsCorrectStage(
            part.partType))
        {
            IsCorrectlyCompleted = false;

            experimentManager.LogEvent(
                "SequenceError",
                part.partID,
                socketID,
                "Part inserted during wrong assembly stage"
            );

            experimentManager.ShowWarning(
                "Incorrect assembly order. " +
                GetCorrectStageMessage()
            );

            return;
        }

        // ========================================
        // 2. CHECK CORRECT LOCATION
        // ========================================

        // GEARS:
        // Any gear is valid in any gear socket.
        //
        // SHAFTS / HANDLE:
        // Can still require an exact component.

        if (!experimentManager.SocketAcceptsType(this, part.partType))
        {
            experimentManager.LogEvent("PlacementError", part.partID, socketID, "Wrong part type for socket");
            experimentManager.ShowWarning("That component is in the wrong location.");
            return;
        }

        if (part.partType != PartType.Gear)
        {
            if (requireExactPart &&
                part.partID != correctPartID)
            {
                IsCorrectlyCompleted = false;

                experimentManager.LogEvent(
                    "PlacementError",
                    part.partID,
                    socketID,
                    "Wrong component placed in socket. " +
                    "Expected: " +
                    correctPartID
                );

                experimentManager.ShowWarning(
                    "That component is in the wrong location."
                );

                return;
            }
        }

        // ========================================
        // 3. CHECK ORIENTATION
        // ========================================

        if (rotationSnap != null &&
            !rotationSnap.IsCorrectOrientation)
        {
            IsCorrectlyCompleted = false;

            experimentManager.LogEvent(
                "OrientationError",
                part.partID,
                socketID,
                "Component placed in incorrect orientation"
            );

            if (part.partType == PartType.Gear)
            {
                // Completion tracks occupied valid gear sockets; accuracy remains in the log.
                IsCorrectlyCompleted = true;
                experimentManager.LogEvent("ReversedGearAccepted", part.partID, socketID,
                    "Reversed gear counts toward completion; orientation error retained.");
                experimentManager.ShowWarning("Gear faces the wrong direction, but you may continue.");
                experimentManager.CheckProgress();
                return;
            }
            experimentManager.ShowWarning(
                "The component is facing the wrong " +
                "direction. Remove it and rotate it."
            );

            return;
        }

        // ========================================
        // CORRECT PLACEMENT
        // ========================================

        IsCorrectlyCompleted = true;

        experimentManager.LogEvent(
            "CorrectPlacement",
            part.partID,
            socketID,
            "Correct component type, order, " +
            "location, and orientation"
        );

        experimentManager.ClearMessage();

        experimentManager.CheckProgress();
    }

    private void OnPartRemoved(
        SelectExitEventArgs args)
    {
        placementVersion++;
        if (!isActiveAndEnabled)
        {
            currentPart = null;
            IsCorrectlyCompleted = false;
            return;
        }

        AssemblyPart removedPart = null;

        if (args != null)
        {
            Component interactable =
                args.interactableObject as Component;

            if (interactable != null)
            {
                removedPart =
                    interactable.GetComponent<AssemblyPart>();
            }
        }

        if (removedPart != null &&
            experimentManager != null && experimentManager.AcceptsInteraction(this))
        {
            experimentManager.LogEvent(
                "PartRemoved",
                removedPart.partID,
                socketID,
                "Part removed from socket"
            );
        }

        currentPart = null;
        IsCorrectlyCompleted = false;

        if (experimentManager != null)
        {
            experimentManager.ClearMessage();
            experimentManager.CheckProgress();
        }
    }

    private string GetCorrectStageMessage()
    {
        if (experimentManager == null)
            return "";

        switch (experimentManager.CurrentStage)
        {
            case AssemblyStage.Gears:
                return "Complete the gears first.";

            case AssemblyStage.Shafts:
                return "Complete the shafts next.";

            case AssemblyStage.Handle:
                return "Attach the handle last.";

            default:
                return "";
        }
    }
}
