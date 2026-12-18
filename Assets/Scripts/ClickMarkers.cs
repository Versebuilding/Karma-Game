using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ClickMarkers : MonoBehaviour, IPointerClickHandler
{
    public Camera minimapCamera;

    public Image textholder1;
    public Image textholder2;

    public GameObject oldmanmarker;
    public GameObject anandamarker;

    private RectTransform minimapRect;

    private void Awake()
    {
        minimapRect = GetComponent<RectTransform>();
    }

    private void Start()
    {
        // Hide all descriptions when the game starts.
        textholder1.gameObject.SetActive(false);
        textholder2.gameObject.SetActive(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Only respond to left clicks.
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        // Convert screen click position into local UI coordinates.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(minimapRect, eventData.position, eventData.pressEventCamera, out Vector2 localClick))
        {
            return;
        }

        // Normalize coordinates to viewport range (0 to 1).
        Rect rect = minimapRect.rect;

        float normalizedX = (localClick.x - rect.x) / rect.width;
        float normalizedY = (localClick.y - rect.y) / rect.height;

        // Cast a ray from the minimap camera.
        Ray ray = minimapCamera.ViewportPointToRay(new Vector3(normalizedX, normalizedY, 0f));

        // Check whether the ray hits a marker.
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            // Hide all descriptions before showing the selected one.
            textholder1.gameObject.SetActive(false);
            textholder2.gameObject.SetActive(false);

            // Show the description belonging to the clicked marker.
            if (hit.collider.CompareTag("OldMan"))
            {
                textholder1.gameObject.SetActive(true);
                minimapCamera.transform.position = new Vector3(oldmanmarker.transform.position.x, minimapCamera.transform.position.y, oldmanmarker.transform.position.z);
            }
            else if (hit.collider.CompareTag("Ananda"))
            {
                textholder2.gameObject.SetActive(true);
                minimapCamera.transform.position = new Vector3(anandamarker.transform.position.x, minimapCamera.transform.position.y, anandamarker.transform.position.z);
            }
        }
    }
}
