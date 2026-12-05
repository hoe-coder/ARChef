using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
//  AR Recipe Guide  -  step-by-step 3D cooking instructions in AR
//  Standalone: no scanning, no recipe list. Your menu just calls:
//      ARRecipeGuide.Instance.StartRecipe("Chicken Curry");
//  Optional:
//      ARRecipeGuide.Instance.SetAnchor(someTrackedImageTransform);  // pin to a marker/plane
//      ARRecipeGuide.Instance.Next(); Back(); Close();               // if you use your own buttons
// =====================================================================

public enum StepViz { Chop, Add, Stir, Heat, Mix, Serve }

[Serializable]
public class GuideStep
{
    public string text; public StepViz viz; public int seconds;
    public GuideStep(string t, StepViz v, int s = 0) { text = t; viz = v; seconds = s; }
}

public class ARRecipeGuide : MonoBehaviour
{
    public static ARRecipeGuide Instance { get; private set; }

    [Tooltip("Draw a simple Back/Next/Close bar. Turn off if you use your own UI.")]
    public bool useBuiltInUI = true;
    [Tooltip("Where the 3D model is placed. Empty = floats in front of the camera.")]
    public Transform anchor;
    public float fallbackDistance = 0.6f;
    [Tooltip("Type a recipe name here to start it automatically in Play mode (for testing).")]
    public string testRecipeOnStart = "";

    public event Action<int, GuideStep> StepChanged;
    public event Action Finished;
    public bool IsActive { get { return steps != null; } }
    public int StepIndex { get { return idx; } }
    public int StepCount { get { return steps == null ? 0 : steps.Count; } }

    string title; List<GuideStep> steps; int idx;
    GameObject vizRoot; Transform fallback; Action<float> anim; float animT0, timerEnd;
    GUIStyle btn, lbl;

    void Awake() { Instance = this; }
    void Start() { if (!string.IsNullOrEmpty(testRecipeOnStart)) StartRecipe(testRecipeOnStart); }

    // ------------------------------------------------------------ public API
    public static string[] RecipeNames { get { return Library().Keys.ToArray(); } }

    public void StartRecipe(string recipeName)
    {
        var lib = Library();
        var key = lib.Keys.FirstOrDefault(k => string.Equals(k, recipeName, StringComparison.OrdinalIgnoreCase));
        if (key == null) { Debug.LogWarning("ARRecipeGuide: unknown recipe '" + recipeName + "'. Known: " + string.Join(", ", lib.Keys)); return; }
        StartRecipe(key, lib[key]);
    }

    // use this to pass your own steps
    public void StartRecipe(string recipeTitle, List<GuideStep> recipeSteps)
    {
        Close(false);
        title = recipeTitle; steps = recipeSteps; idx = 0;
        ShowStep();
    }

    public void Next() { if (steps == null) return; if (idx < steps.Count - 1) { idx++; ShowStep(); } else Close(); }
    public void Back() { if (steps == null) return; if (idx > 0) { idx--; ShowStep(); } }
    public void SetAnchor(Transform t) { anchor = t; }

    public void Close() { Close(true); }
    void Close(bool notify)
    {
        bool was = steps != null;
        steps = null; anim = null; timerEnd = 0;
        if (vizRoot != null) Destroy(vizRoot);
        if (fallback != null) Destroy(fallback.gameObject);
        if (notify && was && Finished != null) Finished();
    }

    // ------------------------------------------------------------ internals
    Transform CamT()
    {
        if (Camera.main != null) return Camera.main.transform;
        var c = FindFirstObjectByType<Camera>();
        return c != null ? c.transform : transform;
    }

    Transform Anchor()
    {
        if (anchor != null) return anchor;
        if (fallback == null)
        {
            var cam = CamT();
            var g = new GameObject("guide_fallback_anchor");
            fallback = g.transform;
            fallback.SetParent(cam, false);
            // The models extend above their origin, so center the preview slightly above its base.
            fallback.localPosition = new Vector3(0f, -0.06f, fallbackDistance);
        }
        return fallback;
    }

    void ShowStep()
    {
        var s = steps[idx];
        timerEnd = s.seconds > 0 ? Time.time + s.seconds : 0;
        BuildViz(s.viz);
        if (StepChanged != null) StepChanged(idx, s);
    }

