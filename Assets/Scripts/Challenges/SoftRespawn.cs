using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Quick fade, move Sammy to the last checkpoint, fade back. No death screen.
/// Builds itself the first time it is needed: SoftRespawn.Send(player);
/// </summary>
public class SoftRespawn : MonoBehaviour
{
    const float FadeOut = 0.2f, Hold = 0.1f, FadeIn = 0.35f;

    static SoftRespawn instance;
    Image veil;
    bool busy;

    public static void Send(PlayerController player, Action onMoved = null)
    {
        if (player == null) return;
        if (Checkpoint.Current == null)
        {
            Debug.LogWarning("[Challenge] No checkpoint reached yet, so Sammy stays put.");
            return;
        }
        if (instance == null) instance = new GameObject("SoftRespawn").AddComponent<SoftRespawn>();
        if (!instance.busy) instance.StartCoroutine(instance.Run(player, Checkpoint.Current, onMoved));
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var go = new GameObject("Veil", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        veil = go.AddComponent<Image>();
        veil.raycastTarget = false;
        veil.rectTransform.anchorMin = Vector2.zero;
        veil.rectTransform.anchorMax = Vector2.one;
        veil.rectTransform.offsetMin = veil.rectTransform.offsetMax = Vector2.zero;
        SetVeil(0f);
    }

    void SetVeil(float alpha)
    {
        veil.color = new Color(1f, 0.95f, 0.86f, alpha); // warm cream, gentler than black
        veil.enabled = alpha > 0f;
    }

    IEnumerator Run(PlayerController player, Checkpoint to, Action onMoved)
    {
        busy = true;
        bool hadInput = player.input.enabled;
        player.input.enabled = false;

        yield return Fade(0f, 1f, FadeOut);
        if (player != null && to != null) Place(player, to.transform);
        onMoved?.Invoke();
        yield return new WaitForSecondsRealtime(Hold);

        if (player != null && hadInput) player.input.enabled = true;
        yield return Fade(1f, 0f, FadeIn);
        busy = false;
    }

    static void Place(PlayerController player, Transform to)
    {
        var cc = player.controller;
        // Sammy's pivot is at the middle of the capsule; put the feet on the checkpoint.
        float feetToPivot = cc.height * 0.5f - cc.center.y + cc.skinWidth;

        cc.enabled = false; // a CharacterController ignores direct moves while enabled
        player.transform.SetPositionAndRotation(to.position + Vector3.up * feetToPivot,
                                                Quaternion.Euler(0f, to.eulerAngles.y, 0f));
        cc.enabled = true;
        player.velocity = Vector3.zero;
        if (player.carriedObject == null) player.stateMachine.SetState<GroundedState>();
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetVeil(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetVeil(to);
    }
}
