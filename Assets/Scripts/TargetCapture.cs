using System;
using System.IO;
using UnityEngine;
using Vuforia;

[DisallowMultipleComponent]
public class TargetCapture : MonoBehaviour
{
    [SerializeField] private VuforiaYoloDetector detector;
    [SerializeField, Range(0f, 1f)] private float captureThreshold = 0.7f;

    private ObserverBehaviour _observer;
    private bool _wasTracked;
    private bool _savedThisTrackingSession;

    private void Awake()
    {
        _observer = GetComponent<ObserverBehaviour>();
    }

    private void OnEnable()
    {
        if (_observer == null)
        {
            Debug.LogError("TargetCapture must be on the same GameObject as a Vuforia target.", this);
            return;
        }

        _wasTracked = false;
        _savedThisTrackingSession = false;
        if (detector != null)
            detector.BestDetectionReady += OnBestDetection;
        else
            Debug.LogWarning("Assign VuforiaYoloDetector to save camera frames.", this);

        _observer.OnTargetStatusChanged += OnTargetStatusChanged;
        OnTargetStatusChanged(_observer, _observer.TargetStatus);
    }

    private void OnDisable()
    {
        if (detector != null)
            detector.BestDetectionReady -= OnBestDetection;
        if (_observer != null)
            _observer.OnTargetStatusChanged -= OnTargetStatusChanged;
    }

    private void OnTargetStatusChanged(ObserverBehaviour observer, TargetStatus targetStatus)
    {
        var status = targetStatus.Status;
        bool isTracked = status == Status.TRACKED || status == Status.EXTENDED_TRACKED;
        _wasTracked = isTracked;
        if (!isTracked)
            _savedThisTrackingSession = false;

    }

    private void OnBestDetection(Texture2D frame, VuforiaYoloDetector.Detection detection)
    {
        if (!_wasTracked || _savedThisTrackingSession || !(detection.Score > captureThreshold))
            return;

        string path;
        try
        {
            string directory = Path.Combine(Application.persistentDataPath, "TargetCaptures");
            Directory.CreateDirectory(directory);
            string filename = $"capture_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.png";
            path = Path.Combine(directory, filename);
            byte[] png = ImageConversion.EncodeToPNG(frame);
            if (png == null || png.Length == 0)
                throw new IOException("The camera frame could not be encoded.");

            File.WriteAllBytes(path, png);
        }
        catch (Exception error)
        {
            _savedThisTrackingSession = true;
            Debug.LogError($"TargetCapture could not save the frame. Reacquire the target to retry. {error.Message}", this);
            return;
        }

        _savedThisTrackingSession = true;
        TrackingDataStore.Add(detection.Label);
        Debug.Log($"Saved {detection.Label} ({detection.Score:P1}) to {path}", this);
    }
}
