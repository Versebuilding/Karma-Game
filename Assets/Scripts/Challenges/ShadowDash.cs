using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A2 "Shadow Dash": food falls on a street in waves. Each piece shows a growing shadow
/// where it will land. Anything with a roof over it is safe. Each hit makes Sammy stumble
/// and costs energy (the bar at the top); at zero the game starts again from the beginning.
/// Reaching the far end wins.
///
/// Put this on an object at the centre of the street, on the ground, blue arrow pointing
/// along it. The zone's trigger goes at the start of the street.
/// </summary>
public class ShadowDash : MonoBehaviour
{
    [Header("Street")]
    public ChallengeZone zone;
    [Tooltip("Width and length of the area food falls on.")]
    public Vector2 streetSize = new Vector2(24f, 96f);

    [Header("Cat (same order as the shelters, then one spot past the end)")]
    public Checkpoint[] shelters;
    [Tooltip("Where the cat waits, one step ahead of Sammy.")]
    public Transform[] catSpots;

    [Header("Food")]
    public GameObject[] foodPrefabs;
    public Material shadowMaterial;
    public Material splatMaterial;
    public AudioClip splatSound;
    public float foodSize = 4f;
    [Tooltip("Seconds from the shadow appearing to the food landing.")]
    public float warning = 1.4f;

    [Header("Waves (pieces per second)")]
    public float calmRate = 2.5f;
    public float calmSeconds = 3.5f;
    public float heavyRate = 8f;
    public float heavySeconds = 4f;
    [Tooltip("Share of the food aimed at where Sammy is heading, so standing still is never safe.")]
    [Range(0f, 1f)] public float aimed = 0.2f;

    [Header("Energy")]
    [Tooltip("Sammy is hit when the middle of his feet is this close to the landing point. Matches the dark part of the shadow.")]
    public float hitRadius = 2.6f;
    [Tooltip("Hits Sammy can take. The last one restarts the game from the beginning.")]
    public int energy = 5;

    const int PoolSize = 36;          // also the most that can be on screen at once
    const float FallHeight = 34f;
    const float SplatSeconds = 1.8f;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    enum Phase { Free, Falling, Landed }

    class Piece
    {
        public Phase phase;
        public Transform food, spin;
        public Renderer shadow, splat;
        public Vector3 landAt, tumble;
        public float time;
    }

    readonly List<Piece> pieces = new();
    MaterialPropertyBlock tint;
    AudioSource audioSource;
    CatCompanion cat;
    Checkpoint lastCheckpoint;
    int nextSpot;
    int hits;
    float waveTime, nextPiece, safeUntil;
    bool heavy;

    PlayerController Player => zone.Player;

    void Awake()
    {
        tint = new MaterialPropertyBlock();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        for (int i = 0; i < PoolSize; i++) pieces.Add(Build(i));
        zone.OnStarted.AddListener(Begin);
        zone.OnRestarted.AddListener(Restart);
    }

    void Begin()
    {
        cat = FindFirstObjectByType<CatCompanion>();
        lastCheckpoint = Checkpoint.Current;
        waveTime = calmSeconds;
        hits = 0;
        ChallengeMeter.Show("Energy", 1f);
        SendCat(0);
    }

    void Restart()
    {
        foreach (var p in pieces) Free(p);
        hits = 0;
        heavy = false;
        waveTime = calmSeconds;
        safeUntil = Time.time + 1.5f;
        ChallengeMeter.Set(1f);
        if (cat != null) cat.ResumeFollow(); // back to Sammy at the start
    }

    void Update()
    {
        bool playing = zone.CurrentState == ChallengeZone.State.Active;
        if (playing)
        {
            CheckProgress();
            Rain();
        }
        foreach (var p in pieces) Move(p, playing);
    }

    // ── Progress ────────────────────────────────────────────────

    void CheckProgress()
    {
        if (Checkpoint.Current != lastCheckpoint) // reached another shelter
        {
            lastCheckpoint = Checkpoint.Current;
            int reached = System.Array.IndexOf(shelters, lastCheckpoint);
            if (reached >= nextSpot)
            {
                if (Juice.Instance != null) Juice.Instance.Step(Juice.Feet(Player));
                SendCat(reached + 1);
            }
        }

        if (transform.InverseTransformPoint(Player.transform.position).z < streetSize.y * 0.5f) return;
        zone.Complete();
        ChallengeMeter.Hide();
        if (cat != null) cat.ResumeFollow();
    }

