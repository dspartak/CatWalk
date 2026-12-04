using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI progressText; // отображает «Уровень 1: 12 / 20»

    // Свойство для полной обратной совместимости со старым кодом
    public int score
    {
        get => GameState.Coins;
        set
        {
            GameState.Coins = value;
            RefreshUI();
        }
    }

    void Awake()
    {
        // Singleton между сценами
        if (Instance != null && Instance != this)
        {
            // Передаём ссылки на UI новой сцены живому Singleton'у
            if (scoreText != null) Instance.scoreText = scoreText;
            Instance.progressText = progressText;
            GameState.SyncWithScene(SceneManager.GetActiveScene().name);
            Instance.RefreshUI();
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameState.SyncWithScene(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    void Start()
    {
        RefreshUI();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GameState.SyncWithScene(scene.name);
        RefreshUI();
    }

    public void Add(int v)
    {
        GameState.AddCoins(v);
        RefreshUI();

        // Уведомляем все порталы на уровне, что счёт изменился
        LevelPortal[] portals = Object.FindObjectsByType<LevelPortal>(FindObjectsSortMode.None);
        foreach (var p in portals)
        {
            if (p != null) p.RefreshState();
        }
    }

    public void RefreshUI()
    {
        if (scoreText != null)
            scoreText.text = "Монетки: " + GameState.Coins;

        if (progressText != null)
            progressText.text = $"Уровень {GameState.CurrentLevel}: {GameState.LevelCoins} / {GameState.CoinsRequired}";
    }

    // Обратная совместимость с UpdateUI
    public void UpdateUI()
    {
        RefreshUI();
    }
}
