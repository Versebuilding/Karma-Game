using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Karma > Set Up Cat Companion
///
/// One click, safe to re-run. Takes the Meshy cat download and:
///   1. Imports every FBX in the cat folder as Generic animation, naming clips
///      (character.fbx = "Pose" still pose, *_animated_Walking = "Walk", any other
///      *_animated_X.fbx dropped in later = "X"), looping idle/walk/run/trot clips.
///   2. Builds a URP Lit material from the colour + normal maps.
///   3. Builds Assets/Animation/CatCompanion.controller (float "Speed": Idle / Walk / Run; bool "Sitting": Sit).
///   4. Builds Assets/Prefab/CatCompanion.prefab (NavMeshAgent + CatCompanion), scaled to Sammy.
///   5. Places one cat beside the Player in the open scene if there is none yet.
/// Then press Cmd+S to save the scene.
/// </summary>
public static class CatCompanionSetup
{
    const string CatFolder = "Assets/3D/Meshy_AI_Emerald_Gaze_20260306_animated_Walking";
    const string CharacterFbx = CatFolder + "/Meshy_AI_Emerald_Gaze_20260306_character.fbx";
    const string MaterialPath = CatFolder + "/CatCompanion.mat";
    const string ControllerPath = "Assets/Animation/CatCompanion.controller";
    const string PrefabPath = "Assets/Prefab/CatCompanion.prefab";

    // Player's CharacterController stands 6 units tall; a cat reads right at about a third of that.
    const float CatHeight = 1.9f;

    static readonly string[] LoopingWords = { "idle", "walk", "run", "trot", "sit", "breath", "sleep" };

    [MenuItem("Karma/Set Up Cat Companion")]
    public static void SetUp()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Cat setup", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(CharacterFbx))
        {
            EditorUtility.DisplayDialog("Cat setup", "Cat model not found at:\n" + CharacterFbx, "OK");
            return;
        }

        var fbxPaths = Directory.GetFiles(CatFolder, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray();
        foreach (var path in fbxPaths) ConfigureImporter(path);

        var clips = fbxPaths
            .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
            .Where(c => !c.name.StartsWith("__preview__"))
            .GroupBy(c => c.name).Select(g => g.First())
            .ToList();
        Debug.Log("[CatSetup] Clips found: " + string.Join(", ", clips.Select(c => $"{c.name} ({c.length:0.00}s)")));

        var material = BuildMaterial();
        var controller = BuildController(clips);
        var prefab = BuildPrefab(controller, material);
        PlaceInScene(prefab);

        string missing = string.Join(", ", new[] { "Run", "Sit", "Jump" }.Where(n => clips.All(c => c.name != n)));
        Debug.Log($"[CatSetup] Done. Prefab: {PrefabPath}. Missing animations (drop more Meshy exports into the cat folder and re-run): {(missing == "" ? "none" : missing)}");
        EditorUtility.DisplayDialog("Cat setup", "Cat ready with these animations:\n" + string.Join(", ", clips.Select(c => c.name)), "OK");
    }

    // ── 1. Import settings ──────────────────────────────────────

    static void ConfigureImporter(string path)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        if (mi == null) return;

        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.materialImportMode = ModelImporterMaterialImportMode.None; // we assign our own URP material

