using UnityEngine;
using UnityEngine.UI;

public class MapScroll : MonoBehaviour
{
    //Rounded image created by material
    public Camera mapCamera;
    public float mapsize = 100f;
    public float scrollSpeed = 20f;
    public float cameraHeight = 100f;

    public Image textholder1;
    public Image textholder2;

    public GameObject playermarker;
    public GameObject oldmanmarker;
    public GameObject anandamarker;

    public GameObject inventory;
    public GameObject oldman;
    public GameObject ananda;

    public Transform player;

    public float minX = -100f;
    public float maxX = 100f;
    public float minZ = -100f;
    public float maxZ = 100f;

    // Keep all map markers at the same height.
    public float markerHeight = 5f;

    void Start()
    {
        // Set up the map camera.
        mapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        mapCamera.fieldOfView = 60f;

        mapCamera.transform.position = new Vector3(player.position.x, cameraHeight, player.position.z);

        // Show all map markers.
        playermarker.SetActive(true);
        oldmanmarker.SetActive(true);
        anandamarker.SetActive(true);

        // Place markers at their corresponding world positions.
        oldmanmarker.transform.position = new Vector3(oldman.transform.position.x, markerHeight, oldman.transform.position.z);

        anandamarker.transform.position = new Vector3(ananda.transform.position.x-7.22f, markerHeight, ananda.transform.position.z);

    }

    void Update()
    {
        ScrollMap();
    }

    void LateUpdate()
    {
        // Player marker follows the player's location.
        playermarker.transform.position = new Vector3(player.position.x, markerHeight, player.position.z);
    }

    void ScrollMap()
    {
        float horizontal = 0f;
        float vertical = 0f;

        if (Input.GetKey(KeyCode.LeftArrow))
        {
            horizontal = -1f;
        }

        if (Input.GetKey(KeyCode.RightArrow))
        {
            horizontal = 1f;
        }

        if (Input.GetKey(KeyCode.DownArrow))
        {
            vertical = -1f;
        }

        if (Input.GetKey(KeyCode.UpArrow))
        {
            vertical = 1f;
        }

        if (horizontal != 0f || vertical != 0f)
        {
            textholder1.gameObject.SetActive(false);
            textholder2.gameObject.SetActive(false);
        }

        Vector3 movement = new Vector3(horizontal, 0f, vertical).normalized;

        // Move the map camera.
        mapCamera.transform.position += movement * scrollSpeed * Time.deltaTime;

        // Prevent the camera from moving outside the map borders.
        Vector3 cameraPosition = mapCamera.transform.position;

        cameraPosition.x = Mathf.Clamp(cameraPosition.x, minX, maxX);
        cameraPosition.z = Mathf.Clamp(cameraPosition.z, minZ, maxZ);

        mapCamera.transform.position = cameraPosition;
    }
}






