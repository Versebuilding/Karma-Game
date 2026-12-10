using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// View layer for the hum statue screen. Wraps the colleague's Hum prefab
/// (3 orbs: each with a liquid Fill driven by OrbFillUI, 8–12 "Lightset"
/// dot pairs flanking the orb, and a Star on top).
///
/// Replaces the prefab's test-mode Hud_Controller. Light sets are
/// discovered by name ("Lightset*"), bottom-to-top in hierarchy order, so
/// the dots rise and fall with the liquid level.
/// </summary>
public class HumStatueUI : MonoBehaviour
{
    [Tooltip("Orb roots in SESSION ORDER (first orb to play first). Each needs an OrbFillUI.")]
    [SerializeField] private GameObject[] orbs;

    [Header("Key Slot sprites")]
    [SerializeField] private Sprite slotEmptySprite;
    [SerializeField] private Sprite slotNearSprite;
    [SerializeField] private Sprite slotLockedSprite;
    [SerializeField] private float slotSize = 150f;

    public enum SlotState { Empty, Near, Locked }
    private UnityEngine.UI.Image[] _slots;
    private SlotState[] _slotStates;

    private OrbFillUI[] _fills;
    private List<CanvasGroup>[] _lightSets;
    private CanvasGroup[] _stars;
    private CanvasGroup[] _orbGroups;
    private UnityEngine.UI.Image[] _activeIcons; // the orb's 'active image' glow

    public int OrbCount => orbs?.Length ?? 0;

    public void Initialize()
    {
        int n = orbs.Length;
        _fills = new OrbFillUI[n];
        _lightSets = new List<CanvasGroup>[n];
        _stars = new CanvasGroup[n];
        _orbGroups = new CanvasGroup[n];
        _activeIcons = new UnityEngine.UI.Image[n];
        _slots = new UnityEngine.UI.Image[n];
        _slotStates = new SlotState[n];

        for (int i = 0; i < n; i++)
        {
            _fills[i] = orbs[i].GetComponent<OrbFillUI>();
            // Glowing, fully saturated liquid colors — hard to miss.
            if (_fills[i] != null) _fills[i].BoostSaturation();
            _orbGroups[i] = orbs[i].GetComponent<CanvasGroup>();
            if (_orbGroups[i] == null) _orbGroups[i] = orbs[i].AddComponent<CanvasGroup>();

            _lightSets[i] = new List<CanvasGroup>();
            foreach (Transform child in orbs[i].transform)
            {
                if (child.name.StartsWith("Lightset"))
                {
                    var cg = child.GetComponent<CanvasGroup>();
                    if (cg != null) _lightSets[i].Add(cg);
                }
                else if (child.name == "Star" && child.childCount > 0)
                {
                    _stars[i] = child.GetChild(0).GetComponent<CanvasGroup>();
                }
                else if (child.name.StartsWith("active image"))
                {
                    _activeIcons[i] = child.GetComponent<UnityEngine.UI.Image>();
                }
            }
        }
        // Engraved key slots: one carved keyhole per orb, centered on the
        // orb. The active orb's slot shimmers; a completed orb's slot shows
        // the key locked in.
        for (int i = 0; i < n; i++)
        {
            var existing = orbs[i].transform.Find("KeySlot");
            GameObject go = existing != null ? existing.gameObject : null;
            if (go == null)
            {
                go = new GameObject("KeySlot", typeof(RectTransform));
                go.transform.SetParent(orbs[i].transform, false);
            }
            {
                // Size the engraving to the orb itself (fixed pixels got
                // lost at statue scale) and keep it drawn ON TOP of the
                // liquid/star/lights so it always reads.
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                float s = Mathf.Max(slotSize, ((RectTransform)orbs[i].transform).rect.height * 0.55f);
                rt.sizeDelta = new Vector2(s * 0.82f, s);
                rt.SetAsLastSibling();
            }
            // The slot must stay readable even while its orb is dimmed:
            // its own CanvasGroup opts out of the orb's alpha fade.
            var slotCg = go.GetComponent<CanvasGroup>();
            if (slotCg == null) slotCg = go.AddComponent<CanvasGroup>();
            slotCg.ignoreParentGroups = true;
            _slots[i] = go.GetComponent<UnityEngine.UI.Image>();
            if (_slots[i] == null) _slots[i] = go.AddComponent<UnityEngine.UI.Image>();
            _slots[i].raycastTarget = false;
            _slots[i].preserveAspect = true;
        }

        ResetAll();
    }

