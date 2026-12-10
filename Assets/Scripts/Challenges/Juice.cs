using System.Collections;
using UnityEngine;

/// <summary>
/// The "feels good" moments shared by every mini-game: landing dust, petal bursts,
/// chimes and a tiny freeze on big moments. One per scene.
/// Two particle systems are reused for everything, so it stays cheap on phones.
/// </summary>
public class Juice : MonoBehaviour
{
    public static Juice Instance { get; private set; }

    [Header("Materials (4 x 1 sprite sheets)")]
    public Material dustMaterial;
    public Material petalMaterial;

    [Header("Sounds")]
    public AudioClip stepSound;
    public AudioClip successSound;
    [Range(0f, 1f)] public float volume = 0.6f;

    ParticleSystem dust, petals;
    AudioSource audioSource;
    PlayerController player;
    bool wasGrounded = true;
    float fallSpeed;
    bool frozen;

    void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        dust = Build("Dust", dustMaterial, playSheet: true, gravity: -0.05f, max: 40);
        petals = Build("Petals", petalMaterial, playSheet: false, gravity: 0.5f, max: 60);
    }

    void OnDestroy()
    {
        if (frozen) Time.timeScale = 1f;
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            return;
        }
        // Sammy's landing puff, only for real drops (walking down a kerb makes none).
        if (player.isGrounded && !wasGrounded && fallSpeed < -8f) Dust(Feet(player));
        fallSpeed = player.isGrounded ? 0f : Mathf.Min(fallSpeed, player.velocity.y);
        wasGrounded = player.isGrounded;
    }

    /// <summary>World position of Sammy's feet (the pivot is at the middle of the body).</summary>
    public static Vector3 Feet(PlayerController p)
        => p.transform.position + Vector3.up * (p.controller.center.y - p.controller.height * 0.5f);

    public void Dust(Vector3 at)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            Emit(dust, at + new Vector3(d.x, 0.4f, d.y) * 0.6f, new Vector3(d.x * 3f, 0.6f, d.y * 3f), Random.Range(1.2f, 2f), 0.5f, 0f);
        }
    }

    /// <summary>Small win: one right step inside a puzzle.</summary>
    public void Step(Vector3 at)
    {
        Petals(at, 8);
        Play(stepSound);
    }

    /// <summary>Big win: the whole challenge.</summary>
    public void Success(Vector3 at)
    {
        Petals(at, 36);
        Play(successSound);
        CameraFraming.Shake(0.15f, 0.3f);
        if (!frozen && Time.timeScale == 1f) StartCoroutine(HitStop(0.06f));
    }

    void Petals(Vector3 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.y = Mathf.Abs(d.y) + 0.6f;
            Emit(petals, at + Vector3.up, d * Random.Range(3f, 7f), Random.Range(0.5f, 0.9f), Random.Range(1f, 1.8f), Random.Range(0f, 360f));
        }
    }

    void Play(AudioClip clip)
    {
        if (clip != null) audioSource.PlayOneShot(clip, volume);
    }

    IEnumerator HitStop(float seconds)
    {
        frozen = true;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = 1f;
        frozen = false;
    }

    static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, float rotation)
        => ps.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = velocity, startSize = size, startLifetime = life,
            rotation = rotation,
        }, 1);

    ParticleSystem Build(string label, Material material, bool playSheet, float gravity, int max)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true; // stays running; particles only appear when we emit them
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.gravityModifier = gravity;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;

        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 4;
        sheet.numTilesY = 1;
        if (playSheet)
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        else // each petal keeps one random picture and tumbles
        {
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        }

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        ps.Play();
        return ps;
    }
}
