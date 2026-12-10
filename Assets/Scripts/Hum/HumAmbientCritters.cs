using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Calm-garden ambience for the hum screen: a few butterflies fluttering
/// lazy figure-eights, and leaves drifting down on a soft wind.
///
/// uGUI Images (one shared sprite each kind = batched draws, mobile-safe).
/// Wing flap is a cheap X-scale oscillation, so ONE butterfly sprite is
/// enough. Either sprite missing → that layer simply doesn't spawn.
/// </summary>
public class HumAmbientCritters : MonoBehaviour
{
    [SerializeField] private Sprite butterflySprite;
    [SerializeField] private Sprite[] leafSprites;
    [SerializeField] private int butterflyCount = 3;
    [SerializeField] private int leafCount = 10;

    private struct Flyer
    {
        public RectTransform rt;
        public float phase, speed, cx, cy, rx, ry;
    }

    private struct Leaf
    {
        public RectTransform rt;
        public float x01, y01, fall, sway, spin, phase, size;
    }

    private Flyer[] flyers;
    private Leaf[] leaves;
    private RectTransform area;

    private void OnEnable()
    {
        area = (RectTransform)transform;
        if (flyers == null) Build();
    }

    private void Build()
    {
        if (butterflySprite != null)
        {
            flyers = new Flyer[butterflyCount];
            for (int i = 0; i < butterflyCount; i++)
            {
                var go = new GameObject("Butterfly", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = butterflySprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = Vector2.one * Random.Range(38f, 60f);
                flyers[i] = new Flyer
                {
                    rt = rt,
                    phase = Random.value * 20f,
                    speed = Random.Range(0.25f, 0.45f),
                    cx = Random.Range(-0.38f, 0.38f),
                    cy = Random.Range(-0.1f, 0.3f),
                    rx = Random.Range(0.08f, 0.2f),
                    ry = Random.Range(0.05f, 0.12f),
                };
            }
        }
        else flyers = new Flyer[0];

        if (leafSprites != null && leafSprites.Length > 0)
        {
            leaves = new Leaf[leafCount];
            for (int i = 0; i < leafCount; i++)
            {
                var go = new GameObject("Leaf", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = leafSprites[Random.Range(0, leafSprites.Length)];
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = new Color(1f, 1f, 1f, 0.85f);
                var rt = (RectTransform)go.transform;
                float size = Random.Range(18f, 34f);
                rt.sizeDelta = Vector2.one * size;
                leaves[i] = new Leaf
                {
                    rt = rt,
                    x01 = Random.value,
                    y01 = Random.value, // scattered on first open
                    fall = Random.Range(0.045f, 0.09f),
                    sway = Random.Range(25f, 70f),
                    spin = Random.Range(-70f, 70f),
                    phase = Random.value * 20f,
                    size = size,
                };
            }
        }
        else leaves = new Leaf[0];
    }

    private void Update()
    {
        float t = Time.time, dt = Time.deltaTime;
        float w = area.rect.width, h = area.rect.height;
        // Soft gusts: the whole scene breathes with a slow wind cycle.
        float wind = 0.6f + 0.4f * Mathf.Sin(t * 0.35f);

        for (int i = 0; i < flyers.Length; i++)
        {
            var f = flyers[i];
            float a = t * f.speed + f.phase;
            // Lissajous wander = lazy figure-eights.
            float x = (f.cx + Mathf.Sin(a) * f.rx + Mathf.Sin(a * 0.37f) * 0.06f) * w;
            float y = (f.cy + Mathf.Sin(a * 2f + 1.3f) * f.ry + Mathf.Sin(a * 0.21f) * 0.05f) * h;
            Vector2 prev = f.rt.anchoredPosition;
            f.rt.anchoredPosition = new Vector2(x, y);
            // Face the travel direction, flap by squashing X.
            Vector2 d = f.rt.anchoredPosition - prev;
            if (d.sqrMagnitude > 0.01f)
                f.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(d.x * -2f, -25f, 25f));
            float flap = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 9f + f.phase));
            f.rt.localScale = new Vector3(flap, 1f, 1f);
            flyers[i] = f;
        }

        for (int i = 0; i < leaves.Length; i++)
        {
            var l = leaves[i];
            l.y01 -= l.fall * wind * dt;
            if (l.y01 < -0.05f) { l.y01 = 1.05f; l.x01 = Random.value; }
            float x = (l.x01 - 0.5f) * w + Mathf.Sin(t * 0.9f + l.phase) * l.sway * wind;
            float y = (l.y01 - 0.5f) * h;
            l.rt.anchoredPosition = new Vector2(x, y);
            l.rt.localRotation = Quaternion.Euler(0, 0, t * l.spin + Mathf.Sin(t * 1.1f + l.phase) * 30f);
            leaves[i] = l;
        }
    }

#if UNITY_EDITOR
    public void EditorWire(Sprite butterfly, Sprite[] leafArr)
    {
        butterflySprite = butterfly;
        leafSprites = leafArr;
    }
#endif
}
