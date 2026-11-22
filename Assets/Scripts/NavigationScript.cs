using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class NavigationScript : MonoBehaviour
{
    // Existing Inspector assignments keep working. For new buttons, use On Click().
    [SerializeField] private Button addHomeButton;
    [SerializeField] private Button addViewButton;
    [SerializeField] private Button addSearchButton;

    private void OnEnable()
    {
        if (addHomeButton != null) addHomeButton.onClick.AddListener(OpenInitial);
        if (addViewButton != null) addViewButton.onClick.AddListener(OpenAddView);
        if (addSearchButton != null) addSearchButton.onClick.AddListener(OpenAddSearch);
    }

    private void OnDisable()
    {
        if (addHomeButton != null) addHomeButton.onClick.RemoveListener(OpenInitial);
        if (addViewButton != null) addViewButton.onClick.RemoveListener(OpenAddView);
        if (addSearchButton != null) addSearchButton.onClick.RemoveListener(OpenAddSearch);
    }

    public void NavigateTo(string scene) => SceneNavigation.NavigateTo(scene);

    private void OpenInitial() => NavigateTo("initial");
    private void OpenAddView() => NavigateTo("add-view");
    private void OpenAddSearch() => NavigateTo("search-view");
}

public static class SceneNavigation
{
    public static void NavigateTo(string scene)
    {
        if (string.IsNullOrWhiteSpace(scene))
        {
            Debug.LogWarning("NavigateTo: provide a scene slug, filename, or asset path.");
            return;
        }

        string input = scene.Trim().Replace('\\', '/');
        bool isPath = input.Contains("/");
        bool isFilename = input.EndsWith(".unity", StringComparison.OrdinalIgnoreCase);
        string slug = ToSlugKey(input) switch
        {
            "initial" => "viewinitial",
            "addview" => "viewadd",
            "searchview" => "viewsearch",
            var key => key
        };
        int match = -1;

        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (string.IsNullOrEmpty(path))
                continue;

            string filename = Path.GetFileName(path);
            bool matches = isPath
                ? string.Equals(path, input, StringComparison.OrdinalIgnoreCase)
                : isFilename
                    ? string.Equals(filename, input, StringComparison.OrdinalIgnoreCase)
                    : ToSlugKey(Path.GetFileNameWithoutExtension(filename)) == slug;

            if (!matches)
                continue;

            if (match >= 0)
            {
                Debug.LogWarning($"NavigateTo: '{scene}' matches several scenes. Use the full asset path.");
                return;
            }

            match = i;
        }

        if (match < 0)
        {
            Debug.LogWarning($"NavigateTo: scene '{scene}' was not found. Check the active Build Profile's Scene List.");
            return;
        }

        SceneManager.LoadScene(match);
    }

    private static string ToSlugKey(string value) =>
        value.Replace("-", "").Replace("_", "").Replace(" ", "").ToLowerInvariant();
}
