using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Строит стилизованную воксельно-кубическую полосатую кошку с синим рюкзачком
/// (общий код для CatWalkSceneBuilder в редакторе, EmptyLevelAutoSetup и BusTransitionController в рантайме).
/// </summary>
public static class VoxelCatBuilder
{
    public struct CatPalette
    {
        public Material fur;
        public Material stripe;
        public Material cream;
        public Material packBlue;
        public Material packDark;
        public Material eyeYellow;
        public Material eyeBlack;
    }

    private static bool initialized;
    private static CatPalette cachedRuntimePalette;
    private static bool hasCachedRuntimePalette;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!initialized)
        {
            initialized = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        UpgradeExistingCatIfNeeded();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UpgradeExistingCatIfNeeded();
    }

    public static void UpgradeExistingCatIfNeeded()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            CatWander wander = UnityEngine.Object.FindAnyObjectByType<CatWander>();
            if (wander != null) player = wander.gameObject;
        }
        if (player == null) return;

        Transform visuals = player.transform.Find("Visuals");
        if (visuals == null) return;
        if (visuals.Find("VoxelCatModel") != null) return;

        for (int i = visuals.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.Destroy(visuals.GetChild(i).gameObject);
        }

        BuildVisuals(visuals, GetRuntimePalette());
    }

    public static CatPalette CreatePalette(Func<string, Color, float, Material> materialFactory)
    {
        return new CatPalette
        {
            fur = materialFactory("Cat_TabbyFur_Mat", new Color(0.58f, 0.37f, 0.22f), 0.25f),
            stripe = materialFactory("Cat_TabbyStripe_Mat", new Color(0.22f, 0.12f, 0.07f), 0.25f),
            cream = materialFactory("Cat_Cream_Mat", new Color(0.85f, 0.83f, 0.86f), 0.25f),
            packBlue = materialFactory("Cat_BackpackBlue_Mat", new Color(0.17f, 0.36f, 0.70f), 0.35f),
            packDark = materialFactory("Cat_BackpackDark_Mat", new Color(0.10f, 0.22f, 0.48f), 0.35f),
            eyeYellow = materialFactory("Cat_EyeYellow_Mat", new Color(0.88f, 0.86f, 0.42f), 0.45f),
            eyeBlack = materialFactory("Cat_EyeBlack_Mat", new Color(0.08f, 0.07f, 0.09f), 0.60f),
        };
    }

    public static CatPalette GetRuntimePalette()
    {
        if (hasCachedRuntimePalette && cachedRuntimePalette.fur != null)
            return cachedRuntimePalette;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Standard");

        cachedRuntimePalette = CreatePalette((_, color, smooth) =>
        {
            Material m = new Material(shader);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        });
        hasCachedRuntimePalette = true;
        return cachedRuntimePalette;
    }

    public static void BuildVisuals(Transform visualsRoot, CatPalette? paletteOverride = null)
    {
        CatPalette pal = paletteOverride ?? GetRuntimePalette();

        // Маркер, что модель уже воксельная
        GameObject marker = new GameObject("VoxelCatModel");
        marker.transform.SetParent(visualsRoot, false);

        // 1. Туловище и полоски на боках/спине
        CreateCube("Body", visualsRoot, new Vector3(0f, 0.45f, -0.02f), Quaternion.identity, new Vector3(0.44f, 0.38f, 0.62f), pal.fur);
        CreateCube("BodyStripeBackL", visualsRoot, new Vector3(-0.222f, 0.48f, -0.18f), Quaternion.identity, new Vector3(0.018f, 0.24f, 0.048f), pal.stripe);
        CreateCube("BodyStripeBackR", visualsRoot, new Vector3(0.222f, 0.48f, -0.18f), Quaternion.identity, new Vector3(0.018f, 0.24f, 0.048f), pal.stripe);
        CreateCube("BodyStripeMidL", visualsRoot, new Vector3(-0.222f, 0.49f, -0.27f), Quaternion.identity, new Vector3(0.018f, 0.20f, 0.042f), pal.stripe);
        CreateCube("BodyStripeMidR", visualsRoot, new Vector3(0.222f, 0.49f, -0.27f), Quaternion.identity, new Vector3(0.018f, 0.20f, 0.042f), pal.stripe);
        CreateCube("BodyStripeTop", visualsRoot, new Vector3(0f, 0.642f, -0.22f), Quaternion.identity, new Vector3(0.22f, 0.016f, 0.055f), pal.stripe);

        // 2. Синий рюкзачок и ремешок вокруг живота
        CreateCube("BackpackStrap", visualsRoot, new Vector3(0f, 0.45f, 0.03f), Quaternion.identity, new Vector3(0.468f, 0.405f, 0.085f), pal.packDark);
        CreateCube("BackpackMain", visualsRoot, new Vector3(0f, 0.71f, -0.02f), Quaternion.identity, new Vector3(0.38f, 0.15f, 0.34f), pal.packBlue);
        CreateCube("BackpackLid", visualsRoot, new Vector3(0f, 0.80f, -0.02f), Quaternion.identity, new Vector3(0.32f, 0.06f, 0.26f), pal.packBlue);
        CreateCube("BackpackHandle", visualsRoot, new Vector3(0f, 0.836f, -0.02f), Quaternion.identity, new Vector3(0.20f, 0.025f, 0.055f), pal.packDark);
        CreateCube("BackpackPocketL", visualsRoot, new Vector3(-0.20f, 0.70f, -0.02f), Quaternion.identity, new Vector3(0.04f, 0.10f, 0.21f), pal.packDark);
        CreateCube("BackpackPocketR", visualsRoot, new Vector3(0.20f, 0.70f, -0.02f), Quaternion.identity, new Vector3(0.04f, 0.10f, 0.21f), pal.packDark);

        // 3. Голова, полоски на лбу и щеках, мордочка и выразительные глаза
        CreateCube("Head", visualsRoot, new Vector3(0f, 0.57f, 0.44f), Quaternion.identity, new Vector3(0.52f, 0.44f, 0.44f), pal.fur);

        // Полоски на лбу
        CreateCube("HeadStripeC", visualsRoot, new Vector3(0f, 0.793f, 0.45f), Quaternion.identity, new Vector3(0.045f, 0.018f, 0.30f), pal.stripe);
        CreateCube("HeadStripeL", visualsRoot, new Vector3(-0.105f, 0.793f, 0.45f), Quaternion.identity, new Vector3(0.040f, 0.018f, 0.28f), pal.stripe);
        CreateCube("HeadStripeR", visualsRoot, new Vector3(0.105f, 0.793f, 0.45f), Quaternion.identity, new Vector3(0.040f, 0.018f, 0.28f), pal.stripe);

        // Полоски на щеках
        CreateCube("CheekStripeL1", visualsRoot, new Vector3(-0.262f, 0.525f, 0.48f), Quaternion.Euler(18f, 0f, 0f), new Vector3(0.018f, 0.038f, 0.17f), pal.stripe);
        CreateCube("CheekStripeL2", visualsRoot, new Vector3(-0.262f, 0.445f, 0.50f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.018f, 0.034f, 0.14f), pal.stripe);
        CreateCube("CheekStripeR1", visualsRoot, new Vector3(0.262f, 0.525f, 0.48f), Quaternion.Euler(18f, 0f, 0f), new Vector3(0.018f, 0.038f, 0.17f), pal.stripe);
        CreateCube("CheekStripeR2", visualsRoot, new Vector3(0.262f, 0.445f, 0.50f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.018f, 0.034f, 0.14f), pal.stripe);

        // Мордочка и носик
        CreateCube("Muzzle", visualsRoot, new Vector3(0f, 0.455f, 0.675f), Quaternion.identity, new Vector3(0.26f, 0.145f, 0.09f), pal.cream);
        CreateCube("Nose", visualsRoot, new Vector3(0f, 0.50f, 0.722f), Quaternion.identity, new Vector3(0.075f, 0.045f, 0.03f), pal.stripe);
        CreateCube("MouthLine", visualsRoot, new Vector3(0f, 0.435f, 0.722f), Quaternion.identity, new Vector3(0.025f, 0.05f, 0.02f), pal.stripe);

        // Глаза (жёлто-салатовые белки + чёрные зрачки + верхнее веко)
        CreateCube("EyeL_Sclera", visualsRoot, new Vector3(-0.175f, 0.565f, 0.664f), Quaternion.identity, new Vector3(0.070f, 0.10f, 0.025f), pal.eyeYellow);
        CreateCube("EyeL_Pupil", visualsRoot, new Vector3(-0.115f, 0.565f, 0.665f), Quaternion.identity, new Vector3(0.065f, 0.10f, 0.028f), pal.eyeBlack);
        CreateCube("EyeL_Brow", visualsRoot, new Vector3(-0.145f, 0.625f, 0.666f), Quaternion.identity, new Vector3(0.135f, 0.026f, 0.030f), pal.stripe);

        CreateCube("EyeR_Sclera", visualsRoot, new Vector3(0.175f, 0.565f, 0.664f), Quaternion.identity, new Vector3(0.070f, 0.10f, 0.025f), pal.eyeYellow);
        CreateCube("EyeR_Pupil", visualsRoot, new Vector3(0.115f, 0.565f, 0.665f), Quaternion.identity, new Vector3(0.065f, 0.10f, 0.028f), pal.eyeBlack);
        CreateCube("EyeR_Brow", visualsRoot, new Vector3(0.145f, 0.625f, 0.666f), Quaternion.identity, new Vector3(0.135f, 0.026f, 0.030f), pal.stripe);

        // Ушки ступенчатые со светлой серединкой
        BuildEar("EarL", visualsRoot, -0.165f, pal);
        BuildEar("EarR", visualsRoot, 0.165f, pal);

        // 4. Полосатый хвост вверх
        GameObject tailPivot = new GameObject("TailPivot");
        tailPivot.transform.SetParent(visualsRoot, false);
        tailPivot.transform.localPosition = new Vector3(0f, 0.54f, -0.30f);
        tailPivot.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

        for (int s = 0; s < 6; s++)
        {
            Material segMat = (s % 2 == 0) ? pal.fur : pal.stripe;
            CreateCube("TailSeg_" + s, tailPivot.transform, new Vector3(0f, 0.05f + s * 0.09f, 0f), Quaternion.identity, new Vector3(0.105f, 0.095f, 0.105f), segMat);
        }

        // 5. Четыре квадратные лапки с полоской и белыми носочками
        BuildLeg("LegFL", visualsRoot, -0.145f, 0.20f, pal);
        BuildLeg("LegFR", visualsRoot, 0.145f, 0.20f, pal);
        BuildLeg("LegBL", visualsRoot, -0.145f, -0.22f, pal);
        BuildLeg("LegBR", visualsRoot, 0.145f, -0.22f, pal);
    }

    private static void BuildEar(string name, Transform parent, float x, CatPalette pal)
    {
        float tipOffset = x < 0f ? -0.015f : 0.015f;
        CreateCube(name + "_Base", parent, new Vector3(x, 0.845f, 0.42f), Quaternion.identity, new Vector3(0.15f, 0.12f, 0.09f), pal.fur);
        CreateCube(name + "_Tip", parent, new Vector3(x + tipOffset, 0.925f, 0.42f), Quaternion.identity, new Vector3(0.09f, 0.07f, 0.075f), pal.stripe);
        CreateCube(name + "_Inner", parent, new Vector3(x, 0.840f, 0.468f), Quaternion.identity, new Vector3(0.085f, 0.085f, 0.02f), pal.cream);
    }

    private static void BuildLeg(string name, Transform parent, float x, float z, CatPalette pal)
    {
        CreateCube(name + "_Sock", parent, new Vector3(x, 0.035f, z + 0.006f), Quaternion.identity, new Vector3(0.135f, 0.07f, 0.142f), pal.cream);
        CreateCube(name + "_Upper", parent, new Vector3(x, 0.175f, z), Quaternion.identity, new Vector3(0.125f, 0.21f, 0.125f), pal.fur);
        CreateCube(name + "_Stripe", parent, new Vector3(x, 0.125f, z), Quaternion.identity, new Vector3(0.138f, 0.045f, 0.138f), pal.stripe);
    }

    private static void CreateCube(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying)
            {
                col.enabled = false;
                UnityEngine.Object.Destroy(col);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
        }

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
        }
    }
}
