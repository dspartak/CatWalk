using UnityEngine;

public static class GameState
{
    public static int Coins = 0;

    // Сколько монеток нужно для перехода — задаётся в Inspector у LevelPortal,
    // но храним и здесь, чтобы UI мог показать «X / 20».
    public static int CoinsRequired = 20;

    public static void ResetIfNeeded()
    {
        // Сброс для «новой игры»
        Coins = 0;
    }
}
