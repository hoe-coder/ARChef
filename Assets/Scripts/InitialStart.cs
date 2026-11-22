using UnityEngine;
using Vuforia;
 
public class InitialStart : MonoBehaviour
{
    // Assign the AR Camera in the Inspector
    [SerializeField] private VuforiaBehaviour vuforiaBehaviour;
 
    // Hook this up to your Button's OnClick event,
    // or assign the Button via the field below
    [SerializeField] private UnityEngine.UI.Button scanButton;

    [ContextMenu("Test Start Vuforia")]
    public void StartVuforia()
    {   
        Debug.Log("Scan button clicked", this);

        if (scanButton == null)
        {
            Debug.LogError("Assign ScanButton on VuforiaStarter.", this);
            return;
        }

        vuforiaBehaviour.enabled = true;

        var app = VuforiaApplication.Instance;
        if (!app.IsInitialized)
            app.Initialize();

        scanButton.gameObject.SetActive(false);
    }

    [SerializeField] private bool startCameraOnLoad;

    private void Start()
    {
        if (!startCameraOnLoad)
            return;

        if (vuforiaBehaviour == null)
        {
            Debug.LogError("Assign ARCamera to Vuforia Behaviour.", this);
            return;
        }

        vuforiaBehaviour.gameObject.SetActive(true);
        vuforiaBehaviour.enabled = true;

        var app = VuforiaApplication.Instance;
        if (!app.IsInitialized)
            app.Initialize();
    }
}