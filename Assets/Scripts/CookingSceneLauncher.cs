using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CookingSceneLauncher : MonoBehaviour
{
    private static string pendingRecipe;

    public void OpenRecipe(string recipeName)
    {
        const string scenePath = "Assets/Scenes/ViewCooking.unity";
        int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
        if (buildIndex < 0)
        {
            Debug.LogError($"Enable {scenePath} in File > Build Profiles > Scene List.", this);
            return;
        }

        pendingRecipe = recipeName;
        SceneManager.LoadScene(buildIndex);
    }

    private void Start()
    {
        if (!TryGetComponent<ARRecipeGuide>(out var guide) ||
            string.IsNullOrWhiteSpace(pendingRecipe))
            return;

        string recipeName = pendingRecipe;
        pendingRecipe = null;
        guide.StartRecipe(recipeName);
    }
}