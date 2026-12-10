using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Owns completed assembly poses after XR selection releases its objects.
[DefaultExecutionOrder(10000)]
public class GearboxCrankController : MonoBehaviour
{
    public float crankSpeed = 100f;
    [Tooltip("Output-shaft speed relative to the input shaft. This is a visual demonstration, not a gear-tooth simulation.")]
    public float outputSpeedRatio = 1f;
    public bool forceRotateForTesting;
    public bool IsCrankModeEnabled { get; private set; }
    public int AnimatedPartCount => rotors.Count;
    InputDevice rightController;
    readonly List<Rotor> rotors = new List<Rotor>();

    sealed class Rotor
    {
        public Transform part;
        public Vector3 position, pivot, axis;
        public Quaternion rotation;
        public float rate;
    }
    float angle;

    public bool EnableCrankMode(AssemblySocket[] gears, AssemblySocket[] shafts, AssemblySocket handle)
    {
        if (IsCrankModeEnabled) return true;
        var sockets = new List<AssemblySocket>(gears);
        sockets.AddRange(shafts);
        sockets.Add(handle);
        // Resolve the actual placed parts: gears can be swapped between sockets.
        foreach (var socket in sockets)
            if (socket == null || socket.PlacedPart == null)
            {
                Debug.LogError("Cannot animate an assembly with an empty socket.", this);
                return false;
            }
        Vector3 axis = handle.GetComponent<XRSocketInteractor>().attachTransform.forward.normalized;
        int inputIndex = ClosestShaft(handle.transform.position, shafts, axis);
        foreach (var socket in sockets)
        {
            var part = socket.PlacedPart;
            int shaftIndex = ClosestShaft(socket.transform.position, shafts, axis);
            Vector3 pivot = part.transform.position;
            // A crank's mesh is intentionally off-center: rotate about its mounting
            // point, not its bounding-box center. Gears/shafts use their mesh center.
            var mesh = part.GetComponent<MeshFilter>();
            if (part.partType != PartType.Handle && mesh != null && mesh.sharedMesh != null)
                pivot = mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center);
            rotors.Add(new Rotor {
                part = part.transform, position = part.transform.position,
                rotation = part.transform.rotation, pivot = pivot, axis = axis,
                rate = part.partType == PartType.Handle || shaftIndex == inputIndex ? 1f : -outputSpeedRatio
            });
        }
        // Capture every pose BEFORE disabling XR. Release can restore a grab's
        // parent/rigidbody state, so freeze after release and own poses in LateUpdate.
        foreach (var socket in sockets)
        {
            var xr = socket.GetComponent<XRSocketInteractor>();
            xr.socketActive = false;
            xr.enabled = false;
        }
        foreach (var rotor in rotors)
        {
            var grab = rotor.part.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.enabled = false;
            var respawn = rotor.part.GetComponent<RespawnIfTooFar>();
            if (respawn != null) respawn.enabled = false;
            Freeze(rotor.part);
        }
        angle = 0;
        IsCrankModeEnabled = true;
        enabled = true;
        ApplyPose();
        return true;
    }
    static int ClosestShaft(Vector3 point, AssemblySocket[] shafts, Vector3 axis)
    {
        int nearest = 0;
        float best = float.PositiveInfinity;
        for (int i = 0; i < shafts.Length; i++)
        {
            float distance = Vector3.ProjectOnPlane(point - shafts[i].transform.position, axis).sqrMagnitude;
            if (distance < best) { best = distance; nearest = i; }
        }
        return nearest;
    }
    static void Freeze(Transform part)
    {
        var body = part.GetComponent<Rigidbody>();
        if (body == null) return;
        if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        body.useGravity = false;
        body.isKinematic = true;
    }
    void LateUpdate()
    {
        if (!IsCrankModeEnabled) return;
        if (!rightController.isValid) rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool held = rightController.TryGetFeatureValue(CommonUsages.secondaryButton, out bool pressed) && pressed;
        if (held || forceRotateForTesting) angle += crankSpeed * Time.deltaTime;
        // Also reapply while stopped; delayed XR drop updates must not move parts.
        ApplyPose();
    }
    void ApplyPose()
    {
        foreach (var rotor in rotors)
        {
            if (rotor.part == null) continue;
            Freeze(rotor.part);
            Quaternion delta = Quaternion.AngleAxis(angle * rotor.rate, rotor.axis);
            rotor.part.SetPositionAndRotation(rotor.pivot + delta * (rotor.position - rotor.pivot), delta * rotor.rotation);
        }
    }
    public void StopCrankMode() { IsCrankModeEnabled = false; enabled = false; }
}
