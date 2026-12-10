using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Floating hearts above the garden statue — one per hum session finished
/// today (so 1/3 of the daily practice = 1 heart, and past the goal they
/// keep coming). Hearts bob gently and face the camera. Rebuilt on scene
/// start and whenever a session completes; resets with the daily counter.
/// </summary>
public class HumStatueHearts : MonoBehaviour
{
    [SerializeField] private Texture2D heartTexture;
    // World units. Not parented to the statue: it is scaled up about 258 times,
    // which would throw the hearts far into the sky.
    private const float HeartSize = 1.4f;
    private const float GapAboveStatue = 1.4f;
    [SerializeField] private int maxShown = 9;

    private readonly List<Transform> hearts = new();
    private Sprite heartSprite;
    private Transform camT;
    private Vector3 crown; // just above the top of the statue

    private void OnEnable()
    {
        HumSessionController.OnSessionCompleted += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        HumSessionController.OnSessionCompleted -= Refresh;
        Clear();
    }

    private void Clear()
    {
        foreach (var h in hearts) if (h != null) Destroy(h.gameObject);
        hearts.Clear();
    }

    public void Refresh()
    {
        Clear();

        int n = Mathf.Min(HumProgressTracker.SessionsToday, maxShown);
        if (n <= 0 || heartTexture == null) return;

        if (heartSprite == null)
            heartSprite = Sprite.Create(heartTexture,
                new Rect(0, 0, heartTexture.width, heartTexture.height),
                new Vector2(0.5f, 0.5f), heartTexture.width);

        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("SessionHeart");
            go.transform.localScale = Vector3.one * HeartSize;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = heartSprite;
            sr.color = new Color(1f, 0.45f, 0.55f, 0.95f);
            hearts.Add(go.transform);
        }

        var body = GetComponentInChildren<MeshRenderer>();
        crown = body != null
            ? new Vector3(body.bounds.center.x, body.bounds.max.y, body.bounds.center.z)
            : transform.position;
        crown.y += GapAboveStatue;
        Debug.Log($"[Hum] {n} heart(s) placed above the statue at {crown}.");
    }

    private void LateUpdate()
    {
        if (hearts.Count == 0) return;
        if (camT == null && Camera.main != null) camT = Camera.main.transform;
        if (camT == null) return;

        // A gentle arc over the crown, always spread across the player's view.
        int n = hearts.Count;
        for (int i = 0; i < n; i++)
        {
            var h = hearts[i];
            if (h == null) continue;
            float arc = n > 1 ? Mathf.Sin(i / (float)(n - 1) * Mathf.PI) * 0.6f : 0f;
            float bob = Mathf.Sin(Time.time * 1.4f + i * 0.9f) * 0.2f;
            h.position = crown
                + camT.right * ((i - (n - 1) * 0.5f) * HeartSize * 1.2f)
                + Vector3.up * (arc + bob);
            h.rotation = Quaternion.LookRotation(h.position - camT.position);
        }
    }

#if UNITY_EDITOR
    public void EditorWire(Texture2D tex) => heartTexture = tex;
#endif
}
