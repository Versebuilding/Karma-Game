using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the Karma/UI/HumWaves backdrop material from the microphone:
/// _Amp follows the player's loudness, _Glow eases up while the key is
/// seated on the target pitch — the light-threads behind the statue swell
/// with the voice and start vibrating when the note is right.
/// </summary>
[RequireComponent(typeof(Image))]
public class HumWaveBackdrop : MonoBehaviour
{
    [SerializeField] private HumPitchMeter meter;

    private Material mat;   // instance, so we never edit the shared asset
    private float amp, glow;

    private void Awake()
    {
        var img = GetComponent<Image>();
        if (img.material != null)
        {
            mat = Instantiate(img.material);
            img.material = mat;
        }
    }

    private void Update()
    {
        if (mat == null) return;
        var mic = HumMicInput.Instance;
        float targetAmp = mic != null ? Mathf.Clamp01(mic.Amplitude01 * 1.6f) : 0f;
        float targetGlow = meter != null && meter.IsOnTarget ? 1f : 0f;
        float dt = Time.deltaTime;
        amp = Mathf.Lerp(amp, targetAmp, dt * 8f);
        glow = Mathf.Lerp(glow, targetGlow, dt * (targetGlow > glow ? 6f : 3f));
        mat.SetFloat("_Amp", amp);
        mat.SetFloat("_Glow", glow);
    }

#if UNITY_EDITOR
    public void EditorWire(HumPitchMeter m) => meter = m;
#endif
}
