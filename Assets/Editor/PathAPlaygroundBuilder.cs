using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Karma > Build Path A Playground   (safe to re-run; replaces only its own scene)
///
/// A test scene made of plain blocks: A1 "Follow the Cat", then a pit to test the soft
/// respawn. Sizes come from Sammy's real jump: about 3.6 units up for a single jump and
/// 6 for a double, crossing gaps of about 4.
/// </summary>
public static class PathAPlaygroundBuilder
{
    const string ScenePath = "Assets/Scenes/PathA_Playground.unity";
    const string DataFolder = "Assets/Scenes/PathA_Playground";
    const string Fx = "Assets/Art/PathA/";

    [MenuItem("Karma/Build Path A Playground")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Path A Playground", "Press Stop first, then run this again.", "OK");
            return;
        }
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Player.prefab");
        var catPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/CatCompanion.prefab");
        if (playerPrefab == null || catPrefab == null)
        {
            EditorUtility.DisplayDialog("Path A Playground", "Player.prefab or CatCompanion.prefab is missing.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var grass = Colour("Ground", new Color(0.55f, 0.68f, 0.5f));
        var wood = Colour("Perch", new Color(0.8f, 0.58f, 0.4f));
        var stone = Colour("Wall", new Color(0.62f, 0.6f, 0.7f));
        var gold = Colour("Gate", new Color(0.93f, 0.72f, 0.32f));

        // ── World (baked into the NavMesh) ──
        var world = new GameObject("World").transform;
        Block("Ground", world, new Vector3(0, -2, 32), new Vector3(36, 4, 104), grass);      // z -20 → 84
        Block("Ground_AfterPit", world, new Vector3(0, -2, 103), new Vector3(36, 4, 26), grass); // z 90 → 116
        Block("Wall_Left", world, new Vector3(-18.5f, 3, 48), new Vector3(1, 10, 136), stone);
        Block("Wall_Right", world, new Vector3(18.5f, 3, 48), new Vector3(1, 10, 136), stone);
        Block("Wall_Back", world, new Vector3(0, 3, -20.5f), new Vector3(38, 10, 1), stone);
        Block("Wall_End", world, new Vector3(0, 3, 116.5f), new Vector3(38, 10, 1), stone);
        Block("GateWall_Left", world, new Vector3(-11.5f, 6, 72), new Vector3(13, 12, 2), stone);
        Block("GateWall_Right", world, new Vector3(11.5f, 6, 72), new Vector3(13, 12, 2), stone);
        foreach (float x in new[] { -18.5f, 18.5f }) // invisible, so a high jump cannot leave the level
        {
            var barrier = new GameObject("Barrier").AddComponent<BoxCollider>();
            barrier.transform.SetParent(world);
            barrier.transform.position = new Vector3(x, 25, 48);
            barrier.size = new Vector3(1, 40, 136);
        }

        // ── A1 Follow the Cat ──
        var a1 = new GameObject("Pocket_A1_FollowTheCat").transform;
        var geometry = Group("Geometry", a1);
        var logic = Group("Logic", a1);
        var perches = new[]
        {
            Perch("Perch1_Bench",    geometry, new Vector3( 0, 1.6f, 14), new Vector2(7, 6), wood),
            Perch("Perch2_LampPost", geometry, new Vector3( 5, 4.2f, 23), new Vector2(7, 6), wood),
            Perch("Perch3_LowRoof",  geometry, new Vector3(-1, 6.8f, 32), new Vector2(8, 6), wood),
            Perch("Perch4_HighRoof", geometry, new Vector3( 2, 10.4f, 41), new Vector2(8, 6), wood), // needs the double jump
            Perch("Perch5_Wall",     geometry, new Vector3( 0, 8.5f, 51), new Vector2(10, 7), wood),
        };

        // The world is baked before the gate exists, so the doorway stays walkable.
        var surface = world.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        string navPath = DataFolder + "/NavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);

        var gateBlock = Block("Gate", a1, new Vector3(0, 6, 72), new Vector3(10, 12, 1), gold);
        GameObjectUtility.SetStaticEditorFlags(gateBlock, 0); // it moves
        var gate = gateBlock.AddComponent<ChallengeGate>();
        gate.openOffset = new Vector3(0, -12.2f, 0);
        var closed = gateBlock.AddComponent<NavMeshObstacle>(); // keeps the cat on this side until it opens
        closed.carving = true;

        var zone = Trigger<ChallengeZone>("Start_FollowTheCat", logic, new Vector3(0, 5, 2), new Vector3(36, 12, 4));
        zone.exitGate = gate;
        var route = zone.gameObject.AddComponent<CatPerchRoute>();
        route.perches = perches;
        route.pawTrails = PawTrails(logic, perches);

        Trigger<Checkpoint>("Checkpoint_A1", logic, new Vector3(0, 0, -4), new Vector3(36, 12, 4));
        var cam = Trigger<CameraZone>("Camera_A1", logic, new Vector3(0, 12, 31), new Vector3(36, 30, 50));
        cam.cameraOffset = new Vector3(0, 8, -15);
        cam.tilt = 13f;

        // ── Pit: tests the checkpoint and fade ──
        var pit = new GameObject("Pocket_PitTest").transform;
        Trigger<Checkpoint>("Checkpoint_Pit", pit, new Vector3(0, 0, 78), new Vector3(36, 12, 4));
        Trigger<FallZone>("Fall", pit, new Vector3(0, -14, 87), new Vector3(60, 8, 30));
        var link = new GameObject("CatJumpLink").AddComponent<NavMeshLink>(); // lets the cat cross the pit
        link.transform.SetParent(pit);
        link.startPoint = new Vector3(0, 0, 82.5f);
        link.endPoint = new Vector3(0, 0, 91.5f);
        link.width = 24;

        // ── Sammy, camera, cat ──
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.transform.SetPositionAndRotation(new Vector3(0, 3.5f, -8), Quaternion.identity);
        CopyFromChapter1(player);

        var rig = new GameObject("CameraRig").AddComponent<ThirdPersonCamera>();
        rig.player = player.transform;
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.transform.SetParent(rig.transform, false);
        camera.transform.localPosition = new Vector3(0, 5.5f, -10);
        camera.transform.localRotation = Quaternion.Euler(5, 0, 0);
        camera.fieldOfView = 72;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.96f, 0.78f, 0.72f);
        player.GetComponent<PlayerController>().cameraTransform = camera.transform;

        var cat = (GameObject)PrefabUtility.InstantiatePrefab(catPrefab);
        cat.transform.position = new Vector3(-3.5f, 0, -6);

        // ── Light and effects ──
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.82f);
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft; // soft shadows help judge the jumps
        sun.transform.rotation = Quaternion.Euler(55, -30, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.56f, 0.62f);

