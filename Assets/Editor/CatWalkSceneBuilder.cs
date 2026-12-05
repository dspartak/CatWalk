using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

[InitializeOnLoad]
public static class CatWalkSceneBuilder
{
    static CatWalkSceneBuilder()
    {
        EditorApplication.delayCall += AutoBuildIfFresh;
    }

    static void AutoBuildIfFresh()
    {
        string scenePath = SceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(scenePath) && !scenePath.EndsWith("SampleScene.unity"))
            return;

        if (GameObject.Find("Cat") == null)
        {
            BuildScene(false);
        }
    }

    [MenuItem("CatWalk/🐱 Собрать сцену (Build Scene)")]
    public static void ManualBuildScene()
    {
        BuildScene(true);
    }

    [MenuItem("CatWalk/🗺️ Создать 10 пустых уровней (Level 1..10)")]
    public static void ManualCreateEmptyLevels()
    {
        int created = EnsureEmptyLevelsExist(10);
        UpdateBuildSettings();
        EditorUtility.DisplayDialog(
            "CatWalk",
            $"Готово! Уровни Level1..Level10 проверены (создано новых: {created}) и добавлены в Build Settings.",
            "OK");
    }

    [MenuItem("CatWalk/🕹️ Добавить джойстик в текущую сцену")]
    public static void ManualAddJoystickToScene()
    {
        GameObject cat = GameObject.FindGameObjectWithTag("Player");
        if (cat == null) cat = GameObject.Find("Cat");

        CatDirectControl directControl = null;
        if (cat != null)
        {
            directControl = cat.GetComponent<CatDirectControl>();
            if (directControl == null)
            {
                directControl = cat.AddComponent<CatDirectControl>();
                Transform visuals = cat.transform.Find("Visuals");
                if (visuals != null) directControl.body = visuals;
            }
        }

        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("UI_Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        VirtualJoystick existing = Object.FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        MainMenuController menuCtrl = Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
        GameObject joyObj = CreateJoystickUI(canvas.transform, directControl, startActive: menuCtrl == null);

        if (menuCtrl != null)
        {
            joyObj.transform.SetSiblingIndex(menuCtrl.transform.GetSiblingIndex());
            menuCtrl.joystickUI = joyObj;
            EditorUtility.SetDirty(menuCtrl);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        EditorUtility.DisplayDialog("CatWalk", "Виртуальный джойстик добавлен на сцену и привязан к котику!", "OK");
    }

    [MenuItem("CatWalk/🚪 Добавить портал на текущую сцену")]
    public static void ManualAddPortalToScene()
    {
        EnsureDirectories();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material portalRedMat = GetOrCreatePortalMaterial("Portal_Red_Mat", new Color(0.95f, 0.15f, 0.15f, 0.9f), new Color(1f, 0.15f, 0.15f) * 1.5f, shader);
        Material portalGreenMat = GetOrCreatePortalMaterial("Portal_Green_Mat", new Color(0.15f, 0.95f, 0.35f, 0.9f), new Color(0.2f, 1f, 0.4f) * 2f, shader);
        Material portalFrameMat = GetOrCreateMaterial("Portal_Frame_Mat", new Color(0.4f, 0.3f, 0.15f, 1f), shader);
        if (portalFrameMat.HasProperty("_Metallic")) portalFrameMat.SetFloat("_Metallic", 0.85f);
        if (portalFrameMat.HasProperty("_Smoothness")) portalFrameMat.SetFloat("_Smoothness", 0.6f);

        DestroyIfExists("Portal");
        Physics.SyncTransforms();

        int level = GameState.GetLevelFromSceneName(SceneManager.GetActiveScene().name);
        int coinsReq = GameState.GetCoinsRequiredForLevel(level);
        string nextScene = GameState.GetNextSceneName(level);

        Vector3 portalPos = new Vector3(0f, 0f, 15f);
        if (Physics.Raycast(new Vector3(portalPos.x, 50f, portalPos.z), Vector3.down, out RaycastHit hit, 120f))
        {
            portalPos.y = hit.point.y;
        }

        CreatePortalObject(portalRedMat, portalGreenMat, portalFrameMat, portalPos, nextScene, coinsReq, level);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        EditorUtility.DisplayDialog(
            "CatWalk",
            $"Портал добавлен!\nУровень {level} → {nextScene}\nНужно собрать монет: {coinsReq}",
            "OK");
    }

    [MenuItem("CatWalk/🏠 Добавить дома на текущую сцену")]
    public static void ManualAddHousesToScene()
    {
        EnsureDirectories();
        int level = GameState.GetLevelFromSceneName(SceneManager.GetActiveScene().name);
        Material[] houseMats = GetOrCreateHouseMaterials(null);
        LevelHousesBuilder.BuildHouses(level, houseMats, clearExisting: true, snapToPhysicsGround: true);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        EditorUtility.DisplayDialog("CatWalk", $"Дома (большие кубики) добавлены на уровень {level}!", "OK");
    }

    [MenuItem("CatWalk/🏗️ Заполнить все 10 уровней шаблонами с порталами")]
    public static void ManualBuildAll10LevelsWithPortals()
    {
        if (!EditorUtility.DisplayDialog(
            "CatWalk",
            "Заполнить сцены Level1..Level10 базовыми шаблонами (земля, котик, монетки, джойстик и портал +10 монет на каждый уровень)?\nТекущее содержимое Level1..Level10 будет перезаписано.",
            "Да, собрать",
            "Отмена"))
        {
            return;
        }

        BuildAllPlayableLevels(10);
        EditorUtility.DisplayDialog(
            "CatWalk",
            "Все 10 уровней (Level1..Level10) собраны с порталами!\nLevel 1: 20 монет → Level 2: 30 → ... → Level 10: 110 монет.",
            "OK");
    }

    [MenuItem("CatWalk/🚪 Собрать только Level 2")]
    public static void ManualBuildLevel2Only()
    {
        BuildLevel2Standalone(true);
    }

    public static void BatchBuildScene()
    {
        BuildScene(false);
    }

    public static void BuildScene(bool interactive)
    {
        EnsureDirectories();
        EnsureNewInputSystem();
        AddTag("Ground");
        AddTag("Player");

        // 1. Shaders & Materials (URP Lit preferred, fallback Standard)
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material groundMat = GetOrCreateMaterial("Ground_Mat", new Color(0.35f, 0.68f, 0.35f), shader);
        
        // Shader & Material for Houdini Vertex Colors (Cd)
        Shader vcShader = Shader.Find("Universal Render Pipeline/Custom/VertexColorLit");
        if (vcShader == null) vcShader = shader;
        Material forestMat = GetOrCreateMaterial("Forest_VertexColor_Mat", Color.white, vcShader);
        if (forestMat.HasProperty("_GroundColor"))
        {
            forestMat.SetColor("_GroundColor", new Color(0.35f, 0.65f, 0.32f, 1f));
        }

        Material catOrangeMat = GetOrCreateMaterial("Cat_Orange_Mat", new Color(0.95f, 0.55f, 0.2f), shader);
        Material catWhiteMat = GetOrCreateMaterial("Cat_White_Mat", new Color(0.95f, 0.95f, 0.95f), shader);
        Material catPinkMat = GetOrCreateMaterial("Cat_Pink_Mat", new Color(0.96f, 0.65f, 0.7f), shader);
        Material catBlackMat = GetOrCreateMaterial("Cat_Black_Mat", new Color(0.1f, 0.1f, 0.1f), shader);
        Material markerMat = GetOrCreateMaterial("TapMarker_Mat", new Color(1f, 0.25f, 0.25f, 0.75f), shader);
        
        Material coinMat = GetOrCreateMaterial("Coin_Gold_Mat", new Color(1f, 0.85f, 0.15f), shader);
        if (coinMat.HasProperty("_Metallic")) coinMat.SetFloat("_Metallic", 0.9f);
        if (coinMat.HasProperty("_Smoothness")) coinMat.SetFloat("_Smoothness", 0.85f);

        Material portalRedMat = GetOrCreateMaterial("Portal_Red_Mat", new Color(0.95f, 0.15f, 0.15f, 0.9f), shader);
        if (portalRedMat.HasProperty("_EmissionColor"))
        {
            portalRedMat.EnableKeyword("_EMISSION");
            portalRedMat.SetColor("_EmissionColor", new Color(1f, 0.15f, 0.15f) * 1.5f);
        }

        Material portalGreenMat = GetOrCreateMaterial("Portal_Green_Mat", new Color(0.15f, 0.95f, 0.35f, 0.9f), shader);
        if (portalGreenMat.HasProperty("_EmissionColor"))
        {
            portalGreenMat.EnableKeyword("_EMISSION");
            portalGreenMat.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.4f) * 2f);
        }

        Material portalFrameMat = GetOrCreateMaterial("Portal_Frame_Mat", new Color(0.4f, 0.3f, 0.15f, 1f), shader);
        if (portalFrameMat.HasProperty("_Metallic")) portalFrameMat.SetFloat("_Metallic", 0.85f);
        if (portalFrameMat.HasProperty("_Smoothness")) portalFrameMat.SetFloat("_Smoothness", 0.6f);

        // 2. Prefabs
        GameObject markerPrefab = CreateOrUpdateTapMarkerPrefab(markerMat);
        GameObject coinPrefab = CreateOrUpdateCoinPrefab(coinMat);
        GameObject catPrefab = CreateOrUpdateCatPrefab(catOrangeMat, catWhiteMat, catPinkMat, catBlackMat);

        // 3. Clear existing objects
        DestroyIfExists("Ground");
        DestroyIfExists("Cat");
        DestroyIfExists("Portal");
        DestroyIfExists("Managers");
        DestroyIfExists("CoinSpawner");
        DestroyIfExists("Houses");
        DestroyIfExists("ScoreManager");
        DestroyIfExists("UI_Canvas");

        // 4. Forest Environment & Ground
        DestroyIfExists("Forest");
        string fbxPath = "Assets/Models/forest.fbx";

        ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (mi != null)
        {
            bool needReimport = false;
            if (!mi.addCollider) { mi.addCollider = true; needReimport = true; }
            if (mi.useFileUnits) { mi.useFileUnits = false; needReimport = true; }
            if (mi.useFileScale) { mi.useFileScale = false; needReimport = true; }
            if (Mathf.Abs(mi.globalScale - 1f) > 0.01f) { mi.globalScale = 1f; needReimport = true; }
            if (needReimport)
            {
                mi.SaveAndReimport();
            }
        }

        GameObject forestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);

        if (forestPrefab != null)
        {
            GameObject forest = Object.Instantiate(forestPrefab);
            forest.name = "Forest";
            forest.transform.position = Vector3.zero;
            forest.transform.localScale = Vector3.one;
            forest.tag = "Ground";

            foreach (var mf in forest.GetComponentsInChildren<MeshFilter>())
            {
                mf.gameObject.tag = "Ground";
                MeshCollider mc = mf.gameObject.GetComponent<MeshCollider>();
                if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = forestMat; // Colored trees, leaves, ground
                }
            }
        }

        // Safety base plane (ниже холмов, чтобы не пересекать 3D рельеф)
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0, -2f, 0);
        ground.transform.localScale = new Vector3(5f, 1f, 5f);
        ground.tag = "Ground";
        ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

        // 5. Cat GameObject
        GameObject cat = BuildCat(catOrangeMat, catWhiteMat, catPinkMat, catBlackMat, Vector3.zero);
        CatWander wander = cat.GetComponent<CatWander>();
        CatDirectControl directControl = cat.GetComponent<CatDirectControl>();

        // 6. Camera Setup
        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
        }
        cam.transform.position = new Vector3(0, 6f, -8f);
        cam.transform.rotation = Quaternion.Euler(30f, 0, 0);

        CameraFollow follow = cam.GetComponent<CameraFollow>();
        if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
        follow.target = cat.transform;
        follow.offset = new Vector3(0, 6f, -8f);
        follow.smooth = 4f;

        // 7. Managers GameObject
        GameObject managers = new GameObject("Managers");
        TapToMove tap = managers.AddComponent<TapToMove>();
        tap.cat = wander;
        tap.cam = cam;
        tap.groundMask = ~0;
        tap.tapMarkerPrefab = markerPrefab;
        managers.AddComponent<ScreenAwake>();

        // 8. Coin Spawner
        GameObject spawnerObj = new GameObject("CoinSpawner");
        CoinSpawner spawner = spawnerObj.AddComponent<CoinSpawner>();
        spawner.coinPrefab = coinPrefab;
        spawner.cat = cat.transform;
        spawner.maxCoins = 10;
        spawner.spawnRadius = 8f;
        spawner.minDistanceFromCat = 3f;

        // 8.5 Level Transition Portal (активируется при 20 монетах)
        DestroyIfExists("Portal");
        Physics.SyncTransforms();
        Vector3 portalPos = new Vector3(0f, 0f, 15f);
        if (Physics.Raycast(new Vector3(portalPos.x, 50f, portalPos.z), Vector3.down, out RaycastHit portalHit, 120f))
        {
            portalPos.y = portalHit.point.y;
        }
        GameObject portalObj = CreatePortalObject(portalRedMat, portalGreenMat, portalFrameMat, portalPos, GameState.GetNextSceneName(1), GameState.GetCoinsRequiredForLevel(1), 1);

        // 8.6 Геометрия домов (большие кубики в произвольном порядке)
        LevelHousesBuilder.BuildHouses(1, GetOrCreateHouseMaterials(shader), clearExisting: true, snapToPhysicsGround: true);

        // 9. UI Canvas with Score
        GameObject canvasObj = new GameObject("UI_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        // EventSystem if needed
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        // ScoreText (TextMeshPro) в правом верхнем углу
        GameObject scoreTextObj = new GameObject("ScoreText");
        scoreTextObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI tmp = scoreTextObj.AddComponent<TextMeshProUGUI>();
        tmp.text = "Монетки: 0";
        tmp.fontSize = 42;
        tmp.color = new Color(1f, 0.95f, 0.2f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.TopRight;

        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f); // Правый верхний угол
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-40f, -40f);
        rt.sizeDelta = new Vector2(450f, 80f);
        scoreTextObj.SetActive(false); // Скрыт на старте, пока открыто меню

        // ProgressText под ScoreText: «0 / 20» (до портала)
        GameObject progressTextObj = new GameObject("ProgressText");
        progressTextObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI progTmp = progressTextObj.AddComponent<TextMeshProUGUI>();
        progTmp.text = "0 / 20";
        progTmp.fontSize = 28;
        progTmp.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        progTmp.fontStyle = FontStyles.Normal;
        progTmp.alignment = TextAlignmentOptions.TopRight;

        RectTransform progRt = progTmp.rectTransform;
        progRt.anchorMin = new Vector2(1f, 1f);
        progRt.anchorMax = new Vector2(1f, 1f);
        progRt.pivot = new Vector2(1f, 1f);
        progRt.anchoredPosition = new Vector2(-40f, -95f);
        progRt.sizeDelta = new Vector2(450f, 50f);
        progressTextObj.SetActive(false); // Скрыт на старте, пока открыто меню

        // 10. ScoreManager
        GameObject scoreMgrObj = new GameObject("ScoreManager");
        ScoreManager sm = scoreMgrObj.AddComponent<ScoreManager>();
        sm.scoreText = tmp;
        sm.progressText = progTmp;

        // 10.1 HUD Pause / Menu Button (в левом верхнем углу)
        GameObject pauseBtnObj = new GameObject("PauseButton");
        pauseBtnObj.transform.SetParent(canvasObj.transform, false);
        pauseBtnObj.SetActive(false); // Скрыта на старте, пока открыто меню
        RectTransform prt = pauseBtnObj.AddComponent<RectTransform>();
        prt.anchorMin = new Vector2(0f, 1f);
        prt.anchorMax = new Vector2(0f, 1f);
        prt.pivot = new Vector2(0f, 1f);
        prt.anchoredPosition = new Vector2(40f, -40f);
        prt.sizeDelta = new Vector2(170f, 65f);

        Image pImg = pauseBtnObj.AddComponent<Image>();
        pImg.color = new Color(0.18f, 0.14f, 0.1f, 0.85f);
        Button pBtn = pauseBtnObj.AddComponent<Button>();

        GameObject pTextObj = new GameObject("Text");
        pTextObj.transform.SetParent(pauseBtnObj.transform, false);
        TextMeshProUGUI pText = pTextObj.AddComponent<TextMeshProUGUI>();
        pText.text = "МЕНЮ";
        pText.fontSize = 28;
        pText.color = new Color(1f, 0.9f, 0.7f);
        pText.fontStyle = FontStyles.Bold;
        pText.alignment = TextAlignmentOptions.Center;
        RectTransform pTextRt = pText.rectTransform;
        pTextRt.anchorMin = Vector2.zero;
        pTextRt.anchorMax = Vector2.one;
        pTextRt.offsetMin = Vector2.zero;
        pTextRt.offsetMax = Vector2.zero;

        // 10.15 Виртуальный джойстик (в левом нижнем углу, скрыт пока открыто меню)
        GameObject joystickObj = CreateJoystickUI(canvasObj.transform, directControl, startActive: false);

        // 10.2 Изолированная 3D-студия шестеренок (MenuGearsStudio)
        // Расположена высоко над лесом (Y = 100), поэтому никакие деревья уровня никогда не попадут в кадр!
        DestroyIfExists("MenuGearsStudio");
        DestroyIfExists("MenuGearsBackground");
        
        GameObject studioRoot = new GameObject("MenuGearsStudio");
        studioRoot.transform.position = new Vector3(0f, 100f, 0f);

        // Собственная камера студии меню
        GameObject menuCamObj = new GameObject("MenuCamera");
        menuCamObj.transform.SetParent(studioRoot.transform, false);
        menuCamObj.transform.localPosition = new Vector3(0f, 0f, -4.5f);
        menuCamObj.transform.localRotation = Quaternion.identity;

        Camera menuCam = menuCamObj.AddComponent<Camera>();
        menuCam.clearFlags = CameraClearFlags.SolidColor;
        menuCam.backgroundColor = new Color(0.06f, 0.04f, 0.04f, 1f);
        menuCam.fieldOfView = 50f;
        menuCam.depth = 1; // рендерится поверх основной камеры
        menuCam.nearClipPlane = 0.1f;
        menuCam.farClipPlane = 50f;

        // Материал для шестеренок и деталей механизма с поддержкой вертексных цветов (Cd из Houdini)
        Material gearMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Steampunk_Assembly_Mat.mat");
        if (gearMat == null)
        {
            Shader spLit = Shader.Find("Universal Render Pipeline/Custom/SteampunkVertexLit");
            if (spLit == null) spLit = Shader.Find("Universal Render Pipeline/Lit");
            if (spLit == null) spLit = Shader.Find("Standard");
            gearMat = new Material(spLit);
            AssetDatabase.CreateAsset(gearMat, "Assets/Materials/Steampunk_Assembly_Mat.mat");
        }

        // Загрузка готовой 3D-модели шестереночного механизма из gear.fbx (Houdini)
        GameObject gearAssemblyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/gear.fbx");
        if (gearAssemblyPrefab != null)
        {
            GameObject assemblyObj = Object.Instantiate(gearAssemblyPrefab, studioRoot.transform);
            assemblyObj.name = "SteampunkGearAssembly";
            assemblyObj.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            // 180 градусов по Y, чтобы лицевая сторона с трубами, лампами и манометрами смотрела прямо на камеру
            assemblyObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            assemblyObj.transform.localScale = Vector3.one * 0.52f;

            // Удаляем дубликаты из FBX (gear_10..gear_19, static_parts1, GEAR_CTRL) при наличии
            for (int i = assemblyObj.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = assemblyObj.transform.GetChild(i);
                string cName = child.name;
                if (cName.Contains("10") || cName.Contains("11") || cName.Contains("12") ||
                    cName.Contains("13") || cName.Contains("14") || cName.Contains("15") ||
                    cName.Contains("16") || cName.Contains("17") || cName.Contains("18") ||
                    cName.Contains("19") || cName.EndsWith("1") || cName.Contains("CTRL"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            // Назначаем вертексный шейдер всем рендерерам сборки
            foreach (var mr in assemblyObj.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.sharedMaterial = gearMat;
            }

            // Точные передаточные отношения зубчатой передачи из Houdini:
            // teeth: [40, 24, 30, 28, 32, 20, 36, 18, 26, 22]
            float baseSpeed = 30f;
            float[] gearRatios = new float[]
            {
                1.000f,   // gear_00 (40 зубов, центральная)
                -1.667f,  // gear_01 (24 зуба)
                -1.333f,  // gear_02 (30 зубов)
                -1.429f,  // gear_03 (28 зубов)
                1.250f,   // gear_04 (32 зуба)
                2.000f,   // gear_05 (20 зубов)
                1.111f,   // gear_06 (36 зубов)
                2.222f,   // gear_07 (18 зубов)
                1.538f,   // gear_08 (26 зубов)
                1.818f    // gear_09 (22 зуба)
            };

            for (int i = 0; i <= 9; i++)
            {
                string gearName = "gear_" + i.ToString("D2");
                Transform gTrans = assemblyObj.transform.Find(gearName);
                if (gTrans != null)
                {
                    SteampunkGearRotator rotator = gTrans.gameObject.AddComponent<SteampunkGearRotator>();
                    rotator.rotationSpeed = baseSpeed * gearRatios[i];
                    rotator.rotationAxis = Vector3.forward;
                }
            }
        }

        // Тёмный задний фон студии
        GameObject backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
        backdrop.name = "MenuBackdrop";
        backdrop.transform.SetParent(studioRoot.transform, false);
        backdrop.transform.localPosition = new Vector3(0f, 0f, 1.2f);
        backdrop.transform.localRotation = Quaternion.identity;
        backdrop.transform.localScale = new Vector3(32f, 20f, 1f);
        Object.DestroyImmediate(backdrop.GetComponent<Collider>());

        Material darkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Menu_Dark_Backdrop.mat");
        if (darkMat == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");
            darkMat = new Material(unlit);
            AssetDatabase.CreateAsset(darkMat, "Assets/Materials/Menu_Dark_Backdrop.mat");
        }
        darkMat.color = new Color(0.06f, 0.04f, 0.04f, 1f);
        backdrop.GetComponent<MeshRenderer>().sharedMaterial = darkMat;

        // Тройное тёплое студийное освещение для сочных металлических бликов
        GameObject lightObj1 = new GameObject("StudioLight_Left");
        lightObj1.transform.SetParent(studioRoot.transform, false);
        lightObj1.transform.localPosition = new Vector3(-2.5f, 1.5f, -2.5f);
        Light l1 = lightObj1.AddComponent<Light>();
        l1.type = LightType.Point;
        l1.color = new Color(1f, 0.92f, 0.7f);
        l1.range = 15f;
        l1.intensity = 4.0f;

        GameObject lightObj2 = new GameObject("StudioLight_Right");
        lightObj2.transform.SetParent(studioRoot.transform, false);
        lightObj2.transform.localPosition = new Vector3(2.5f, -1.5f, -2.5f);
        Light l2 = lightObj2.AddComponent<Light>();
        l2.type = LightType.Point;
        l2.color = new Color(1f, 0.85f, 0.55f);
        l2.range = 15f;
        l2.intensity = 4.0f;

        GameObject lightObj3 = new GameObject("StudioLight_Center");
        lightObj3.transform.SetParent(studioRoot.transform, false);
        lightObj3.transform.localPosition = new Vector3(0f, 0f, -3.0f);
        Light l3 = lightObj3.AddComponent<Light>();
        l3.type = LightType.Point;
        l3.color = new Color(1f, 0.96f, 0.85f);
        l3.range = 12f;
        l3.intensity = 2.5f;
        // 10.3 MainMenu UI (Стимпанк-меню Studio Agata с прозрачным фоном вокруг плашки)
        string menuPath = "Assets/Textures/MainMenu_Agata.png";
        AssetDatabase.ImportAsset(menuPath, ImportAssetOptions.ForceUpdate);
        TextureImporter menuTi = AssetImporter.GetAtPath(menuPath) as TextureImporter;
        if (menuTi != null && menuTi.textureType != TextureImporterType.Sprite)
        {
            menuTi.textureType = TextureImporterType.Sprite;
            menuTi.spriteImportMode = SpriteImportMode.Single;
            menuTi.alphaIsTransparency = true;
            menuTi.SaveAndReimport();
        }

        Sprite menuSprite = AssetDatabase.LoadAssetAtPath<Sprite>(menuPath);

        GameObject menuObj = new GameObject("MainMenu");
        menuObj.transform.SetParent(canvasObj.transform, false);

        RectTransform menuRt = menuObj.AddComponent<RectTransform>();
        menuRt.anchorMin = Vector2.zero;
        menuRt.anchorMax = Vector2.one;
        menuRt.offsetMin = Vector2.zero;
        menuRt.offsetMax = Vector2.zero;

        Image menuBg = menuObj.AddComponent<Image>();
        menuBg.color = new Color(0f, 0f, 0f, 0.001f); // прозрачный, чтобы 3D шестеренки были видны сзади

        CanvasGroup menuCg = menuObj.AddComponent<CanvasGroup>();
        MainMenuController menuCtrl = menuObj.AddComponent<MainMenuController>();
        menuCtrl.gearsBackground = studioRoot;

        // Карточка меню по центру с артом
        GameObject cardObj = new GameObject("MenuCard");
        cardObj.transform.SetParent(menuObj.transform, false);
        RectTransform cardRt = cardObj.AddComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = Vector2.zero;
        cardRt.sizeDelta = new Vector2(1024f, 983f);
        cardRt.localScale = new Vector3(0.88f, 0.88f, 1f);

        Image cardImg = cardObj.AddComponent<Image>();
        if (menuSprite != null)
        {
            cardImg.sprite = menuSprite;
            cardImg.preserveAspect = true;
        }

        // Кнопка "Новая игра" (поверх таблички на арте)
        GameObject newGameObj = new GameObject("Button_NewGame");
        newGameObj.transform.SetParent(cardObj.transform, false);
        RectTransform ngRt = newGameObj.AddComponent<RectTransform>();
        ngRt.anchorMin = new Vector2(0.5f, 0.5f);
        ngRt.anchorMax = new Vector2(0.5f, 0.5f);
        ngRt.pivot = new Vector2(0.5f, 0.5f);
        ngRt.anchoredPosition = new Vector2(0f, -25f);
        ngRt.sizeDelta = new Vector2(620f, 150f);

        Image ngImg = newGameObj.AddComponent<Image>();
        ngImg.color = new Color(1f, 1f, 1f, 0.002f);
        Button ngBtn = newGameObj.AddComponent<Button>();
        ColorBlock ngCb = ngBtn.colors;
        ngCb.highlightedColor = new Color(1f, 0.85f, 0.4f, 0.25f);
        ngCb.pressedColor = new Color(0.5f, 0.3f, 0.1f, 0.4f);
        ngBtn.colors = ngCb;

        // Кнопка "Выйти" (поверх таблички на арте)
        GameObject exitObj = new GameObject("Button_Exit");
        exitObj.transform.SetParent(cardObj.transform, false);
        RectTransform exitRt = exitObj.AddComponent<RectTransform>();
        exitRt.anchorMin = new Vector2(0.5f, 0.5f);
        exitRt.anchorMax = new Vector2(0.5f, 0.5f);
        exitRt.pivot = new Vector2(0.5f, 0.5f);
        exitRt.anchoredPosition = new Vector2(0f, -235f);
        exitRt.sizeDelta = new Vector2(460f, 105f);

        Image exitImg = exitObj.AddComponent<Image>();
        exitImg.color = new Color(1f, 1f, 1f, 0.002f);
        Button exitBtn = exitObj.AddComponent<Button>();
        ColorBlock exitCb = exitBtn.colors;
        exitCb.highlightedColor = new Color(1f, 0.85f, 0.4f, 0.25f);
        exitCb.pressedColor = new Color(0.5f, 0.3f, 0.1f, 0.4f);
        exitBtn.colors = exitCb;

        // Привязываем кнопки и HUD к контроллеру
        menuCtrl.newGameButton = ngBtn;
        menuCtrl.exitButton = exitBtn;
        menuCtrl.pauseButton = pBtn;
        menuCtrl.scoreText = scoreTextObj;
        menuCtrl.progressText = progressTextObj;
        menuCtrl.joystickUI = joystickObj;

        // 10.5 SplashScreen (Studio Agata - 3 sec)
        string splashPath = "Assets/Textures/StudioAgata_Splash.jpg";
        TextureImporter ti = AssetImporter.GetAtPath(splashPath) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.Sprite)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }

        Sprite splashSprite = AssetDatabase.LoadAssetAtPath<Sprite>(splashPath);
        if (splashSprite != null)
        {
            GameObject splashObj = new GameObject("SplashScreen");
            splashObj.transform.SetParent(canvasObj.transform, false);

            RectTransform srt = splashObj.AddComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            Image bgImg = splashObj.AddComponent<Image>();
            bgImg.color = new Color(0.12f, 0.08f, 0.05f, 1f);

            GameObject artObj = new GameObject("SplashArt");
            artObj.transform.SetParent(splashObj.transform, false);
            RectTransform artRt = artObj.AddComponent<RectTransform>();
            artRt.anchorMin = Vector2.zero;
            artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;

            Image artImg = artObj.AddComponent<Image>();
            artImg.sprite = splashSprite;
            artImg.preserveAspect = true;

            splashObj.AddComponent<CanvasGroup>();
            SplashScreenController splashCtrl = splashObj.AddComponent<SplashScreenController>();
            splashCtrl.displayDuration = 3f;
            splashCtrl.fadeOutDuration = 0.6f;

            splashObj.transform.SetAsLastSibling();
        }

        // 11. Light
        Light dirLight = Object.FindAnyObjectByType<Light>();
        if (dirLight == null)
        {
            GameObject lightObj = new GameObject("Directional Light");
            dirLight = lightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }
        dirLight.transform.rotation = Quaternion.Euler(50f, -30f, 0);
        dirLight.color = new Color(1f, 0.96f, 0.88f);
        dirLight.intensity = 1.2f;

        SetupAppIcon();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        // Создаём недостающие пустые уровни Level1..Level10 (не перезаписывая существующие)
        EnsureEmptyLevelsExist(10);

        // Обновляем список сцен в Build Settings (SampleScene + Level1..Level10)
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();

        Debug.Log("CatWalk: Сцена, джойстик и 10 уровней (Level1..Level10) успешно настроены!");
        if (interactive)
        {
            EditorUtility.DisplayDialog("CatWalk", "Сцена, виртуальный джойстик и 10 уровней (Level1..Level10) успешно настроены!\nНажмите Play для проверки.", "OK");
        }
    }

    static void CreatePaw(string name, Vector3 pos, Transform parent, Material mat)
    {
        GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        leg.name = name;
        leg.transform.SetParent(parent, false);
        leg.transform.localPosition = pos;
        leg.transform.localScale = new Vector3(0.08f, 0.25f, 0.08f);
        leg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Object.DestroyImmediate(leg.GetComponent<Collider>());
    }

    static GameObject CreateOrUpdateTapMarkerPrefab(Material mat)
    {
        string path = "Assets/Prefabs/TapMarker.prefab";
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "TapMarker";
        go.transform.localScale = new Vector3(0.5f, 0.01f, 0.5f);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject CreateOrUpdateCoinPrefab(Material mat)
    {
        string path = "Assets/Prefabs/Coin.prefab";
        
        // Root GameObject
        GameObject coinRoot = new GameObject("Coin");
        coinRoot.AddComponent<Coin>();

        SphereCollider sc = coinRoot.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.45f;
        sc.center = Vector3.zero;

        Rigidbody rb = coinRoot.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Внутренняя 3D-модель (повернута ребром вертикально)
        GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        model.name = "Model";
        model.transform.SetParent(coinRoot.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        model.transform.localScale = new Vector3(0.6f, 0.05f, 0.6f);
        Object.DestroyImmediate(model.GetComponent<Collider>());
        model.GetComponent<MeshRenderer>().sharedMaterial = mat;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(coinRoot, path);
        Object.DestroyImmediate(coinRoot);
        return prefab;
    }

    static Material[] GetOrCreateHouseMaterials(Shader shader)
    {
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Color[] colors = new Color[]
        {
            new Color(0.84f, 0.76f, 0.64f),
            new Color(0.72f, 0.44f, 0.36f),
            new Color(0.50f, 0.56f, 0.64f),
            new Color(0.90f, 0.86f, 0.74f),
            new Color(0.46f, 0.60f, 0.58f)
        };

        Material[] mats = new Material[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            Material m = GetOrCreateMaterial($"House_{i + 1}_Mat", colors[i], shader);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            mats[i] = m;
        }
        return mats;
    }

    static Material GetOrCreateMaterial(string name, Color color, Shader shader)
    {
        string path = $"Assets/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            mat.color = color;
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.color = color;
        }
        return mat;
    }

    static void DestroyIfExists(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go != null) Object.DestroyImmediate(go);
    }

    static void AddTag(string tag)
    {
        UnityEngine.Object[] asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (asset != null && asset.Length > 0)
        {
            SerializedObject so = new SerializedObject(asset[0]);
            SerializedProperty tags = so.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; ++i)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue.Equals(tag)) return;
            }
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            so.ApplyModifiedProperties();
            so.Update();
        }
    }

    static void EnsureDirectories()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Shaders")) AssetDatabase.CreateFolder("Assets", "Shaders");
        if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
        if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Scripts")) AssetDatabase.CreateFolder("Assets", "Scripts");
    }

    [MenuItem("CatWalk/🐱 Установить иконку приложения (Set App Icon)")]
    public static void SetAppIconMenuItem()
    {
        SetupAppIcon();
        EditorUtility.DisplayDialog("CatWalk", "Иконка приложения успешно установлена для всех платформ (включая Android)!", "OK");
    }

    public static void SetupAppIcon()
    {
        string iconPath = "Assets/Textures/AppIcon.jpg";
        AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = AssetImporter.GetAtPath(iconPath) as TextureImporter;
        if (ti != null)
        {
            if (ti.textureType != TextureImporterType.Default || !ti.isReadable)
            {
                ti.textureType = TextureImporterType.Default;
                ti.isReadable = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
        }

        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        if (icon == null)
        {
            Debug.LogError("CatWalk: Не удалось загрузить текстуру иконки: " + iconPath);
            return;
        }

        // 1. Дефолтная иконка для всех платформ (Default Icon в PlayerSettings)
        int[] defaultSizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Unknown);
        Texture2D[] defaultIcons = new Texture2D[defaultSizes != null && defaultSizes.Length > 0 ? defaultSizes.Length : 1];
        for (int i = 0; i < defaultIcons.Length; i++) defaultIcons[i] = icon;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, defaultIcons);

        // 2. Иконки для платформы Android
        int[] androidSizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
        if (androidSizes != null && androidSizes.Length > 0)
        {
            Texture2D[] androidIcons = new Texture2D[androidSizes.Length];
            for (int i = 0; i < androidIcons.Length; i++) androidIcons[i] = icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, androidIcons);
        }

        // 3. Иконки для Standalone (Windows / macOS)
        int[] standaloneSizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
        if (standaloneSizes != null && standaloneSizes.Length > 0)
        {
            Texture2D[] standaloneIcons = new Texture2D[standaloneSizes.Length];
            for (int i = 0; i < standaloneIcons.Length; i++) standaloneIcons[i] = icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, standaloneIcons);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("CatWalk: Иконка приложения успешно установлена в PlayerSettings!");
    }

    [MenuItem("CatWalk/📱 Подготовить настройки для Android")]
    public static void ConfigureForAndroid()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.companyName = "CatWalkStudio";
        PlayerSettings.productName = "CatWalk";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.catwalk.game");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EnsureNewInputSystem();
        SetupAppIcon();
        
        AssetDatabase.SaveAssets();
        Debug.Log("CatWalk: Проект переключён на платформу Android и настроен!");
        EditorUtility.DisplayDialog("CatWalk", "Платформа переключена на Android!\nPackage: com.catwalk.game\nАрхитектура: ARM64\n\nТеперь откройте File -> Build Profiles (или Build Settings) и нажмите Build.", "OK");
    }

    public static GameObject BuildCat(Material catOrangeMat, Material catWhiteMat, Material catPinkMat, Material catBlackMat, Vector3 pos)
    {
        GameObject cat = new GameObject("Cat");
        cat.transform.position = pos;
        cat.tag = "Player"; // Важно для сбора монет и триггера портала!

        CharacterController cc = cat.AddComponent<CharacterController>();
        cc.center = new Vector3(0, 0.5f, 0);
        cc.height = 1.0f;
        cc.radius = 0.3f;

        CatWander wander = cat.AddComponent<CatWander>();
        CatDirectControl directControl = cat.AddComponent<CatDirectControl>();

        // Общий визуальный контейнер котика
        GameObject visuals = new GameObject("Visuals");
        visuals.transform.SetParent(cat.transform, false);
        visuals.transform.localPosition = Vector3.zero;

        wander.body = visuals.transform;
        directControl.body = visuals.transform;

        // Body
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(visuals.transform, false);
        body.transform.localPosition = new Vector3(0, 0.45f, 0);
        body.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        body.transform.localScale = new Vector3(0.35f, 0.5f, 0.6f);
        body.GetComponent<MeshRenderer>().sharedMaterial = catOrangeMat;
        Object.DestroyImmediate(body.GetComponent<Collider>());

        // Head
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(visuals.transform, false);
        head.transform.localPosition = new Vector3(0, 0.8f, 0.55f);
        head.transform.localScale = Vector3.one * 0.5f;
        head.GetComponent<MeshRenderer>().sharedMaterial = catOrangeMat;
        Object.DestroyImmediate(head.GetComponent<Collider>());

        // Ears
        GameObject earL = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        earL.name = "EarL";
        earL.transform.SetParent(visuals.transform, false);
        earL.transform.localPosition = new Vector3(-0.15f, 1.1f, 0.5f);
        earL.transform.localRotation = Quaternion.Euler(15f, 0, -20f);
        earL.transform.localScale = new Vector3(0.1f, 0.15f, 0.05f);
        earL.GetComponent<MeshRenderer>().sharedMaterial = catOrangeMat;
        Object.DestroyImmediate(earL.GetComponent<Collider>());

        GameObject earR = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        earR.name = "EarR";
        earR.transform.SetParent(visuals.transform, false);
        earR.transform.localPosition = new Vector3(0.15f, 1.1f, 0.5f);
        earR.transform.localRotation = Quaternion.Euler(15f, 0, 20f);
        earR.transform.localScale = new Vector3(0.1f, 0.15f, 0.05f);
        earR.GetComponent<MeshRenderer>().sharedMaterial = catOrangeMat;
        Object.DestroyImmediate(earR.GetComponent<Collider>());

        // Nose
        GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nose.name = "Nose";
        nose.transform.SetParent(visuals.transform, false);
        nose.transform.localPosition = new Vector3(0, 0.77f, 0.82f);
        nose.transform.localScale = new Vector3(0.08f, 0.06f, 0.08f);
        nose.GetComponent<MeshRenderer>().sharedMaterial = catPinkMat;
        Object.DestroyImmediate(nose.GetComponent<Collider>());

        // Eyes
        GameObject eyeL = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eyeL.name = "EyeL";
        eyeL.transform.SetParent(visuals.transform, false);
        eyeL.transform.localPosition = new Vector3(-0.12f, 0.9f, 0.75f);
        eyeL.transform.localScale = new Vector3(0.08f, 0.08f, 0.04f);
        eyeL.GetComponent<MeshRenderer>().sharedMaterial = catBlackMat;
        Object.DestroyImmediate(eyeL.GetComponent<Collider>());

        GameObject eyeR = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eyeR.name = "EyeR";
        eyeR.transform.SetParent(visuals.transform, false);
        eyeR.transform.localPosition = new Vector3(0.12f, 0.9f, 0.75f);
        eyeR.transform.localScale = new Vector3(0.08f, 0.08f, 0.04f);
        eyeR.GetComponent<MeshRenderer>().sharedMaterial = catBlackMat;
        Object.DestroyImmediate(eyeR.GetComponent<Collider>());

        // Tail
        GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        tail.name = "Tail";
        tail.transform.SetParent(visuals.transform, false);
        tail.transform.localPosition = new Vector3(0, 0.55f, -0.6f);
        tail.transform.localRotation = Quaternion.Euler(30f, 0, 0);
        tail.transform.localScale = new Vector3(0.08f, 0.45f, 0.08f);
        tail.GetComponent<MeshRenderer>().sharedMaterial = catOrangeMat;
        Object.DestroyImmediate(tail.GetComponent<Collider>());

        // Legs (Paws)
        CreatePaw("LegFL", new Vector3(-0.15f, 0.22f, 0.3f), visuals.transform, catWhiteMat);
        CreatePaw("LegFR", new Vector3(0.15f, 0.22f, 0.3f), visuals.transform, catWhiteMat);
        CreatePaw("LegBL", new Vector3(-0.15f, 0.22f, -0.3f), visuals.transform, catWhiteMat);
        CreatePaw("LegBR", new Vector3(0.15f, 0.22f, -0.3f), visuals.transform, catWhiteMat);

        return cat;
    }

    public static GameObject CreateOrUpdateCatPrefab(Material catOrangeMat, Material catWhiteMat, Material catPinkMat, Material catBlackMat)
    {
        string path = "Assets/Prefabs/Cat.prefab";
        GameObject cat = BuildCat(catOrangeMat, catWhiteMat, catPinkMat, catBlackMat, Vector3.zero);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(cat, path);
        Object.DestroyImmediate(cat);
        return prefab;
    }

    static Material GetOrCreatePortalMaterial(string name, Color color, Color emission, Shader shader)
    {
        Material mat = GetOrCreateMaterial(name, color, shader);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        return mat;
    }

    static GameObject CreatePortalObject(Material redMat, Material greenMat, Material frameMat, Vector3 position, string nextScene, int coinsReq, int currentLevel = 1)
    {
        GameObject portal = new GameObject("Portal");
        portal.transform.position = position;

        // Колонны портала
        GameObject colL = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        colL.name = "Column_Left";
        colL.transform.SetParent(portal.transform, false);
        colL.transform.localPosition = new Vector3(-1.0f, 1.5f, 0f);
        colL.transform.localScale = new Vector3(0.35f, 1.5f, 0.35f);
        colL.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
        Object.DestroyImmediate(colL.GetComponent<Collider>());

        GameObject colR = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        colR.name = "Column_Right";
        colR.transform.SetParent(portal.transform, false);
        colR.transform.localPosition = new Vector3(1.0f, 1.5f, 0f);
        colR.transform.localScale = new Vector3(0.35f, 1.5f, 0.35f);
        colR.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
        Object.DestroyImmediate(colR.GetComponent<Collider>());

        // Верхняя арка
        GameObject arch = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arch.name = "Arch_Top";
        arch.transform.SetParent(portal.transform, false);
        arch.transform.localPosition = new Vector3(0f, 3.1f, 0f);
        arch.transform.localScale = new Vector3(2.4f, 0.3f, 0.5f);
        arch.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
        Object.DestroyImmediate(arch.GetComponent<Collider>());

        // LockedVisual: красный светящийся щит «закрыто»
        GameObject lockedVis = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lockedVis.name = "LockedVisual";
        lockedVis.transform.SetParent(portal.transform, false);
        lockedVis.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        lockedVis.transform.localScale = new Vector3(1.6f, 2.9f, 0.15f);
        lockedVis.GetComponent<MeshRenderer>().sharedMaterial = redMat;
        Object.DestroyImmediate(lockedVis.GetComponent<Collider>());

        // UnlockedVisual: изумрудно-зеленый светящийся портал «открыто»
        GameObject unlockedVis = GameObject.CreatePrimitive(PrimitiveType.Cube);
        unlockedVis.name = "UnlockedVisual";
        unlockedVis.transform.SetParent(portal.transform, false);
        unlockedVis.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        unlockedVis.transform.localScale = new Vector3(1.6f, 2.9f, 0.15f);
        unlockedVis.GetComponent<MeshRenderer>().sharedMaterial = greenMat;
        Object.DestroyImmediate(unlockedVis.GetComponent<Collider>());
        unlockedVis.SetActive(false);

        // Подсказка над порталом
        GameObject hintObj = new GameObject("LockedHint");
        hintObj.transform.SetParent(portal.transform, false);
        hintObj.transform.localPosition = new Vector3(0f, 3.65f, 0f);
        TextMeshPro hintTmp = hintObj.AddComponent<TextMeshPro>();
        string destLabel = currentLevel >= GameState.TotalLevels ? "ФИНАЛ" : $"Уровень {currentLevel + 1}";
        hintTmp.text = $"ПОРТАЛ → {destLabel}\nНужно монет: 0 / {coinsReq}";
        hintTmp.fontSize = 4;
        hintTmp.alignment = TextAlignmentOptions.Center;
        hintTmp.color = new Color(1f, 0.85f, 0.4f);

        // Коллайдер триггера и физика перехода
        BoxCollider boxCol = portal.AddComponent<BoxCollider>();
        boxCol.isTrigger = true;
        boxCol.size = new Vector3(2.2f, 3.2f, 1.4f);
        boxCol.center = new Vector3(0f, 1.5f, 0f);

        Rigidbody rb = portal.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        LevelPortal lp = portal.AddComponent<LevelPortal>();
        lp.autoConfigureByLevel = true;
        lp.nextSceneName = nextScene;
        lp.coinsRequired = coinsReq;
        lp.lockedVisual = lockedVis;
        lp.unlockedVisual = unlockedVis;
        lp.lockedHint = hintObj;

        return portal;
    }

    public static void BuildAllPlayableLevels(int totalLevels = 10)
    {
        EnsureDirectories();
        EnsureNewInputSystem();
        AddTag("Ground");
        AddTag("Player");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material groundMat = GetOrCreateMaterial("Ground_Mat", new Color(0.35f, 0.68f, 0.35f), shader);
        Material catOrangeMat = GetOrCreateMaterial("Cat_Orange_Mat", new Color(0.95f, 0.55f, 0.2f), shader);
        Material catWhiteMat = GetOrCreateMaterial("Cat_White_Mat", new Color(0.95f, 0.95f, 0.95f), shader);
        Material catPinkMat = GetOrCreateMaterial("Cat_Pink_Mat", new Color(0.96f, 0.65f, 0.7f), shader);
        Material catBlackMat = GetOrCreateMaterial("Cat_Black_Mat", new Color(0.1f, 0.1f, 0.1f), shader);
        Material markerMat = GetOrCreateMaterial("TapMarker_Mat", new Color(1f, 0.25f, 0.25f, 0.75f), shader);
        Material coinMat = GetOrCreateMaterial("Coin_Gold_Mat", new Color(1f, 0.85f, 0.15f), shader);
        if (coinMat.HasProperty("_Metallic")) coinMat.SetFloat("_Metallic", 0.9f);
        if (coinMat.HasProperty("_Smoothness")) coinMat.SetFloat("_Smoothness", 0.85f);

        Material portalRedMat = GetOrCreatePortalMaterial("Portal_Red_Mat", new Color(0.95f, 0.15f, 0.15f, 0.9f), new Color(1f, 0.15f, 0.15f) * 1.5f, shader);
        Material portalGreenMat = GetOrCreatePortalMaterial("Portal_Green_Mat", new Color(0.15f, 0.95f, 0.35f, 0.9f), new Color(0.2f, 1f, 0.4f) * 2f, shader);
        Material portalFrameMat = GetOrCreateMaterial("Portal_Frame_Mat", new Color(0.4f, 0.3f, 0.15f, 1f), shader);
        if (portalFrameMat.HasProperty("_Metallic")) portalFrameMat.SetFloat("_Metallic", 0.85f);
        if (portalFrameMat.HasProperty("_Smoothness")) portalFrameMat.SetFloat("_Smoothness", 0.6f);

        GameObject markerPrefab = CreateOrUpdateTapMarkerPrefab(markerMat);
        GameObject coinPrefab = CreateOrUpdateCoinPrefab(coinMat);

        for (int i = 1; i <= totalLevels; i++)
        {
            BuildLevelSceneInternal(i, groundMat, catOrangeMat, catWhiteMat, catPinkMat, catBlackMat, markerPrefab, coinPrefab, portalRedMat, portalGreenMat, portalFrameMat);
        }

        UpdateBuildSettings();
        AssetDatabase.SaveAssets();
    }

    public static void BuildLevel2Standalone(bool interactive)
    {
        EnsureDirectories();
        EnsureNewInputSystem();
        AddTag("Ground");
        AddTag("Player");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material groundMat = GetOrCreateMaterial("Ground_Mat", new Color(0.35f, 0.68f, 0.35f), shader);
        Material catOrangeMat = GetOrCreateMaterial("Cat_Orange_Mat", new Color(0.95f, 0.55f, 0.2f), shader);
        Material catWhiteMat = GetOrCreateMaterial("Cat_White_Mat", new Color(0.95f, 0.95f, 0.95f), shader);
        Material catPinkMat = GetOrCreateMaterial("Cat_Pink_Mat", new Color(0.96f, 0.65f, 0.7f), shader);
        Material catBlackMat = GetOrCreateMaterial("Cat_Black_Mat", new Color(0.1f, 0.1f, 0.1f), shader);
        Material markerMat = GetOrCreateMaterial("TapMarker_Mat", new Color(1f, 0.25f, 0.25f, 0.75f), shader);
        
        Material coinMat = GetOrCreateMaterial("Coin_Gold_Mat", new Color(1f, 0.85f, 0.15f), shader);
        if (coinMat.HasProperty("_Metallic")) coinMat.SetFloat("_Metallic", 0.9f);
        if (coinMat.HasProperty("_Smoothness")) coinMat.SetFloat("_Smoothness", 0.85f);

        Material portalRedMat = GetOrCreatePortalMaterial("Portal_Red_Mat", new Color(0.95f, 0.15f, 0.15f, 0.9f), new Color(1f, 0.15f, 0.15f) * 1.5f, shader);
        Material portalGreenMat = GetOrCreatePortalMaterial("Portal_Green_Mat", new Color(0.15f, 0.95f, 0.35f, 0.9f), new Color(0.2f, 1f, 0.4f) * 2f, shader);
        Material portalFrameMat = GetOrCreateMaterial("Portal_Frame_Mat", new Color(0.4f, 0.3f, 0.15f, 1f), shader);
        if (portalFrameMat.HasProperty("_Metallic")) portalFrameMat.SetFloat("_Metallic", 0.85f);
        if (portalFrameMat.HasProperty("_Smoothness")) portalFrameMat.SetFloat("_Smoothness", 0.6f);

        GameObject markerPrefab = CreateOrUpdateTapMarkerPrefab(markerMat);
        GameObject coinPrefab = CreateOrUpdateCoinPrefab(coinMat);

        BuildLevelSceneInternal(2, groundMat, catOrangeMat, catWhiteMat, catPinkMat, catBlackMat, markerPrefab, coinPrefab, portalRedMat, portalGreenMat, portalFrameMat);
        UpdateBuildSettings();

        if (interactive)
        {
            EditorUtility.DisplayDialog("CatWalk", "Сцена Level 2 успешно создана с порталом в Level 3 (30 монет) и добавлена в Build Settings!\nФайл: Assets/Scenes/Level2.unity", "OK");
        }
    }

    public static void BuildLevelSceneInternal(
        int levelNumber,
        Material groundMat,
        Material catOrangeMat,
        Material catWhiteMat,
        Material catPinkMat,
        Material catBlackMat,
        GameObject markerPrefab,
        GameObject coinPrefab,
        Material portalRedMat,
        Material portalGreenMat,
        Material portalFrameMat)
    {
        string levelPath = $"Assets/Scenes/Level{levelNumber}.unity";
        Scene levelScene;

        bool sceneExisted = File.Exists(levelPath);
        if (sceneExisted)
        {
            levelScene = EditorSceneManager.OpenScene(levelPath, OpenSceneMode.Additive);
            foreach (var root in levelScene.GetRootGameObjects())
            {
                Object.DestroyImmediate(root);
            }
        }
        else
        {
            levelScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        // 1. Площадка (Plane) scale 5,1,5 с тегом Ground
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(5f, 1f, 5f);
        ground.tag = "Ground";
        ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
        SceneManager.MoveGameObjectToScene(ground, levelScene);

        // 2. Направленный свет
        GameObject dirLightObj = new GameObject("Directional Light");
        Light dirLight = dirLightObj.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.transform.rotation = Quaternion.Euler(50f, -30f, 0);
        dirLight.color = new Color(1f, 0.96f, 0.88f);
        dirLight.intensity = 1.2f;
        SceneManager.MoveGameObjectToScene(dirLightObj, levelScene);

        // 3. Точка спавна кошки
        GameObject spawnPointObj = new GameObject("SpawnPoint");
        spawnPointObj.transform.position = Vector3.zero;
        spawnPointObj.AddComponent<CatSpawnPoint>();
        SceneManager.MoveGameObjectToScene(spawnPointObj, levelScene);

        // 4. Кошка
        GameObject cat = BuildCat(catOrangeMat, catWhiteMat, catPinkMat, catBlackMat, Vector3.zero);
        CatWander wander = cat.GetComponent<CatWander>();
        CatDirectControl directControl = cat.GetComponent<CatDirectControl>();
        SceneManager.MoveGameObjectToScene(cat, levelScene);

        // 5. Камера с CameraFollow и ScreenAwake
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        camObj.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(0, 6f, -8f);
        cam.transform.rotation = Quaternion.Euler(30f, 0, 0);
        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        follow.target = cat.transform;
        follow.offset = new Vector3(0, 6f, -8f);
        follow.smooth = 4f;
        camObj.AddComponent<ScreenAwake>();
        SceneManager.MoveGameObjectToScene(camObj, levelScene);

        // 6. Менеджеры управления
        GameObject managers = new GameObject("Managers");
        TapToMove tap = managers.AddComponent<TapToMove>();
        tap.cat = wander;
        tap.cam = cam;
        tap.groundMask = ~0;
        tap.tapMarkerPrefab = markerPrefab;
        managers.AddComponent<ScreenAwake>();
        SceneManager.MoveGameObjectToScene(managers, levelScene);

        // 7. Coin Spawner
        int coinsRequired = GameState.GetCoinsRequiredForLevel(levelNumber);
        GameObject spawnerObj = new GameObject("CoinSpawner");
        CoinSpawner spawner = spawnerObj.AddComponent<CoinSpawner>();
        spawner.coinPrefab = coinPrefab;
        spawner.cat = cat.transform;
        spawner.maxCoins = Mathf.Clamp(10 + levelNumber * 2, 12, 25);
        spawner.spawnRadius = 15f;
        spawner.minDistanceFromCat = 3f;
        SceneManager.MoveGameObjectToScene(spawnerObj, levelScene);

        // 7.5 Портал перехода на следующий уровень (+10 монет за каждый уровень)
        string nextScene = GameState.GetNextSceneName(levelNumber);
        GameObject portalObj = CreatePortalObject(portalRedMat, portalGreenMat, portalFrameMat, new Vector3(0f, 0f, 15f), nextScene, coinsRequired, levelNumber);
        SceneManager.MoveGameObjectToScene(portalObj, levelScene);

        // 7.6 Геометрия домов (большие кубики в произвольном порядке)
        GameObject housesObj = LevelHousesBuilder.BuildHouses(levelNumber, GetOrCreateHouseMaterials(null), clearExisting: false, snapToPhysicsGround: false);
        SceneManager.MoveGameObjectToScene(housesObj, levelScene);

        // 8. UI Canvas
        GameObject canvasObj = new GameObject("UI_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
        esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        SceneManager.MoveGameObjectToScene(esObj, levelScene);

        GameObject scoreTextObj = new GameObject("ScoreText");
        scoreTextObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI tmp = scoreTextObj.AddComponent<TextMeshProUGUI>();
        tmp.text = "Монетки: 0";
        tmp.fontSize = 42;
        tmp.color = new Color(1f, 0.95f, 0.2f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.TopRight;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-40f, -40f);
        rt.sizeDelta = new Vector2(450f, 80f);

        GameObject progressTextObj = new GameObject("ProgressText");
        progressTextObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI progTmp = progressTextObj.AddComponent<TextMeshProUGUI>();
        progTmp.text = $"Уровень {levelNumber}: 0 / {coinsRequired}";
        progTmp.fontSize = 28;
        progTmp.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        progTmp.fontStyle = FontStyles.Normal;
        progTmp.alignment = TextAlignmentOptions.TopRight;
        RectTransform progRt = progTmp.rectTransform;
        progRt.anchorMin = new Vector2(1f, 1f);
        progRt.anchorMax = new Vector2(1f, 1f);
        progRt.pivot = new Vector2(1f, 1f);
        progRt.anchoredPosition = new Vector2(-40f, -100f);
        progRt.sizeDelta = new Vector2(520f, 50f);

        // Виртуальный джойстик
        CreateJoystickUI(canvasObj.transform, directControl, startActive: true);

        GameObject scoreMgrObj = new GameObject("ScoreManager");
        ScoreManager sm = scoreMgrObj.AddComponent<ScoreManager>();
        sm.scoreText = tmp;
        sm.progressText = progTmp;
        SceneManager.MoveGameObjectToScene(canvasObj, levelScene);
        SceneManager.MoveGameObjectToScene(scoreMgrObj, levelScene);

        // Сохраняем сцену уровня и выгружаем её
        EditorSceneManager.SaveScene(levelScene, levelPath);
        EditorSceneManager.CloseScene(levelScene, true);
        Debug.Log($"CatWalk: Сцена Level {levelNumber} сохранена ({levelPath}), портал → {nextScene} за {coinsRequired} монет.");
    }

    static GameObject CreateJoystickUI(Transform parentCanvas, CatDirectControl directControl, bool startActive)
    {
        GameObject joyBg = new GameObject("VirtualJoystick");
        joyBg.transform.SetParent(parentCanvas, false);

        RectTransform bgRt = joyBg.AddComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0f);
        bgRt.anchorMax = new Vector2(0f, 0f);
        bgRt.pivot = new Vector2(0.5f, 0.5f);
        bgRt.anchoredPosition = new Vector2(180f, 180f);
        bgRt.sizeDelta = new Vector2(240f, 240f);

        Image bgImg = joyBg.AddComponent<Image>();
        bgImg.color = new Color(0.16f, 0.12f, 0.08f, 0.55f);

        GameObject handleObj = new GameObject("Handle");
        handleObj.transform.SetParent(joyBg.transform, false);

        RectTransform handleRt = handleObj.AddComponent<RectTransform>();
        handleRt.anchorMin = new Vector2(0.5f, 0.5f);
        handleRt.anchorMax = new Vector2(0.5f, 0.5f);
        handleRt.pivot = new Vector2(0.5f, 0.5f);
        handleRt.anchoredPosition = Vector2.zero;
        handleRt.sizeDelta = new Vector2(100f, 100f);

        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = new Color(1f, 0.86f, 0.45f, 0.92f);
        handleImg.raycastTarget = false;

        VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
        joystick.handle = handleRt;
        joystick.maxRadius = 85f;
        joystick.cat = directControl;

        joyBg.SetActive(startActive);
        return joyBg;
    }

    public static int EnsureEmptyLevelsExist(int totalLevels = 10)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        int created = 0;
        for (int i = 1; i <= totalLevels; i++)
        {
            string levelPath = $"Assets/Scenes/Level{i}.unity";
            if (File.Exists(levelPath)) continue;

            Scene emptyScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(emptyScene, levelPath);
            EditorSceneManager.CloseScene(emptyScene, true);
            created++;
        }

        if (created > 0) AssetDatabase.Refresh();
        return created;
    }

    public static void UpdateBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>();
        var candidates = new List<string> { "Assets/Scenes/SampleScene.unity" };
        for (int i = 1; i <= 10; i++)
        {
            candidates.Add($"Assets/Scenes/Level{i}.unity");
        }

        foreach (var p in candidates)
        {
            if (File.Exists(p))
            {
                scenes.Add(new EditorBuildSettingsScene(p, true));
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("CatWalk: Build Settings обновлены, активных сцен: " + scenes.Count);
    }
    static void EnsureNewInputSystem()
    {
        UnityEngine.Object[] projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (projectSettings != null && projectSettings.Length > 0)
        {
            SerializedObject ps = new SerializedObject(projectSettings[0]);
            SerializedProperty aih = ps.FindProperty("activeInputHandler");
            if (aih != null && aih.intValue != 1)
            {
                aih.intValue = 1; // 1 = Input System Package (New)
                ps.ApplyModifiedProperties();
            }
        }
    }
}
