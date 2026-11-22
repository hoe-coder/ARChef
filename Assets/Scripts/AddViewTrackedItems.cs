using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public sealed class AddViewTrackedItems : MonoBehaviour
{
    [SerializeField] private TMP_Text itemsText;

    private void OnEnable()
    {
        TrackingDataStore.CountChanged += OnCountChanged;
        RefreshItems();
    }

    private void OnDisable()
    {
        TrackingDataStore.CountChanged -= OnCountChanged;
    }

    private void OnCountChanged(string label, int count)
    {
        RefreshItems();
    }

    private void RefreshItems()
    {
        if (itemsText == null)
            return;

        var items = TrackingDataStore.TrackedItems;
        if (items.Count == 0)
        {
            itemsText.text = "No saved items";
            return;
        }

        var labels = new List<string>(items.Keys);
        labels.Sort(StringComparer.OrdinalIgnoreCase);

        var summary = new StringBuilder();
        foreach (string label in labels)
            summary.AppendLine($"{label} × {items[label]}");

        itemsText.text = summary.ToString().TrimEnd();
    }
}
