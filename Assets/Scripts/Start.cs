using UnityEngine;
using Vuforia;
 
public class VuforiaStartOnButton : MonoBehaviour
{
    // Assign the AR Camera in the Inspector
    [SerializeField] private VuforiaBehaviour vuforiaBehaviour;
 
    // Hook this up to your Button's OnClick event,
    // or assign the Button via the field below
    [SerializeField] private UnityEngine.UI.Button startButton;
 
    void Start()
    {
        // Make sure Vuforia is NOT running yet
        if (vuforiaBehaviour != null)
            vuforiaBehaviour.enabled = false;
 
        startButton.onClick.AddListener(StartVuforia);
    }
 
    public void StartVuforia()
    {
        if (vuforiaBehaviour == null)
        {
            vuforiaBehaviour = FindFirstObjectByType<VuforiaBehaviour>();
        }
 
        vuforiaBehaviour.enabled = true; // Vuforia initializes and the camera feed starts
        startButton.interactable = false; // optional: prevent double-tapsstartButton
        startButton.gameObject.SetActive(false); // optional: hide the button after starting
    }
}