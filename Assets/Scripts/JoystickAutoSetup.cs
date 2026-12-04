using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public static class JoystickAutoSetup
{
    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!initialized)
        {
            initialized = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        EnsureJoystickInScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureJoystickInScene();
    }

    public static void EnsureJoystickInScene()
    {
        // Ищем котика; на пустых уровнях без игрока джойстик не создаём
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            CatWander wander = Object.FindFirstObjectByType<CatWander>();
            if (wander != null) player = wander.gameObject;
        }
        if (player == null) return;

        // Гарантируем компонент CatDirectControl на котике
        CatDirectControl directControl = player.GetComponent<CatDirectControl>();
        if (directControl == null)
        {
            directControl = player.AddComponent<CatDirectControl>();
            Transform visuals = player.transform.Find("Visuals");
            if (visuals != null) directControl.body = visuals;
        }

        // Проверяем, не создан ли уже VirtualJoystick (включая скрытый под меню)
        VirtualJoystick existing = Object.FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (existing.cat == null) existing.cat = directControl;
            LinkToMainMenu(existing.gameObject);
            return;
        }

        // Находим или создаём Canvas
        Canvas canvas = FindTargetCanvas();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("UI_Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        // Гарантируем EventSystem
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            InputSystemUIInputModule uiModule = es.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        GameObject joyObj = CreateJoystickUI(canvas.transform, directControl);

        // Помещаем джойстик ниже MainMenu / SplashScreen в иерархии Canvas
        Transform menuTransform = canvas.transform.Find("MainMenu");
        if (menuTransform != null)
        {
            joyObj.transform.SetSiblingIndex(menuTransform.GetSiblingIndex());
        }

        LinkToMainMenu(joyObj);
    }

    public static GameObject CreateJoystickUI(Transform parentCanvas, CatDirectControl directControl)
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

        return joyBg;
    }

    private static Canvas FindTargetCanvas()
    {
        GameObject named = GameObject.Find("UI_Canvas");
        if (named != null)
        {
            Canvas c = named.GetComponent<Canvas>();
            if (c != null) return c;
        }
        return Object.FindFirstObjectByType<Canvas>();
    }

    private static void LinkToMainMenu(GameObject joyObj)
    {
        MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
        if (menu != null)
        {
            menu.joystickUI = joyObj;
            joyObj.SetActive(!menu.isMenuOpen);
        }
    }
}
