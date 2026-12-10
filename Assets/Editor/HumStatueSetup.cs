using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Karma > Build Hum Statue UI
///
/// Run in EDIT MODE with the target chapter scene open, then SAVE (Cmd+S).
/// Builds the fullscreen hum statue screen:
///   HumCanvas (overlay, sort 15 — always active, hosts the controller)
///     └── HumScreen (CanvasGroup — hidden until a session starts)
///         ├── DarkOverlay (fullscreen black, 80% during session)
///         ├── Hum (colleague's prefab; Hud_Controller swapped for HumStatueUI)
///         ├── HoldRing (circular hold progress, re-parented to stars at runtime)
///         └── InstructionText (bottom-center cue text)
/// plus a HumMicInput singleton, and HumStatue on the "gargoyle statue".
/// </summary>
public static class HumStatueSetup
{
    [MenuItem("Karma/Reset Hum Sessions Today")]
    public static void ResetHumSessions()
    {
        PlayerPrefs.DeleteKey("hum_sessions_done");
        PlayerPrefs.DeleteKey("hum_sessions_date");
        PlayerPrefs.Save();
        Debug.Log("[Hum] Daily session counter reset to 0/3 (easiest difficulty).");
    }

    [MenuItem("Karma/Forget My Hum Voice")]
    public static void ForgetHumVoice()
    {
        HumVoiceProfile.Clear();
        Debug.Log("[Hum] Saved voice range cleared — the next 'Me' session runs the warm-up again.");
    }

    [MenuItem("Karma/Build Hum Statue UI")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hum Statue", "Run this in Edit Mode (not Play Mode), then save the scene.", "OK");
            return;
        }

