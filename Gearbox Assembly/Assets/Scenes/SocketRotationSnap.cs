using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class SocketRotationSnap : MonoBehaviour
{
    [Header("Snap Settings")]
    [SerializeField] private Transform attachPoint;

    [Tooltip("Axis around which the object can be flipped 180 degrees.")]
    [SerializeField] private Vector3 flipAxis = Vector3.forward;

    public bool IsCorrectOrientation { get; private set; } = true;

    private XRSocketInteractor socket;
    private Quaternion correctRotation;

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();

        if (socket == null)
        {
            Debug.LogError(name + " needs an XR Socket Interactor.");
            enabled = false;
            return;
        }

        if (attachPoint == null)
            attachPoint = socket.attachTransform;

        if (attachPoint == null)
        {
            Debug.LogError(name + " does not have an Attach Transform.");
            enabled = false;
            return;
        }

        // Save the original correct orientation.
        correctRotation = attachPoint.rotation;
    }

    private void OnEnable()
    {
        if (socket == null)
            return;

        socket.hoverEntered.AddListener(OnPartApproached);
        socket.selectExited.AddListener(OnPartRemoved);
    }

    private void OnDisable()
    {
        if (socket == null)
            return;

        socket.hoverEntered.RemoveListener(OnPartApproached);
        socket.selectExited.RemoveListener(OnPartRemoved);
    }

    private void OnPartApproached(HoverEnterEventArgs args)
    {
        if (socket != null && socket.hasSelection) return;
        if (args == null)
            return;

        Component interactable =
            args.interactableObject as Component;

        if (interactable == null)
            return;

        Transform part = interactable.transform;

        // Correct orientation.
        Quaternion rightRotation = correctRotation;

        // Same position, but flipped 180 degrees.
        Quaternion wrongRotation =
            correctRotation *
            Quaternion.AngleAxis(
                180f,
                flipAxis.normalized
            );

        // Determine which orientation the participant
        // is currently closer to.
        float distanceToRight =
            Quaternion.Angle(
                part.rotation,
                rightRotation
            );

        float distanceToWrong =
            Quaternion.Angle(
                part.rotation,
                wrongRotation
            );

        if (distanceToRight <= distanceToWrong)
        {
            attachPoint.rotation = rightRotation;
            IsCorrectOrientation = true;

            Debug.Log(
                name + ": Correct orientation selected."
            );
        }
        else
        {
            attachPoint.rotation = wrongRotation;
            IsCorrectOrientation = false;

            Debug.Log(
                name + ": Wrong orientation selected."
            );
        }
    }

    private void OnPartRemoved(SelectExitEventArgs args)
    {
        if (attachPoint == null)
            return;

        // Put socket back into its normal orientation
        // for the next attempt.
        attachPoint.rotation = correctRotation;

        IsCorrectOrientation = true;
    }
}
