using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>A gate that slides out of the way (into the ground by default) when opened.</summary>
public class ChallengeGate : MonoBehaviour
{
    [Tooltip("How far it moves when open, in world units.")]
    public Vector3 openOffset = new Vector3(0f, -12f, 0f);
    public float seconds = 1.6f;

    Vector3 closedAt;
    Coroutine moving;

    void Awake() => closedAt = transform.position;

    public void Open() => MoveTo(closedAt + openOffset, false);
    public void Close() => MoveTo(closedAt, true);

    void MoveTo(Vector3 target, bool blocksNavMesh)
    {
        if (TryGetComponent(out NavMeshObstacle obstacle)) obstacle.enabled = blocksNavMesh;
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(Slide(target));
    }

    IEnumerator Slide(Vector3 target)
    {
        Vector3 from = transform.position;
        CameraFraming.Shake(0.12f, seconds);
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            transform.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        transform.position = target;
        moving = null;
    }
}
