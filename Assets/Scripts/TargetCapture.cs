using TMPro;
using UnityEngine;
using Vuforia;

[DisallowMultipleComponent]
public class TargetCapture : MonoBehaviour
{
    [SerializeField] private TMP_Text itemLabel;

    private ObserverBehaviour _observer;
    private bool _wasTracked;

    private void Awake()
    {
        _observer = GetComponent<ObserverBehaviour>();
        if (itemLabel == null)
            itemLabel = GetComponentInChildren<TMP_Text>(true);
    }

    private void OnEnable()
    {
        if (_observer == null)
        {
            Debug.LogError("TargetCapture must be on the same GameObject as a Vuforia target.", this);
            return;
        }

        _observer.OnTargetStatusChanged += OnTargetStatusChanged;
        OnTargetStatusChanged(_observer, _observer.TargetStatus);
    }

    private void OnDisable()
    {
        if (_observer != null)
            _observer.OnTargetStatusChanged -= OnTargetStatusChanged;
    }

    private void OnTargetStatusChanged(ObserverBehaviour observer, TargetStatus targetStatus)
    {
        var status = targetStatus.Status;
        bool isTracked = status == Status.TRACKED || status == Status.EXTENDED_TRACKED;
        bool justAcquired = isTracked && !_wasTracked;
        _wasTracked = isTracked;

        if (!justAcquired)
            return;

        string itemName = itemLabel != null ? itemLabel.text : null;
        TrackingDataStore.Add(string.IsNullOrWhiteSpace(itemName) ? observer.TargetName : itemName);
    }
}
