using UnityEngine;

/// <summary>
/// The main player's fitted hum range (lowest / highest comfortable pitch),
/// kept between sessions in PlayerPrefs. The hum statue places its three
/// orb pitches inside this range, so the notes suit the player's own voice.
/// A guest never reads or writes this: their range lives for one session.
/// </summary>
public static class HumVoiceProfile
{
    public const float DefaultMinHz = 155f;
    public const float DefaultMaxHz = 335f;

    private const string MinKey = "hum_voice_min_hz";
    private const string MaxKey = "hum_voice_max_hz";

    public static bool HasSaved => PlayerPrefs.HasKey(MinKey) && PlayerPrefs.HasKey(MaxKey);
    public static float SavedMinHz => PlayerPrefs.GetFloat(MinKey, DefaultMinHz);
    public static float SavedMaxHz => PlayerPrefs.GetFloat(MaxKey, DefaultMaxHz);

    public static void Save(float minHz, float maxHz)
    {
        PlayerPrefs.SetFloat(MinKey, minHz);
        PlayerPrefs.SetFloat(MaxKey, maxHz);
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(MinKey);
        PlayerPrefs.DeleteKey(MaxKey);
        PlayerPrefs.Save();
    }
}