        // ── Canvas root (always active; hosts HumSessionController) ─
        var canvasGo = GameObject.Find("HumCanvas");
        if (canvasGo == null)
        {
            canvasGo = new GameObject("HumCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15; // above HUD (5) and dialogue (10)
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
        }

        // ── HumScreen child panel (this is what fades/toggles) ──────
        var screenGo = FindOrCreateChild(canvasGo.transform, "HumScreen");
        Stretch((RectTransform)screenGo.transform);
        var group = screenGo.GetComponent<CanvasGroup>();
        if (group == null) group = screenGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // ── Dark overlay ────────────────────────────────────────────
        var overlay = FindOrCreateChild(screenGo.transform, "DarkOverlay");
        var overlayImg = overlay.GetComponent<Image>();
        if (overlayImg == null) overlayImg = overlay.AddComponent<Image>();
        overlayImg.color = new Color(0f, 0f, 0f, 0f);
        Stretch((RectTransform)overlay.transform);

        // ── Hum statue prefab ───────────────────────────────────────
        var humPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Art/Prefab/Hum.prefab");
        if (humPrefab == null)
        {
            EditorUtility.DisplayDialog("Hum Statue", "Assets/UI/Art/Prefab/Hum.prefab not found.", "OK");
            return;
        }
        var humGo = screenGo.transform.Find("Hum")?.gameObject;
        if (humGo == null)
        {
            humGo = (GameObject)PrefabUtility.InstantiatePrefab(humPrefab, screenGo.transform);
            humGo.name = "Hum";
            // Unpack so we can remove the prefab's test controller.
            PrefabUtility.UnpackPrefabInstance(humGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var humRt = (RectTransform)humGo.transform;
            humRt.anchorMin = humRt.anchorMax = new Vector2(0.5f, 0.5f);
            humRt.anchoredPosition = Vector2.zero;
        }
        // Statue fills the screen: measure the ACTUAL rendered bounds of
        // all its children (the art can be smaller than the root rect) and
        // scale so it spans the full 1080-unit reference height.
        var humRect = (RectTransform)humGo.transform;
        humGo.transform.localScale = Vector3.one;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(humRect, humRect);
        foreach (var child in humGo.GetComponentsInChildren<RectTransform>(true))
            bounds.Encapsulate(RectTransformUtility.CalculateRelativeRectTransformBounds(humRect, child));
        float h = Mathf.Max(1f, bounds.size.y);
        float scale = Mathf.Clamp(1080f * 1.7f / h, 0.2f, 8f);
        humGo.transform.localScale = Vector3.one * scale;

        // Swap the test controller for the real view.
        var testCtrl = humGo.GetComponent<Hud_Controller>();
        if (testCtrl != null) Object.DestroyImmediate(testCtrl);

        var statueUI = humGo.GetComponent<HumStatueUI>();
        if (statueUI == null) statueUI = humGo.AddComponent<HumStatueUI>();
        var red = humGo.transform.Find("Red (1)")?.gameObject;
        var blue = humGo.transform.Find("Blue (1)")?.gameObject;
        var purple = humGo.transform.Find("Purple (1)")?.gameObject;
        if (red == null || blue == null || purple == null)
        {
            EditorUtility.DisplayDialog("Hum Statue",
                "Couldn't find orb children 'Red (1)' / 'Blue (1)' / 'Purple (1)' under the Hum object.", "OK");
            return;
        }
        // Session order = rising pitch: Red (low), Blue (mid), Purple (high).
        statueUI.EditorSetOrbs(new[] { red, blue, purple });

        // ── Key & slot art ──────────────────────────────────────────
        var keySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_key.png");
        var keyLitSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_key_lit.png");
        var slotEmpty = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_slot_empty.png");
        var slotNear = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_slot_near.png");
        var slotLocked = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_slot_locked.png");
        var burstRing = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_burst_ring.png");

        var statueSo = new SerializedObject(statueUI);
        statueSo.FindProperty("slotEmptySprite").objectReferenceValue = slotEmpty;
        statueSo.FindProperty("slotNearSprite").objectReferenceValue = slotNear;
        statueSo.FindProperty("slotLockedSprite").objectReferenceValue = slotLocked;
        statueSo.ApplyModifiedPropertiesWithoutUndo();

        // ── Pitch meter (liquid column connecting the orbs) ─────────
        var meterGo = screenGo.transform.Find("PitchMeter")?.gameObject;
        if (meterGo != null) Object.DestroyImmediate(meterGo); // rebuild fresh
        meterGo = null;
        {
            meterGo = new GameObject("PitchMeter", typeof(RectTransform));
            meterGo.transform.SetParent(screenGo.transform, false);
            ((RectTransform)meterGo.transform).sizeDelta = new Vector2(28, 600);

            // No visible track: the glowing star alone is the indicator,
            // riding up and down the invisible rail with the player's pitch.
            var beadGo = new GameObject("SurfaceBead", typeof(RectTransform));
            beadGo.transform.SetParent(meterGo.transform, false);
            var beadRt = (RectTransform)beadGo.transform;
            beadRt.anchorMin = beadRt.anchorMax = new Vector2(0.5f, 0f);
            beadRt.sizeDelta = new Vector2(100, 100);
            var beadImg = beadGo.AddComponent<Image>();
            beadImg.sprite = keySprite != null ? keySprite
                : AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Resources/sparkle_star.png");
            beadImg.preserveAspect = true;
            beadImg.raycastTarget = false;

            var meter = meterGo.AddComponent<HumPitchMeter>();
            meter.EditorWire(null, beadImg, (RectTransform)meterGo.transform, keySprite, keyLitSprite);
        }
        var meterComp = meterGo.GetComponent<HumPitchMeter>();
        meterGo.SetActive(false); // controller shows it per session

        // ── Hold ring ───────────────────────────────────────────────
        var ringGo = screenGo.transform.Find("HoldRing")?.gameObject;
        if (ringGo == null)
        {
            ringGo = new GameObject("HoldRing", typeof(RectTransform));
            ringGo.transform.SetParent(screenGo.transform, false);
            ((RectTransform)ringGo.transform).sizeDelta = new Vector2(150, 150);
        }
        var ring = ringGo.GetComponent<HumHoldRing>();
        if (ring == null) ring = ringGo.AddComponent<HumHoldRing>();
        ringGo.SetActive(false);

        // ── Instruction text ────────────────────────────────────────
        var textGo = FindOrCreateChild(screenGo.transform, "InstructionText");
        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        if (tmp == null) tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.fontSize = 40;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.93f, 0.72f, 1f); // warm candlelight gold
        var cueFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Oswald Bold SDF.asset");
        if (cueFont != null) tmp.font = cueFont;
        tmp.characterSpacing = 3f;
        tmp.fontStyle = FontStyles.SmallCaps;
        tmp.outlineWidth = 0.18f;
        tmp.outlineColor = new Color32(40, 22, 8, 255);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = new Vector2(0.5f, 0f);
        trt.anchorMax = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0, 110);
        trt.sizeDelta = new Vector2(1200, 80);

