using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The central "am I too high or too low?" readout of the hum statue:
/// a glowing liquid column that connects the three orbs. The liquid level
/// IS the player's current pitch — hum higher and it climbs, lower and it
/// sinks. As the liquid passes each orb's height it morphs to that orb's
/// color, and when it reaches the TARGET orb's height the surface bead
/// glows and pulses: "you're on the note, hold it."
///
/// Configure() is called by HumSessionController with each orb's position
/// along the column (0..1, bottom→top) and its liquid color.
/// </summary>
public class HumPitchMeter : MonoBehaviour
{
    [SerializeField] private Image fillImage;     // optional liquid column (unused when null)
    [SerializeField] private Image surfaceBead;   // the key sigil riding the rail
    [SerializeField] private RectTransform fillArea;

    [Header("Key sprites")]
    [SerializeField] private Sprite keySprite;     // drifting
    [SerializeField] private Sprite keyLitSprite;  // seated / on the note

    [Tooltip("How close (0..1 of column) counts as 'on the note'")]
    [SerializeField] private float onNoteTolerance = 0.07f;
    [SerializeField] private float riseRate = 7f;   // liquid eases up fast
    [SerializeField] private float fallRate = 2.5f; // and drains gently

    private float[] orbAnchors01 = new float[0];
    private Color[] orbColors = new Color[0];
    private float level;       // smoothed liquid level 0..1
    private float targetLevel; // raw pitch level
    private bool voiced;
    private int targetOrb = -1;

    public bool IsOnTarget { get; private set; }

    /// <summary>The indicator star's rect (hold ring parents to this).</summary>
    public RectTransform BeadRect => surfaceBead != null ? surfaceBead.rectTransform : (RectTransform)transform;

    private bool beadHidden;
    private RectTransform snapTarget; // active orb's slot engraving
    private float snapBlend;          // 0 = riding the rail, 1 = seated on the slot

    /// <summary>
    /// The slot the key should magnetically settle onto while on the note,
    /// so "correct pitch" reads as a PERFECT overlap, not "hovering near".
    /// </summary>
    public void SetSnapTarget(RectTransform slot)
    {
        snapTarget = slot;
        snapBlend = 0f;
    }

    /// <summary>
    /// Hide the traveling key while its "soul" sits locked in a slot;
    /// show it again (reset to the bottom) when the next note begins.
    /// </summary>
    public void SetBeadVisible(bool visible, bool resetToBottom = false)
    {
        beadHidden = !visible;
        if (surfaceBead != null) surfaceBead.gameObject.SetActive(visible);
        if (resetToBottom)
        {
            level = 0f;
            targetLevel = 0f;
            voiced = false;
        }
    }

    /// <summary>
    /// How far (0..1 of the rail) the key may sit from the target orb and
    /// still count as on the note. Wide = forgiving, narrow = hard.
    /// </summary>
    public void SetTolerance(float tolerance01) => onNoteTolerance = tolerance01;

    public void Configure(float[] anchors01, Color[] colors)
    {
        orbAnchors01 = anchors01;
        orbColors = colors;
        level = 0f;
        targetLevel = 0f;
        if (fillImage != null) fillImage.fillAmount = 0f;
    }

