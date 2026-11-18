using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;
using Vuforia;

public sealed class VuforiaYoloDetector : MonoBehaviour
{
    [SerializeField] private ModelAsset model;
    [SerializeField] private TextAsset classNames;
    [SerializeField] private DetectionOverlay overlay;
    [SerializeField] private ImageTargetBehaviour requiredTarget;
    [SerializeField] private BackendType backend = BackendType.GPUCompute;
    [SerializeField, Min(0.05f)] private float interval = 0.2f;
    [SerializeField, Range(0.01f, 1f)] private float confidence = 0.4f;
    [SerializeField, Range(0f, 1f)] private float overlapThreshold = 0.45f;
    [SerializeField, Min(1)] private int maxBoxes = 30;

    [SerializeField] private string[] groceryLabels =
    {
        "bottle", "banana", "apple", "sandwich", "orange", "broccoli",
        "carrot", "hot dog", "pizza", "donut", "cake"
    };

    private const int InputSize = 640;
    private const int Predictions = 8400;
    private const int Classes = 80;
    private const PixelFormat Format = PixelFormat.RGB888;

    private readonly List<Detection> candidates = new();
    private readonly List<Detection> visible = new();
    private string[] labels;
    private bool[] groceryClasses;
    private Worker worker;
    private Tensor<float> input;
    private Texture2D cameraFrame;
    private VuforiaApplication app;
    private bool formatReady;
    private bool inferenceFailed;
    [SerializeField, Min(0f)] private float detectionHoldSeconds = 0.75f;
    private float nextRun;
    private float lastDetectionTime = float.NegativeInfinity;

    public event Action<Texture2D, Detection> BestDetectionReady;

    public readonly struct Detection
    {
        public readonly Rect Bounds;
        public readonly int ClassIndex;
        public readonly string Label;
        public readonly float Score;

        public Detection(Rect bounds, int classIndex, string label, float score)
        {
            Bounds = bounds;
            ClassIndex = classIndex;
            Label = label;
            Score = score;
        }
    }

    private void OnEnable()
    {
        if (model == null || classNames == null || overlay == null)
        {
            Debug.LogError("Assign the ONNX model, class names and overlay.", this);
            enabled = false;
            return;
        }

        labels = classNames.text.Trim().Split('\n');
        for (int i = 0; i < labels.Length; i++)
            labels[i] = labels[i].Trim().TrimStart('\uFEFF');

        if (labels.Length != Classes || Array.Exists(labels, string.IsNullOrWhiteSpace))
        {
            Debug.LogError("Use the matching class list with 80 labels in model output order.", this);
            enabled = false;
            return;
        }

        var allowedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string label in groceryLabels)
        {
            if (!string.IsNullOrWhiteSpace(label))
                allowedLabels.Add(label.Trim());
        }

        groceryClasses = Array.ConvertAll(labels, allowedLabels.Contains);

