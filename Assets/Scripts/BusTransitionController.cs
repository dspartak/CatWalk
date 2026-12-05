using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Управляет переходом между локациями в виде поездки на процедурном автобусе-кубике:
/// 1. Автобус приезжает к кошке у портала, кошка запрыгивает внутрь.
/// 2. Автобус везёт кошку по дороге с разметкой, деревьями и фонарями к следующей локации.
/// 3. На новой локации автобус привозит кошку, высаживает её и уезжает дальше.
/// </summary>
public class BusTransitionController : MonoBehaviour
{
    public static bool IsTransitioning { get; private set; }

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

    private static readonly Color[] LevelGrassColors = new Color[]
    {
        new Color(0.35f, 0.68f, 0.35f),
        new Color(0.30f, 0.62f, 0.55f),
        new Color(0.76f, 0.64f, 0.36f),
        new Color(0.68f, 0.45f, 0.30f),
        new Color(0.45f, 0.52f, 0.72f),
        new Color(0.58f, 0.44f, 0.66f),
        new Color(0.78f, 0.84f, 0.88f),
        new Color(0.42f, 0.58f, 0.36f),
        new Color(0.72f, 0.42f, 0.38f),
        new Color(0.85f, 0.72f, 0.30f)
    };

    private class CubeBusRig
    {
        public GameObject root;
        public Transform bodyBounce;
        public Transform seatAnchor;
        public Transform exhaustPoint;
        public readonly List<Transform> wheels = new List<Transform>();
    }

    private class ExhaustPuff
    {
        public GameObject go;
        public float age;
        public float lifetime;
        public Vector3 velocity;
    }

    private Shader cachedShader;
    private readonly List<Material> createdMaterials = new List<Material>();
    private Image fadeImage;
    private GameObject bannerObj;
    private TextMeshProUGUI bannerText;
    private Image progressFill;

    public static void StartTransition(GameObject cat, Vector3 pickupPoint, string nextSceneName, int fromLevel, bool isFinalLevel)
    {
        if (IsTransitioning) return;

        IsTransitioning = true;
        VirtualJoystick.ClearDragState();

        GameObject host = new GameObject("BusTransitionController");
        DontDestroyOnLoad(host);
        BusTransitionController ctrl = host.AddComponent<BusTransitionController>();
        ctrl.StartCoroutine(ctrl.RunBusTransition(cat, pickupPoint, nextSceneName, fromLevel, isFinalLevel));
    }

    void OnDestroy()
    {
        IsTransitioning = false;
        foreach (Material m in createdMaterials)
        {
            if (m != null) Destroy(m);
        }
        createdMaterials.Clear();
    }

    private IEnumerator RunBusTransition(GameObject cat, Vector3 pickupPoint, string nextSceneName, int fromLevel, bool isFinalLevel)
    {
        cachedShader = Shader.Find("Universal Render Pipeline/Lit");
        if (cachedShader == null) cachedShader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (cachedShader == null) cachedShader = Shader.Find("Standard");

        int nextLevel = isFinalLevel ? 1 : GameState.GetLevelFromSceneName(nextSceneName);
        string destTitle = isFinalLevel ? "ФИНИШ! НА СТАРТ" : $"УРОВЕНЬ {nextLevel}";

        BuildOverlayUI(destTitle);

        // =====================================================================
        // ФАЗА 1: Приезд автобуса-кубика к кошке и посадка
        // =====================================================================
        yield return StartCoroutine(Phase1_PickupCat(cat, pickupPoint, destTitle));

        // Плавное затемнение перед выездом на трассу
        yield return StartCoroutine(FadeTo(1f, 0.32f));

        // =====================================================================
        // ФАЗА 2: Поездка на автобусе-кубике по дороге к новой локации
        // =====================================================================
        GameObject roadStage = BuildRoadStage(fromLevel, nextLevel, destTitle, out Camera roadCam, out CubeBusRig roadBus, out List<Transform> scrollingProps, out Material exhaustMat);

        if (bannerObj != null) bannerObj.SetActive(true);
        yield return StartCoroutine(FadeTo(0f, 0.32f));

        yield return StartCoroutine(Phase2_DriveAlongRoad(roadStage.transform, roadBus, scrollingProps, exhaustMat, 3.2f));

        // Затемнение и загрузка следующей сцены
        yield return StartCoroutine(FadeTo(1f, 0.32f));
        if (bannerObj != null) bannerObj.SetActive(false);

        if (isFinalLevel)
        {
            GameState.ResetIfNeeded();
        }
        else
        {
            GameState.PrepareForNextLevel(nextSceneName);
        }

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneName);
        if (loadOp != null)
        {
            while (!loadOp.isDone) yield return null;
        }
        else
        {
            SceneManager.LoadScene(nextSceneName);
        }

        // Ждём 1 кадр, чтобы EmptyLevelAutoSetup / ScoreManager / JoystickAutoSetup завершили инициализацию
        yield return null;

        // Убираем сцену дороги и камеру автобуса — в кадр вступает камера новой локации
        if (roadStage != null) Destroy(roadStage);

