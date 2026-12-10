using UnityEngine;

/// <summary>Trigger under a pit: falling in sends Sammy back to the last checkpoint.</summary>
[RequireComponent(typeof(BoxCollider))]
public class FallZone : MonoBehaviour
{
    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out PlayerController player)) SoftRespawn.Send(player);
    }
}
