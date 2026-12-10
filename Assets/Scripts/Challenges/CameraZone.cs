using UnityEngine;

/// <summary>
/// While Sammy is inside, the camera eases to this framing, then back on the way out.
/// Position is relative to Sammy (normal is 0, 5.5, -10 with a 5 degree tilt).
/// It still turns with Sammy, because the controls follow the camera.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class CameraZone : MonoBehaviour
{
    public Vector3 cameraOffset = new Vector3(0f, 8f, -14f);
    [Range(-20f, 60f)] public float tilt = 14f;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out PlayerController _)) CameraFraming.Enter(this);
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out PlayerController _)) CameraFraming.Leave(this);
    }

    void OnDisable() => CameraFraming.Leave(this);
}
