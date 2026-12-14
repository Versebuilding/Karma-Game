using System.Collections;
using UnityEngine;

/// <summary>
/// A1 "Follow the Cat": the cat leaps to each perch in turn and waits for Sammy to catch
/// up, looking back and meowing if it takes a while. Reaching the last perch completes the zone.
/// </summary>
[RequireComponent(typeof(ChallengeZone))]
public class CatPerchRoute : MonoBehaviour
{
    [Tooltip("Points on top of each perch, in order.")]
    public Transform[] perches;
    [Tooltip("Sammy counts as arrived within this distance (and at about the same height).")]
    public float arriveDistance = 4f;
    [Tooltip("Seconds before the cat calls Sammy, then again each time.")]
    public float callEvery = 5f;

    [Tooltip("Optional paw prints leading to each perch, same order. Lit up one set at a time.")]
    public GameObject[] pawTrails;

    ChallengeZone zone;
    CatCompanion cat;

    void Awake()
    {
        zone = GetComponent<ChallengeZone>();
        zone.OnStarted.AddListener(() => StartCoroutine(Run()));
        foreach (var trail in pawTrails) if (trail != null) trail.SetActive(false);
    }

    IEnumerator Run()
    {
        cat = FindFirstObjectByType<CatCompanion>();
        if (cat == null)
        {
            Debug.LogWarning("[Challenge] Follow the Cat needs a CatCompanion in the scene.");
            yield break;
        }

        for (int i = 0; i < perches.Length; i++)
        {
            if (i < pawTrails.Length && pawTrails[i] != null) pawTrails[i].SetActive(true);
            cat.HopTo(perches[i].position);

            float waited = 0f;
            bool meow = false;
            while (!Arrived(perches[i].position))
            {
                waited += Time.deltaTime;
                if (waited > callEvery && !cat.IsHopping)
                {
                    waited = 0f;
                    cat.PlayAction(meow ? "Meow" : "LookBack");
                    meow = !meow;
                }
                yield return null;
            }

            if (i < pawTrails.Length && pawTrails[i] != null) pawTrails[i].SetActive(false);
            if (i < perches.Length - 1 && Juice.Instance != null) Juice.Instance.Step(perches[i].position);
        }

        zone.Complete();
        yield return new WaitForSeconds(1.5f);
        cat.ResumeFollow();
    }

    bool Arrived(Vector3 perch)
    {
        if (cat.IsHopping || !zone.Player.isGrounded) return false;
        Vector3 d = Juice.Feet(zone.Player) - perch;
        return Mathf.Abs(d.y) < 1.2f && new Vector2(d.x, d.z).magnitude < arriveDistance;
    }
}
