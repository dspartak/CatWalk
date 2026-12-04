using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelPortal : MonoBehaviour
{
    [Header("Переход")]
    public string nextSceneName = "Level2";
    public int coinsRequired = 20;

    [Header("Визуал")]
    public GameObject lockedVisual;    // красный «закрыто»
    public GameObject unlockedVisual;  // зелёный «открыто»
    public GameObject lockedHint;      // подсказка «Собери 20 монет»

    [Header("Звук (опционально)")]
    public AudioClip unlockSound;
    public AudioClip enterSound;

    private bool unlocked = false;
    private bool transitioning = false;

    void Start()
    {
        GameState.CoinsRequired = coinsRequired;
        if (ScoreManager.Instance != null) ScoreManager.Instance.RefreshUI();
        RefreshState();
    }

    void Update()
    {
        // Перепроверяем состояние
        RefreshState();

        // Дополнительная надёжная проверка дистанции для CharacterController
        if (unlocked && !transitioning)
        {
            GameObject cat = GameObject.FindGameObjectWithTag("Player");
            if (cat != null)
            {
                Vector3 p = transform.position;
                p.y = cat.transform.position.y;
                if (Vector3.Distance(cat.transform.position, p) < 1.3f)
                {
                    EnterPortal();
                }
            }
        }
    }

    public void RefreshState()
    {
        bool shouldBeUnlocked = GameState.Coins >= coinsRequired;

        if (shouldBeUnlocked != unlocked)
        {
            unlocked = shouldBeUnlocked;
            ApplyVisuals();

            if (unlocked && unlockSound != null)
                AudioSource.PlayClipAtPoint(unlockSound, transform.position);
        }
    }

    void ApplyVisuals()
    {
        if (lockedVisual != null) lockedVisual.SetActive(!unlocked);
        if (unlockedVisual != null) unlockedVisual.SetActive(unlocked);
        if (lockedHint != null) lockedHint.SetActive(!unlocked);
    }

    void OnTriggerEnter(Collider other)
    {
        if (transitioning) return;
        if (!unlocked) return;
        if (!other.CompareTag("Player")) return;

        EnterPortal();
    }

    void EnterPortal()
    {
        if (transitioning) return;
        transitioning = true;

        if (enterSound != null)
            AudioSource.PlayClipAtPoint(enterSound, transform.position);

        Debug.Log("CatWalk: Переход через портал на сцену '" + nextSceneName + "' с " + GameState.Coins + " монетками!");
        SceneManager.LoadScene(nextSceneName);
    }
}