    /// <summary>Per-frame drive. pitch01 = shaped pitch along the column.</summary>
    public void SetPitch(float pitch01, bool isVoiced, int activeOrb)
    {
        targetLevel = Mathf.Clamp01(pitch01);
        voiced = isVoiced;
        targetOrb = activeOrb;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Liquid follows the voice while humming, drains when silent.
        float goal = voiced ? targetLevel : 0f;
        level = Mathf.Lerp(level, goal, dt * (goal > level ? riseRate : fallRate));

        if (fillImage != null) fillImage.fillAmount = level;

        // Color: morph toward the color of the orb zone the liquid is in.
        Color c = ZoneColor(level);
        bool wasOnTarget = IsOnTarget;
        IsOnTarget = false;
        if (voiced && targetOrb >= 0 && targetOrb < orbAnchors01.Length)
        {
            float d = Mathf.Abs(level - orbAnchors01[targetOrb]);
            // Sticky: once seated, the key holds on through small wobbles.
            if (d < (wasOnTarget ? onNoteTolerance * 1.3f : onNoteTolerance))
            {
                IsOnTarget = true;
                // On the note: liquid glows — pulse toward white.
                float pulse = 0.35f + 0.25f * Mathf.Sin(Time.time * 8f);
                c = Color.Lerp(c, Color.white, pulse);
            }
        }
        if (fillImage != null)
            fillImage.color = Color.Lerp(fillImage.color, c, dt * 8f);

        // Surface bead rides the liquid surface.
        if (surfaceBead != null && fillArea != null)
        {
            // The key is always visible while traveling (it climbs with the
            // voice, sinks when quiet) — except while seated in a slot.
            if (beadHidden) return;
            if (!surfaceBead.gameObject.activeSelf) surfaceBead.gameObject.SetActive(true);
            var rt = surfaceBead.rectTransform;
            float h = fillArea.rect.height;
            rt.anchoredPosition = new Vector2(0f, level * h);
            // Magnetic snap: on the note, the key glides off the rail and
            // seats EXACTLY over the slot engraving (perfect overlap).
            snapBlend = Mathf.MoveTowards(snapBlend, IsOnTarget && snapTarget != null ? 1f : 0f, dt * 5f);
            if (snapBlend > 0f && snapTarget != null)
                rt.position = Vector3.Lerp(rt.position, snapTarget.position, snapBlend);
            // Key swaps to its radiant form on the note; gold stays gold,
            // with only a whisper of the zone color while drifting.
            if (keySprite != null)
                surfaceBead.sprite = IsOnTarget && keyLitSprite != null ? keyLitSprite : keySprite;
            Color tinted = Color.Lerp(Color.white, c, IsOnTarget ? 0f : 0.25f);
            surfaceBead.color = Color.Lerp(surfaceBead.color, tinted, dt * 10f);
            float s = IsOnTarget ? 1.1f + Mathf.Sin(Time.time * 8f) * 0.06f : 1f;
            rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * s, dt * 10f);
        }
    }

    private Color ZoneColor(float lvl)
    {
        if (orbAnchors01.Length == 0) return Color.white;
        if (lvl <= orbAnchors01[0]) return orbColors[0];
        for (int i = 0; i < orbAnchors01.Length - 1; i++)
        {
            if (lvl <= orbAnchors01[i + 1])
            {
                float t = Mathf.InverseLerp(orbAnchors01[i], orbAnchors01[i + 1], lvl);
                return Color.Lerp(orbColors[i], orbColors[i + 1], t);
            }
        }
        return orbColors[orbColors.Length - 1];
    }

    /// <summary>
    /// Stretch the column between two orb rects (world space), run at
    /// session start so the meter visually connects the orbs.
    /// </summary>
    public void SpanBetween(RectTransform lowOrb, RectTransform highOrb, float width = 46f, float pad = 60f)
    {
        var self = (RectTransform)transform;
        var parent = (RectTransform)self.parent;
        Vector2 lo = parent.InverseTransformPoint(lowOrb.position);
        Vector2 hi = parent.InverseTransformPoint(highOrb.position);
        float x = (lo.x + hi.x) * 0.5f;
        float bottom = Mathf.Min(lo.y, hi.y) - pad;
        float top = Mathf.Max(lo.y, hi.y) + pad;
        self.anchorMin = self.anchorMax = new Vector2(0.5f, 0.5f);
        self.anchoredPosition = new Vector2(x, (bottom + top) * 0.5f);
        self.sizeDelta = new Vector2(width, top - bottom);
    }

#if UNITY_EDITOR
    public void EditorWire(Image fill, Image bead, RectTransform area, Sprite key = null, Sprite keyLit = null)
    {
        fillImage = fill;
        surfaceBead = bead;
        fillArea = area;
        keySprite = key;
        keyLitSprite = keyLit;
    }
#endif
}
