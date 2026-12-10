using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Orchestrates a hum statue session:
///
///   E at a statue → screen fades in (80% dark overlay, statue UI)
///   → per orb: hum in that orb's pitch band — the liquid rises and the
///     side dots climb with it; stop humming and both fall back
///   → liquid full → star lights → HOLD the pitch while the circular
///     progress ring fills (Riley hum-dial style)
///   → ring complete → step chime → BREATH-OUT break: every light on the
///     statue flickers ("breathe out…"), then all lights fade off
///   → next orb activates
///   → after the last orb: star burst + completion chime + karma reward,
///     screen fades out, player control returns.
///
/// Orb → band order: Low, Mid, High (one tier per orb, rising pitch).
/// </summary>
public class HumSessionController : MonoBehaviour
{
    public static HumSessionController Instance { get; private set; }

    [Header("Wiring (set by Karma > Build Hum Statue UI)")]
    [SerializeField] private CanvasGroup rootGroup;     // whole hum screen
    [SerializeField] private Image darkOverlay;         // fullscreen black
    [SerializeField] private HumStatueUI statueUI;
    [SerializeField] private HumHoldRing holdRing;
    [SerializeField] private HumPitchMeter pitchMeter;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip stepClip;        // ring complete (per orb)
    [SerializeField] private AudioClip completeClip;    // session complete
    [SerializeField] private Sprite keySprite;          // lock flourish key
    [SerializeField] private Sprite burstRingSprite;    // lock flourish ring

    [Header("Tuning")]
    [SerializeField] private float overlayAlpha = 0.8f;
    [SerializeField] private float fadeSeconds = 0.4f;
    [SerializeField] private float fillSeconds = 2.5f;      // hum time to fill an orb
    [SerializeField] private float drainSeconds = 1.6f;     // fall when silent
    [SerializeField] private float holdSeconds = 1.25f;     // ring hold (Riley value)
    [SerializeField] private float breathOutSeconds = 2.0f; // flicker phase
    [SerializeField] private float lightsOffSeconds = 0.8f; // fade-to-dark after flicker
    [SerializeField] private int karmaReward = 20;
    [Tooltip("Notes per session (orbs repeat; never twice in a row).")]
    [SerializeField] private int sequenceLength = 5;
    [SerializeField] private TMP_Text sessionCounterText;

    [Tooltip("Band each orb listens for, in session order.")]
    [SerializeField] private HumBand[] orbBands = { HumBand.Low, HumBand.Mid, HumBand.High };

    public bool SessionActive { get; private set; }

    /// <summary>Fired once each time a full 3-note session is completed
    /// (after the fade back to gameplay). Used by AnandaSequenceDirector
    /// to resume Ananda's dialogue after the hum tutorial.</summary>
    public static event System.Action OnSessionCompleted;

    // Pitch → column position mapping (Riley hum-dial shaping: narrow range
    // with a power curve so the low register isn't cramped).
    private const float EasyTolerance01 = 0.17f; // easiest pitch window (rail units)
    // The rail and the three orb pitches are fitted to the current
    // hummer's voice range (saved for the main player, fresh for a guest).
    private float _meterLoHz = 120f;
    private float _meterHiHz = 350f;
    private float[] _targetHz = { 165f, 230f, 320f };
    private float PitchToMeter01(float hz)
        => Mathf.Pow(Mathf.Clamp01(Mathf.InverseLerp(_meterLoHz, _meterHiHz, hz)), 0.7f);

    // One-breath pairs (difficulty from the 3rd session of the day on).
    private const int OneBreathFromSession = 2;        // sessions already done today
    private const float OneBreathGraceSeconds = 1.5f;  // silence allowed mid-pair
    private bool _orbFailed;
    private AudioClip _failClip;

    // Who is humming: a guest gets a fresh voice fit and leaves no trace.
    private bool _guest;
    private bool _refit;

    private PlayerController _player;
    private Coroutine _session;
    private float _prevListenerVolume = 1f;
    private float _liveHoldSeconds;    // difficulty-scaled per session
    private float _liveBreathSeconds;

