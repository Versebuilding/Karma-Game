using System.Collections;
using UnityEngine;

/// <summary>
/// Glue for the Ananda tutorial beat:
///
///   Ananda's intro dialogue ends on "go hum with the statue" and sets the
///   flag hum_tutorial_pending → the player hums the statue (HumStatue /
///   HumSessionController) → when the session completes, this director
///   swaps Ananda's dialogue to the post-hum half (quest 2 + blessed
///   offerings) and starts it automatically, so the scene flows:
///   teaching → hum tutorial → quest 2 → bread into the backpack.
///
/// Wired by Karma > Build Hum Statue UI.
/// </summary>
public class AnandaSequenceDirector : MonoBehaviour
{
    [SerializeField] private DialogueNPC anandaNpc;
    [SerializeField] private DialogueSO postHumDialogue;

    private const string PendingFlag = "hum_tutorial_pending";
    private const string DoneFlag = "hum_tutorial_done";

    private void OnEnable() => HumSessionController.OnSessionCompleted += OnHumCompleted;
    private void OnDisable() => HumSessionController.OnSessionCompleted -= OnHumCompleted;

    private void Start()
    {
        // Rejoining after the tutorial already happened (flags persist in
        // the editor session): Ananda speaks the post-hum dialogue, whose
        // nodes are flag-guarded against double rewards.
        var vars = VariableStore.Instance;
        if (vars != null && vars.GetFlag(DoneFlag) && anandaNpc != null && postHumDialogue != null)
            anandaNpc.SetDialogue(postHumDialogue);
    }

    private void OnHumCompleted()
    {
        var vars = VariableStore.Instance;
        if (vars == null || !vars.GetFlag(PendingFlag) || vars.GetFlag(DoneFlag)) return;
        vars.SetFlag(PendingFlag, false);
        vars.SetFlag(DoneFlag, true);
        StartCoroutine(ResumeAnanda());
    }

    private IEnumerator ResumeAnanda()
    {
        // Small beat after the hum screen fades so the handover reads.
        yield return new WaitForSeconds(0.9f);
        if (anandaNpc == null || postHumDialogue == null) yield break;

        anandaNpc.SetDialogue(postHumDialogue);

        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null && DialogueManager.Instance != null
            && !DialogueManager.Instance.IsDialogueActive)
        {
            anandaNpc.Interact(player); // Ananda calls out across the courtyard
        }
    }
}