        string clipName = ClipNameFor(path);
        var source = mi.defaultClipAnimations;
        if (source.Length > 0)
        {
            var clip = source[0];
            clip.name = clipName;
            clip.loopTime = LoopingWords.Any(w => clipName.ToLowerInvariant().Contains(w));
            clip.loopPose = clip.loopTime;
            mi.clipAnimations = new[] { clip };
        }
        mi.SaveAndReimport();
    }

    static string ClipNameFor(string path)
    {
        string file = Path.GetFileNameWithoutExtension(path);
        if (file.EndsWith("_character")) return "Pose"; // still bind pose; used only if no Idle clip exists
        int i = file.IndexOf("_animated_");
        if (i >= 0)
        {
            string raw = file.Substring(i + "_animated_".Length).Replace('_', ' ').Trim();
            if (raw == "Walking") return "Walk"; // Meshy's name; the controller looks for "Walk"
            return string.IsNullOrEmpty(raw) ? "Clip" : char.ToUpperInvariant(raw[0]) + raw.Substring(1).Replace(" ", "");
        }
        return file;
    }

    // ── 2. Material ─────────────────────────────────────────────

    static Material BuildMaterial()
    {
        string baseMap = CatFolder + "/Meshy_AI_Emerald_Gaze_20260306_animated_Walking.png";
        string normalMap = CatFolder + "/Meshy_AI_Emerald_Gaze_20260306_animated_Walking_normal.png";

        var ni = AssetImporter.GetAtPath(normalMap) as TextureImporter;
        if (ni != null && ni.textureType != TextureImporterType.NormalMap)
        {
            ni.textureType = TextureImporterType.NormalMap;
            ni.SaveAndReimport();
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap);
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap);
        if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex; }
        if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ── 3. Animator controller ──────────────────────────────────

    static AnimatorController BuildController(System.Collections.Generic.List<AnimationClip> clips)
    {
        Directory.CreateDirectory("Assets/Animation");
        AssetDatabase.DeleteAsset(ControllerPath); // rebuild cleanly each run
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Sitting", AnimatorControllerParameterType.Bool);
        var sm = ctrl.layers[0].stateMachine;

        AnimationClip Find(string n) => clips.FirstOrDefault(c => c.name == n);
        var idle = sm.AddState("Idle"); idle.motion = Find("Idle") ?? Find("Pose") ?? clips.FirstOrDefault();
        sm.defaultState = idle;

        AnimatorState walk = null, run = null, sit = null;
        if (Find("Walk") != null) { walk = sm.AddState("Walk"); walk.motion = Find("Walk"); }
        if (Find("Run") != null) { run = sm.AddState("Run"); run.motion = Find("Run"); }

        if (Find("Sit") != null)
        {
            sit = sm.AddState("Sit"); sit.motion = Find("Sit");
            var down = idle.AddTransition(sit);
            down.hasExitTime = false; down.duration = 0.4f;
            down.AddCondition(AnimatorConditionMode.If, 0f, "Sitting");
            var up = sit.AddTransition(idle);
            up.hasExitTime = false; up.duration = 0.2f;
            up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sitting");
        }

        // One-off clips (Jump, Meow, LookBack, Paw): CatCompanion.PlayAction(name) starts them,
        // and they hand back on their own when finished, or at once if she starts moving.
        var looped = new[] { "Idle", "Walk", "Run", "Sit", "Pose" };
        foreach (var c in clips.Where(c => !looped.Contains(c.name)))
        {
            var action = sm.AddState(c.name); action.motion = c;
            if (walk != null && c.name != "Jump") Link(action, walk, AnimatorConditionMode.Greater, 0.4f);
            // Paw is animated from the sitting pose, the others from standing.
            var back = action.AddTransition(c.name == "Paw" && sit != null ? sit : idle);
            back.hasExitTime = true; back.exitTime = 0.9f; back.duration = 0.2f;
        }

        if (walk != null)
        {
            Link(idle, walk, AnimatorConditionMode.Greater, 0.4f);
            Link(walk, idle, AnimatorConditionMode.Less, 0.4f);
        }
        if (walk != null && run != null)
        {
            Link(walk, run, AnimatorConditionMode.Greater, CatCompanion.RunAnimationSpeed);
            Link(run, walk, AnimatorConditionMode.Less, CatCompanion.RunAnimationSpeed - 1.5f);
            Link(run, idle, AnimatorConditionMode.Less, 0.4f);
        }
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    static void Link(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float value)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.15f;
        t.AddCondition(mode, value, "Speed");
    }

    // ── 4. Prefab ───────────────────────────────────────────────

    static GameObject BuildPrefab(AnimatorController controller, Material material)
    {
        var root = new GameObject("CatCompanion");
        try
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "CatModel";
            model.transform.SetParent(root.transform, false);

            foreach (var r in model.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();

            // Scale the (centimetre-sized) Meshy model to stand about a third of Sammy's height, feet on the ground.
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (b.size.y > 0.0001f) model.transform.localScale *= CatHeight / b.size.y;
                b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                model.transform.localPosition += Vector3.up * (root.transform.position.y - b.min.y);
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.6f;
            agent.height = CatHeight;
            agent.speed = 7f;
            agent.acceleration = 30f;
            agent.angularSpeed = 540f;
            agent.stoppingDistance = 0.5f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            var cat = root.AddComponent<CatCompanion>();
            cat.animator = animator;

            Directory.CreateDirectory("Assets/Prefab");
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ── 5. Scene placement ──────────────────────────────────────

    static void PlaceInScene(GameObject prefab)
    {
        if (Object.FindFirstObjectByType<CatCompanion>() != null)
        {
            Debug.Log("[CatSetup] A cat is already in the scene; it now uses the rebuilt prefab.");
            return;
        }
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null)
        {
            Debug.LogWarning("[CatSetup] No PlayerController in the open scene. Drag CatCompanion.prefab in by hand.");
            return;
        }

        var cat = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Vector3 spot = player.transform.TransformPoint(new Vector3(-3.5f, 0f, 2f));
        if (NavMesh.SamplePosition(spot, out var hit, 20f, NavMesh.AllAreas)) spot = hit.position;
        cat.transform.position = spot;
        cat.transform.rotation = player.transform.rotation;
        Undo.RegisterCreatedObjectUndo(cat, "Place Cat Companion");
        Selection.activeGameObject = cat;
        EditorSceneManager.MarkSceneDirty(cat.scene);
        Debug.Log("[CatSetup] Cat placed beside the Player. Press Cmd+S to save the scene.");
    }
}
