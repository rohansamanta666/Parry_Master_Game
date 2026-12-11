using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum FightState { Fighting, Victory, Defeat }

// Watches for the end of the fight and handles restarting (R).
public class GameManager : MonoBehaviour
{
    [SerializeField] private PlayerCombat player;
    [SerializeField] private BossController boss;
    [SerializeField] private GameUI ui;

    public FightState State { get; private set; } = FightState.Fighting;

    private void Awake()
    {
        Time.timeScale = 1f; // in case we restarted during a parry hit-stop
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
        {
            Restart();
            return;
        }

        if (State != FightState.Fighting)
            return;

        if (boss.IsDead) EndFight(FightState.Victory);
        else if (player.IsDead) EndFight(FightState.Defeat);
    }

    private void EndFight(FightState result)
    {
        State = result;
        boss.Halt();
        player.Freeze();
        ui.ShowEndScreen(result == FightState.Victory);
    }

    // Reloading the scene puts every object back exactly as it was saved.
    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
