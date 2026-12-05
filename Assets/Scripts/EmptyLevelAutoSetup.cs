using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Если игрок переходит через портал на пока ещё пустой уровень (Level1..Level10 без камеры и игрока),
/// автоматически создаёт минимальную рабочую тестовую сцену в рантайме:
/// камера, свет, площадка, котик, монетки, джойстик, HUD с кнопкой МЕНЮ и портал на следующий уровень.
/// Сами пустые файлы .unity на диске остаются чистыми для последующего дизайна в редакторе.
/// </summary>
public static class EmptyLevelAutoSetup
{
    private static bool initialized;

    private static readonly Color[] LevelGroundColors = new Color[]
    {
        new Color(0.35f, 0.68f, 0.35f), // Level 1
        new Color(0.30f, 0.62f, 0.55f), // Level 2 - бирюзовая поляна
        new Color(0.76f, 0.64f, 0.36f), // Level 3 - золотистый песок
        new Color(0.68f, 0.45f, 0.30f), // Level 4 - осенняя долина
        new Color(0.45f, 0.52f, 0.72f), // Level 5 - сумеречный луг
        new Color(0.58f, 0.44f, 0.66f), // Level 6 - лавандовое поле
        new Color(0.78f, 0.84f, 0.88f), // Level 7 - снежная поляна
        new Color(0.42f, 0.58f, 0.36f), // Level 8 - хвойный лес
        new Color(0.72f, 0.42f, 0.38f), // Level 9 - терракотовое плато
        new Color(0.85f, 0.72f, 0.30f)  // Level 10 - золотой финал
    };

