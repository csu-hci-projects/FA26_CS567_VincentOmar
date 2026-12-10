using UnityEngine;
using UnityEngine.XR;

public class StartExperimentWithA : MonoBehaviour
{
    [Header("References")]
    public ExperimentManager experimentManager;

    private InputDevice rightController;

    private bool lastButtonState = false;


    // ========================================
    // START
    // ========================================

    private void Start()
    {
        if (experimentManager == null) experimentManager = FindAnyObjectByType<ExperimentManager>();
        GetRightController();
    }


    // ========================================
    // UPDATE
    // ========================================

    private void Update()
    {
        if (!rightController.isValid)
        {
            lastButtonState = false;
            GetRightController();
            return;
        }


        bool aPressed = false;


        bool gotValue =
            rightController.TryGetFeatureValue(
                CommonUsages.primaryButton,
                out aPressed
            );


        if (!gotValue) { lastButtonState = false; return; }


        // Only trigger when A changes from
        // not pressed to pressed.
        if (aPressed &&
            !lastButtonState)
        {
            Debug.Log(
                "Quest A button pressed."
            );


            if (experimentManager != null)
            {
                experimentManager
                    .HandleAButtonPressed();
            }
            else
            {
                Debug.LogError(
                    "ExperimentManager is not assigned."
                );
            }
        }


        lastButtonState =
            aPressed;
    }


    // ========================================
    // GET RIGHT CONTROLLER
    // ========================================

    private void GetRightController()
    {
        rightController =
            InputDevices.GetDeviceAtXRNode(
                XRNode.RightHand
            );


        if (rightController.isValid)
        {
            Debug.Log(
                "Right controller found: " +
                rightController.name
            );
        }
    }
}
