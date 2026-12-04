using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public static class PortalAutoSetup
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
        EnsurePortalInScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GameState.SyncWithScene(scene.name);
        EnsurePortalInScene();
    }

    public static void EnsurePortalInScene()
    {
        // На пустых уровнях без игрока портал автоматически не создаём
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            CatWander wander = Object.FindFirstObjectByType<CatWander>();
            if (wander != null) player = wander.gameObject;
        }
        if (player == null) return;

        // Если портал уже есть в сцене, ничего не дублируем
        LevelPortal existing = Object.FindFirstObjectByType<LevelPortal>(FindObjectsInactive.Include);
        if (existing != null) return;

        int level = GameState.GetLevelFromSceneName(SceneManager.GetActiveScene().name);
        int coinsReq = GameState.GetCoinsRequiredForLevel(level);
        string nextScene = GameState.GetNextSceneName(level);

        Vector3 portalPos = new Vector3(0f, 0f, 15f);
        if (Physics.Raycast(new Vector3(portalPos.x, 50f, portalPos.z), Vector3.down, out RaycastHit hit, 120f))
        {
            portalPos.y = hit.point.y;
        }
        else
        {
            portalPos.y = player.transform.position.y;
        }

        CreateRuntimePortal(portalPos, nextScene, coinsReq, level);
    }

    public static GameObject CreateRuntimePortal(Vector3 position, string nextScene, int coinsReq, int currentLevel)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material frameMat = CreateMat(shader, new Color(0.4f, 0.3f, 0.15f, 1f), Color.black, 0.85f, 0.6f);
        Material redMat = CreateMat(shader, new Color(0.95f, 0.15f, 0.15f, 0.9f), new Color(1f, 0.15f, 0.15f) * 1.5f, 0.1f, 0.5f);
        Material greenMat = CreateMat(shader, new Color(0.15f, 0.95f, 0.35f, 0.9f), new Color(0.2f, 1f, 0.4f) * 2f, 0.1f, 0.5f);

        GameObject portal = new GameObject("Portal");
        portal.transform.position = position;

        CreateVisualPart("Column_Left", PrimitiveType.Cylinder, portal.transform,
            new Vector3(-1.0f, 1.5f, 0f), new Vector3(0.35f, 1.5f, 0.35f), frameMat);
        CreateVisualPart("Column_Right", PrimitiveType.Cylinder, portal.transform,
            new Vector3(1.0f, 1.5f, 0f), new Vector3(0.35f, 1.5f, 0.35f), frameMat);
        CreateVisualPart("Arch_Top", PrimitiveType.Cube, portal.transform,
            new Vector3(0f, 3.1f, 0f), new Vector3(2.4f, 0.3f, 0.5f), frameMat);

        GameObject lockedVis = CreateVisualPart("LockedVisual", PrimitiveType.Cube, portal.transform,
            new Vector3(0f, 1.5f, 0f), new Vector3(1.6f, 2.9f, 0.15f), redMat);

        GameObject unlockedVis = CreateVisualPart("UnlockedVisual", PrimitiveType.Cube, portal.transform,
            new Vector3(0f, 1.5f, 0f), new Vector3(1.6f, 2.9f, 0.15f), greenMat);
        unlockedVis.SetActive(false);

        GameObject hintObj = new GameObject("LockedHint");
        hintObj.transform.SetParent(portal.transform, false);
        hintObj.transform.localPosition = new Vector3(0f, 3.7f, 0f);
        TextMeshPro hintTmp = hintObj.AddComponent<TextMeshPro>();
        string dest = currentLevel >= GameState.TotalLevels ? "ФИНАЛ" : $"Уровень {currentLevel + 1}";
        hintTmp.text = $"ПОРТАЛ → {dest}\nНужно монет: 0 / {coinsReq}";
        hintTmp.fontSize = 4;
        hintTmp.alignment = TextAlignmentOptions.Center;
        hintTmp.color = new Color(1f, 0.85f, 0.4f);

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

    private static GameObject CreateVisualPart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Object.Destroy(col);
        }
        return go;
    }

    private static Material CreateMat(Shader shader, Color color, Color emission, float metallic, float smoothness)
    {
        if (shader == null) return null;
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission != Color.black && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        return mat;
    }
}