    public void SetSlotState(int orb, SlotState state)
    {
        _slotStates[orb] = state;
        if (_slots[orb] == null) return;
        switch (state)
        {
            case SlotState.Empty: _slots[orb].sprite = slotEmptySprite; break;
            case SlotState.Near: _slots[orb].sprite = slotNearSprite; break;
            case SlotState.Locked: _slots[orb].sprite = slotLockedSprite; break;
        }
        // Empty engraving sits greyed-out but clearly visible in the stone;
        // near/locked glow bright.
        _slots[orb].color = state == SlotState.Empty
            ? new Color(0.62f, 0.62f, 0.68f, 0.85f)
            : Color.white;
        _slots[orb].enabled = _slots[orb].sprite != null;
    }

    public RectTransform GetSlotRect(int orb)
        => _slots[orb] != null ? _slots[orb].rectTransform : GetOrbRect(orb);

    /// <summary>The actual liquid color of this orb's Fill.</summary>
    public Color GetOrbLiquidColor(int orb)
        => _fills[orb] != null ? _fills[orb].FillColor : Color.white;

    public void ResetAll()
    {
        for (int i = 0; i < orbs.Length; i++)
        {
            SetFill(i, 0f);
            SetDots(i, 0f);
            SetStarLit(i, false);
            SetOrbDimmed(i, true);
            SetTargetIndicator(i, false);
            if (_slots != null && _slots[i] != null) SetSlotState(i, SlotState.Empty);
        }
    }

    /// <summary>
    /// Glow icon on the ACTIVE orb: tells the player which pitch to hum
    /// right now. Call PulseTargetIndicator every frame while active.
    /// </summary>
    public void SetTargetIndicator(int orb, bool on)
    {
        // The slot IS the indicator now: active orb shows the shimmering
        // "near" keyhole, inactive orbs the dark empty engraving (locked
        // slots stay locked).
        if (_slotStates != null && _slotStates[orb] == SlotState.Locked) return;
        SetSlotState(orb, on ? SlotState.Near : SlotState.Empty);
    }

    public void PulseTargetIndicator(int orb, float time)
    {
        if (_slots == null || _slots[orb] == null || _slotStates[orb] != SlotState.Near) return;
        float a = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(time * 3f));
        _slots[orb].color = new Color(1f, 1f, 1f, a);
    }

    /// <summary>Liquid level 0..1 on one orb.</summary>
    public void SetFill(int orb, float fill01)
    {
        if (_fills[orb] != null) _fills[orb].SetFill(fill01);
    }

    /// <summary>
    /// Light the side dots in step with the liquid: the bottom
    /// (fill * count) dot pairs are on, the rest off — so dots rise as the
    /// liquid rises and fall as it drops.
    /// </summary>
    public void SetDots(int orb, float fill01)
    {
        var sets = _lightSets[orb];
        float lit = fill01 * sets.Count;
        for (int i = 0; i < sets.Count; i++)
        {
            // Fractional edge so the topmost active dot fades in instead
            // of popping — reads as the liquid "reaching" it.
            sets[i].alpha = Mathf.Clamp01(lit - i);
        }
    }

    public void SetStarLit(int orb, bool lit)
    {
        if (_stars[orb] != null) _stars[orb].alpha = lit ? 1f : 0f;
    }

    public void SetStarAlpha(int orb, float a)
    {
        if (_stars[orb] != null) _stars[orb].alpha = Mathf.Clamp01(a);
    }

    /// <summary>Inactive orbs sit dimmed so the active one reads clearly.</summary>
    public void SetOrbDimmed(int orb, bool dimmed)
    {
        // Inactive orbs sink well into the dark so the lit one clearly pops.
        _orbGroups[orb].alpha = dimmed ? 0.15f : 1f;
    }

    /// <summary>
    /// Breath-out flicker: every dot on every orb shimmers (alpha follows
    /// a per-dot offset sine) — the whole statue "breathes".
    /// </summary>
    public void FlickerAllLights(float time, float intensity01)
    {
        for (int o = 0; o < orbs.Length; o++)
        {
            var sets = _lightSets[o];
            for (int i = 0; i < sets.Count; i++)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(time * 9f + i * 0.9f + o * 2.1f);
                sets[i].alpha = Mathf.Lerp(sets[i].alpha, wave, intensity01);
            }
        }
    }

    /// <summary>Fade every light toward 0 (end of the breath phase).</summary>
    public void FadeAllLights(float dt, float rate = 3f)
    {
        for (int o = 0; o < orbs.Length; o++)
            foreach (var cg in _lightSets[o])
                cg.alpha = Mathf.Lerp(cg.alpha, 0f, dt * rate);
    }

    public RectTransform GetStarRect(int orb)
    {
        return _stars[orb] != null ? (RectTransform)_stars[orb].transform : (RectTransform)orbs[orb].transform;
    }

    public RectTransform GetOrbRect(int orb) => (RectTransform)orbs[orb].transform;

#if UNITY_EDITOR
    public void EditorSetOrbs(GameObject[] o) => orbs = o;
#endif
}
