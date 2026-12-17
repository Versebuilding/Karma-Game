using UnityEngine;

/// <summary>
/// Walk through it and this becomes the place Sammy returns to.
/// Put the object on the ground, its blue arrow facing the way Sammy should look.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    /// <summary>The last checkpoint Sammy passed, or null.</summary>
    public static Checkpoint Current { get; private set; }

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (Current == this || !other.TryGetComponent(out PlayerController _)) return;
        Current = this;
        Debug.Log($"[Challenge] Checkpoint: {name}");
    }

    /// <summary>Make this the place Sammy returns to, without walking through it.</summary>
    public void MakeCurrent() => Current = this;

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, 0.5f);
        Gizmos.DrawRay(transform.position, transform.forward * 2f);
    }
}
