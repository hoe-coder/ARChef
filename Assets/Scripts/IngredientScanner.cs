using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using Unity.InferenceEngine;
using Vuforia;

public sealed class IngredientScanner : MonoBehaviour
{
    [SerializeField] private string scanUrl = "http://127.0.0.1:8765/scan";
    [SerializeField] private TMP_Text resultText;

    private const PixelFormat CameraFormat = PixelFormat.RGB888;
    private bool scanning;

    [Serializable]
    private sealed class ScanResult
    {
        public string text;
        public string[] ingredients;
        public string error;
    }

    public void Scan()
    {
        if (isActiveAndEnabled && !scanning)
            StartCoroutine(ScanCameraFrame());
    }

    static float[] RunIngredientModel(
        ModelAsset modelAsset, int[] tokenIds, int[] attentionMask)
    {
        var model = ModelLoader.Load(modelAsset);
        using var worker = new Worker(model, BackendType.CPU);
        var shape = new TensorShape(1, tokenIds.Length);

        using var ids = new Tensor<int>(shape, tokenIds);
        using var mask = new Tensor<int>(shape, attentionMask);

        worker.SetInput("input_ids", ids);
        worker.SetInput("attention_mask", mask);
        worker.Schedule();

        using var logits = ((Tensor<float>)worker.PeekOutput("logits"))
            .ReadbackAndClone();
        return logits.DownloadToArray();
    }

    private IEnumerator ScanCameraFrame()
    {
        SetResult("Starting camera… Point it at the ingredients label.");
        try
        {
            float startupDeadline = Time.realtimeSinceStartup + 10f;

            var vuforia = VuforiaBehaviour.Instance;
            while (vuforia == null || !VuforiaApplication.Instance.IsRunning)
            {
                if (Time.realtimeSinceStartup >= startupDeadline)
                {
                    SetResult("Camera did not start. Check ARCamera and try again.");
                    yield break;
                }

                yield return null;
                vuforia = VuforiaBehaviour.Instance;
            }

            SetResult("Waiting for a camera frame…");           
            scanning = true;
            SetResult("Reading the label…");

            var cameraDevice = vuforia.CameraDevice;
            var frame = cameraDevice.GetCameraImage(CameraFormat);
            if (Vuforia.Image.IsNullOrEmpty(frame))
            {
                if (!cameraDevice.SetFrameFormat(CameraFormat, true))
                {
                    SetResult("This camera could not provide RGB frames.");
                    yield break;
                }

                float deadline = Time.realtimeSinceStartup + 2f;
                do
                {
                    yield return null;
                    frame = cameraDevice.GetCameraImage(CameraFormat);
                }
                while (Vuforia.Image.IsNullOrEmpty(frame) && Time.realtimeSinceStartup < deadline);
            }

            if (Vuforia.Image.IsNullOrEmpty(frame))
            {
                SetResult("No camera frame. Try again.");
                yield break;
            }

            byte[] jpg;
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                frame.CopyToTexture(texture, true);
                jpg = texture.EncodeToJPG(90);
            }
            finally
            {
                Destroy(texture);
            }

            using var request = new UnityWebRequest(scanUrl, UnityWebRequest.kHttpVerbPOST);
            request.uploadHandler = new UploadHandlerRaw(jpg);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "image/jpeg");
            request.timeout = 45;
            yield return request.SendWebRequest();

            ScanResult result = null;
            string body = request.downloadHandler.text;
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith("{"))
                result = JsonUtility.FromJson<ScanResult>(body);

            if (request.result != UnityWebRequest.Result.Success || result == null)
            {
                SetResult(result?.error ?? $"Scan failed: {request.error}");
                yield break;
            }

            if (string.IsNullOrWhiteSpace(result.text))
            {
                SetResult("No text found. Move closer and hold the label steady.");
                yield break;
            }

            string ingredients = result.ingredients?.Length > 0
                ? string.Join("\n", result.ingredients)
                : "No ingredients identified.";
            SetResult($"Ingredients\n{ingredients}\n\nScanned text\n{result.text}");
        }
        finally
        {
            scanning = false;
        }
    }

    private void SetResult(string message)
    {
        if (resultText != null)
        {
            resultText.richText = false;
            resultText.text = message;
        }
        else
        {
            Debug.Log(message, this);
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        scanning = false;
    }
}