        // =====================================================================
        // ФАЗА 3: Прибытие на новую локацию, высадка кошки и отъезд автобуса
        // =====================================================================
        if (nextSceneName == "SampleScene")
        {
            // Возврат в главное меню после 10 уровня
            yield return StartCoroutine(FadeTo(0f, 0.35f));
        }
        else
        {
            yield return StartCoroutine(Phase3_ArriveAndDropOff(destTitle));
        }

        IsTransitioning = false;
        Destroy(gameObject);
    }

    private IEnumerator Phase1_PickupCat(GameObject cat, Vector3 pickupPoint, string destTitle)
    {
        if (cat == null) yield break;

        // Отключаем управление кошкой и прячем джойстик на время посадки
        CharacterController cc = cat.GetComponent<CharacterController>();
        CatWander wander = cat.GetComponent<CatWander>();
        CatDirectControl direct = cat.GetComponent<CatDirectControl>();
        if (wander != null) wander.enabled = false;
        if (direct != null) direct.enabled = false;
        if (cc != null) cc.enabled = false;

        VirtualJoystick joy = Object.FindFirstObjectByType<VirtualJoystick>();
        if (joy != null) joy.gameObject.SetActive(false);

        // Определяем направление движения автобуса (слева направо относительно камеры)
        Vector3 driveDir = Vector3.right;
        if (Camera.main != null)
        {
            Vector3 camRight = Camera.main.transform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.01f) driveDir = camRight.normalized;
        }

        Vector3 groundStopPos = new Vector3(pickupPoint.x, cat.transform.position.y, pickupPoint.z);
        Vector3 busStopPos = groundStopPos - Vector3.forward * 1.4f;
        if (Physics.Raycast(busStopPos + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 50f))
        {
            busStopPos.y = hit.point.y;
        }

        // Короткая полоска дороги прямо под местом остановки автобуса
        GameObject stopRoad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stopRoad.name = "BusStopRoadStrip";
        stopRoad.transform.position = busStopPos + new Vector3(0f, 0.03f, 0f);
        stopRoad.transform.rotation = Quaternion.LookRotation(driveDir, Vector3.up);
        stopRoad.transform.localScale = new Vector3(3.4f, 0.06f, 28f);
        RemoveCollider(stopRoad);
        ApplyMaterial(stopRoad, CreateMat(new Color(0.22f, 0.23f, 0.26f), 0f, 0.2f));

        CubeBusRig bus = BuildCubeBus(destTitle, withMiniCatPassenger: false);
        Vector3 busStartPos = busStopPos - driveDir * 11f;
        Vector3 busExitPos = busStopPos + driveDir * 8f;
        Quaternion busRot = Quaternion.LookRotation(driveDir, Vector3.up);

        bus.root.transform.position = busStartPos;
        bus.root.transform.rotation = busRot;

        // Кошка разворачивается к подъезжающему автобусу
        Vector3 lookAtBus = busStopPos - cat.transform.position;
        lookAtBus.y = 0f;
        if (lookAtBus.sqrMagnitude > 0.01f)
            cat.transform.rotation = Quaternion.LookRotation(lookAtBus);

        // 1.1 Автобус-кубик подъезжает и плавно тормозит
        float arriveDuration = 1.35f;
        float t = 0f;
        while (t < arriveDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / arriveDuration);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);

            bus.root.transform.position = Vector3.Lerp(busStartPos, busStopPos, easeOut);
            AnimateBusMotion(bus, (1f - u) * 520f, t, 1f - u * 0.6f);
            yield return null;
        }
        bus.root.transform.position = busStopPos;

        // 1.2 Кошка с прыжком садится в автобус
        Vector3 catStart = cat.transform.position;
        float hopDuration = 0.55f;
        t = 0f;
        while (t < hopDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / hopDuration);
            Vector3 targetSeat = bus.seatAnchor.position;
            Vector3 pos = Vector3.Lerp(catStart, targetSeat, u);
            pos.y += Mathf.Sin(u * Mathf.PI) * 1.4f;
            cat.transform.position = pos;
            cat.transform.rotation = Quaternion.Slerp(cat.transform.rotation, busRot, u);
            yield return null;
        }

        cat.transform.SetParent(bus.seatAnchor, true);
        cat.transform.localPosition = Vector3.zero;
        cat.transform.localRotation = Quaternion.identity;

        // 1.3 Автобус трогается и начинает ехать вперёд
        float departDuration = 0.65f;
        t = 0f;
        while (t < departDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / departDuration);
            float easeIn = u * u;
            bus.root.transform.position = Vector3.Lerp(busStopPos, busExitPos, easeIn);
            AnimateBusMotion(bus, u * 620f, t, 0.8f);
            yield return null;
        }

        // Открепляем кошку перед выгрузкой сцены, чтобы она спокойно выгрузилась вместе со сценой
        cat.transform.SetParent(null, true);
    }

    private GameObject BuildRoadStage(
        int fromLevel,
        int nextLevel,
        string destTitle,
        out Camera roadCam,
        out CubeBusRig roadBus,
        out List<Transform> scrollingProps,
        out Material exhaustMat)
    {
        GameObject stage = new GameObject("BusRoadStage");
        stage.transform.SetParent(transform, false);
        stage.transform.position = new Vector3(0f, 260f, 0f);

        int skyIdx = Mathf.Clamp(nextLevel - 1, 0, LevelSkyColors.Length - 1);
        int grassIdx = Mathf.Clamp(nextLevel - 1, 0, LevelGrassColors.Length - 1);

        Material asphaltMat = CreateMat(new Color(0.20f, 0.21f, 0.25f), 0f, 0.25f);
        Material curbMat = CreateMat(new Color(0.75f, 0.74f, 0.70f), 0f, 0.2f);
        Material dashMat = CreateMat(new Color(1f, 0.86f, 0.22f), 0f, 0.3f, new Color(1f, 0.82f, 0.2f) * 0.4f);
        Material grassMat = CreateMat(LevelGrassColors[grassIdx], 0f, 0.2f);
        Material trunkMat = CreateMat(new Color(0.45f, 0.28f, 0.14f), 0f, 0.2f);
        Material leavesMat = CreateMat(new Color(0.18f, 0.56f, 0.24f), 0f, 0.25f);
        Material poleMat = CreateMat(new Color(0.28f, 0.24f, 0.20f), 0.7f, 0.5f);
        Material lampGlowMat = CreateMat(new Color(1f, 0.92f, 0.55f), 0f, 0.8f, new Color(1f, 0.88f, 0.45f) * 2.2f);
        exhaustMat = CreateMat(new Color(0.95f, 0.95f, 0.98f, 0.75f), 0f, 0.1f);

        // Освещение сцены дороги
        GameObject lightObj = new GameObject("RoadLight");
        lightObj.transform.SetParent(stage.transform, false);
        Light light = lightObj.AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        light.color = new Color(1f, 0.95f, 0.85f);
        light.intensity = 1.35f;

        // Трава по бокам
        GameObject grass = CreateBox("Grass", stage.transform, new Vector3(0f, -0.15f, 20f), new Vector3(120f, 0.2f, 160f), grassMat);

        // Асфальтовая дорога
        CreateBox("Asphalt", stage.transform, new Vector3(0f, 0f, 20f), new Vector3(6.2f, 0.12f, 160f), asphaltMat);

        // Бордюры
        CreateBox("CurbLeft", stage.transform, new Vector3(-3.35f, 0.08f, 20f), new Vector3(0.5f, 0.22f, 160f), curbMat);
        CreateBox("CurbRight", stage.transform, new Vector3(3.35f, 0.08f, 20f), new Vector3(0.5f, 0.22f, 160f), curbMat);

        scrollingProps = new List<Transform>();

        // Бегущая жёлтая разметка по центру дороги (14 полос)
        for (int i = 0; i < 14; i++)
        {
            GameObject dash = CreateBox($"Dash_{i}", stage.transform, new Vector3(0f, 0.075f, -20f + i * 8f), new Vector3(0.28f, 0.03f, 3.6f), dashMat);
            scrollingProps.Add(dash.transform);
        }

        // Мелькающие придорожные деревья и фонари с обеих сторон
        for (int i = 0; i < 14; i++)
        {
            float zPos = -20f + i * 8f;
            float xOffsetLeft = -5.5f - (i % 3) * 1.8f;
            float xOffsetRight = 5.5f + ((i + 1) % 3) * 1.8f;

            GameObject treeL = CreateStylizedTree($"TreeL_{i}", stage.transform, new Vector3(xOffsetLeft, 0f, zPos), trunkMat, leavesMat, 0.85f + (i % 3) * 0.2f);
            GameObject treeR = CreateStylizedTree($"TreeR_{i}", stage.transform, new Vector3(xOffsetRight, 0f, zPos + 3.5f), trunkMat, leavesMat, 0.9f + ((i + 1) % 3) * 0.2f);
            scrollingProps.Add(treeL.transform);
            scrollingProps.Add(treeR.transform);

            if (i % 2 == 0)
            {
                GameObject lampL = CreateStreetLamp($"LampL_{i}", stage.transform, new Vector3(-4.1f, 0f, zPos + 1.5f), poleMat, lampGlowMat, true);
                GameObject lampR = CreateStreetLamp($"LampR_{i}", stage.transform, new Vector3(4.1f, 0f, zPos + 5.5f), poleMat, lampGlowMat, false);
                scrollingProps.Add(lampL.transform);
                scrollingProps.Add(lampR.transform);
            }
        }

        // Дорожный указатель «→ УРОВЕНЬ N»
        GameObject sign = CreateRoadSign(stage.transform, new Vector3(4.4f, 0f, 48f), poleMat, dashMat, destTitle);
        scrollingProps.Add(sign.transform);

        // Автобус-кубик с котиком-пассажиром едет по центру дороги
        roadBus = BuildCubeBus(destTitle, withMiniCatPassenger: true);
        roadBus.root.transform.SetParent(stage.transform, false);
        roadBus.root.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        roadBus.root.transform.localRotation = Quaternion.identity;

        // Камера поездки (без AudioListener, чтобы не было дубликатов)
        GameObject camObj = new GameObject("BusRoadCamera");
        camObj.transform.SetParent(stage.transform, false);
        camObj.transform.localPosition = new Vector3(4.8f, 3.1f, -5.2f);
        camObj.transform.LookAt(stage.transform.position + new Vector3(0f, 1.1f, 2.2f));
        roadCam = camObj.AddComponent<Camera>();
        roadCam.clearFlags = CameraClearFlags.SolidColor;
        roadCam.backgroundColor = LevelSkyColors[skyIdx];
        roadCam.fieldOfView = 52f;
        roadCam.depth = 50f;

        return stage;
    }

    private IEnumerator Phase2_DriveAlongRoad(
        Transform stageTransform,
        CubeBusRig bus,
        List<Transform> scrollingProps,
        Material exhaustMat,
        float duration)
    {
        float speed = 22f;
        float wrapMinZ = -24f;
        float wrapSpan = 112f; // 14 * 8
        float puffTimer = 0f;
        List<ExhaustPuff> puffs = new List<ExhaustPuff>();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float progress = Mathf.Clamp01(elapsed / duration);

            if (progressFill != null)
                progressFill.rectTransform.anchorMax = new Vector2(progress, 1f);

            // Прокрутка дороги, разметки, деревьев и фонарей
            for (int i = 0; i < scrollingProps.Count; i++)
            {
                Transform tr = scrollingProps[i];
                if (tr == null) continue;
                Vector3 lp = tr.localPosition;
                lp.z -= speed * dt;
                if (lp.z < wrapMinZ) lp.z += wrapSpan;
                tr.localPosition = lp;
            }

            // Колёса и покачивание автобуса-кубика
            AnimateBusMotion(bus, 760f, elapsed, 1f);

            // Лёгкое «подруливание» по полосе
            Vector3 busPos = bus.root.transform.localPosition;
            busPos.x = Mathf.Sin(elapsed * 1.9f) * 0.25f;
            bus.root.transform.localPosition = busPos;

            // Облачка выхлопа позади автобуса
            puffTimer -= dt;
            if (puffTimer <= 0f && bus.exhaustPoint != null)
            {
                puffTimer = 0.14f;
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = "ExhaustPuff";
                puff.transform.SetParent(stageTransform, true);
                puff.transform.position = bus.exhaustPoint.position;
                puff.transform.localScale = Vector3.one * 0.26f;
                RemoveCollider(puff);
                ApplyMaterial(puff, exhaustMat);
                puffs.Add(new ExhaustPuff
                {
                    go = puff,
                    age = 0f,
                    lifetime = 0.7f,
                    velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.7f, 1.3f), -speed * 0.45f)
                });
            }

            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                ExhaustPuff p = puffs[i];
                p.age += dt;
                if (p.age >= p.lifetime || p.go == null)
                {
                    if (p.go != null) Destroy(p.go);
                    puffs.RemoveAt(i);
                    continue;
                }
                float k = p.age / p.lifetime;
                p.go.transform.position += p.velocity * dt;
                float s = Mathf.Lerp(0.26f, 0.72f, k) * (1f - k * 0.55f);
                p.go.transform.localScale = Vector3.one * Mathf.Max(0.05f, s);
            }

            yield return null;
        }
    }

    private IEnumerator Phase3_ArriveAndDropOff(string destTitle)
    {
        GameObject newCat = GameObject.FindGameObjectWithTag("Player");
        if (newCat == null)
        {
            CatWander w = Object.FindFirstObjectByType<CatWander>();
            if (w != null) newCat = w.gameObject;
        }

        if (newCat == null)
        {
            yield return StartCoroutine(FadeTo(0f, 0.35f));
            yield break;
        }

        CharacterController cc = newCat.GetComponent<CharacterController>();
        CatWander wander = newCat.GetComponent<CatWander>();
        CatDirectControl direct = newCat.GetComponent<CatDirectControl>();
        if (wander != null) wander.enabled = false;
        if (direct != null) direct.enabled = false;
        if (cc != null) cc.enabled = false;

        VirtualJoystick joy = Object.FindFirstObjectByType<VirtualJoystick>();
        if (joy != null) joy.gameObject.SetActive(false);

        Vector3 dropCenter = new Vector3(0f, newCat.transform.position.y, 0f);
        if (Physics.Raycast(dropCenter + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 50f))
        {
            dropCenter.y = hit.point.y;
        }

        Vector3 driveDir = Vector3.right;
        CubeBusRig arrivalBus = BuildCubeBus(destTitle, withMiniCatPassenger: false);
        Vector3 busStart = dropCenter - driveDir * 8f + Vector3.forward * 2.2f;
        Vector3 busStop = dropCenter + Vector3.forward * 2.2f;
        Vector3 busDepart = dropCenter + driveDir * 18f + Vector3.forward * 2.2f;
        Quaternion busRot = Quaternion.LookRotation(driveDir, Vector3.up);

        arrivalBus.root.transform.position = busStart;
        arrivalBus.root.transform.rotation = busRot;

        // Сажаем нового котика в прибывающий автобус
        newCat.transform.SetParent(arrivalBus.seatAnchor, false);
        newCat.transform.localPosition = Vector3.zero;
        newCat.transform.localRotation = Quaternion.identity;

        // Плавно проявляем экран, пока автобус подъезжает к центру нового уровня
        StartCoroutine(FadeTo(0f, 0.35f));

        float arriveTime = 0.85f;
        float t = 0f;
        while (t < arriveTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / arriveTime);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);
            arrivalBus.root.transform.position = Vector3.Lerp(busStart, busStop, easeOut);
            AnimateBusMotion(arrivalBus, (1f - u) * 520f, t, 1f - u * 0.6f);
            yield return null;
        }
        arrivalBus.root.transform.position = busStop;

        // Кошка выпрыгивает из автобуса на новую локацию
        newCat.transform.SetParent(null, true);
        Vector3 hopStart = newCat.transform.position;
        Vector3 landPos = dropCenter + new Vector3(0f, 0.1f, 0f);
        float hopTime = 0.45f;
        t = 0f;
        while (t < hopTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / hopTime);
            Vector3 pos = Vector3.Lerp(hopStart, landPos, u);
            pos.y += Mathf.Sin(u * Mathf.PI) * 1.3f;
            newCat.transform.position = pos;
            newCat.transform.rotation = Quaternion.Slerp(newCat.transform.rotation, Quaternion.identity, u);
            yield return null;
        }
        newCat.transform.position = landPos;

        // Возвращаем игроку управление кошкой и джойстик
        if (cc != null) cc.enabled = true;
        if (wander != null) wander.enabled = true;
        if (direct != null) direct.enabled = true;
        if (joy != null) joy.gameObject.SetActive(true);
        IsTransitioning = false;

        // Автобус весело уезжает дальше и исчезает
        float leaveTime = 1.25f;
        t = 0f;
        while (t < leaveTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / leaveTime);
            float easeIn = u * u;
            arrivalBus.root.transform.position = Vector3.Lerp(busStop, busDepart, easeIn);
            AnimateBusMotion(arrivalBus, u * 680f, t, 0.9f);
            yield return null;
        }

        if (arrivalBus.root != null) Destroy(arrivalBus.root);
    }

    private CubeBusRig BuildCubeBus(string routeText, bool withMiniCatPassenger)
    {
        CubeBusRig rig = new CubeBusRig();
        rig.root = new GameObject("CubeBus");

        GameObject bounceObj = new GameObject("BodyBounce");
        bounceObj.transform.SetParent(rig.root.transform, false);
        rig.bodyBounce = bounceObj.transform;

        Material busYellowMat = CreateMat(new Color(1f, 0.72f, 0.14f), 0.15f, 0.55f);
        Material busStripeMat = CreateMat(new Color(0.90f, 0.36f, 0.12f), 0.1f, 0.45f);
        Material busRoofMat = CreateMat(new Color(0.98f, 0.94f, 0.84f), 0.1f, 0.5f);
        Material glassMat = CreateMat(new Color(0.45f, 0.80f, 0.98f, 0.85f), 0.2f, 0.9f);
        Material bumperMat = CreateMat(new Color(0.26f, 0.26f, 0.30f), 0.6f, 0.4f);
        Material tireMat = CreateMat(new Color(0.12f, 0.12f, 0.14f), 0f, 0.25f);
        Material hubMat = CreateMat(new Color(0.82f, 0.84f, 0.86f), 0.7f, 0.7f);
        Material headlightMat = CreateMat(new Color(1f, 0.98f, 0.82f), 0f, 0.9f, new Color(1f, 0.95f, 0.6f) * 2.2f);
        Material taillightMat = CreateMat(new Color(1f, 0.18f, 0.15f), 0f, 0.8f, new Color(1f, 0.15f, 0.1f) * 1.8f);

        // Главный кузов-кубик
        CreateBox("Chassis", bounceObj.transform, new Vector3(0f, 0.95f, 0f), new Vector3(1.9f, 1.25f, 3.3f), busYellowMat);
        // Яркая полоса вдоль кузова
        CreateBox("SideStripe", bounceObj.transform, new Vector3(0f, 0.68f, 0f), new Vector3(1.94f, 0.22f, 3.34f), busStripeMat);
        // Белая крыша-кубик (с местом под котика-пассажира)
        CreateBox("Roof", bounceObj.transform, new Vector3(0f, 1.63f, -0.15f), new Vector3(1.82f, 0.14f, 2.85f), busRoofMat);

        // Лобовое стекло и боковые окна
        CreateBox("Windshield", bounceObj.transform, new Vector3(0f, 1.15f, 1.66f), new Vector3(1.62f, 0.58f, 0.06f), glassMat);
        CreateBox("RearWindow", bounceObj.transform, new Vector3(0f, 1.15f, -1.66f), new Vector3(1.56f, 0.52f, 0.06f), glassMat);
        for (int i = -1; i <= 1; i++)
        {
            float wz = i * 0.92f;
            CreateBox($"WindowL_{i}", bounceObj.transform, new Vector3(-0.96f, 1.15f, wz), new Vector3(0.06f, 0.52f, 0.72f), glassMat);
            CreateBox($"WindowR_{i}", bounceObj.transform, new Vector3(0.96f, 1.15f, wz), new Vector3(0.06f, 0.52f, 0.72f), glassMat);
        }

        // Бамперы
        CreateBox("BumperFront", bounceObj.transform, new Vector3(0f, 0.42f, 1.72f), new Vector3(1.98f, 0.20f, 0.18f), bumperMat);
        CreateBox("BumperRear", bounceObj.transform, new Vector3(0f, 0.42f, -1.72f), new Vector3(1.98f, 0.20f, 0.18f), bumperMat);

        // Фары и задние огни
        CreateBox("HeadlightL", bounceObj.transform, new Vector3(-0.62f, 0.66f, 1.67f), new Vector3(0.32f, 0.20f, 0.08f), headlightMat);
        CreateBox("HeadlightR", bounceObj.transform, new Vector3(0.62f, 0.66f, 1.67f), new Vector3(0.32f, 0.20f, 0.08f), headlightMat);
        CreateBox("TaillightL", bounceObj.transform, new Vector3(-0.65f, 0.66f, -1.67f), new Vector3(0.28f, 0.18f, 0.08f), taillightMat);
        CreateBox("TaillightR", bounceObj.transform, new Vector3(0.65f, 0.66f, -1.67f), new Vector3(0.28f, 0.18f, 0.08f), taillightMat);

        // Табличка маршрута на крыше
        CreateBox("RouteBoard", bounceObj.transform, new Vector3(0f, 1.92f, 0.95f), new Vector3(1.45f, 0.42f, 0.16f), bumperMat);
        GameObject signTxtObj = new GameObject("RouteText");
        signTxtObj.transform.SetParent(bounceObj.transform, false);
        signTxtObj.transform.localPosition = new Vector3(0f, 1.92f, 1.05f);
        signTxtObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMeshPro signTmp = signTxtObj.AddComponent<TextMeshPro>();
        signTmp.text = "CAT BUS\n" + routeText;
        signTmp.fontSize = 1.7f;
        signTmp.alignment = TextAlignmentOptions.Center;
        signTmp.color = new Color(1f, 0.92f, 0.45f);

        // 4 вращающихся колеса
        Vector3[] wheelPositions = new Vector3[]
        {
            new Vector3(-0.98f, 0.34f, 1.05f),
            new Vector3(0.98f, 0.34f, 1.05f),
            new Vector3(-0.98f, 0.34f, -1.05f),
            new Vector3(0.98f, 0.34f, -1.05f)
        };
        for (int i = 0; i < wheelPositions.Length; i++)
        {
            GameObject wheelPivot = new GameObject($"Wheel_{i}");
            wheelPivot.transform.SetParent(rig.root.transform, false);
            wheelPivot.transform.localPosition = wheelPositions[i];

            GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "Tire";
            tire.transform.SetParent(wheelPivot.transform, false);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.68f, 0.18f, 0.68f);
            RemoveCollider(tire);
            ApplyMaterial(tire, tireMat);

            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hub.name = "Hub";
            hub.transform.SetParent(wheelPivot.transform, false);
            hub.transform.localScale = new Vector3(0.40f, 0.24f, 0.24f);
            RemoveCollider(hub);
            ApplyMaterial(hub, hubMat);

            rig.wheels.Add(wheelPivot.transform);
        }

        // Посадочное место на открытой смотровой площадке крыши (чтобы котика было видно!)
        GameObject seatObj = new GameObject("SeatAnchor");
        seatObj.transform.SetParent(bounceObj.transform, false);
        seatObj.transform.localPosition = new Vector3(0f, 1.66f, -0.35f);
        rig.seatAnchor = seatObj.transform;

        // Точка выхлопа
        GameObject exhaustObj = new GameObject("ExhaustPoint");
        exhaustObj.transform.SetParent(bounceObj.transform, false);
        exhaustObj.transform.localPosition = new Vector3(-0.55f, 0.36f, -1.85f);
        rig.exhaustPoint = exhaustObj.transform;

        if (withMiniCatPassenger)
        {
            BuildMiniCatPassenger(rig.seatAnchor);
        }

        return rig;
    }

    private void BuildMiniCatPassenger(Transform parent)
    {
        Material orange = CreateMat(new Color(0.95f, 0.55f, 0.2f), 0f, 0.35f);
        Material white = CreateMat(new Color(0.95f, 0.95f, 0.95f), 0f, 0.35f);
        Material pink = CreateMat(new Color(0.96f, 0.65f, 0.7f), 0f, 0.4f);
        Material black = CreateMat(new Color(0.1f, 0.1f, 0.1f), 0f, 0.5f);

        GameObject cat = new GameObject("CatPassenger");
        cat.transform.SetParent(parent, false);
        cat.transform.localPosition = Vector3.zero;

        CreatePrimitivePart("Body", PrimitiveType.Capsule, cat.transform, new Vector3(0, 0.45f, 0), Quaternion.Euler(90f, 0, 0), new Vector3(0.35f, 0.5f, 0.6f), orange);
        CreatePrimitivePart("Head", PrimitiveType.Sphere, cat.transform, new Vector3(0, 0.8f, 0.55f), Quaternion.identity, Vector3.one * 0.5f, orange);
        CreatePrimitivePart("EarL", PrimitiveType.Cylinder, cat.transform, new Vector3(-0.15f, 1.1f, 0.5f), Quaternion.Euler(15f, 0, -20f), new Vector3(0.1f, 0.15f, 0.05f), orange);
        CreatePrimitivePart("EarR", PrimitiveType.Cylinder, cat.transform, new Vector3(0.15f, 1.1f, 0.5f), Quaternion.Euler(15f, 0, 20f), new Vector3(0.1f, 0.15f, 0.05f), orange);
        CreatePrimitivePart("Nose", PrimitiveType.Sphere, cat.transform, new Vector3(0, 0.77f, 0.82f), Quaternion.identity, new Vector3(0.08f, 0.06f, 0.08f), pink);
        CreatePrimitivePart("EyeL", PrimitiveType.Sphere, cat.transform, new Vector3(-0.12f, 0.9f, 0.75f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.04f), black);
        CreatePrimitivePart("EyeR", PrimitiveType.Sphere, cat.transform, new Vector3(0.12f, 0.9f, 0.75f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.04f), black);
        CreatePrimitivePart("Tail", PrimitiveType.Capsule, cat.transform, new Vector3(0, 0.55f, -0.6f), Quaternion.Euler(30f, 0, 0), new Vector3(0.08f, 0.45f, 0.08f), orange);
        CreatePrimitivePart("LegFL", PrimitiveType.Cylinder, cat.transform, new Vector3(-0.15f, 0.22f, 0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePrimitivePart("LegFR", PrimitiveType.Cylinder, cat.transform, new Vector3(0.15f, 0.22f, 0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePrimitivePart("LegBL", PrimitiveType.Cylinder, cat.transform, new Vector3(-0.15f, 0.22f, -0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
        CreatePrimitivePart("LegBR", PrimitiveType.Cylinder, cat.transform, new Vector3(0.15f, 0.22f, -0.3f), Quaternion.identity, new Vector3(0.08f, 0.25f, 0.08f), white);
    }

    private void AnimateBusMotion(CubeBusRig bus, float wheelDegPerSec, float time, float bounceIntensity)
    {
        for (int i = 0; i < bus.wheels.Count; i++)
        {
            if (bus.wheels[i] != null)
                bus.wheels[i].Rotate(Vector3.right, wheelDegPerSec * Time.deltaTime, Space.Self);
        }

        if (bus.bodyBounce != null)
        {
            float bobY = Mathf.Abs(Mathf.Sin(time * 14f)) * 0.055f * bounceIntensity;
            float rollZ = Mathf.Sin(time * 7f) * 1.4f * bounceIntensity;
            bus.bodyBounce.localPosition = new Vector3(0f, bobY, 0f);
            bus.bodyBounce.localRotation = Quaternion.Euler(0f, 0f, rollZ);
        }
    }

    private void BuildOverlayUI(string destTitle)
    {
        GameObject canvasObj = new GameObject("BusTransitionCanvas");
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Баннер сверху во время поездки
        bannerObj = new GameObject("TripBanner");
        bannerObj.transform.SetParent(canvasObj.transform, false);
        RectTransform brt = bannerObj.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -36f);
        brt.sizeDelta = new Vector2(680f, 118f);

        Image bBg = bannerObj.AddComponent<Image>();
        bBg.color = new Color(0.12f, 0.09f, 0.07f, 0.86f);
        bBg.raycastTarget = false;

        GameObject txtObj = new GameObject("TripText");
        txtObj.transform.SetParent(bannerObj.transform, false);
        bannerText = txtObj.AddComponent<TextMeshProUGUI>();
        bannerText.text = $"ЕДЕМ НА АВТОБУСЕ → {destTitle}";
        bannerText.fontSize = 34;
        bannerText.fontStyle = FontStyles.Bold;
        bannerText.color = new Color(1f, 0.90f, 0.45f);
        bannerText.alignment = TextAlignmentOptions.Center;
        bannerText.raycastTarget = false;
        RectTransform trt = bannerText.rectTransform;
        trt.anchorMin = new Vector2(0f, 0.35f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        // Прогресс-бар поездки
        GameObject barBgObj = new GameObject("ProgressBarBG");
        barBgObj.transform.SetParent(bannerObj.transform, false);
        RectTransform barBgRt = barBgObj.AddComponent<RectTransform>();
        barBgRt.anchorMin = new Vector2(0.08f, 0.14f);
        barBgRt.anchorMax = new Vector2(0.92f, 0.30f);
        barBgRt.offsetMin = Vector2.zero;
        barBgRt.offsetMax = Vector2.zero;
        Image barBgImg = barBgObj.AddComponent<Image>();
        barBgImg.color = new Color(0.28f, 0.22f, 0.18f, 1f);
        barBgImg.raycastTarget = false;

        GameObject fillObj = new GameObject("ProgressFill");
        fillObj.transform.SetParent(barBgObj.transform, false);
        RectTransform fillRt = fillObj.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        progressFill = fillObj.AddComponent<Image>();
        progressFill.color = new Color(1f, 0.78f, 0.20f, 1f);
        progressFill.raycastTarget = false;

        bannerObj.SetActive(false);

        // Затемнение перехода поверх всего
        GameObject fadeObj = new GameObject("FadeOverlay");
        fadeObj.transform.SetParent(canvasObj.transform, false);
        RectTransform frt = fadeObj.AddComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        fadeImage = fadeObj.AddComponent<Image>();
        fadeImage.color = new Color(0.07f, 0.05f, 0.04f, 0f);
        fadeImage.raycastTarget = false;
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (fadeImage == null) yield break;

        Color c = fadeImage.color;
        float startAlpha = c.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(t / duration));
            fadeImage.color = c;
            yield return null;
        }
        c.a = targetAlpha;
        fadeImage.color = c;
    }

    private GameObject CreateStylizedTree(string name, Transform parent, Vector3 localPos, Material trunkMat, Material leavesMat, float scale)
    {
        GameObject tree = new GameObject(name);
        tree.transform.SetParent(parent, false);
        tree.transform.localPosition = localPos;
        tree.transform.localScale = Vector3.one * scale;

        CreatePrimitivePart("Trunk", PrimitiveType.Cylinder, tree.transform, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(0.45f, 1.0f, 0.45f), trunkMat);
        CreateBox("Crown1", tree.transform, new Vector3(0f, 2.3f, 0f), new Vector3(2.2f, 1.5f, 2.2f), leavesMat);
        CreateBox("Crown2", tree.transform, new Vector3(0f, 3.4f, 0f), new Vector3(1.4f, 1.2f, 1.4f), leavesMat);
        return tree;
    }

    private GameObject CreateStreetLamp(string name, Transform parent, Vector3 localPos, Material poleMat, Material glowMat, bool onLeftSide)
    {
        GameObject lamp = new GameObject(name);
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = localPos;

        float armDir = onLeftSide ? 1f : -1f;
        CreatePrimitivePart("Pole", PrimitiveType.Cylinder, lamp.transform, new Vector3(0f, 2.2f, 0f), Quaternion.identity, new Vector3(0.16f, 2.2f, 0.16f), poleMat);
        CreateBox("Arm", lamp.transform, new Vector3(armDir * 0.55f, 4.3f, 0f), new Vector3(1.2f, 0.14f, 0.14f), poleMat);
        CreateBox("Bulb", lamp.transform, new Vector3(armDir * 1.05f, 4.12f, 0f), new Vector3(0.35f, 0.25f, 0.35f), glowMat);
        return lamp;
    }

    private GameObject CreateRoadSign(Transform parent, Vector3 localPos, Material poleMat, Material boardMat, string label)
    {
        GameObject sign = new GameObject("DestinationSign");
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPos;

        CreatePrimitivePart("Post", PrimitiveType.Cylinder, sign.transform, new Vector3(0f, 1.4f, 0f), Quaternion.identity, new Vector3(0.16f, 1.4f, 0.16f), poleMat);
        CreateBox("Board", sign.transform, new Vector3(0f, 2.7f, 0f), new Vector3(2.8f, 1.1f, 0.15f), boardMat);

        GameObject txtObj = new GameObject("SignText");
        txtObj.transform.SetParent(sign.transform, false);
        txtObj.transform.localPosition = new Vector3(0f, 2.7f, -0.10f);
        TextMeshPro tmp = txtObj.AddComponent<TextMeshPro>();
        tmp.text = "→ " + label;
        tmp.fontSize = 3.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.12f, 0.08f, 0.04f);

        return sign;
    }

    private GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        return CreatePrimitivePart(name, PrimitiveType.Cube, parent, localPos, Quaternion.identity, localScale, mat);
    }

    private GameObject CreatePrimitivePart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        RemoveCollider(go);
        ApplyMaterial(go, mat);
        return go;
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Destroy(col);
        }
    }

    private Material CreateMat(Color color, float metallic, float smoothness, Color emission = default)
    {
        if (cachedShader == null) return null;
        Material mat = new Material(cachedShader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission != default && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        createdMaterials.Add(mat);
        return mat;
    }

    private static void ApplyMaterial(GameObject go, Material mat)
    {
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
    }
}
