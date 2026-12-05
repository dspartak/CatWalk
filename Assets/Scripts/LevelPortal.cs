using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class LevelPortal : MonoBehaviour
{
    [Header("Авто-настройка по номеру уровня")]
    [Tooltip("Автоматически задавать nextSceneName и coinsRequired (+10 за каждый уровень: 20, 30, 40... 110)")]
    public bool autoConfigureByLevel = true;

    [Header("Переход")]
    public string nextSceneName = "Level2";
    public int coinsRequired = 20;
    public float enterDistance = 1.6f;

    [Header("Визуал")]
    public GameObject lockedVisual;    // красный «закрыто»
    public GameObject unlockedVisual;  // зелёный «открыто»
    public GameObject lockedHint;      // подсказка над порталом

    [Header("Звук (опционально)")]
    public AudioClip unlockSound;
    public AudioClip enterSound;

    private TMP_Text hintLabel;
    private int currentLevel = 1;
    private bool unlocked = false;
    private bool transitioning = false;

    void Start()
    {
        ConfigureForCurrentScene();

        if (lockedHint != null)
        {
            hintLabel = lockedHint.GetComponentInChildren<TMP_Text>(true);
        }

        GameState.CoinsRequired = coinsRequired;
        if (ScoreManager.Instance != null) ScoreManager.Instance.RefreshUI();

        ApplyVisuals();
        RefreshState();
    }

    public void ConfigureForCurrentScene()
    {
        string activeSceneName = SceneManager.GetActiveScene().name;
        GameState.SyncWithScene(activeSceneName);
        currentLevel = GameState.CurrentLevel;

        if (autoConfigureByLevel)
        {
            coinsRequired = GameState.GetCoinsRequiredForLevel(currentLevel);
            nextSceneName = GameState.GetNextSceneName(currentLevel);
        }
    }

    void Update()
    {
        // Перепроверяем состояние
        RefreshState();

        // Не переходить, пока открыто главное меню или уже идёт поездка на автобусе
        if (BusTransitionController.IsTransitioning)
            return;

        if (MainMenuController.Instance != null && MainMenuController.Instance.isMenuOpen)
            return;

        // Дополнительная надёжная проверка дистанции для CharacterController
        if (unlocked && !transitioning)
        {
            GameObject cat = GameObject.FindGameObjectWithTag("Player");
            if (cat == null)
            {
                CatDirectControl dc = Object.FindFirstObjectByType<CatDirectControl>();
                if (dc != null) cat = dc.gameObject;
            }
            if (cat != null)
            {
                Vector3 p = transform.position;
                p.y = cat.transform.position.y;
                if (Vector3.Distance(cat.transform.position, p) < enterDistance)
                {
                    EnterPortal();
                }
            }
        }
    }

    public void RefreshState()
    {
        bool shouldBeUnlocked = GameState.LevelCoins >= coinsRequired;

        if (shouldBeUnlocked != unlocked)
        {
            unlocked = shouldBeUnlocked;
            ApplyVisuals();

            if (unlocked && unlockSound != null)
                AudioSource.PlayClipAtPoint(unlockSound, transform.position);
        }

        UpdateHintText();
    }

    void ApplyVisuals()
    {
        if (lockedVisual != null) lockedVisual.SetActive(!unlocked);
        if (unlockedVisual != null) unlockedVisual.SetActive(unlocked);
        if (lockedHint != null) lockedHint.SetActive(true);
        UpdateHintText();
    }

    void UpdateHintText()
    {
        if (hintLabel == null) return;

        bool isFinalLevel = currentLevel >= GameState.TotalLevels;
        string destinationLabel = isFinalLevel ? "ФИНАЛ" : $"Уровень {currentLevel + 1}";

        if (unlocked)
        {
            hintLabel.text = $"ОСТАНОВКА ОТКРЫТА!\nАвтобус → {destinationLabel}";
            hintLabel.color = new Color(0.35f, 1f, 0.45f);
        }
        else
        {
            int collected = Mathf.Min(GameState.LevelCoins, coinsRequired);
            hintLabel.text = $"АВТОБУС → {destinationLabel}\nНужно монет: {collected} / {coinsRequired}";
            hintLabel.color = new Color(1f, 0.85f, 0.4f);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (transitioning) return;
        if (!unlocked) return;
        if (!other.CompareTag("Player")) return;
        if (MainMenuController.Instance != null && MainMenuController.Instance.isMenuOpen) return;

        EnterPortal();
    }

    void EnterPortal()
    {
        if (transitioning || BusTransitionController.IsTransitioning) return;

        if (string.IsNullOrEmpty(nextSceneName) || !Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError($"CatWalk: Сцена '{nextSceneName}' не найдена в Build Settings! Добавьте сцены Level1..Level10 в Build Settings.");
            return;
        }

        transitioning = true;
        VirtualJoystick.ClearDragState();

        if (enterSound != null)
            AudioSource.PlayClipAtPoint(enterSound, transform.position);

        GameObject cat = GameObject.FindGameObjectWithTag("Player");
        if (cat == null)
        {
            CatDirectControl dc = Object.FindFirstObjectByType<CatDirectControl>();
            if (dc != null) cat = dc.gameObject;
        }

        bool isFinalLevel = currentLevel >= GameState.TotalLevels;
        Debug.Log($"CatWalk: Вызов автобуса-кубика с уровня {currentLevel} на '{nextSceneName}' (собрано на уровне: {GameState.LevelCoins}/{coinsRequired}, всего: {GameState.Coins})!");
        BusTransitionController.StartTransition(cat, transform.position, nextSceneName, currentLevel, isFinalLevel);
    }
}