        // ── Audio-reactive wave backdrop + floating motes ───────────
        // Both sit just above the dark overlay, BEHIND the statue.
        {
            var waveGo = FindOrCreateChild(screenGo.transform, "WaveBackdrop");
            var waveRt = (RectTransform)waveGo.transform;
            waveRt.anchorMin = Vector2.zero; waveRt.anchorMax = Vector2.one;
            waveRt.offsetMin = waveRt.offsetMax = Vector2.zero;
            var waveImg = waveGo.GetComponent<Image>();
            if (waveImg == null) waveImg = waveGo.AddComponent<Image>();
            waveImg.raycastTarget = false;
            var waveMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/Hum/HumWaves.mat");
            if (waveMat == null)
            {
                var shader = Shader.Find("Karma/UI/HumWaves");
                if (shader != null)
                {
                    waveMat = new Material(shader);
                    AssetDatabase.CreateAsset(waveMat, "Assets/UI/Hum/HumWaves.mat");
                }
            }
            waveImg.material = waveMat;
            var backdrop = waveGo.GetComponent<HumWaveBackdrop>();
            if (backdrop == null) backdrop = waveGo.AddComponent<HumWaveBackdrop>();
            backdrop.EditorWire(meterComp);
            waveGo.transform.SetSiblingIndex(1); // right after DarkOverlay

            var motesGo = FindOrCreateChild(screenGo.transform, "Motes");
            var motesRt = (RectTransform)motesGo.transform;
            motesRt.anchorMin = Vector2.zero; motesRt.anchorMax = Vector2.one;
            motesRt.offsetMin = motesRt.offsetMax = Vector2.zero;
            var motes = motesGo.GetComponent<HumAmbientMotes>();
            if (motes == null) motes = motesGo.AddComponent<HumAmbientMotes>();
            motes.EditorWire(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Resources/sparkle_star.png"));
            motesGo.transform.SetSiblingIndex(2);

            // Butterflies + falling leaves (skips whatever art isn't there yet).
            var critGo = FindOrCreateChild(screenGo.transform, "Critters");
            var critRt = (RectTransform)critGo.transform;
            critRt.anchorMin = Vector2.zero; critRt.anchorMax = Vector2.one;
            critRt.offsetMin = critRt.offsetMax = Vector2.zero;
            var crit = critGo.GetComponent<HumAmbientCritters>();
            if (crit == null) crit = critGo.AddComponent<HumAmbientCritters>();
            var leafList = new List<Sprite>();
            foreach (var p in new[] { "Assets/UI/Hum/hum_leaf1.png", "Assets/UI/Hum/hum_leaf2.png", "Assets/UI/Hum/hum_leaf3.png" })
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (s != null) leafList.Add(s);
            }
            crit.EditorWire(
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Hum/hum_butterfly.png"),
                leafList.ToArray());
            critGo.transform.SetSiblingIndex(3);
        }

        // ── Session counter ("Sessions today 1/3", top center) ──────
        var counterGo = FindOrCreateChild(screenGo.transform, "SessionCounterText");
        var counterTmp = counterGo.GetComponent<TextMeshProUGUI>();
        if (counterTmp == null) counterTmp = counterGo.AddComponent<TextMeshProUGUI>();
        counterTmp.fontSize = 30;
        counterTmp.alignment = TextAlignmentOptions.Center;
        counterTmp.color = new Color(1f, 0.93f, 0.72f, 0.95f);
        var counterFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Oswald Bold SDF.asset");
        if (counterFont != null) counterTmp.font = counterFont;
        counterTmp.characterSpacing = 3f;
        counterTmp.fontStyle = FontStyles.SmallCaps;
        var counterRt = (RectTransform)counterGo.transform;
        counterRt.anchorMin = counterRt.anchorMax = new Vector2(0.5f, 1f);
        counterRt.anchoredPosition = new Vector2(0, -60);
        counterRt.sizeDelta = new Vector2(700, 50);

