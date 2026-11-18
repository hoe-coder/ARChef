using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

// Counts survive scene changes within the running app.
public static class TrackingDataStore
{
    private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

    public static IReadOnlyDictionary<string, int> TrackedItems { get; } =
        new ReadOnlyDictionary<string, int>(Counts);

    // Sends the item name and its new total after each capture.
    public static event Action<string, int> CountChanged;

    public static void Add(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        key = key.Trim();
        int count = Counts.TryGetValue(key, out int previous) ? previous + 1 : 1;
        Counts[key] = count;
        CountChanged?.Invoke(key, count);
    }
}