    void SendCat(int spot)
    {
        nextSpot = spot;
        if (cat != null && spot < catSpots.Length) cat.LeadTo(catSpots[spot].position);
    }

    // ── Rain ────────────────────────────────────────────────────

    void Rain()
    {
        waveTime -= Time.deltaTime;
        if (waveTime <= 0f)
        {
            heavy = !heavy;
            waveTime = heavy ? heavySeconds : calmSeconds;
            if (heavy) CameraFraming.Shake(0.1f, 0.8f); // a rumble before the downpour
        }

        nextPiece -= Time.deltaTime;
        if (nextPiece > 0f) return;
        nextPiece = Random.Range(0.7f, 1.3f) / Mathf.Max(0.1f, heavy ? heavyRate : calmRate);
        Drop();
    }

    void Drop()
    {
        var p = pieces.Find(x => x.phase == Phase.Free);
        if (p == null) return;

        float halfWidth = streetSize.x * 0.5f, halfLength = streetSize.y * 0.5f;
        Vector3 at = transform.InverseTransformPoint(Player.transform.position);
        if (Random.value < aimed)
        {
            Vector3 heading = Player.velocity;
            heading.y = 0f;
            at += transform.InverseTransformDirection(heading) * (warning * 0.8f);
        }
        else // only around Sammy; the rest of the street is out of view
        {
            at.x = Random.Range(-halfWidth, halfWidth);
            at.z += Random.Range(-6f, 32f);
        }
        if (Mathf.Abs(at.z) > halfLength) return; // the ends of the street stay clear
        at.x = Mathf.Clamp(at.x, -halfWidth, halfWidth);
        at.y = 0f;

        // Lands on whatever is there: the street, a crate, or a shelter's roof.
        Vector3 ground = transform.TransformPoint(at);
        if (!Physics.Raycast(ground + Vector3.up * FallHeight, Vector3.down, out var hit, FallHeight * 2f, ~0, QueryTriggerInteraction.Ignore)) return;
        if (hit.collider.GetComponentInParent<PlayerController>() != null)
        {
            // Sammy is in the way. A ray that starts inside him does not see him.
            Vector3 inside = new Vector3(ground.x, Player.transform.position.y, ground.z);
            if (!Physics.Raycast(inside, Vector3.down, out hit, FallHeight, ~0, QueryTriggerInteraction.Ignore)) return;
        }

        p.phase = Phase.Falling;
        p.time = 0f;
        p.landAt = hit.point;
        p.tumble = Random.onUnitSphere * 160f;
        p.spin.localRotation = Random.rotation;
        p.food.localScale = Vector3.one;
        p.food.position = p.landAt + Vector3.up * FallHeight;
        p.food.gameObject.SetActive(true);
        LayDown(p.shadow, p.landAt, 0.05f);
        Grow(p, 0f);
    }

    void Move(Piece p, bool playing)
    {
        if (p.phase == Phase.Free) return;
        p.time += Time.deltaTime;

        if (p.phase == Phase.Falling)
        {
            float t = Mathf.Clamp01(p.time / warning);
            float height = foodSize * 0.4f + FallHeight * (1f - t * t); // speeds up as it falls
            p.food.position = p.landAt + Vector3.up * height;
            p.spin.Rotate(p.tumble * Time.deltaTime, Space.World);
            Grow(p, t);

            bool hitSammy = playing && Hits(p);
            if (t >= 1f || hitSammy) Land(p, hitSammy);
            return;
        }

        // Landed: a quick squash, then the splat fades.
        float squash = Mathf.Clamp01(p.time / 0.14f);
        p.food.localScale = new Vector3(1f + squash * 0.5f, 1f - squash * 0.9f, 1f + squash * 0.5f);
        if (squash >= 1f) p.food.gameObject.SetActive(false);
        SetAlpha(p.splat, Mathf.Clamp01((SplatSeconds - p.time) / 0.6f));
        if (p.time >= SplatSeconds) Free(p);
    }

