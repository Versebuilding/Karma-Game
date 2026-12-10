using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Sammy's silent black-cat companion.
///
/// Default behaviour: keeps pace beside the player (slightly ahead, so the camera can
/// see it), on whichever side it is already on. Runs to keep up, strolls into place when
/// Sammy stops, then sits and looks at him. Teleports back if stranded far away.
///
/// Hooks for level challenges (e.g. "Follow the Cat", "Cat Through the Gap"):
///   LeadTo(point)   — run ahead to a point and wait there, looking back at Sammy.
///   WaitAt(point)   — go to a point and stay until ResumeFollow().
///   ResumeFollow()  — return to normal following.
///   HopTo(point)    — leap to a spot off the NavMesh (a crate, a roof) and wait there.
///   PlayAction(clip) — play a one-off: "LookBack", "Meow", "Paw" or "Jump".
///
/// Animator contract: float "Speed" (world units / second), bool "Sitting".
/// Built by Karma > Set Up Cat Companion.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class CatCompanion : MonoBehaviour
{
    public enum Mode { Follow, Lead, Wait, Perch }

    [Header("Target")]
    [Tooltip("Left empty = finds the PlayerController in the scene.")]
    public Transform player;

    [Header("Following")]
    [Tooltip("Where the cat likes to be, relative to the player (x = right, z = forward).")]
    public Vector3 followOffset = new Vector3(-3.5f, 0f, 2f);
    [Tooltip("While Sammy stands still: starts moving when further than this from its spot.")]
    public float startFollowDistance = 2f;
    [Tooltip("Stops and idles when closer than this.")]
    public float stopDistance = 0.8f;
    [Tooltip("Gentle pace for strolling the last few steps into place.")]
    public float walkSpeed = 2.4f;
    [Tooltip("Top speed. Must be above Sammy's sprint speed (14) or she falls behind, out of view.")]
    public float runSpeed = 19f;
    [Tooltip("Teleports to the player's side if stranded further than this.")]
    public float teleportDistance = 70f;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("Fastest the Walk animation plays (1 = as authored). Lower = calmer steps.")]
    public float walkPlayback = 1.5f;
    [Tooltip("How fast the Run animation plays when Sammy sprints (1 = as authored).")]
    public float runPlayback = 1f;
    public float turnToPlayerSpeed = 4f;
    [Tooltip("Sits down after standing still this long.")]
    public float sitAfterSeconds = 3f;

    public Mode CurrentMode { get; private set; } = Mode.Follow;

    private NavMeshAgent agent;
    private Vector3 lastPlayerPos;
    private Vector3 playerVelocity;
    private float side = -1f; // which side of Sammy she is on: -1 left, +1 right
    private float stillFor;
    private float nextPawAt;
    private bool canSit;      // the controller has the "Sitting" parameter

    /// <summary>Above this speed (units / second) the Run clip takes over from Walk.
    /// Between Sammy's walk (8) and sprint (14), so she walks when he walks.</summary>
    public const float RunAnimationSpeed = 11f;
    private const float HurrySpeed = 8f;
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int SittingHash = Animator.StringToHash("Sitting");

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            foreach (var p in animator.parameters)
                if (p.nameHash == SittingHash) canSit = true;
        }
    }

    void Start()
    {
        if (player == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (player != null)
        {
            lastPlayerPos = player.position;
            side = Mathf.Sign(followOffset.x);
            SnapToNavMesh(SideSpot(side)); // start beside Sammy, in view
        }
        else if (!agent.isOnNavMesh) SnapToNavMesh(transform.position);
    }

    void Update()
    {
        if (player != null && CurrentMode == Mode.Perch)
        {
            if (!IsHopping) FacePlayer();
            UpdateAnimation();
            return;
        }
        if (player == null || !agent.isOnNavMesh) return;

        TrackPlayerVelocity();

        switch (CurrentMode)
        {
            case Mode.Follow: UpdateFollow(); break;
            case Mode.Lead:
            case Mode.Wait: UpdateHold(); break;
        }

        UpdateAnimation();
    }

    // ── Public hooks for challenges ─────────────────────────────

    public void LeadTo(Vector3 point)
    {
        if (!agent.enabled) BackOnNavMesh(Mode.Lead);
        CurrentMode = Mode.Lead;
        GoTo(point, runSpeed);
    }

    public void WaitAt(Vector3 point)
    {
        if (!agent.enabled) BackOnNavMesh(Mode.Wait);
        CurrentMode = Mode.Wait;
        GoTo(point, HurrySpeed);
    }

    void GoTo(Vector3 point, float speed)
    {
        agent.speed = speed;
        agent.autoBraking = true;
        agent.isStopped = false; // following may have left her parked
        agent.SetDestination(point);
    }

    /// <summary>Back to Sammy's side. From a perch, she jumps down first.</summary>
    public void ResumeFollow()
    {
        if (agent.enabled)
        {
            CurrentMode = Mode.Follow;
            return;
        }
        if (player != null && NavMesh.SamplePosition(SideSpot(side), out var hit, 20f, NavMesh.AllAreas))
        {
            StopAllCoroutines();
            StartCoroutine(Hop(hit.position, Mode.Follow));
        }
        else BackOnNavMesh(Mode.Follow);
    }

    public bool IsHopping { get; private set; }

    /// <summary>Leap to a point that may be off the NavMesh, then wait there facing Sammy.</summary>
    public void HopTo(Vector3 point)
    {
        StopAllCoroutines();
        StartCoroutine(Hop(point, Mode.Perch));
    }

    IEnumerator Hop(Vector3 to, Mode then)
    {
        CurrentMode = Mode.Perch;
        IsHopping = true;
        agent.enabled = false; // the NavMesh would pull her back to the ground
        stillFor = 0f;
        if (canSit) animator.SetBool(SittingHash, false);
        PlayAction("Jump");

        Vector3 from = transform.position;
        float seconds = Mathf.Clamp(Vector3.Distance(from, to) / 14f, 0.55f, 1.6f);
        float arc = Mathf.Max(0f, to.y - from.y) * 0.5f + 2f;
        Vector3 ahead = new Vector3(to.x - from.x, 0f, to.z - from.z);
        Quaternion facing = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead) : transform.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (4f * arc * t * (1f - t));
            transform.rotation = Quaternion.Slerp(transform.rotation, facing, 12f * Time.deltaTime);
            yield return null;
        }
        transform.position = to;
        IsHopping = false;
        if (Juice.Instance != null) Juice.Instance.Dust(to);
        if (then != Mode.Perch) BackOnNavMesh(then);
    }

    void BackOnNavMesh(Mode then)
    {
        StopAllCoroutines();
        IsHopping = false;
        // An agent can only be switched on when it is already standing on the NavMesh.
        if (NavMesh.SamplePosition(transform.position, out var hit, 30f, NavMesh.AllAreas))
            transform.position = hit.position;
        agent.enabled = true;
        CurrentMode = then;
    }

    /// <summary>Play a one-off clip (LookBack, Meow, Paw, Jump), then carry on as before.</summary>
    public void PlayAction(string clip)
    {
        if (animator == null) return;
        int state = Animator.StringToHash(clip);
        if (animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.2f, 0);
        else Debug.LogWarning($"CatCompanion: no '{clip}' animation. Run Karma > Set Up Cat Companion.");
    }

    // ── Behaviour ───────────────────────────────────────────────

    void UpdateFollow()
    {
        ChooseSide();
        Vector3 spot = SideSpot(side);
        float toSpot = FlatDistance(transform.position, spot);

        if (FlatDistance(transform.position, player.position) > teleportDistance)
        {
            SnapToNavMesh(spot);
            return;
        }

        float playerSpeed = playerVelocity.magnitude;
        bool playerMoving = playerSpeed > 0.5f;
        bool go = playerMoving || toSpot > startFollowDistance || (agent.hasPath && toSpot > stopDistance);

        if (!go)
        {
            agent.isStopped = true;
            agent.ResetPath();
            FacePlayer();
            return;
        }

        // Match Sammy's pace plus a bit more the further behind she is.
        // Once he stops, hurry if far, then stroll the last few steps.
        float pace = playerMoving ? playerSpeed + (toSpot - 0.5f) * 2f
                   : toSpot > 4f ? HurrySpeed : walkSpeed;
        agent.speed = Mathf.Clamp(pace, walkSpeed, runSpeed);
        agent.autoBraking = !playerMoving; // no slowing down while the spot keeps moving
        agent.isStopped = false;
        // Aim a little ahead of a moving Sammy, so she runs beside him instead of chasing.
        if (!agent.pathPending) agent.SetDestination(spot + playerVelocity * 0.4f);
    }

    Vector3 SideSpot(float s)
        => player.TransformPoint(new Vector3(Mathf.Abs(followOffset.x) * s, followOffset.y, followOffset.z));

    /// <summary>Stay on the side she is already on; swap if a wall or hedge takes up that side.</summary>
    void ChooseSide()
    {
        float x = player.InverseTransformPoint(transform.position).x;
        float want = Mathf.Abs(x) > 1.5f ? Mathf.Sign(x) : side;
        if (!HasRoom(want) && HasRoom(-want)) want = -want;
        side = want;
    }

    bool HasRoom(float s)
    {
        // Sammy's pivot is at his middle, so compare sideways distance only.
        Vector3 spot = SideSpot(s);
        return NavMesh.SamplePosition(spot, out var hit, 6f, NavMesh.AllAreas) && FlatDistance(hit.position, spot) < 1f;
    }

    void TrackPlayerVelocity()
    {
        if (Time.deltaTime <= 0f) return;
        Vector3 v = (player.position - lastPlayerPos) / Time.deltaTime;
        lastPlayerPos = player.position;
        v.y = 0f;
        if (v.magnitude > 40f) v = Vector3.zero; // Sammy was teleported, not running
        playerVelocity = Vector3.Lerp(playerVelocity, v, 1f - Mathf.Exp(-10f * Time.deltaTime));
    }

    void UpdateHold()
    {
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
        {
            agent.isStopped = true;
            FacePlayer(); // the "come on, this way" look-back
        }
    }

    void UpdateAnimation()
    {
        if (animator == null) return;
        float speed = agent.velocity.magnitude;
        animator.SetFloat(SpeedHash, speed);

        bool moving = speed > 0.3f;
        // Calm steps, a little quicker the faster she goes. Not matched exactly to the ground:
        // her short legs would have to blur to cover Sammy's walking speed.
        if (!moving) animator.speed = 1f;
        else if (speed > RunAnimationSpeed) animator.speed = runPlayback;
        else animator.speed = Mathf.Lerp(0.9f, walkPlayback, speed / 8f);

        stillFor = moving ? 0f : stillFor + Time.deltaTime;
        if (!canSit) return;
        bool sitting = stillFor > sitAfterSeconds;
        animator.SetBool(SittingHash, sitting);

        // Now and then, a sitting cat lifts a paw at Sammy.
        if (!sitting) nextPawAt = sitAfterSeconds + Random.Range(6f, 12f);
        else if (stillFor > nextPawAt)
        {
            PlayAction("Paw");
            nextPawAt = stillFor + Random.Range(10f, 20f);
        }
    }

    void FacePlayer()
    {
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        Quaternion want = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, want, Time.deltaTime * turnToPlayerSpeed);
    }

    void SnapToNavMesh(Vector3 near)
    {
        if (NavMesh.SamplePosition(near, out var hit, 20f, NavMesh.AllAreas))
            agent.Warp(hit.position);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
