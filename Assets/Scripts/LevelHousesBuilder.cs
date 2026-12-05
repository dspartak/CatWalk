using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Генерирует геометрию домов (большие кубики в произвольном порядке) на каждом уровне.
/// Работает как в рантайме (если в сцене ещё нет объекта Houses), так и из CatWalkSceneBuilder в редакторе.
/// </summary>
public static class LevelHousesBuilder
{
    private struct PlacedHouse
    {
        public Vector2 center;
        public float radius;
    }

    private static readonly Color[] DefaultHouseColors = new Color[]
    {
        new Color(0.84f, 0.76f, 0.64f), // тёплый бежевый
        new Color(0.72f, 0.44f, 0.36f), // терракотовый кирпич
        new Color(0.50f, 0.56f, 0.64f), // сланцево-серый
        new Color(0.90f, 0.86f, 0.74f), // светло-кремовый
        new Color(0.46f, 0.60f, 0.58f)  // приглушённый серо-зелёный
    };

    private static bool initialized;
    private static Material[] cachedRuntimeMaterials;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!initialized)
        {
            initialized = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        EnsureHousesIfPlayableScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureHousesIfPlayableScene();
    }

    public static void EnsureHousesIfPlayableScene()
    {
        // На пустых шаблонах без игрока (и без EmptyLevelAutoSetup) дома не создаём
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            CatWander wander = Object.FindAnyObjectByType<CatWander>();
            if (wander != null) player = wander.gameObject;
        }
        if (player == null) return;

        if (GameObject.Find("Houses") != null) return;

        int level = GameState.GetLevelFromSceneName(SceneManager.GetActiveScene().name);
        BuildHouses(level, null, clearExisting: false);
    }

    public static GameObject BuildHouses(int levelNumber, Material[] materials = null, bool clearExisting = true, bool snapToPhysicsGround = true)
    {
        if (clearExisting)
        {
            GameObject old = GameObject.Find("Houses");
            if (old != null)
            {
                if (Application.isPlaying) Object.Destroy(old);
                else Object.DestroyImmediate(old);
            }
        }

        Material[] palette = (materials != null && materials.Length > 0) ? materials : GetRuntimePalette();

        GameObject root = new GameObject("Houses");
        Physics.SyncTransforms();

        int count = 14 + (Mathf.Max(1, levelNumber) % 4) * 2;
        System.Random rng = new System.Random(levelNumber * 9173 + 137);
        List<PlacedHouse> placed = new List<PlacedHouse>(count);

        int attempts = 0;
        int maxAttempts = count * 35;

        while (placed.Count < count && attempts < maxAttempts)
        {
            attempts++;

            float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float dist = Mathf.Lerp(7.5f, 22.0f, (float)rng.NextDouble());
            float x = Mathf.Cos(angle) * dist;
            float z = Mathf.Sin(angle) * dist;

            float width = Mathf.Lerp(3.0f, 6.5f, (float)rng.NextDouble());
            float depth = Mathf.Lerp(3.0f, 6.5f, (float)rng.NextDouble());
            float height = Mathf.Lerp(3.5f, 9.5f, (float)rng.NextDouble());
            float halfDiag = 0.5f * Mathf.Sqrt(width * width + depth * depth);

            Vector2 center = new Vector2(x, z);
            if (!IsSpotClear(center, halfDiag, placed))
                continue;

            float groundY = 0f;
            if (snapToPhysicsGround && !TrySampleOpenGroundY(x, z, out groundY))
                continue;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = $"House_{(placed.Count + 1):D2}";
            cube.transform.SetParent(root.transform, false);
            cube.transform.position = new Vector3(x, groundY + height * 0.5f - 0.15f, z);
            cube.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            cube.transform.localScale = new Vector3(width, height, depth);

            MeshRenderer mr = cube.GetComponent<MeshRenderer>();
            if (mr != null && palette != null && palette.Length > 0)
            {
                mr.sharedMaterial = palette[rng.Next(palette.Length)];
            }

            placed.Add(new PlacedHouse { center = center, radius = halfDiag });
        }

        return root;
    }

    private static bool IsSpotClear(Vector2 pos, float halfDiag, List<PlacedHouse> placed)
    {
        // Свободная зона вокруг спавна котика (0, 0)
        if (Vector2.Distance(pos, Vector2.zero) < 5.5f + halfDiag)
            return false;

        // Свободная зона вокруг портала (0, 15)
        if (Vector2.Distance(pos, new Vector2(0f, 15f)) < 5.0f + halfDiag)
            return false;

        // Свободные полосы для проезда автобуса при посадке и высадке
        if (Mathf.Abs(pos.x) < 10.5f &&
            (Mathf.Abs(pos.y - 2.2f) < 2.6f + halfDiag || Mathf.Abs(pos.y - 13.6f) < 2.6f + halfDiag))
            return false;

        for (int i = 0; i < placed.Count; i++)
        {
            if (Vector2.Distance(pos, placed[i].center) < placed[i].radius + halfDiag + 1.2f)
                return false;
        }

        return true;
    }

    private static bool TrySampleOpenGroundY(float x, float z, out float groundY)
    {
        groundY = 0f;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 50f, z), Vector3.down, 120f);
        if (hits == null || hits.Length == 0)
            return false;

        bool found = false;
        float bestY = float.MinValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.gameObject.name.StartsWith("House_")) continue;

            float y = hits[i].point.y;
            if (!found || y > bestY)
            {
                bestY = y;
                found = true;
            }
        }

        // Если луч попал высоко (например, в крону дерева на SampleScene), пропускаем это место
        if (!found || bestY > 2.5f)
            return false;

        groundY = bestY;
        return true;
    }

    private static Material[] GetRuntimePalette()
    {
        if (cachedRuntimeMaterials != null && cachedRuntimeMaterials.Length > 0 && cachedRuntimeMaterials[0] != null)
            return cachedRuntimeMaterials;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        cachedRuntimeMaterials = new Material[DefaultHouseColors.Length];
        for (int i = 0; i < DefaultHouseColors.Length; i++)
        {
            Material mat = new Material(shader);
            mat.color = DefaultHouseColors[i];
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", DefaultHouseColors[i]);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            cachedRuntimeMaterials[i] = mat;
        }
        return cachedRuntimeMaterials;
    }
}
