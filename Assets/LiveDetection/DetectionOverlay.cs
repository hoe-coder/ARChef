using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage), typeof(AspectRatioFitter))]
public sealed class DetectionOverlay : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private TMP_Text saveStatus;
    [SerializeField] private Color boxColor = new(0.4f, 1f, 0.35f);
    [Tooltip("Debug only: draws the frame YOLO sees on top of Vuforia's camera view.")]
    [SerializeField] private bool showDebugPreview = false;

    public const string SavedLabelsKey = "LiveDetection.SavedLabels";

    private readonly List<RectTransform> boxes = new();
    private readonly List<TMP_Text> captions = new();
    private readonly List<string> currentLabels = new();
    private RawImage preview;
    private AspectRatioFitter fitter;

    [System.Serializable]
    private sealed class LabelSnapshot
    {
        public string savedAtUtc;
        public string[] labels;
    }

    private void Awake()
    {
        preview = GetComponent<RawImage>();
        fitter = GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        preview.raycastTarget = false;
        preview.enabled = false;
    }

    public void SetPreview(Texture texture)
    {
        float aspect = (float)texture.width / texture.height;
        if (!Mathf.Approximately(fitter.aspectRatio, aspect))
            fitter.aspectRatio = aspect;

        // Vuforia already renders the camera background. Only draw the frame
        // when debugging; the boxes are children and stay visible either way.
        preview.texture = showDebugPreview ? texture : null;
        preview.enabled = showDebugPreview;
    }

    public void ShowDetections(IReadOnlyList<VuforiaYoloDetector.Detection> detections)
    {
        currentLabels.Clear();

        for (int i = 0; i < detections.Count; i++)
        {
            if (i == boxes.Count)
                CreateBox();

            var detection = detections[i];
            var bounds = detection.Bounds;
            var box = boxes[i];

            // YOLO y increases downward. Unity UI anchors increase upward.
            box.anchorMin = new Vector2(bounds.xMin, 1f - bounds.yMax);
            box.anchorMax = new Vector2(bounds.xMax, 1f - bounds.yMin);
            box.offsetMin = Vector2.zero;
            box.offsetMax = Vector2.zero;
            box.gameObject.SetActive(true);

            captions[i].text = $"{detection.Label} {detection.Score:P0}";
            currentLabels.Add(detection.Label);
        }

        for (int i = detections.Count; i < boxes.Count; i++)
            boxes[i].gameObject.SetActive(false);
    }

    private void CreateBox()
    {
        var box = new GameObject("Detection box", typeof(RectTransform))
            .GetComponent<RectTransform>();
        box.SetParent(transform, false);
        boxes.Add(box);

        AddEdge(box, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(2, 0));
        AddEdge(box, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-2, 0), Vector2.zero);
        AddEdge(box, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2));
        AddEdge(box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -2), Vector2.zero);

        var caption = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        caption.transform.SetParent(box, false);
        if (labelFont != null)
            caption.font = labelFont;

        caption.color = boxColor;
        caption.raycastTarget = false;
        caption.fontSize = 22;
        caption.overflowMode = TextOverflowModes.Overflow;
        caption.rectTransform.anchorMin = new Vector2(0, 1);
        caption.rectTransform.anchorMax = new Vector2(0, 1);
        caption.rectTransform.pivot = new Vector2(0, 1);
        caption.rectTransform.anchoredPosition = new Vector2(4, -3);
        caption.rectTransform.sizeDelta = new Vector2(240, 30);
        captions.Add(caption);
    }

    private void AddEdge(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        var edge = new GameObject("Border", typeof(RectTransform), typeof(Image))
            .GetComponent<Image>();
        edge.transform.SetParent(parent, false);
        edge.color = boxColor;
        edge.raycastTarget = false;
        edge.rectTransform.anchorMin = anchorMin;
        edge.rectTransform.anchorMax = anchorMax;
        edge.rectTransform.offsetMin = offsetMin;
        edge.rectTransform.offsetMax = offsetMax;
    }

    public void ClearDetections()
    {
        currentLabels.Clear();
        foreach (var box in boxes)
            box.gameObject.SetActive(false);
    }

    public void ClearPreview()
    {
        ClearDetections();
        if (preview == null)
            return;

        preview.texture = null;
        preview.enabled = false;
    }

    public void SaveVisibleLabels()
    {
        if (currentLabels.Count == 0)
        {
            if (saveStatus != null)
                saveStatus.text = "No objects to save";
            return;
        }

        var snapshot = new LabelSnapshot
        {
            savedAtUtc = System.DateTime.UtcNow.ToString("O"),
            labels = currentLabels.ToArray()
        };

        PlayerPrefs.SetString(SavedLabelsKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();

        if (saveStatus != null)
            saveStatus.text = $"Saved {snapshot.labels.Length} labels";
    }
}