    void Update()
    {
        if (vizRoot == null) return;
        if (anchor != null && vizRoot.transform.parent != anchor) vizRoot.transform.SetParent(anchor, false);
        if (anim != null) anim(Time.time - animT0);
    }

    GameObject P(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().material.color = c;
        return g;
    }

    void MakePot(Transform t, Color body, Color content)
    {
        P(PrimitiveType.Cylinder, t, new Vector3(0, 0.03f, 0), new Vector3(0.12f, 0.03f, 0.12f), body);
        P(PrimitiveType.Cylinder, t, new Vector3(0, 0.058f, 0), new Vector3(0.105f, 0.002f, 0.105f), content);
        P(PrimitiveType.Cube, t, new Vector3(0.085f, 0.05f, 0), new Vector3(0.05f, 0.008f, 0.012f), body);
    }

    void BuildViz(StepViz v)
    {
        if (vizRoot != null) Destroy(vizRoot);
        vizRoot = new GameObject("step_viz");
        vizRoot.transform.SetParent(Anchor(), false);
        vizRoot.transform.localPosition = Vector3.zero;
        vizRoot.transform.localRotation = Quaternion.identity;
        animT0 = Time.time;
        var t = vizRoot.transform;

        Color wood = new Color(.65f, .45f, .25f), steel = new Color(.7f, .7f, .75f), dark = new Color(.15f, .15f, .17f);
        Color red = new Color(.85f, .15f, .1f), food = new Color(.9f, .6f, .2f), white = Color.white;

        switch (v)
        {
            case StepViz.Chop:
            {
                P(PrimitiveType.Cube, t, new Vector3(0, 0.005f, 0), new Vector3(0.20f, 0.01f, 0.13f), wood);
                P(PrimitiveType.Cube, t, new Vector3(0, 0.03f, 0), new Vector3(0.05f, 0.04f, 0.05f), red);
                var knife = new GameObject("knife").transform; knife.SetParent(t, false);
                P(PrimitiveType.Cube, knife, Vector3.zero, new Vector3(0.004f, 0.05f, 0.09f), steel);
                P(PrimitiveType.Cube, knife, new Vector3(0, 0.05f, 0), new Vector3(0.012f, 0.03f, 0.05f), dark);
                anim = tt => knife.localPosition = new Vector3(0.03f * Mathf.Sin(tt * 1.2f), 0.06f + 0.035f * Mathf.Abs(Mathf.Sin(tt * 5f)), 0);
                break;
            }
            case StepViz.Add:
            {
                MakePot(t, dark, food);
                var piece = P(PrimitiveType.Sphere, t, new Vector3(0, 0.2f, 0), Vector3.one * 0.035f, red);
                anim = tt => { float f = (tt * 1.2f) % 1f; piece.transform.localPosition = new Vector3(0, Mathf.Lerp(0.22f, 0.07f, f * f), 0); };
                break;
            }
            case StepViz.Stir:
            {
                MakePot(t, dark, food);
                var spoon = P(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.01f, 0.06f, 0.01f), wood).transform;
                anim = tt => { spoon.localPosition = new Vector3(0.03f * Mathf.Cos(tt * 3f), 0.09f, 0.03f * Mathf.Sin(tt * 3f)); spoon.localRotation = Quaternion.Euler(10f * Mathf.Sin(tt * 3f), 0, 10f * Mathf.Cos(tt * 3f)); };
                break;
            }
            case StepViz.Heat:
            {
                MakePot(t, dark, food);
                var flames = new List<Transform>();
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f;
                    flames.Add(P(PrimitiveType.Sphere, t, new Vector3(0.035f * Mathf.Cos(a), -0.005f, 0.035f * Mathf.Sin(a)), new Vector3(0.025f, 0.04f, 0.025f), new Color(1f, .45f, .05f)).transform);
                }
                var steam = new List<Transform>();
                for (int i = 0; i < 3; i++) steam.Add(P(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.02f, white).transform);
                anim = tt =>
                {
                    for (int i = 0; i < flames.Count; i++) flames[i].localScale = new Vector3(0.025f, 0.035f + 0.015f * Mathf.Sin(tt * 9f + i), 0.025f);
                    for (int i = 0; i < steam.Count; i++) { float f = (tt * 0.5f + i / 3f) % 1f; steam[i].localPosition = new Vector3(0.015f * Mathf.Sin(tt * 2f + i), 0.08f + 0.12f * f, 0); steam[i].localScale = Vector3.one * 0.02f * (1f - f); }
                };
                break;
            }
            case StepViz.Mix:
            {
                P(PrimitiveType.Sphere, t, new Vector3(0, 0.04f, 0), new Vector3(0.13f, 0.08f, 0.13f), new Color(.6f, .8f, .95f));
                P(PrimitiveType.Cylinder, t, new Vector3(0, 0.075f, 0), new Vector3(0.1f, 0.003f, 0.1f), food);
                var whisk = P(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.012f, 0.06f, 0.012f), steel).transform;
                anim = tt => { whisk.localPosition = new Vector3(0.025f * Mathf.Cos(tt * 6f), 0.11f, 0.025f * Mathf.Sin(tt * 6f)); whisk.localRotation = Quaternion.Euler(12f * Mathf.Sin(tt * 6f), 0, 12f * Mathf.Cos(tt * 6f)); };
                break;
            }
            case StepViz.Serve:
            {
                P(PrimitiveType.Cylinder, t, new Vector3(0, 0.004f, 0), new Vector3(0.17f, 0.004f, 0.17f), white);
                var meal = new GameObject("meal").transform; meal.SetParent(t, false);
                P(PrimitiveType.Sphere, meal, new Vector3(0.02f, 0.025f, 0), Vector3.one * 0.05f, food);
                P(PrimitiveType.Sphere, meal, new Vector3(-0.025f, 0.02f, 0.02f), Vector3.one * 0.04f, red);
                P(PrimitiveType.Sphere, meal, new Vector3(0, 0.02f, -0.03f), Vector3.one * 0.035f, new Color(.3f, .7f, .3f));
                var sparks = new List<Transform>();
                for (int i = 0; i < 5; i++) sparks.Add(P(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.012f, Color.yellow).transform);
                anim = tt =>
                {
                    meal.localRotation = Quaternion.Euler(0, tt * 40f, 0);
                    for (int i = 0; i < sparks.Count; i++) { float a = tt * 2f + i * 1.26f; sparks[i].localPosition = new Vector3(0.09f * Mathf.Cos(a), 0.08f + 0.02f * Mathf.Sin(tt * 4f + i), 0.09f * Mathf.Sin(a)); }
                };
                break;
            }
        }
    }

    // ------------------------------------------------------------ built-in UI (optional)
    void OnGUI()
    {
        if (!useBuiltInUI || steps == null) return;
        if (btn == null)
        {
            btn = new GUIStyle(GUI.skin.button) { fontSize = 18, wordWrap = true };
            btn.normal.textColor = Color.white;
            btn.hover.textColor = Color.white;
            btn.active.textColor = Color.white;
            btn.focused.textColor = Color.white;
            lbl = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            lbl.normal.textColor = Color.white;
        }

        float scale = Mathf.Min(Screen.height / 900f, Screen.width / 360f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        const float buttonBottomOffsetPixels = 30f;
        const float buttonHeight = 40f;
        const float margin = 10f;
        const float panelHeight = 168f;
        float panelWidth = Mathf.Min(520f, width - 2f * margin);
        float panelLeft = (width - panelWidth) * 0.5f;
        float buttonBottom = height - buttonBottomOffsetPixels / scale;
        float buttonY = buttonBottom - buttonHeight;
        float panelTop = buttonBottom + margin - panelHeight;
        float x = panelLeft + margin;
        float contentWidth = panelWidth - 2f * margin;

        var previousMatrix = GUI.matrix;
        bool wasEnabled = GUI.enabled;
        GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        GUI.Box(new Rect(panelLeft, panelTop, panelWidth, panelHeight), GUIContent.none);
        var step = steps[idx];
        GUI.Label(new Rect(x, panelTop + 8f, contentWidth, 28f),
            $"{title}  -  Step {idx + 1}/{steps.Count}", lbl);
        GUI.Label(new Rect(x, panelTop + 36f, contentWidth, 50f), step.text, lbl);
        if (timerEnd > 0)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(timerEnd - Time.time));
            GUI.Label(new Rect(x, panelTop + 86f, contentWidth, 24f),
                $"Timer {left / 60:00}:{left % 60:00}", lbl);
        }

        float buttonWidth = (contentWidth - 2f * margin) / 3f;
        bool last = idx == steps.Count - 1;
        Color previousBackgroundColor = GUI.backgroundColor;
        GUI.backgroundColor = new Color32(0, 102, 255, 255);
        GUI.enabled = wasEnabled && idx > 0;
        if (GUI.Button(new Rect(x, buttonY, buttonWidth, buttonHeight), "Back", btn)) Back();
        GUI.enabled = wasEnabled;
        if (GUI.Button(new Rect(x + buttonWidth + margin, buttonY, buttonWidth, buttonHeight),
            last ? "Done" : "Next", btn))
        {
            Next();
            if (last)
                SceneManager.LoadScene("ViewInitial");
        }
        if (GUI.Button(new Rect(x + 2f * (buttonWidth + margin), buttonY, buttonWidth, buttonHeight),
            "Close", btn))
        {
            Close(); 
            SceneManager.LoadScene("ViewSearch");
        }

        GUI.backgroundColor = previousBackgroundColor;
        GUI.matrix = previousMatrix;
    }

    // ------------------------------------------------------------ built-in recipes (names = what you pass to StartRecipe)
    static Dictionary<string, List<GuideStep>> Library()
    {
        Func<string, StepViz, int, GuideStep> S = (t, v, sec) => new GuideStep(t, v, sec);
        var d = new Dictionary<string, List<GuideStep>>();
        d["Tomato Pasta"] = new List<GuideStep> {
            S("Chop the tomato into small pieces.", StepViz.Chop, 0), S("Boil the pasta for 10 minutes.", StepViz.Heat, 600), S("Add the chopped tomato to the pan.", StepViz.Add, 0),
            S("Stir the sauce and let it simmer.", StepViz.Stir, 120), S("Mix pasta and sauce, top with cheese.", StepViz.Mix, 0), S("Serve and enjoy!", StepViz.Serve, 0) };
        d["Cheese Omelette"] = new List<GuideStep> {
            S("Chop the tomato.", StepViz.Chop, 0), S("Whisk the eggs in a bowl.", StepViz.Mix, 0), S("Heat the pan for 1 minute.", StepViz.Heat, 60),
            S("Pour in the eggs, add cheese and tomato.", StepViz.Add, 0), S("Cook for 2 minutes.", StepViz.Heat, 120), S("Serve hot!", StepViz.Serve, 0) };
        d["Chicken Curry"] = new List<GuideStep> {
            S("Chop the onion and tomato.", StepViz.Chop, 0), S("Fry the onion until golden.", StepViz.Stir, 180), S("Add the chicken and tomato.", StepViz.Add, 0),
            S("Simmer for 20 minutes.", StepViz.Heat, 1200), S("Cook the rice for 10 minutes.", StepViz.Heat, 600), S("Serve curry with rice.", StepViz.Serve, 0) };
        d["Chicken Tacos"] = new List<GuideStep> {
            S("Chop the onion and tomato for the salsa.", StepViz.Chop, 0), S("Fry the chicken in a pan.", StepViz.Stir, 300), S("Mix the salsa.", StepViz.Mix, 0),
            S("Add everything to the tortilla, top with cheese.", StepViz.Add, 0), S("Serve!", StepViz.Serve, 0) };
       d["Banana Cookies"] = new List<GuideStep> {
            S("Preheat the oven to 175°C (350°F). Line a baking tray with parchment paper.", StepViz.Heat, 0),
            S("Mash 2 ripe bananas in a bowl.", StepViz.Mix, 0),
            S("Stir in 1 cup of rolled oats and 1/4 cup of chocolate chips.", StepViz.Mix, 0),
            S("Scoop 12 portions onto the tray and flatten each slightly.", StepViz.Add, 0),
            S("Bake for 15 minutes, until the edges are lightly golden.", StepViz.Heat, 900),
            S("Let the cookies cool on the tray for 5 minutes before serving.", StepViz.Serve, 300)
        };
        return d;
    }
}