        try
        {
            worker = new Worker(ModelLoader.Load(model), backend);
            input = new Tensor<float>(new TensorShape(1, 3, InputSize, InputSize));
            cameraFrame = new Texture2D(2, 2, TextureFormat.RGB24, false);
            inferenceFailed = false;
            app = VuforiaApplication.Instance;
            app.OnVuforiaStarted += RegisterCameraFormat;
            app.OnVuforiaStopped += CameraStopped;

            if (app.IsRunning)
                RegisterCameraFormat();
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
            enabled = false;
        }
    }

    private void RegisterCameraFormat()
    {
        var behaviour = VuforiaBehaviour.Instance;
        formatReady = behaviour != null && behaviour.CameraDevice.SetFrameFormat(Format, true);
        nextRun = 0f;
        lastDetectionTime = float.NegativeInfinity;

        if (!formatReady)
            Debug.LogError("Vuforia could not provide RGB888 camera frames.", this);
    }

    private void CameraStopped()
    {
        formatReady = false;
        overlay.ClearPreview();
    }

    private void Update()
    {
        if (!formatReady)
            return;

        var behaviour = VuforiaBehaviour.Instance;
        if (behaviour == null)
            return;

        var frame = behaviour.CameraDevice.GetCameraImage(Format);
        if (Vuforia.Image.IsNullOrEmpty(frame))
        {
            overlay.ClearPreview();
            return;
        }

        frame.CopyToTexture(cameraFrame, true);
        overlay.SetPreview(cameraFrame);

        if (requiredTarget != null && requiredTarget.TargetStatus.Status != Status.TRACKED)
        {
            overlay.ClearDetections();
            nextRun = 0f;
            return;
        }

        if (inferenceFailed || Time.unscaledTime < nextRun)
            return;

        nextRun = Time.unscaledTime + interval;
        try
        {
            TextureConverter.ToTensor(cameraFrame, input);
            worker.Schedule(input);
            if (worker.PeekOutput() is not Tensor<float> output ||
                !output.shape.Equals(new TensorShape(1, Classes + 4, Predictions)))
            {
                throw new InvalidOperationException(
                    "Expected YOLOv8n output [1, 84, 8400]. Use the ONNX linked in the setup guide.");
            }

            using var scores = output.ReadbackAndClone();
            Decode(scores);
            if (visible.Count > 0)
            {
                lastDetectionTime = Time.unscaledTime;
                overlay.ShowDetections(visible);
                BestDetectionReady?.Invoke(cameraFrame, visible[0]);
            }
            else if (Time.unscaledTime - lastDetectionTime >= detectionHoldSeconds)
            {
                overlay.ClearDetections();
            }
        }
        catch (Exception error)
        {
            inferenceFailed = true;
            overlay.ClearDetections();
            Debug.LogException(error, this);
        }
    }

    private void Decode(Tensor<float> output)
    {
        candidates.Clear();
        visible.Clear();

        for (int i = 0; i < Predictions; i++)
        {
            int bestClass = 0;
            float bestScore = output[0, 4, i];
            for (int c = 1; c < Classes; c++)
            {
                float score = output[0, 4 + c, i];
                if (score > bestScore)
                {
                    bestClass = c;
                    bestScore = score;
                }
            }

            if (!(bestScore >= confidence) || !groceryClasses[bestClass])
                continue;

            float centerX = output[0, 0, i] / InputSize;
            float centerY = output[0, 1, i] / InputSize;
            float halfWidth = output[0, 2, i] / (2f * InputSize);
            float halfHeight = output[0, 3, i] / (2f * InputSize);
            var bounds = Rect.MinMaxRect(
                Mathf.Clamp01(centerX - halfWidth), Mathf.Clamp01(centerY - halfHeight),
                Mathf.Clamp01(centerX + halfWidth), Mathf.Clamp01(centerY + halfHeight));

            if (bounds.width > 0f && bounds.height > 0f)
                candidates.Add(new Detection(bounds, bestClass, labels[bestClass], bestScore));
        }

        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        foreach (var candidate in candidates)
        {
            bool overlaps = visible.Exists(box => box.ClassIndex == candidate.ClassIndex &&
                IntersectionOverUnion(box.Bounds, candidate.Bounds) > overlapThreshold);

            if (!overlaps)
                visible.Add(candidate);

            if (visible.Count == maxBoxes)
                break;
        }
    }

    private static float IntersectionOverUnion(Rect a, Rect b)
    {
        float width = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
        float height = Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
        float intersection = width * height;
        return intersection / (a.width * a.height + b.width * b.height - intersection);
    }

    private void OnDisable()
    {
        if (app != null)
        {
            app.OnVuforiaStarted -= RegisterCameraFormat;
            app.OnVuforiaStopped -= CameraStopped;
            var behaviour = VuforiaBehaviour.Instance;
            if (formatReady && app.IsRunning && behaviour != null)
                behaviour.CameraDevice.SetFrameFormat(Format, false);

            app = null;
        }

        formatReady = false;
        if (overlay != null)
            overlay.ClearPreview();

        worker?.Dispose();
        worker = null;
        input?.Dispose();
        input = null;
        if (cameraFrame != null)
            Destroy(cameraFrame);
        cameraFrame = null;
    }
}