    // Built per-orb in SessionRoutine (first note vs raise vs lower).
    private string _currentHint = "";

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (rootGroup != null)
        {
            rootGroup.alpha = 0f;
            rootGroup.gameObject.SetActive(false);
        }
    }

    public void BeginSession(PlayerController player)
    {
        if (SessionActive) return;
        _player = player;
        _session = StartCoroutine(SessionRoutine());
    }

    // ── Leaving early ────────────────────────────────────────────────
    private GameObject _exitButton;
    private bool _canExit;
    private readonly System.Collections.Generic.List<GameObject> _temp = new(); // removed if the player quits mid-effect
    private CursorLockMode _prevCursorLock;
    private bool _prevCursorVisible;

    private void Update()
    {
        if (_canExit && Input.GetKeyDown(KeyCode.Escape)) ExitSession();
    }

    /// <summary>
    /// Quit the running session (Exit button or Esc). Nothing is recorded:
    /// no daily count, no karma, and OnSessionCompleted does not fire.
    /// </summary>
    public void ExitSession()
    {
        if (!_canExit) return;
        SetCanExit(false);
        StopAllCoroutines(); // the session and whichever phase is running
        foreach (var go in _temp) if (go != null) Destroy(go);
        _temp.Clear();
        _session = StartCoroutine(CloseEarly());
    }

    private IEnumerator CloseEarly()
    {
        holdRing.gameObject.SetActive(false);
        if (pitchMeter != null)
        {
            pitchMeter.SetSnapTarget(null);
            pitchMeter.gameObject.SetActive(false);
        }
        yield return Fade(rootGroup.alpha, 0f);
        CloseScreen();
        Debug.Log("[Hum] Session exited early, nothing saved.");
    }

    /// <summary>Hide the hum screen and give the game back to the player.</summary>
    private void CloseScreen()
    {
        ShowInstruction("");
        if (sessionCounterText != null) sessionCounterText.text = "";
        rootGroup.gameObject.SetActive(false);

        if (BackgroundMusicManager.Instance != null) BackgroundMusicManager.Instance.ResumeMusic();
        AudioListener.volume = _prevListenerVolume;
        Cursor.lockState = _prevCursorLock;
        Cursor.visible = _prevCursorVisible;
        if (_player != null && _player.input != null) _player.input.enabled = true;

        SessionActive = false;
        _session = null;
    }

    private void SetCanExit(bool on)
    {
        _canExit = on;
        if (on && _exitButton == null) BuildExitButton();
        if (_exitButton == null) return;
        _exitButton.SetActive(on);
        _exitButton.transform.SetAsLastSibling();
    }

    private void BuildExitButton()
    {
        _exitButton = new GameObject("ExitButton", typeof(RectTransform));
        _exitButton.transform.SetParent(rootGroup.transform, false);
        var rt = (RectTransform)_exitButton.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one; // top-right corner
        rt.anchoredPosition = new Vector2(-64f, -48f);
        rt.sizeDelta = new Vector2(180f, 80f);
        var img = _exitButton.AddComponent<Image>();
        img.color = new Color(0.30f, 0.24f, 0.36f, 0.95f);
        var btn = _exitButton.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.navigation = new Navigation { mode = Navigation.Mode.None }; // Space/Enter never trigger it
        btn.onClick.AddListener(ExitSession);

        var label = new GameObject("Text", typeof(RectTransform));
        label.transform.SetParent(_exitButton.transform, false);
        var text = label.AddComponent<TextMeshProUGUI>();
        if (instructionText != null) text.font = instructionText.font;
        text.text = "Exit";
        text.fontSize = 36f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.93f, 0.72f);
        text.raycastTarget = false;
        var lrt = (RectTransform)label.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;
    }

    private IEnumerator SessionRoutine()
    {
        SessionActive = true;
        _temp.Clear();
        _prevCursorLock = Cursor.lockState;
        _prevCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None; // the Exit button needs a cursor
        Cursor.visible = true;

        // ── Lock the world ───────────────────────────────────────────
        if (_player != null && _player.input != null)
        {
            _player.input.enabled = false;
            _player.velocity = Vector3.zero;
        }
        if (HUDManager.Instance != null) HUDManager.Instance.HideInteractionPrompt();
        if (BackgroundMusicManager.Instance != null) BackgroundMusicManager.Instance.PauseMusic();
        // Quiet ambient game audio so the player can hear their own hum
        // (and the mic doesn't pick up game sounds). Our chimes still play
        // through sfxSource which bypasses the listener attenuation.
        _prevListenerVolume = AudioListener.volume;
        AudioListener.volume = 0.15f;

        // ── Fade in ──────────────────────────────────────────────────
        rootGroup.gameObject.SetActive(true);
        statueUI.Initialize();

        // Pitch meter: connect the orbs, anchor each band at its height.
        if (pitchMeter != null)
        {
            int n = statueUI.OrbCount;
            pitchMeter.SpanBetween(statueUI.GetOrbRect(0), statueUI.GetOrbRect(n - 1));
            ApplyVoiceRange(HumVoiceProfile.DefaultMinHz, HumVoiceProfile.DefaultMaxHz);
            pitchMeter.gameObject.SetActive(true);

            // Size the traveling key so it FITS INSIDE the slot engraving:
            // slots live under the scaled statue, the key on the unscaled
            // screen — convert through world scale.
            var slot0 = statueUI.GetSlotRect(0);
            float slotScreenH = slot0.rect.height * slot0.lossyScale.y
                              / Mathf.Max(0.0001f, pitchMeter.BeadRect.lossyScale.y);
            pitchMeter.BeadRect.sizeDelta = Vector2.one * slotScreenH * 0.62f;
        }

        holdRing.ResetRing();
        holdRing.gameObject.SetActive(false);
        SetOverlay(0f);
        SetCanExit(true);
        yield return Fade(0f, 1f);

        // ── Who is humming? ──────────────────────────────────────────
        // Me: my saved voice range, my daily progress. Guest: a fresh
        // range fitted to their voice, easiest level, nothing saved.
        if (sessionCounterText != null) sessionCounterText.text = "";
        ShowInstruction("");
        if (pitchMeter != null) pitchMeter.SetBeadVisible(false);
        yield return WhoIsHummingPopup();
        if (pitchMeter != null) pitchMeter.SetBeadVisible(true, resetToBottom: true);

        var micNow = HumMicInput.Instance;
        bool canFit = micNow != null && !micNow.UsingDebugInput;
        if (canFit && (_guest || _refit || !HumVoiceProfile.HasSaved))
            yield return FitVoicePhase();
        else if (!_guest && HumVoiceProfile.HasSaved)
            ApplyVoiceRange(HumVoiceProfile.SavedMinHz, HumVoiceProfile.SavedMaxHz);

        // ── Settle in ────────────────────────────────────────────────
        ShowInstruction("Relax… take deep breaths");
        yield return new WaitForSeconds(2.4f);

        // ── Difficulty + daily counter ───────────────────────────────
        // Session 0/3 is the gentlest; each completed session today makes
        // the next hold longer and the breathers shorter. A guest always
        // plays the gentlest level.
        _liveHoldSeconds = _guest ? holdSeconds : HumProgressTracker.ScaledHoldSeconds(holdSeconds);
        _liveBreathSeconds = _guest ? breathOutSeconds : HumProgressTracker.ScaledBreathSeconds(breathOutSeconds);
        if (sessionCounterText != null)
            sessionCounterText.text = _guest
                ? "Guest session  ·  nothing is saved"
                : HumProgressTracker.Label(HumProgressTracker.SessionsToday);
        // Forgiving pitch window: anywhere around the orb counts and the
        // key snaps onto the slot. Tightens as sessions are completed.
        if (pitchMeter != null)
            pitchMeter.SetTolerance(_guest ? EasyTolerance01 : HumProgressTracker.ScaledTolerance(EasyTolerance01));

        // ── Notes, one at a time, in a RANDOM sequence each session ──
        // Longer than the orb count: orbs repeat, just never twice in a
        // row. Each orb keeps its own pitch band and color.
        int orbCount = statueUI.OrbCount;
        int noteCount = Mathf.Max(sequenceLength, 3);
        int[] order = new int[noteCount];
        int prevOrb = -1;
        for (int i = 0; i < noteCount; i++)
        {
            int pick;
            do { pick = Random.Range(0, orbCount); } while (pick == prevOrb && orbCount > 1);
            order[i] = pick;
            prevOrb = pick;
        }

        // From the third session of the day, notes come in PAIRS that must
        // be hummed in one breath: the second orb lights the moment the
        // first locks, with no breather. Pause and the round restarts.
        bool pairs = !_guest && HumProgressTracker.SessionsToday >= OneBreathFromSession;

        for (int step = 0; step < noteCount; step++)
        {
            int orb = order[step];
            HumBand band = orbBands[Mathf.Clamp(orb, 0, orbBands.Length - 1)];
            bool secondOfPair = pairs && step % 2 == 1;
            bool firstOfPair = pairs && step % 2 == 0 && step + 1 < noteCount;

            // Cue text: first note teaches the mechanic; later notes say
            // which DIRECTION to move the voice (vs the note just sung).
            if (secondOfPair)
                _currentHint = TargetHz(orb) > TargetHz(order[step - 1])
                    ? "Same breath — slide HIGHER to the next orb, don't pause!"
                    : "Same breath — slide LOWER to the next orb, don't pause!";
            else if (firstOfPair)
                _currentHint = "Two orbs in ONE breath — take a deep breath, then hum the glowing orb";
            else if (step == 0)
                _currentHint = "Now start humming — raise your voice and watch the key move with it";
            else
            {
                _currentHint = TargetHz(orb) > TargetHz(order[step - 1])
                    ? "Now raise your hum HIGHER to match the glowing orb"
                    : "Now LOWER your hum to match the glowing orb's pitch";
            }

            if (secondOfPair)
            {
                // No breather inside a pair, so switch the first orb off here.
                statueUI.SetSlotState(order[step - 1], HumStatueUI.SlotState.Empty);
                statueUI.SetOrbDimmed(order[step - 1], true);
            }

            _orbFailed = false;
            yield return OrbPhase(orb, band, oneBreath: secondOfPair, leadsPair: firstOfPair);

            if (_orbFailed)
            {
                // Breath broke mid-pair: back to the start of the round.
                PlaySfx(GetFailClip());
                holdRing.gameObject.SetActive(false);
                statueUI.ResetAll();
                if (pitchMeter != null)
                {
                    pitchMeter.SetSnapTarget(null);
                    pitchMeter.SetBeadVisible(true, resetToBottom: true);
                }
                ShowInstruction("");
                yield return Toast("Round Restarted!");
                step = -1;
                continue;
            }

            // Breath-out break BETWEEN notes only (never inside a pair) —
            // after the last note the session closes straight into the
            // finale and back to the game.
            if (step < noteCount - 1 && !firstOfPair)
                yield return BreathOutPhase(orb, isLast: false);
        }

        // ── Session complete: celebration ────────────────────────────
        SetCanExit(false); // closes by itself from here, with the reward
        if (_guest)
        {
            // A guest leaves no trace: no daily count, no heart, no karma.
            ShowInstruction("Beautiful humming! (guest session — nothing saved)");
        }
        else
        {
            int sessionsDone = HumProgressTracker.RecordSessionDone();
            ShowInstruction(sessionsDone <= HumProgressTracker.DailyGoal
                ? $"Beautiful. {sessionsDone}/{HumProgressTracker.DailyGoal} sessions today!"
                : $"Beyond the practice — {sessionsDone}/{HumProgressTracker.DailyGoal}!");
            if (sessionCounterText != null)
                sessionCounterText.text = HumProgressTracker.Label(sessionsDone);
        }

        PlaySfx(completeClip);
        Vector2 mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        HumUIBurst.PlayAtScreen(mid, new Color(1f, 0.86f, 0.45f), 30);
        yield return new WaitForSeconds(0.35f);
        HumUIBurst.PlayAtScreen(mid + new Vector2(-180f, 120f), new Color(1f, 0.5f, 0.6f), 18);
        HumUIBurst.PlayAtScreen(mid + new Vector2(180f, 100f), new Color(0.7f, 0.55f, 1f), 18);
        if (!_guest && KarmaManager.Instance != null) KarmaManager.Instance.AddKarma(karmaReward);
        yield return new WaitForSeconds(1.3f);

        // ── Fade out, unlock ─────────────────────────────────────────
        if (pitchMeter != null) pitchMeter.gameObject.SetActive(false);
        yield return Fade(1f, 0f);
        CloseScreen();
        OnSessionCompleted?.Invoke();
        // The InteractionDetector re-shows "Press E" on its own next frame.
    }

    /// <summary>Fill the orb by humming its band, then hold for the ring.</summary>
    /// <param name="oneBreath">Second orb of a one-breath pair: the hum
    /// must carry over from the previous orb. Going silent for longer than
    /// the grace time sets _orbFailed and ends the phase.</param>
    /// <param name="leadsPair">First orb of a pair: when it locks, tell the
    /// hummer to keep going instead of relaxing.</param>
    private IEnumerator OrbPhase(int orb, HumBand band, bool oneBreath = false, bool leadsPair = false)
    {
        float silentFor = 0f;
        var mic = HumMicInput.Instance;
        if (mic != null) mic.DebugPitchHz = TargetHz(orb);

        statueUI.SetOrbDimmed(orb, false);
        statueUI.SetTargetIndicator(orb, true);
        if (pitchMeter != null)
        {
            // In a one-breath pair the key carries on from where the voice is.
            pitchMeter.SetBeadVisible(true, resetToBottom: !oneBreath);
            pitchMeter.SetSnapTarget(statueUI.GetSlotRect(orb));
        }
        ShowInstruction(_currentHint + (mic != null && mic.UsingDebugInput ? "  (no mic: hold SPACE)" : ""));

        float fill = 0f;
        bool starLit = false;
        float holdProgress = 0f;

        // The hold ring wraps the pitch indicator star itself, so the
        // progress reads exactly where the player is already looking.
        if (pitchMeter != null)
            holdRing.rectTransform.SetParent(pitchMeter.BeadRect, false);
        else
            holdRing.rectTransform.SetParent(statueUI.GetStarRect(orb), false);
        holdRing.rectTransform.anchorMin = holdRing.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        holdRing.rectTransform.anchoredPosition = Vector2.zero;
        holdRing.rectTransform.sizeDelta = new Vector2(120f, 120f);
        holdRing.RingColor = statueUI.GetOrbLiquidColor(orb);

        while (true)
        {
            float dt = Time.deltaTime;
            bool voiced = mic != null && mic.IsPitchValid && mic.VoiceConfidence01 > 0.3f;

            if (oneBreath)
            {
                // "Still humming" = still making sound. Pitch tracking drops
                // out while the voice slides between notes, so loudness is
                // the honest breath test, not a valid pitch.
                bool sounding = voiced || (mic != null && mic.Amplitude01 > 0.05f);
                silentFor = sounding ? 0f : silentFor + dt;
                if (silentFor > OneBreathGraceSeconds)
                {
                    _orbFailed = true;
                    yield break;
                }
            }
            // What you see is what counts: if the key is seated on the
            // orb's slot, the note is matched. (Falls back to the raw Hz
            // band test only when there is no meter.)
            bool matched = pitchMeter != null
                ? voiced && pitchMeter.IsOnTarget
                : voiced && HumBands.IsMatched(band, mic.PitchHz, mic.Amplitude01);

            // Which pitch to sing: the active orb's icon glows…
            statueUI.PulseTargetIndicator(orb, Time.time);
            // …and the liquid column shows where the player's pitch sits.
            if (pitchMeter != null && mic != null)
                pitchMeter.SetPitch(PitchToMeter01(mic.PitchHz), voiced && mic.Amplitude01 > 0.08f, orb);

            if (!starLit)
            {
                // Liquid + dots climb while the hum matches, drain otherwise.
                fill += (matched ? dt / fillSeconds : -dt / drainSeconds);
                fill = Mathf.Clamp01(fill);
                statueUI.SetFill(orb, fill);
                statueUI.SetDots(orb, fill);

                // Star previews faintly as the dots approach it.
                statueUI.SetStarAlpha(orb, Mathf.InverseLerp(0.75f, 1f, fill) * 0.5f);

                if (fill >= 1f)
                {
                    // Dots reached the star → it lights. Now hold the note.
                    starLit = true;
                    statueUI.SetStarLit(orb, true);
                    holdRing.gameObject.SetActive(true);
                    holdRing.ResetRing();
                    ShowInstruction("Great work — hold that hum a second more…");
                }
            }
            else
            {
                // Hold phase: ring climbs while the hum stays on pitch.
                holdProgress += (matched ? dt : -dt) / Mathf.Max(0.1f, _liveHoldSeconds);
                holdProgress = Mathf.Clamp01(holdProgress);
                holdRing.fillAmount = holdProgress;

                // If the player drops the note completely, the star unwinds
                // and we return to filling (liquid partially drains).
                if (holdProgress <= 0f && !matched)
                {
                    fill = 0.8f;
                    starLit = false;
                    statueUI.SetStarLit(orb, false);
                    holdRing.gameObject.SetActive(false);
                    ShowInstruction(_currentHint);
                    continue;
                }

                if (holdProgress >= 1f)
                {
                    holdRing.gameObject.SetActive(false);
                    PlaySfx(stepClip);
                    if (leadsPair) ShowInstruction("Keep humming — slide straight to the next orb!");
                    yield return KeyLockFlourish(orb);
                    yield break;
                }
            }
            yield return null;
        }
    }

    /// <summary>
    /// The key-turn moment: the key seats into the orb's slot, rotates a
    /// quarter turn, the slot lights up LOCKED, and a golden ring bursts.
    /// </summary>
    private IEnumerator KeyLockFlourish(int orb)
    {
        var slot = statueUI.GetSlotRect(orb);

        // The traveling key leaves the rail and seats itself in the slot.
        Vector3 startWorld = pitchMeter != null ? pitchMeter.BeadRect.position : slot.position;
        if (pitchMeter != null) pitchMeter.SetBeadVisible(false);

        GameObject keyGo = null;
        RectTransform keyRt = null;
        if (keySprite != null)
        {
            keyGo = new GameObject("KeyTurn", typeof(RectTransform));
            _temp.Add(keyGo);
            keyGo.transform.SetParent(slot, false);
            var img = keyGo.AddComponent<Image>();
            img.sprite = keySprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            keyRt = (RectTransform)keyGo.transform;
            keyRt.sizeDelta = slot.sizeDelta * 0.62f; // nest inside the engraving
            keyRt.position = startWorld;
        }

        // Fly into the heart of the slot…
        float t = 0f;
        const float seatTime = 0.18f;
        Vector2 from = keyRt != null ? keyRt.anchoredPosition : Vector2.zero;
        while (t < seatTime && keyRt != null)
        {
            t += Time.deltaTime;
            keyRt.anchoredPosition = Vector2.Lerp(from, Vector2.zero, Mathf.SmoothStep(0f, 1f, t / seatTime));
            yield return null;
        }
        if (keyRt != null) keyRt.anchoredPosition = Vector2.zero;

        // …turn the key…
        t = 0f;
        const float turnTime = 0.3f;
        while (t < turnTime)
        {
            t += Time.deltaTime;
            float e = Mathf.SmoothStep(0f, 1f, t / turnTime);
            if (keyRt != null) keyRt.localRotation = Quaternion.Euler(0, 0, -90f * e);
            yield return null;
        }

        // …click: the slot locks with the key held inside it. The locked
        // slot art IS the seated key, so the flier merges away.
        statueUI.SetSlotState(orb, HumStatueUI.SlotState.Locked);
        if (keyGo != null) Destroy(keyGo);

        // Golden ring burst.
        if (burstRingSprite != null)
        {
            var ringGo = new GameObject("LockBurst", typeof(RectTransform));
            _temp.Add(ringGo);
            ringGo.transform.SetParent(slot, false);
            var img = ringGo.AddComponent<Image>();
            img.sprite = burstRingSprite;
            img.raycastTarget = false;
            var rt = (RectTransform)ringGo.transform;
            float t2 = 0f;
            const float burstTime = 0.5f;
            while (t2 < burstTime)
            {
                t2 += Time.deltaTime;
                float p = t2 / burstTime;
                float size = Mathf.Lerp(80f, 420f, 1f - Mathf.Pow(1f - p, 3f));
                rt.sizeDelta = new Vector2(size, size);
                img.color = new Color(1f, 1f, 1f, 1f - p);
                yield return null;
            }
            Destroy(ringGo);
        }
    }

    /// <summary>
    /// Breath-out break: all statue lights flicker (cue to exhale), then
    /// every light fades off; the next orb lights up after.
    /// </summary>
    private IEnumerator BreathOutPhase(int completedOrb, bool isLast)
    {
        ShowInstruction("Relax, take a deep breath… ready for the next");

        // Nothing is "active" during the breather: the cleared orb's slot
        // switches back OFF (empty engraving, not left "activated"), the
        // orb dims, and the key drops back to the bottom of the rail —
        // still riding the mic, but touching nothing while the lights
        // flicker.
        statueUI.SetSlotState(completedOrb, HumStatueUI.SlotState.Empty);
        statueUI.SetOrbDimmed(completedOrb, true);
        if (pitchMeter != null)
        {
            pitchMeter.SetSnapTarget(null);
            pitchMeter.SetBeadVisible(true, resetToBottom: true);
        }

        float t = 0f;
        while (t < _liveBreathSeconds)
        {
            t += Time.deltaTime;
            statueUI.FlickerAllLights(Time.time, 0.25f);
            DriveMeterIdle();
            yield return null;
        }

        // Lights off.
        float f = 0f;
        while (f < lightsOffSeconds)
        {
            f += Time.deltaTime;
            statueUI.FadeAllLights(Time.deltaTime, 4f);
            DriveMeterIdle();
            yield return null;
        }

        if (!isLast)
        {
            // Completed orb keeps its liquid; a beat of dark so the next
            // orb "waking up" reads clearly.
            statueUI.SetFill(completedOrb, 1f);
            yield return new WaitForSeconds(0.4f);
        }
    }

    /// <summary>Short falling two-note "aww" — synthesized, no asset needed.</summary>
    private AudioClip GetFailClip()
    {
        if (_failClip != null) return _failClip;
        const int rate = 44100;
        const float length = 0.55f;
        int n = Mathf.RoundToInt(rate * length);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float hz = t < 0.22f ? 330f : Mathf.Lerp(247f, 196f, (t - 0.22f) / (length - 0.22f));
            phase += 2f * Mathf.PI * hz / rate;
            float env = Mathf.Min(1f, t * 40f) * Mathf.Clamp01((length - t) * 6f);
            data[i] = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * 0.22f * env;
        }
        _failClip = AudioClip.Create("hum_fail", n, 1, rate, false);
        _failClip.SetData(data, 0);
        return _failClip;
    }

    /// <summary>Big centered message that pops in, holds, and fades.</summary>
    private IEnumerator Toast(string message)
    {
        var go = new GameObject("Toast", typeof(RectTransform));
        _temp.Add(go);
        go.transform.SetParent(rootGroup.transform, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (instructionText != null) text.font = instructionText.font;
        text.text = message;
        text.fontSize = 64f;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(1200f, 120f);
        var color = new Color(1f, 0.55f, 0.45f);

        const float popTime = 0.18f, holdTime = 1.0f, fadeTime = 0.4f;
        float t = 0f;
        while (t < popTime + holdTime + fadeTime)
        {
            t += Time.deltaTime;
            float scale = t < popTime ? Mathf.Lerp(0.6f, 1f, t / popTime) : 1f;
            float alpha = t > popTime + holdTime ? 1f - (t - popTime - holdTime) / fadeTime : 1f;
            rt.localScale = Vector3.one * scale;
            color.a = Mathf.Clamp01(alpha);
            text.color = color;
            yield return null;
        }
        Destroy(go);
    }

    private float TargetHz(int orb)
        => _targetHz[Mathf.Clamp(orb, 0, _targetHz.Length - 1)];

    /// <summary>
    /// Fit the rail and the orb pitches to a voice range: the orbs sit at
    /// 15% / 50% / 85% of the range (in musical, i.e. log, spacing) and the
    /// rail runs a little past both ends.
    /// </summary>
    private void ApplyVoiceRange(float minHz, float maxHz)
    {
        minHz = Mathf.Clamp(minHz, 70f, 600f);
        maxHz = Mathf.Clamp(maxHz, minHz * 1.3f, 800f);
        _meterLoHz = minHz * 0.88f;
        _meterHiHz = maxHz * 1.12f;

        int n = statueUI.OrbCount;
        _targetHz = new float[n];
        var anchors = new float[n];
        var colors = new Color[n];
        for (int i = 0; i < n; i++)
        {
            float t = n > 1 ? Mathf.Lerp(0.15f, 0.85f, i / (n - 1f)) : 0.5f;
            _targetHz[i] = minHz * Mathf.Pow(maxHz / minHz, t);
            anchors[i] = PitchToMeter01(_targetHz[i]);
            colors[i] = statueUI.GetOrbLiquidColor(i);
        }
        if (pitchMeter != null) pitchMeter.Configure(anchors, colors);
    }

    /// <summary>
    /// "Who is humming?" card. Me keeps my voice and my progress; a guest
    /// gets a fresh voice fit and nothing they do is saved.
    /// Keys: 1 / M / Enter = me, 2 / G = guest, R = me + refit my voice.
    /// </summary>
    private IEnumerator WhoIsHummingPopup()
    {
        _guest = false;
        _refit = false;
        int choice = 0; // 1 me, 2 guest, 3 me + refit

        var prevLock = Cursor.lockState;
        bool prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        TMP_FontAsset font = instructionText != null ? instructionText.font : null;
        var gold = new Color(1f, 0.93f, 0.72f);

        var dim = new GameObject("WhoIsHumming", typeof(RectTransform));
        _temp.Add(dim);
        dim.transform.SetParent(rootGroup.transform, false);
        if (_exitButton != null) _exitButton.transform.SetAsLastSibling(); // stay clickable above the card
        var dimRt = (RectTransform)dim.transform;
        dimRt.anchorMin = Vector2.zero; dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
        dim.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var card = new GameObject("Card", typeof(RectTransform));
        card.transform.SetParent(dim.transform, false);
        var cardRt = (RectTransform)card.transform;
        cardRt.sizeDelta = new Vector2(760f, 400f);
        card.AddComponent<Image>().color = new Color(0.13f, 0.09f, 0.17f, 0.96f);

        TMP_Text Label(Transform parent, string text, float size, Vector2 pos, Vector2 box, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = color;
            t.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            return t;
        }

        void Choice(string text, float size, Vector2 pos, Vector2 box, Color fill, int value)
        {
            var go = new GameObject("Button", typeof(RectTransform));
            go.transform.SetParent(card.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var img = go.AddComponent<Image>();
            img.color = fill;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => choice = value);
            Label(go.transform, text, size, Vector2.zero, box, Color.white);
        }

        Label(card.transform, "Who is humming?", 46f, new Vector2(0f, 140f), new Vector2(700f, 60f), gold);
        Choice("Me", 36f, new Vector2(-175f, 35f), new Vector2(310f, 96f), new Color(0.80f, 0.52f, 0.18f), 1);
        Choice("A guest", 36f, new Vector2(175f, 35f), new Vector2(310f, 96f), new Color(0.42f, 0.36f, 0.72f), 2);
        if (HumVoiceProfile.HasSaved)
            Choice("Me — fit my voice again", 22f, new Vector2(0f, -55f), new Vector2(360f, 48f),
                   new Color(0.30f, 0.24f, 0.36f), 3);
        Label(card.transform,
            "A guest gets fresh pitches fitted to their own voice.\nNothing a guest does is saved, and it never changes yours.",
            22f, new Vector2(0f, -135f), new Vector2(700f, 70f), new Color(1f, 1f, 1f, 0.8f));

        yield return null; // don't read the E press that opened the statue
        while (choice == 0)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.M)
                || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) choice = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.G)) choice = 2;
            else if (Input.GetKeyDown(KeyCode.R) && HumVoiceProfile.HasSaved) choice = 3;
            yield return null;
        }

        _guest = choice == 2;
        _refit = choice == 3;
        Destroy(dim);
        Cursor.lockState = prevLock;
        Cursor.visible = prevVisible;
    }

    /// <summary>
    /// Warm-up that fits the pitches to this voice: the hummer slides from
    /// low to high, we keep the middle 84% of what we heard as their range.
    /// Saved for the main player; a guest's fit lasts one session.
    /// </summary>
    private IEnumerator FitVoicePhase()
    {
        // Wide rail while listening so the key visibly follows any voice.
        _meterLoHz = 80f;
        _meterHiHz = 500f;

        var mic = HumMicInput.Instance;
        var heard = new System.Collections.Generic.List<float>(600);
        const float needVoiced = 3f, timeout = 15f, minRatio = 1.25f;
        float voicedTime = 0f, elapsed = 0f, lo = float.MaxValue, hi = 0f;
        string who = _guest ? "Guest warm-up" : "Warm-up";

        while (elapsed < timeout)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            DriveMeterIdle();
            if (mic != null && mic.IsPitchValid && mic.VoiceConfidence01 > 0.3f && mic.Amplitude01 > 0.08f)
            {
                heard.Add(mic.PitchHz);
                voicedTime += dt;
                lo = Mathf.Min(lo, mic.PitchHz);
                hi = Mathf.Max(hi, mic.PitchHz);
            }
            bool wideEnough = hi > 0f && hi / lo >= minRatio;
            float pct = Mathf.Clamp01(voicedTime / needVoiced) * (wideEnough ? 1f : 0.9f);
            ShowInstruction($"{who}: slide your hum from LOW to HIGH  ({Mathf.RoundToInt(pct * 100f)}%)");
            if (voicedTime >= needVoiced && wideEnough) break;
            yield return null;
        }

        bool fitted = heard.Count >= 20 && hi / Mathf.Max(lo, 1f) >= minRatio;
        if (fitted)
        {
            heard.Sort();
            float min = heard[Mathf.FloorToInt(heard.Count * 0.08f)];
            float max = heard[Mathf.Min(heard.Count - 1, Mathf.FloorToInt(heard.Count * 0.92f))];
            ApplyVoiceRange(min, max);
            if (!_guest) HumVoiceProfile.Save(min, max);
            ShowInstruction("Got it — the orbs are tuned to your voice");
        }
        else
        {
            // Couldn't hear a clear slide: fall back without saving anything.
            if (!_guest && HumVoiceProfile.HasSaved)
                ApplyVoiceRange(HumVoiceProfile.SavedMinHz, HumVoiceProfile.SavedMaxHz);
            else
                ApplyVoiceRange(HumVoiceProfile.DefaultMinHz, HumVoiceProfile.DefaultMaxHz);
            ShowInstruction("Couldn't hear a clear slide — using a standard range");
        }
        yield return new WaitForSeconds(1.4f);
    }

    private void DriveMeterIdle()
    {
        var mic = HumMicInput.Instance;
        if (pitchMeter == null || mic == null) return;
        bool voiced = mic.IsPitchValid && mic.VoiceConfidence01 > 0.3f && mic.Amplitude01 > 0.08f;
        pitchMeter.SetPitch(PitchToMeter01(mic.PitchHz), voiced, -1);
    }

    private IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.deltaTime;
            float a = Mathf.Lerp(from, to, t / fadeSeconds);
            rootGroup.alpha = a;
            SetOverlay(a * overlayAlpha);
            yield return null;
        }
        rootGroup.alpha = to;
        SetOverlay(to * overlayAlpha);
    }

    private void SetOverlay(float alpha)
    {
        if (darkOverlay != null)
        {
            var c = darkOverlay.color; c.a = alpha; darkOverlay.color = c;
        }
    }

    private void ShowInstruction(string msg)
    {
        if (instructionText != null) instructionText.text = msg;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (sfxSource == null || clip == null) return;
        // Compensate for the lowered AudioListener volume during sessions.
        float boost = AudioListener.volume > 0.01f ? Mathf.Clamp(1f / AudioListener.volume, 1f, 4f) : 1f;
        sfxSource.PlayOneShot(clip, Mathf.Min(boost, 4f));
    }
}