        // ── Audio ───────────────────────────────────────────────────
        var sfx = canvasGo.GetComponent<AudioSource>();
        if (sfx == null) sfx = canvasGo.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        var stepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/hum_sheen.mp3");
        if (stepClip == null) stepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/hum_step.wav");
        // Celebration fanfare for a finished sequence (big), fallbacks after.
        var completeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/chapter_complete.mp3");
        if (completeClip == null) completeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bonus.mp3");
        if (completeClip == null) completeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/piece_unlock.mp3");

        // ── Mic input singleton ─────────────────────────────────────
        if (Object.FindFirstObjectByType<HumMicInput>(FindObjectsInactive.Include) == null)
            new GameObject("HumMicInput").AddComponent<HumMicInput>();

        // ── Session controller (on the always-active canvas root) ──
        var session = canvasGo.GetComponent<HumSessionController>();
        if (session == null) session = canvasGo.AddComponent<HumSessionController>();
        var so = new SerializedObject(session);
        so.FindProperty("rootGroup").objectReferenceValue = group;
        so.FindProperty("darkOverlay").objectReferenceValue = overlayImg;
        so.FindProperty("statueUI").objectReferenceValue = statueUI;
        so.FindProperty("holdRing").objectReferenceValue = ring;
        so.FindProperty("pitchMeter").objectReferenceValue = meterComp;
        so.FindProperty("instructionText").objectReferenceValue = tmp;
        so.FindProperty("sfxSource").objectReferenceValue = sfx;
        so.FindProperty("stepClip").objectReferenceValue = stepClip;
        so.FindProperty("completeClip").objectReferenceValue = completeClip;
        so.FindProperty("keySprite").objectReferenceValue = keySprite;
        so.FindProperty("burstRingSprite").objectReferenceValue = burstRing;
        // Tuning: shorter breathers (stamped here because the scene's
        // serialized values override the script defaults).
        so.FindProperty("breathOutSeconds").floatValue = 2.0f;
        so.FindProperty("lightsOffSeconds").floatValue = 0.8f;
        so.FindProperty("sequenceLength").intValue = 5;
        so.FindProperty("sessionCounterText").objectReferenceValue = counterTmp;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ── Statue in the world ─────────────────────────────────────
        var statueObj = GameObject.Find("gargoyle statue");
        string statueMsg;
        if (statueObj != null)
        {
            if (statueObj.GetComponent<HumStatue>() == null)
            {
                var hs = statueObj.AddComponent<HumStatue>();
                var promptSo = new SerializedObject(hs);
                promptSo.FindProperty("prompt").stringValue = "Hum";
                promptSo.ApplyModifiedPropertiesWithoutUndo();
            }
            if (statueObj.GetComponent<Collider>() == null)
            {
                var box = statueObj.AddComponent<BoxCollider>();
                box.size = new Vector3(2f, 4f, 2f);
                box.center = new Vector3(0f, 2f, 0f);
            }
            statueMsg = "HumStatue attached to 'gargoyle statue'.";

            // Daily-session hearts floating above the garden statue.
            var hearts = statueObj.GetComponent<HumStatueHearts>();
            if (hearts == null) hearts = statueObj.AddComponent<HumStatueHearts>();
            hearts.EditorWire(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Heart/heart.png"));
        }
        else
        {
            statueMsg = "No 'gargoyle statue' found — add the HumStatue component to any statue object manually.";
        }

        // ── Ghost barriers ──────────────────────────────────────────
        // Carving NavMeshObstacles makes the wandering ghosts path AROUND
        // the statue, the NPCs, and the player instead of drifting through
        // them mid-conversation or mid-hum.
        int barriers = 0;
        foreach (var name in new[] { "gargoyle statue", "NPC1_Oldman", "Ananda", "Player" })
        {
            var obj = GameObject.Find(name);
            if (obj == null) continue;
            var obstacle = obj.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (obstacle == null)
                obstacle = obj.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            // Sizes are in world units, so divide out the object's scale.
            Vector3 sc = obj.transform.lossyScale;
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
            obstacle.radius = (name == "gargoyle statue" ? 3f : 1.5f) / Mathf.Max(sc.x, sc.z);
            obstacle.height = 4f / sc.y;
            obstacle.center = new Vector3(0f, 2f / sc.y, 0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = name != "Player"; // player moves
            EditorUtility.SetDirty(obstacle);
            Debug.Log($"[Hum] Keep-out circle '{name}': {obstacle.radius * Mathf.Max(sc.x, sc.z):F1} units radius.");
            barriers++;
        }

        // ── Ananda sequence director (hum tutorial → post-hum dialogue) ─
        string directorMsg;
        {
            var anandaGo = GameObject.Find("Ananda");
            var anandaNpc = anandaGo != null ? anandaGo.GetComponent<DialogueNPC>() : null;
            var postHum = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Data/Dialogues/Ananda_PostHum.asset");
            if (anandaNpc != null && postHum != null)
            {
                var dirGo = GameObject.Find("AnandaSequenceDirector")
                            ?? new GameObject("AnandaSequenceDirector");
                var director = dirGo.GetComponent<AnandaSequenceDirector>()
                               ?? dirGo.AddComponent<AnandaSequenceDirector>();
                var dso = new SerializedObject(director);
                dso.FindProperty("anandaNpc").objectReferenceValue = anandaNpc;
                dso.FindProperty("postHumDialogue").objectReferenceValue = postHum;
                dso.ApplyModifiedPropertiesWithoutUndo();
                directorMsg = "Ananda sequence director wired.";
            }
            else directorMsg = "Ananda director NOT wired (missing Ananda DialogueNPC or Ananda_PostHum asset).";
        }

        // ── Backpack item display ───────────────────────────────────
        // Lives on the backpack UI's always-active canvas root so pickups
        // register even while the panel is closed.
        string backpackMsg = "Backpack binder: Backpack_UI not found.";
        {
            var bp = FindInactiveByName("Backpack_UI");
            if (bp != null)
            {
                var canvasRoot = bp.GetComponentInParent<Canvas>(true);
                var host = canvasRoot != null ? canvasRoot.gameObject : bp.gameObject;
                if (host.GetComponent<BackpackItemsUI>() == null)
                    host.AddComponent<BackpackItemsUI>();
                backpackMsg = $"Backpack item binder on '{host.name}'.";
            }
        }

        // ── Fall-through blockers ───────────────────────────────────
        // The temple grounds and the long bridge have render meshes with
        // no colliders, so the player can drop through. Give every
        // collider-less MeshRenderer under "Bridge", and within 30 m of
        // Ananda (the temple area), a MeshCollider.
        int blockers = 0;
        {
            void AddMeshColliders(IEnumerable<MeshRenderer> renderers)
            {
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    var go = r.gameObject;
                    if (go.GetComponent<Collider>() != null) continue;
                    var mf = go.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    blockers++;
                }
            }

            var bridge = GameObject.Find("Bridge");
            if (bridge != null)
                AddMeshColliders(bridge.GetComponentsInChildren<MeshRenderer>(true));

            var ananda = GameObject.Find("Ananda");
            if (ananda != null)
            {
                Vector3 p = ananda.transform.position;
                var near = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Where(r =>
                    {
                        Vector3 d = r.bounds.center - p;
                        d.y = 0f;
                        return d.magnitude < 30f;
                    });
                AddMeshColliders(near);
            }
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        EditorUtility.DisplayDialog("Hum Statue",
            $"Hum statue UI built.\n{statueMsg}\nGhost barriers added: {barriers}.\n{directorMsg}\n{backpackMsg}\nFall-through blockers (MeshColliders) added: {blockers}.\n\nNow SAVE THE SCENE (Cmd+S).", "OK");
    }

    /// <summary>GameObject.Find skips inactive objects; this doesn't.</summary>
    private static GameObject FindInactiveByName(string name)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) return t.gameObject;
        return null;
    }

    private static GameObject FindOrCreateChild(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) return t.gameObject;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchRT(RectTransform rt) => Stretch(rt);

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
