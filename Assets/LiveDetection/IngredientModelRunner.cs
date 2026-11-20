using Unity.InferenceEngine;
using UnityEngine;

public sealed class IngredientModelRunner : MonoBehaviour
{
    [SerializeField] private ModelAsset modelAsset;

    [ContextMenu("Verify Ingredient Model")]
    private void VerifyIngredientModel()
    {
        if (modelAsset == null)
        {
            Debug.LogError("Assign the ingredient ONNX asset to Model Asset.", this);
            return;
        }

        var model = ModelLoader.Load(modelAsset);
        Debug.Log($"Loaded {modelAsset.name}.", this);

        foreach (var input in model.inputs)
            Debug.Log($"Input {input.name} ({input.dataType}, {input.shape})", this);

        foreach (var output in model.outputs)
            Debug.Log($"Output {output.name}", this);
    }

    public void Scan()
    {
        var vuforia = Vuforia.VuforiaBehaviour.Instance;
        if (vuforia == null)
        {
            Debug.LogWarning("The Vuforia ARCamera is unavailable.", this);
            return;
        }

        var frame = vuforia.CameraDevice.GetCameraImage(Vuforia.PixelFormat.RGB888);
        if (Vuforia.Image.IsNullOrEmpty(frame))
        {
            Debug.LogWarning("No camera frame yet. Wait for the camera preview and tap again.", this);
            return;
        }

        Debug.Log($"Captured a Vuforia frame ({frame.Width} × {frame.Height}).", this);
    }
}