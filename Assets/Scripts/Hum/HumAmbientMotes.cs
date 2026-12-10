using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Floating light-motes behind the hum statue: soft star particles that
/// drift upward with a lazy sway and breathe with the microphone (louder
/// hum = quicker, brighter drift). Pure uGUI Images sharing one sprite,
/// so the whole field batches into a single draw call — mobile-safe.
/// </summary>
public class HumAmbientMotes : MonoBehaviour
{
    [SerializeField] private Sprite moteSprite;
    [SerializeField] private int count = 24;

    private struct Mote
    {
        public RectTransform rt;
        public Image img;
        public float x01, y01, speed, sway, phase, size, baseAlpha;
    }

    private Mote[] motes;
    private RectTransform area;

    private void OnEnable()
    {
        area = (RectTransform)transform;
        if (motes == null) Build();
    }

    private void Build()
    {
        motes = new Mote[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Mote", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = moteSprite;
            img.raycastTarget = false;
            var m = new Mote
            {
                rt = (RectTransform)go.transform,
                img = img,
                x01 = Random.value,
                y01 = Random.value,
                speed = Random.Range(0.015f, 0.045f),
                sway = Random.Range(10f, 40f),
                phase = Random.value * 20f,
                size = Random.Range(10f, 30f),
                baseAlpha = Random.Range(0.15f, 0.5f),
            };
            m.rt.sizeDelta = Vector2.one * m.size;
            motes[i] = m;
        }
    }

    private void Update()
    {
        if (motes == null) return;
        var mic = HumMicInput.Instance;
        float micBoost = mic != null ? Mathf.Clamp01(mic.Amplitude01 * 1.5f) : 0f;
        float w = area.rect.width, h = area.rect.height;
        float t = Time.time, dt = Time.deltaTime;

        for (int i = 0; i < motes.Length; i++)
        {
            var m = motes[i];
            m.y01 += m.speed * (1f + micBoost * 2f) * dt;
            if (m.y01 > 1.05f) { m.y01 = -0.05f; m.x01 = Random.value; }
            float x = (m.x01 - 0.5f) * w + Mathf.Sin(t * 0.6f + m.phase) * m.sway;
            float y = (m.y01 - 0.5f) * h;
            m.rt.anchoredPosition = new Vector2(x, y);
            float a = m.baseAlpha * (0.6f + 0.4f * Mathf.Sin(t * 1.3f + m.phase)) * (0.7f + 0.6f * micBoost);
            m.img.color = new Color(1f, 0.95f, 0.8f, Mathf.Clamp01(a));
            motes[i] = m;
        }
    }

#if UNITY_EDITOR
    public void EditorWire(Sprite s) => moteSprite = s;
#endif
}
