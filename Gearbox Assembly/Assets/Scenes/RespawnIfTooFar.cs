using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class RespawnIfTooFar : MonoBehaviour
{
    [Header("Respawn Settings")]

    [Tooltip("Maximum distance the object can travel from its starting position.")]
    public float maxDistance = 3f;

    [Tooltip("If the object falls below this Y position, it will respawn.")]
    public float minimumY = -1f;

    [Tooltip("Return dropped parts this far below their original visible center, including parts on the floor.")]
    public float maximumDrop = 0.35f;

    [Header("Optional Data Logging")]
    public ExperimentManager experimentManager;

    private Vector3 startPosition;
    private Quaternion startRotation;

    private bool initialized;
    private Vector3 startCenter;
    private Renderer partRenderer;
    private Vector3 PartCenter => partRenderer != null ? partRenderer.bounds.center : transform.position;

    private Rigidbody rb;
    private XRGrabInteractable grabInteractable;
    private AssemblyPart assemblyPart;

    private void Start() => InitializeHome();

    public void InitializeHome()
    {
        if (initialized) return;
        initialized = true;
        partRenderer = GetComponentInChildren<Renderer>();
        startCenter = PartCenter;
        // Remember where this object originally started.
        startPosition = transform.position;
        startRotation = transform.rotation;

        rb = GetComponent<Rigidbody>();
        grabInteractable = GetComponent<XRGrabInteractable>();
        assemblyPart = GetComponent<AssemblyPart>();

        // Automatically find the ExperimentManager if needed.
        if (experimentManager == null)
        {
            experimentManager =
                FindAnyObjectByType<ExperimentManager>();
        }
    }

    private void Update()
    {
        InitializeHome();
        if (experimentManager != null && (!experimentManager.IsRunning || experimentManager.IsPaused)) return;
        // Do NOT reset an object while the user is holding it
        // or while a socket is holding it.
        if (grabInteractable != null &&
            grabInteractable.isSelected)
        {
            return;
        }

        float distanceFromStart =
            Vector3.Distance(
                PartCenter,
                startCenter
            );

        bool tooFar =
            distanceFromStart > maxDistance;

        bool fellTooLow =
            PartCenter.y < minimumY || PartCenter.y < startCenter.y - maximumDrop;

        if (tooFar || fellTooLow)
        {
            Respawn();
        }
    }

    private void Respawn()
    {
        // Stop any motion from the thrown object.
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // Return it to its original position.
        transform.SetPositionAndRotation(
            startPosition,
            startRotation
        );

        // Record the event if data logging is available.
        if (experimentManager != null)
        {
            string partName =
                assemblyPart != null
                ? assemblyPart.partID
                : gameObject.name;

            experimentManager.LogEvent(
                "PartRespawned",
                partName,
                "",
                "Part moved outside the allowed area and was returned to its starting position."
            );
        }

        Debug.Log(
            gameObject.name +
            " respawned at its starting position."
        );
    }
}