using UnityEngine;

/// <summary>
/// Open/close control for the backpack panel. The panel starts CLOSED and
/// toggles with the B key (and Escape closes it). Lives on the Backpack
/// root and toggles its children, so this component keeps running while
/// the panel is hidden.
/// </summary>
public class BackpackToggle : MonoBehaviour
{
    [Tooltip("Key that opens/closes the backpack")]
    [SerializeField] private KeyCode toggleKey = KeyCode.B;

    public GameObject player;

    private MonoBehaviour playerController;
    private MonoBehaviour playerInputHandler;

    private Animator playerAnimator;

    public bool IsOpen { get; private set; }

    private bool controllerWasEnabled;
    private bool inputHandlerWasEnabled;

    private void Start()
    {
        // Find both movement scripts attached to the Player GameObject.
        if (player != null)
        {
            MonoBehaviour[] scripts = player.GetComponents<MonoBehaviour>();

            foreach (MonoBehaviour script in scripts)
            {
                if (script == null)
                    continue;

                if (script.GetType().Name == "PlayerController")
                {
                    playerController = script;
                    controllerWasEnabled = script.enabled;
                }

                if (script.GetType().Name == "PlayerInputHandler")
                {
                    playerInputHandler = script;
                    inputHandlerWasEnabled = script.enabled;
                }
            }

            // Find the Animator attached to the Player or its children.
            playerAnimator = player.GetComponentInChildren<Animator>();
        }

        SetOpen(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            SetOpen(!IsOpen);
        else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            SetOpen(false);
    }

    public void SetOpen(bool open)
    {
        IsOpen = open;

        foreach (Transform child in transform)
            child.gameObject.SetActive(open);

        // Disable both movement scripts while the inventory is open.
        // Restore their original enabled states when the inventory closes.
        if (playerController != null)
        {
            playerController.enabled = open ? false : controllerWasEnabled;
        }

        if (playerInputHandler != null)
        {
            playerInputHandler.enabled = open ? false : inputHandlerWasEnabled;
        }

        // Reset movement animation parameters so the player returns to idle.
        if (playerAnimator != null && open)
        {
            foreach (AnimatorControllerParameter parameter in playerAnimator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Float)
                {
                    playerAnimator.SetFloat(parameter.name, 0f);
                }
                else if (parameter.type == AnimatorControllerParameterType.Bool)
                {
                    playerAnimator.SetBool(parameter.name, false);
                }
            }
        }
    }
}

