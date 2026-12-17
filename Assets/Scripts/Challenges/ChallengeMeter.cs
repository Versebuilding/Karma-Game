using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The energy bar shown at the top of the screen during a mini-game.
/// Builds itself the first time it is needed:
///   ChallengeMeter.Show("Energy", 1f);   ChallengeMeter.Set(0.6f);   ChallengeMeter.Hide();
/// </summary>
public class ChallengeMeter : MonoBehaviour
{
    const float Width = 420f, Height = 26f, Border = 4f;
    static readonly Color Back = new(0.24f, 0.17f, 0.2f, 0.85f);
    static readonly Color Full = new(0.98f, 0.78f, 0.33f);   // warm gold
    static readonly Color Low = new(0.93f, 0.36f, 0.3f);     // red when nearly empty
    static readonly Color Flash = new(1f, 0.96f, 0.9f);

    static ChallengeMeter instance;
    CanvasGroup group;
    RectTransform panel;
    Image fill, trail;
    Text label;
    float target = 1f, shown = 1f, trailShown = 1f, flash;
    Coroutine fading;

    public static void Show(string title, float amount)
    {
        var m = Get();
        m.label.text = title;
        m.target = m.shown = m.trailShown = Mathf.Clamp01(amount);
        m.FadeTo(1f);
    }

    /// <summary>0 = empty, 1 = full. Going down makes the bar flash and shake.</summary>
    public static void Set(float amount)
    {
        var m = Get();
        amount = Mathf.Clamp01(amount);
        if (amount < m.target) m.flash = 1f;
        else m.trailShown = amount; // refills have no trail
        m.target = amount;
    }

    public static void Hide()
    {
        if (instance != null) instance.FadeTo(0f);
    }

    static ChallengeMeter Get()
    {
        if (instance == null) instance = new GameObject("ChallengeMeter").AddComponent<ChallengeMeter>();
        return instance;
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800; // under the respawn fade
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        // Top centre, below the phone's notch.
        panel = Box("Meter", transform, Back);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(Width + Border * 2f, Height + Border * 2f);
        panel.anchoredPosition = new Vector2(0f, -56f - SafeTop());

        trail = Bar("Trail", new Color(1f, 1f, 1f, 0.55f));
        fill = Bar("Fill", Full);

        var text = new GameObject("Label", typeof(RectTransform));
        text.transform.SetParent(panel, false);
        label = text.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 26;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.LowerCenter;
        label.color = new Color(1f, 0.97f, 0.9f);
        label.raycastTarget = false;
        var shadow = text.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        var r = label.rectTransform;
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 0f);
        r.sizeDelta = new Vector2(0f, 34f);
        r.anchoredPosition = new Vector2(0f, 2f);
    }

    Image Bar(string name, Color colour)
    {
        var r = Box(name, panel, colour);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = new Vector2(Border, Border) * 1f;
        r.offsetMax = -r.offsetMin;
        var image = r.GetComponent<Image>();
        image.sprite = WhiteSprite();
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        return image;
    }

    static RectTransform Box(string name, Transform parent, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    static Sprite white;
    static Sprite WhiteSprite() // Filled images need a sprite
        => white != null ? white : white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);

    static float SafeTop() => Mathf.Max(0f, Screen.height - Screen.safeArea.yMax) * 1080f / Mathf.Max(1, Screen.height);

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, target, dt * 2.5f);
        // The pale trail waits a moment, then catches up, so you can see what you lost.
        if (flash < 0.4f) trailShown = Mathf.MoveTowards(trailShown, target, dt * 0.8f);
        flash = Mathf.Max(0f, flash - dt * 2.5f);

        fill.fillAmount = shown;
        trail.fillAmount = trailShown;
        Color c = Color.Lerp(Low, Full, Mathf.InverseLerp(0.15f, 0.5f, shown));
        fill.color = Color.Lerp(c, Flash, flash);
        float shake = flash * 9f * Mathf.Sin(Time.unscaledTime * 60f);
        panel.anchoredPosition = new Vector2(shake, panel.anchoredPosition.y);
    }

    void FadeTo(float alpha)
    {
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(Fade(alpha));
    }

    IEnumerator Fade(float to)
    {
        while (!Mathf.Approximately(group.alpha, to))
        {
            group.alpha = Mathf.MoveTowards(group.alpha, to, Time.unscaledDeltaTime * 4f);
            yield return null;
        }
        fading = null;
    }
}
