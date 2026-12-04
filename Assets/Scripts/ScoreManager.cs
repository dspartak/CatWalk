using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI progressText; // отображает «12 / 20»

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
            Instance.RefreshUI();
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        RefreshUI();
    }

    public void Add(int v)
    {
        GameState.Coins += v;
        RefreshUI();

        // Уведомляем портал, что счёт изменился
        LevelPortal[] portals = Object.FindObjectsByType<LevelPortal>();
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
            progressText.text = GameState.Coins + " / " + GameState.CoinsRequired;
    }

    // Обратная совместимость с UpdateUI
    public void UpdateUI()
    {
        RefreshUI();
    }
}
