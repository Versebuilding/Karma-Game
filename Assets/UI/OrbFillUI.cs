using UnityEngine;
using UnityEngine.UI;

public class OrbFillUI : MonoBehaviour
{
    [SerializeField] private Image fillImage;
    [Range(0f, 1f)] public float fillAmount = 1f;

    private Material fillMat;

    /// <summary>The orb's liquid color (used by the hold ring / meter).</summary>
    public Color FillColor => fillImage != null ? fillImage.color : Color.white;

    void Awake()
    {
        fillMat = Instantiate(fillImage.material);
        fillImage.material = fillMat;
    }

    void Update()
    {
        fillMat.SetFloat("_Fill", fillAmount);
    }

    /// <summary>
    /// Push the liquid to a fully saturated, max-brightness version of its
    /// own hue — glowing, hard-to-miss orb colors (hum statue).
    /// </summary>
    public void BoostSaturation()
    {
        if (fillImage == null) return;
        Color c = fillImage.color;
        Color.RGBToHSV(c, out float h, out float s, out float v);
        var boosted = Color.HSVToRGB(h, 1f, 1f);
        boosted.a = c.a;
        fillImage.color = boosted;
    }

    public void SetFill(float value)
    {
        fillAmount = Mathf.Clamp01(value);
        fillMat.SetFloat("_Fill", fillAmount);
    }
}