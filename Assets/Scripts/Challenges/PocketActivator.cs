using UnityEngine;

/// <summary>
/// Saves battery and frame time on phones: switches a pocket's moving parts (effects,
/// sound, logic) off while Sammy is far away. Leave static scenery out of the list.
/// Must sit on an object that stays active, not on one it switches.
/// </summary>
public class PocketActivator : MonoBehaviour
{
    public GameObject[] parts;
    [Tooltip("On when Sammy is closer than this (world units).")]
    public float radius = 120f;

    Transform player;
    float nextCheck;

    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;

        if (player == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }

        float distance = Vector3.Distance(player.position, transform.position);
        foreach (var part in parts)
        {
            if (part == null) continue;
            // A little slack so it does not flicker on and off at the edge.
            bool on = distance < (part.activeSelf ? radius * 1.1f : radius);
            if (part.activeSelf != on) part.SetActive(on);
        }
    }
}
