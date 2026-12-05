using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;
using Vuforia;

public sealed class VuforiaYoloDetector : MonoBehaviour
{
    [SerializeField] private ModelAsset model;
    [Tooltip("Full Objects365 class list in the model's output order.")]
    [SerializeField] private TextAsset classNames;
    [SerializeField] private DetectionOverlay overlay;
    [SerializeField] private ImageTargetBehaviour requiredTarget;
    [SerializeField] private BackendType backend = BackendType.GPUCompute;
    [SerializeField, Min(0.05f)] private float interval = 0.2f;
    [SerializeField, Range(0.01f, 1f)] private float confidence = 0.4f;
    [SerializeField, Range(0f, 1f)] private float overlapThreshold = 0.45f;
    [SerializeField, Min(1)] private int maxBoxes = 1;
    [Tooltip("Subset of model class names the detector may report.")]
    [SerializeField] private string[] groceryLabels =
    {
        "apple", "orange", "banana", "tomato", "tangerine", "broccoli",
        "lemon", "pumpkin", "carrot", "strawberry", "pepper", "grapes",
        "pear", "potato", "sausage", "cucumber", "mango", "chicken",
        "onion", "ice cream", "plum", "watermelon", "cabbage", "pine apple",
        "peach", "green beans", "garlic", "avocado", "kiwi fruit", "cherry",
        "green vegetables", "nuts", "corn", "eggplant", "dates", "hamimelon",
        "lettuce", "meat balls", "pomegranate", "coconut", "mushroom", "cheese",
        "pomelo", "green onion", "steak", "radish", "red cabbage",
        "mangosteen", "pitaya", "okra", "durian", "asparagus"
    };
    [SerializeField, Range(0.3f, 1f)] private float centerCropFraction = 0.7f;
    private const float TrackingConfidence = 0.7f;
    private const int InputSize = 640;
    private const int Predictions = 8400;
    private const int ModelClassCount = 365;
    private const PixelFormat Format = PixelFormat.RGB888;

    private readonly List<Detection> candidates = new();
    private readonly List<Detection> visible = new();
    private readonly Dictionary<int, float> lastSeenTrackedClasses = new();

    private string[] labels;
    private bool[] groceryClasses;
    private Worker worker;
    private Tensor<float> input;
    private Texture2D cameraFrame;
    private RenderTexture inferenceFrame;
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

        if (labels.Length != ModelClassCount || Array.Exists(labels, string.IsNullOrWhiteSpace))
        {
            Debug.LogError($"Class Names must contain all {ModelClassCount} Objects365 labels in model output order. " +
                $"Check the assigned text asset '{classNames.name}' ({labels.Length} lines).", this);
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
            inferenceFrame = new RenderTexture(InputSize, InputSize, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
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
        lastSeenTrackedClasses.Clear();
        if (overlay != null)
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
            float cropSize = Mathf.Min(cameraFrame.width, cameraFrame.height) * centerCropFraction;
            var scale = new Vector2(cropSize / cameraFrame.width, cropSize / cameraFrame.height);
            var offset = (Vector2.one - scale) * 0.5f;
            Graphics.Blit(cameraFrame, inferenceFrame, scale, offset);
            TextureConverter.ToTensor(inferenceFrame, input);
            worker.Schedule(input);
            if (worker.PeekOutput() is not Tensor<float> output ||
                !output.shape.Equals(new TensorShape(1, ModelClassCount + 4, Predictions)))
            {
                throw new InvalidOperationException(
                    $"Expected YOLO26 Objects365 output [1, {ModelClassCount + 4}, {Predictions}].");
            }

            using var scores = output.ReadbackAndClone();
            // A centered crop has the same offset measured from the top or bottom.
            Decode(scores, new Rect(offset, scale));
            if (visible.Count > 0)
            {
                lastDetectionTime = Time.unscaledTime;
                overlay.ShowDetections(visible);
                RecordTrackedLabels(lastDetectionTime);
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

    private void RecordTrackedLabels(float now)
    {
        foreach (var detection in visible)
        {
            if (lastSeenTrackedClasses.TryGetValue(detection.ClassIndex, out float lastSeen) &&
                now - lastSeen <= Mathf.Max(interval, detectionHoldSeconds))
            {
                lastSeenTrackedClasses[detection.ClassIndex] = now;
                continue;
            }

            if (detection.Score >= TrackingConfidence)
            {
                lastSeenTrackedClasses[detection.ClassIndex] = now;
                TrackingDataStore.Add(detection.Label);
            }
        }
    }

    private void Decode(Tensor<float> output, Rect crop)
    {
        candidates.Clear();
        visible.Clear();

        for (int i = 0; i < Predictions; i++)
        {
            int bestClass = 0;
            float bestScore = output[0, 4, i];
            for (int c = 1; c < ModelClassCount; c++)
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
            {
                var frameBounds = new Rect(
                    crop.x + bounds.x * crop.width,
                    crop.y + bounds.y * crop.height,
                    bounds.width * crop.width,
                    bounds.height * crop.height);
                candidates.Add(new Detection(frameBounds, bestClass, labels[bestClass], bestScore));
            }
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

        lastSeenTrackedClasses.Clear();
        worker?.Dispose();
        worker = null;
        input?.Dispose();
        input = null;
        if (cameraFrame != null)
            Destroy(cameraFrame);
        cameraFrame = null;
        if (inferenceFrame != null)
            Destroy(inferenceFrame);
        inferenceFrame = null;
    }
}