    bool Hits(Piece p)
    {
        if (Time.time < safeUntil) return false;
        Vector3 d = p.landAt - Player.transform.position;
        if (new Vector2(d.x, d.z).sqrMagnitude > hitRadius * hitRadius) return false;

        float feet = Juice.Feet(Player).y;
        float bottom = p.food.position.y - foodSize * 0.5f;
        if (bottom > feet + Player.controller.height || p.food.position.y < feet) return false;
        // A roof over his head always protects him, even from food landing at its edge.
        return !Physics.Raycast(Player.transform.position, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore);
    }

    void Land(Piece p, bool hitSammy)
    {
        p.phase = Phase.Landed;
        p.time = 0f;
        p.shadow.gameObject.SetActive(false);
        LayDown(p.splat, p.landAt, 0.04f);
        SetAlpha(p.splat, 1f);

        if (splatSound != null && Player != null)
        {
            float near = 1f - Mathf.Clamp01(Vector3.Distance(p.landAt, Player.transform.position) / 35f);
            if (hitSammy) audioSource.PlayOneShot(splatSound, 1f);
            else if (near > 0f) audioSource.PlayOneShot(splatSound, near * 0.35f);
        }
        if (hitSammy) Bonk();
    }

    void Bonk()
    {
        hits++;
        Debug.Log($"[Challenge] Shadow Dash: hit {hits}, energy {Mathf.Max(0, energy - hits)} of {energy}.");
        ChallengeMeter.Set(1f - hits / (float)Mathf.Max(1, energy));
        safeUntil = Time.time + 1.2f; // never two hits from one cluster
        CameraFraming.Shake(0.35f, 0.3f);
        if (Juice.Instance != null) Juice.Instance.Dust(Juice.Feet(Player));
        if (hits >= energy)
        {
            zone.Restart();
            return;
        }
        Player.stumbleTimer = Player.stumbleDuration;
        Player.anim.TriggerStumble();
    }

    // ── Pieces ──────────────────────────────────────────────────

    Piece Build(int index)
    {
        var p = new Piece { food = new GameObject("Food_" + index).transform };
        p.food.SetParent(transform, false);
        p.spin = new GameObject("Spin").transform;
        p.spin.SetParent(p.food, false);

        var prefab = foodPrefabs != null && foodPrefabs.Length > 0 ? foodPrefabs[index % foodPrefabs.Length] : null;
        if (prefab != null)
        {
            var model = Instantiate(prefab, p.spin);
            foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
            Fit(model.transform);
        }
        p.shadow = Decal("Shadow_" + index, shadowMaterial);
        p.splat = Decal("Splat_" + index, splatMaterial);
        Free(p);
        return p;
    }

    /// <summary>The food models come in different sizes and positions: centre each one and scale it to foodSize.</summary>
    void Fit(Transform model)
    {
        model.localPosition = Vector3.zero;
        var parts = model.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return;
        Bounds b = parts[0].bounds;
        foreach (var r in parts) b.Encapsulate(r.bounds);
        float largest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (largest < 0.0001f) return;
        float scale = foodSize / largest;
        Vector3 centre = b.center - model.parent.position;
        model.localScale *= scale;
        model.position = model.parent.position - centre * scale;
    }

    Renderer Decal(string label, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = label;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    void LayDown(Renderer decal, Vector3 at, float lift)
    {
        decal.transform.SetPositionAndRotation(at + Vector3.up * lift, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
        decal.transform.localScale = Vector3.one * (foodSize * 1.5f);
        decal.gameObject.SetActive(true);
    }

    void Grow(Piece p, float t)
    {
        // Full size by the time it lands, when its dark part is as wide as the hit area.
        p.shadow.transform.localScale = Vector3.one * (hitRadius * 2.5f * Mathf.Lerp(0.35f, 1f, t));
        SetAlpha(p.shadow, Mathf.Lerp(0.45f, 1f, t));
    }

    void SetAlpha(Renderer r, float alpha)
    {
        tint.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
        r.SetPropertyBlock(tint);
    }

    static void Free(Piece p)
    {
        p.phase = Phase.Free;
        p.food.gameObject.SetActive(false);
        p.shadow.gameObject.SetActive(false);
        p.splat.gameObject.SetActive(false);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.3f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(streetSize.x, 0.1f, streetSize.y));
    }
}