        var juice = new GameObject("Juice").AddComponent<Juice>();
        juice.dustMaterial = Effect("Dust", "landing_dust_puff_sheet.png");
        juice.petalMaterial = Effect("Petals", "lotus_petal_sprite_sheet.png");
        juice.stepSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/piece_unlock.mp3");
        juice.successSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/level_win.mp3");

        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[Playground] Built and saved {ScenePath}. Press Play.");
        EditorUtility.DisplayDialog("Path A Playground", "Ready. Press Play and follow the cat.\n\nYour Chapter 1 scene was not changed.", "OK");
    }

    // ── Helpers ─────────────────────────────────────────────────

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        return t;
    }

    static GameObject Block(string name, Transform parent, Vector3 centre, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = centre;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    /// <summary>A solid block whose top is at top.y. Returns where the cat sits: the far edge, so Sammy has room to land.</summary>
    static Transform Perch(string name, Transform parent, Vector3 top, Vector2 size, Material material)
    {
        var block = Block(name, parent, new Vector3(top.x, top.y * 0.5f, top.z), new Vector3(size.x, top.y, size.y), material);
        var area = block.AddComponent<NavMeshModifier>(); // the cat walks around it, never onto it
        area.overrideArea = true;
        area.area = NavMesh.GetAreaFromName("Not Walkable");

        var seat = new GameObject(name + "_CatSeat").transform;
        seat.SetParent(parent);
        seat.position = top + new Vector3(0, 0, size.y * 0.5f - 1.2f);
        return seat;
    }

    static T Trigger<T>(string name, Transform parent, Vector3 position, Vector3 size) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        return go.AddComponent<T>();
    }

    static GameObject[] PawTrails(Transform parent, Transform[] perches)
    {
        var material = Effect("PawPrint", "glowing_paw_print_decal.png");
        var trails = new GameObject[perches.Length];
        // Only the first leg is on the ground; the others are leaps between roofs.
        var trail = new GameObject("PawTrail_1");
        trail.transform.SetParent(parent);
        for (int i = 0; i < 4; i++)
        {
            var paw = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(paw.GetComponent<Collider>());
            paw.name = "Paw";
            paw.transform.SetParent(trail.transform);
            paw.transform.SetPositionAndRotation(new Vector3(i % 2 == 0 ? -0.6f : 0.6f, 0.03f, 4f + i * 1.8f), Quaternion.Euler(90, 0, 0));
            paw.transform.localScale = Vector3.one * 1.3f;
            paw.GetComponent<Renderer>().sharedMaterial = material;
            paw.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        trails[0] = trail;
        return trails;
    }

    static Material Colour(string name, Color colour)
    {
        var m = LoadOrCreate($"{DataFolder}/{name}.mat", "Universal Render Pipeline/Simple Lit");
        m.SetColor("_BaseColor", colour);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>See-through material for a picture. Saved as a file so its shader is included in phone builds.</summary>
    static Material Effect(string name, string picture)
    {
        var m = LoadOrCreate($"{DataFolder}/{name}.mat", "Universal Render Pipeline/Particles/Unlit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Fx + picture));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrCreate(string path, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        return m;
    }

    /// <summary>Chapter 1 sets Sammy's animator and model height on the scene copy, not the prefab, so match them here.</summary>
    static void CopyFromChapter1(GameObject player)
    {
        var animator = player.GetComponentInChildren<Animator>();
        string path = AssetDatabase.GUIDToAssetPath("2dda1316991624e5bb6e47efbfb65599");
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (animator != null && controller != null) {
            animator.runtimeAnimatorController = controller;
            if (animator.transform != player.transform) animator.transform.localPosition = new Vector3(0, -2.9f, 0);
        }
        else Debug.LogWarning("[Playground] Sammy's animator controller was not found; Sammy may not animate.");
    }
}
