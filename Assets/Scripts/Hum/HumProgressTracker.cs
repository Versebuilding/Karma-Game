using UnityEngine;

/// <summary>
/// Daily hum-session progress, persisted in PlayerPrefs.
///
/// "Sessions today: n/3" — n keeps counting past 3 (4/3, 5/3…) and resets
/// to 0 at the next calendar day. Difficulty scales with n: each finished
/// session makes the next one a little harder (longer pitch-hold, shorter
/// breathers).
/// </summary>
public static class HumProgressTracker
{
    public const int DailyGoal = 3;

    private const string CountKey = "hum_sessions_done";
    private const string DateKey = "hum_sessions_date";

    private static string Today => System.DateTime.Now.ToString("yyyyMMdd");

    public static int SessionsToday =>
        PlayerPrefs.GetString(DateKey, "") == Today ? PlayerPrefs.GetInt(CountKey, 0) : 0;

    /// <summary>Call once when a full sequence completes. Returns the new count.</summary>
    public static int RecordSessionDone()
    {
        int n = SessionsToday + 1;
        PlayerPrefs.SetString(DateKey, Today);
        PlayerPrefs.SetInt(CountKey, n);
        PlayerPrefs.Save();
        return n;
    }

    public static string Label(int sessions) => $"Sessions today  {sessions}/{DailyGoal}";

    // ── Difficulty curve (session 0 easiest, grows per completion) ──
    public static float ScaledHoldSeconds(float baseHold) =>
        Mathf.Min(baseHold + 0.25f * SessionsToday, baseHold + 1.5f);

    /// <summary>Pitch window around each orb: wide at 0/3, tightening per session.</summary>
    public static float ScaledTolerance(float baseTolerance) =>
        Mathf.Max(baseTolerance - 0.02f * SessionsToday, 0.08f);

    public static float ScaledBreathSeconds(float baseBreath) =>
        Mathf.Max(baseBreath - 0.25f * SessionsToday, 0.8f);
}