    private static readonly Color[] LevelSkyColors = new Color[]
    {
        new Color(0.55f, 0.78f, 0.96f),
        new Color(0.48f, 0.76f, 0.92f),
        new Color(0.95f, 0.82f, 0.60f),
        new Color(0.88f, 0.64f, 0.48f),
        new Color(0.28f, 0.34f, 0.56f),
        new Color(0.46f, 0.36f, 0.62f),
        new Color(0.72f, 0.84f, 0.94f),
        new Color(0.42f, 0.68f, 0.76f),
        new Color(0.82f, 0.52f, 0.44f),
        new Color(0.96f, 0.80f, 0.42f)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (initialized) return;
        initialized = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Проверяем только объекты внутри самой загружаемой сцены
        // (чтобы DontDestroyOnLoad-камера автобуса не мешала определить пустой уровень)
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<Camera>(true) != null ||
                root.CompareTag("Player") ||
                root.GetComponentInChildren<CatWander>(true) != null)
            {
                return;
            }
        }

        int level = GameState.GetLevelFromSceneName(scene.name);
        GameState.SyncWithScene(scene.name);
        BuildRuntimeEmptyLevel(level);
    }

    private static void BuildRuntimeEmptyLevel(int level)
    {
        int colorIdx = Mathf.Clamp(level - 1, 0, LevelGroundColors.Length - 1);
        int coinsRequired = GameState.GetCoinsRequiredForLevel(level);
        string nextScene = GameState.GetNextSceneName(level);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material groundMat = CreateMat(shader, LevelGroundColors[colorIdx], 0f, 0.25f);
        Material catOrangeMat = CreateMat(shader, new Color(0.95f, 0.55f, 0.2f), 0f, 0.35f);
        Material catWhiteMat = CreateMat(shader, new Color(0.95f, 0.95f, 0.95f), 0f, 0.35f);
        Material catPinkMat = CreateMat(shader, new Color(0.96f, 0.65f, 0.7f), 0f, 0.4f);
        Material catBlackMat = CreateMat(shader, new Color(0.1f, 0.1f, 0.1f), 0f, 0.5f);
        Material coinMat = CreateMat(shader, new Color(1f, 0.85f, 0.15f), 0.9f, 0.85f);
        Material markerMat = CreateMat(shader, new Color(1f, 0.25f, 0.25f, 0.75f), 0f, 0.3f);

        // 1. Площадка
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(6f, 1f, 6f);
        TrySetTag(ground, "Ground");
        ApplyMaterial(ground, groundMat);
        Physics.SyncTransforms();

        // 2. Свет
        GameObject lightObj = new GameObject("Directional Light");
        Light dirLight = lightObj.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        dirLight.color = new Color(1f, 0.96f, 0.88f);
        dirLight.intensity = 1.25f;

        // 3. Котик
        GameObject cat = BuildRuntimeCat(catOrangeMat, catWhiteMat, catPinkMat, catBlackMat);
        CatWander wander = cat.GetComponent<CatWander>();
        CatDirectControl directControl = cat.GetComponent<CatDirectControl>();

        // 4. Камера
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = LevelSkyColors[colorIdx];
        camObj.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(0f, 6f, -8f);
        cam.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        follow.target = cat.transform;
        follow.offset = new Vector3(0f, 6f, -8f);
        follow.smooth = 4f;

        // 5. Менеджеры управления
        GameObject tapMarkerTemplate = CreateTapMarkerTemplate(markerMat);
        GameObject managers = new GameObject("Managers");
        TapToMove tap = managers.AddComponent<TapToMove>();
        tap.cat = wander;
        tap.cam = cam;
        tap.groundMask = ~0;
        tap.tapMarkerPrefab = tapMarkerTemplate;
        managers.AddComponent<ScreenAwake>();

        // 6. Монетки и спавнер
        GameObject coinTemplate = CreateCoinTemplate(coinMat);
        GameObject spawnerObj = new GameObject("CoinSpawner");
        CoinSpawner spawner = spawnerObj.AddComponent<CoinSpawner>();
        spawner.coinPrefab = coinTemplate;
        spawner.cat = cat.transform;
        spawner.maxCoins = Mathf.Clamp(10 + level * 2, 12, 25);
        spawner.spawnRadius = 15f;
        spawner.minDistanceFromCat = 3f;

        // 7. Портал на следующий уровень (+10 монет за каждый уровень)
        PortalAutoSetup.CreateRuntimePortal(new Vector3(0f, 0f, 15f), nextScene, coinsRequired, level);

        // 7.5 Дома (большие кубики в произвольном порядке)
        LevelHousesBuilder.BuildHouses(level);

        // 8. UI Canvas + EventSystem
        GameObject canvasObj = new GameObject("UI_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasObj.AddComponent<GraphicRaycaster>();

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            InputSystemUIInputModule uiModule = esObj.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        // ScoreText
        TextMeshProUGUI scoreTmp = CreateHudText(
            canvasObj.transform, "ScoreText",
            "Монетки: " + GameState.Coins, 42,
            new Color(1f, 0.95f, 0.2f), FontStyles.Bold,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(480f, 80f));

        // ProgressText
        TextMeshProUGUI progressTmp = CreateHudText(
            canvasObj.transform, "ProgressText",
            $"Уровень {level}: 0 / {coinsRequired}", 30,
            new Color(0.95f, 0.95f, 0.95f, 0.95f), FontStyles.Normal,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(-40f, -100f), new Vector2(560f, 60f));

        // Заголовок уровня по центру сверху
        CreateHudText(
            canvasObj.transform, "LevelTitle",
            $"УРОВЕНЬ {level}", 38,
            new Color(1f, 0.95f, 0.8f, 0.9f), FontStyles.Bold,
            TextAlignmentOptions.Top,
            new Vector2(0.5f, 1f), new Vector2(0f, -35f), new Vector2(500f, 70f));

        // Кнопка МЕНЮ в левом верхнем углу (возврат в SampleScene)
        CreateReturnToMenuButton(canvasObj.transform);

        // Виртуальный джойстик
        JoystickAutoSetup.CreateJoystickUI(canvasObj.transform, directControl);

        // Привязка к ScoreManager
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.scoreText = scoreTmp;
            ScoreManager.Instance.progressText = progressTmp;
            ScoreManager.Instance.RefreshUI();
        }
        else
        {
            GameObject smObj = new GameObject("ScoreManager");
            ScoreManager sm = smObj.AddComponent<ScoreManager>();
            sm.scoreText = scoreTmp;
            sm.progressText = progressTmp;
        }

        Debug.Log($"CatWalk: Пустой уровень Level {level} запущен в тестовом режиме. Нужно собрать {coinsRequired} монет для портала → {nextScene}.");
    }

    private static GameObject BuildRuntimeCat(Material orange, Material white, Material pink, Material black)
    {
        GameObject cat = new GameObject("Cat");
        cat.transform.position = new Vector3(0f, 0.1f, 0f);
        TrySetTag(cat, "Player");

        CharacterController cc = cat.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.5f, 0f);
        cc.height = 1.0f;
        cc.radius = 0.3f;

        GameObject visuals = new GameObject("Visuals");
        visuals.transform.SetParent(cat.transform, false);
        visuals.transform.localPosition = Vector3.zero;

        CreatePart("Body", PrimitiveType.Capsule, visuals.transform, new Vector3(0, 0.45f, 0), Quaternion.Euler(90f, 0, 0), new Vector3(0.35f, 0.5f, 0.6f), orange);
        CreatePart("Head", PrimitiveType.Sphere, visuals.transform, new Vector3(0, 0.8f, 0.55f), Quaternion.identity, Vector3.one * 0.5f, orange);
        CreatePart("EarL", PrimitiveType.Cylinder, visuals.transform, new Vector3(-0.15f, 1.1f, 0.5f), Quaternion.Euler(15f, 0, -20f), new Vector3(0.1f, 0.15f, 0.05f), orange);
        CreatePart("EarR", PrimitiveType.Cylinder, visuals.transform, new Vector3(0.15f, 1.1f, 0.5f), Quaternion.Euler(15f, 0, 20f), new Vector3(0.1f, 0.15f, 0.05f), orange);
        CreatePart("Nose", PrimitiveType.Sphere, visuals.transform, new Vector3(0, 0.77f, 0.82f), Quaternion.identity, new Vector3(0.08f, 0.06f, 0.08f), pink);
        CreatePart("EyeL", PrimitiveType.Sphere, visuals.transform, new Vector3(-0.12f, 0.9f, 0.75f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.04f), black);
        CreatePart("EyeR", PrimitiveType.Sphere, visuals.transform, new Vector3(0.12f, 0.9f, 0.75f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.04f), black);
        CreatePart("Tail", PrimitiveType.Capsule, visuals.transform, new Vector3(0, 0.55f, -0.6f), Quaternion.Euler(30f, 0, 0), new Vector3(0.08f, 0.45f, 0.08f), orange);
        CreatePart("LegFL", PrimitiveType.Cylinder, visuals.transform, new Vector3(-0.15f, 0.22f, 0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePart("LegFR", PrimitiveType.Cylinder, visuals.transform, new Vector3(0.15f, 0.22f, 0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePart("LegBL", PrimitiveType.Cylinder, visuals.transform, new Vector3(-0.15f, 0.22f, -0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePart("LegBR", PrimitiveType.Cylinder, visuals.transform, new Vector3(0.15f, 0.22f, -0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);

        CatWander wander = cat.AddComponent<CatWander>();
        wander.body = visuals.transform;

        CatDirectControl direct = cat.AddComponent<CatDirectControl>();
        direct.body = visuals.transform;

        return cat;
    }

    private static GameObject CreateCoinTemplate(Material coinMat)
    {
        GameObject coinRoot = new GameObject("Coin_Template");
        coinRoot.SetActive(false);
        coinRoot.AddComponent<Coin>();

        SphereCollider sc = coinRoot.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.45f;

        Rigidbody rb = coinRoot.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        CreatePart("Model", PrimitiveType.Cylinder, coinRoot.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.6f, 0.05f, 0.6f), coinMat);
        return coinRoot;
    }

    private static GameObject CreateTapMarkerTemplate(Material markerMat)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "TapMarker_Template";
        marker.SetActive(false);
        marker.transform.localScale = new Vector3(0.5f, 0.01f, 0.5f);
        Collider col = marker.GetComponent<Collider>();
        if (col != null) { col.enabled = false; Object.Destroy(col); }
        ApplyMaterial(marker, markerMat);
        return marker;
    }

    private static void CreateReturnToMenuButton(Transform canvasTransform)
    {
        GameObject btnObj = new GameObject("MenuButton");
        btnObj.transform.SetParent(canvasTransform, false);

        RectTransform rt = btnObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -40f);
        rt.sizeDelta = new Vector2(180f, 65f);

        Image img = btnObj.AddComponent<Image>();
        img.color = new Color(0.18f, 0.14f, 0.1f, 0.85f);

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            VirtualJoystick.ClearDragState();
            GameState.ResetIfNeeded();
            SceneManager.LoadScene("SampleScene");
        });

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(btnObj.transform, false);
        TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
        txt.text = "МЕНЮ";
        txt.fontSize = 28;
        txt.color = new Color(1f, 0.9f, 0.7f);
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;

        RectTransform trt = txt.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI CreateHudText(
        Transform parent, string name, string text, float fontSize,
        Color color, FontStyles style, TextAlignmentOptions align,
        Vector2 anchor, Vector2 anchoredPos, Vector2 size)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = align;

        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return tmp;
    }

    private static void CreatePart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        Collider col = go.GetComponent<Collider>();
        if (col != null) { col.enabled = false; Object.Destroy(col); }
        ApplyMaterial(go, mat);
    }

    private static Material CreateMat(Shader shader, Color color, float metallic, float smoothness)
    {
        if (shader == null) return null;
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }

    private static void ApplyMaterial(GameObject go, Material mat)
    {
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
    }

    private static void TrySetTag(GameObject go, string tag)
    {
        try { go.tag = tag; } catch { }
    }
}
