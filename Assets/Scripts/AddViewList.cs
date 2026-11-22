using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AddViewList : MonoBehaviour
{
    [SerializeField] private Transform contentParent; // The Scroll View's Content.
    [SerializeField] private Color textColor = Color.black;

    private readonly Dictionary<string, TextMeshProUGUI> _countLabels =
        new Dictionary<string, TextMeshProUGUI>();

    private void OnEnable()
    {
        if (contentParent == null)
        {
            Debug.LogError("AddViewList: assign the Scroll View's Content in the Inspector.", this);
            return;
        }

        TrackingDataStore.CountChanged += ShowCount;

        foreach (var item in TrackingDataStore.TrackedItems)
            ShowCount(item.Key.ToUpper(), item.Value);
    }

    private void OnDisable()
    {
        TrackingDataStore.CountChanged -= ShowCount;
    }

    private void ShowCount(string itemName, int count)
    {
        if (contentParent == null)
            return;

        if (!_countLabels.TryGetValue(itemName, out var countLabel) || countLabel == null)
        {
            var row = new GameObject(itemName, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(contentParent, false);

            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 4, 4);
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            var nameLabel = CreateLabel(row.transform, "Item Name", TextAlignmentOptions.MidlineLeft);
            nameLabel.text = itemName;
            nameLabel.overflowMode = TextOverflowModes.Ellipsis;
            var nameLayout = nameLabel.gameObject.AddComponent<LayoutElement>();
            nameLayout.minWidth = 0;
            nameLayout.preferredWidth = 0;
            nameLayout.flexibleWidth = 1;

            countLabel = CreateLabel(row.transform, "Count", TextAlignmentOptions.MidlineRight);
            countLabel.gameObject.AddComponent<LayoutElement>().minWidth = 56;
            _countLabels[itemName] = countLabel;
        }

        countLabel.text = count.ToString();
    }

    private TextMeshProUGUI CreateLabel(Transform parent, string objectName, TextAlignmentOptions alignment)
    {
        var labelObject = new GameObject(objectName, typeof(RectTransform));
        labelObject.transform.SetParent(parent, false);

        var label = labelObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 56;
        label.color = textColor;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }
}
