using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Adds itself to the main camera when a CameraZone or a shake needs it. Only moves the
/// camera within its rig, so ThirdPersonCamera keeps working as before. Steps aside
/// during dialogue.
/// </summary>
public class CameraFraming : MonoBehaviour
{
    const float EaseRate = 2.5f;

    static CameraFraming instance;

    readonly List<CameraZone> zones = new();
    Vector3 homePosition, offset;
    Quaternion homeRotation, rotation;
    float shakeSize, shakeTime, shakeLength;

    static CameraFraming Get()
    {
        if (instance == null && Camera.main != null)
            instance = Camera.main.gameObject.AddComponent<CameraFraming>();
        return instance;
    }

    public static void Enter(CameraZone zone)
    {
        var c = Get();
        if (c != null && !c.zones.Contains(zone)) c.zones.Add(zone);
    }

    public static void Leave(CameraZone zone)
    {
        if (instance != null) instance.zones.Remove(zone);
    }

    /// <summary>Size in world units (0.1 = soft, 0.4 = strong).</summary>
    public static void Shake(float size, float seconds)
    {
        var c = Get();
        if (c == null || seconds <= 0f) return;
        c.shakeSize = size;
        c.shakeTime = c.shakeLength = seconds;
    }

    void Awake()
    {
        homePosition = offset = transform.localPosition;
        homeRotation = rotation = transform.localRotation;
    }

    void LateUpdate()
    {
        bool talking = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;
        var zone = zones.Count > 0 && !talking ? zones[^1] : null;

        float ease = 1f - Mathf.Exp(-EaseRate * Time.deltaTime);
        offset = Vector3.Lerp(offset, zone != null ? zone.cameraOffset : homePosition, ease);
        rotation = Quaternion.Slerp(rotation, zone != null ? Quaternion.Euler(zone.tilt, 0f, 0f) : homeRotation, ease);

        Vector3 jitter = Vector3.zero;
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float strength = shakeSize * Mathf.Clamp01(shakeTime / shakeLength);
            float t = Time.time * 22f;
            jitter = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (2f * strength);
        }
        transform.localPosition = offset + jitter;
        transform.localRotation = rotation;
    }
}
