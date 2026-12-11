using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for Part 9: the Sword Slam and its floor shockwave.
// Jumps use the real Space key on a virtual keyboard, so they go through the normal jump code.
public class SwordSlamTests
{
    private PlayerCombat player;
    private PlayerController controller;
    private BossController boss;
    private GameManager game;

    private Keyboard keyboard;
    private InputSettings.BackgroundBehavior savedBackgroundBehavior;
    private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        InputSettings settings = InputSystem.settings;
        savedBackgroundBehavior = settings.backgroundBehavior;
        savedEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();

        SceneManager.LoadScene("Arena");
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false; // each test starts the slam itself
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
        InputSystem.settings.backgroundBehavior = savedBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
    }

    private void FindFightObjects()
    {
        player = Object.FindAnyObjectByType<PlayerCombat>();
        controller = Object.FindAnyObjectByType<PlayerController>();
        boss = Object.FindAnyObjectByType<BossController>();
        game = Object.FindAnyObjectByType<GameManager>();
    }

    // ---------------- helpers ----------------

    private static ShockWave[] Waves() => Object.FindObjectsByType<ShockWave>();
    private Bounds PlayerBounds => controller.GetComponent<Collider2D>().bounds;

    // Player on the floor (or at a given height) at a distance from the boss (negative = left of it, in front).
    private void PlacePlayer(float offsetFromBoss, float y = -3.4f)
    {
        Vector2 at = new Vector2(boss.transform.position.x + offsetFromBoss, y);
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = at;
        body.linearVelocity = Vector2.zero;
        controller.transform.position = at;
        Physics2D.SyncTransforms();
    }

    // Starts a slam and returns the wave once the sword hits the floor.
    private IEnumerator SlamAndWaitForWave(System.Action<ShockWave> gotWave)
    {
        boss.StartMove(BossMove.Slam);
        float timeout = 2f;
        while (Waves().Length == 0 && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(1, Waves().Length, "one shockwave per slam");
        gotWave(Waves()[0]);
    }

    // Distance from the wave's leading edge to the player's near edge. The waves in these tests travel left.
    private float Gap(ShockWave wave) => wave.Hitbox.min.x - PlayerBounds.max.x;

    private IEnumerator WaitUntilWavesAreGone()
    {
        float timeout = 4f;
        while (Waves().Length > 0 && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(0, Waves().Length, "the wave was removed at the arena edge");
    }

    // ---------------- the move and the wave ----------------

    [UnityTest]
    public IEnumerator TuningMatchesSpec()
    {
        Assert.AreEqual(0.85f, boss.SlamTimings.windup, 0.0001f);
        Assert.AreEqual(9f, boss.WaveSpeed, 0.0001f);
        Assert.AreEqual(1f, boss.WaveHeight, 0.0001f);
        Assert.AreEqual(1.2f, boss.WaveWidth, 0.0001f);
        boss.StartMove(BossMove.Slam);
        Assert.AreEqual(6f, boss.SlamCooldownLeft, 0.0001f, "slam cooldown");
        yield break;
    }

    [UnityTest]
    public IEnumerator SlamHasATellThenSendsOneFloorWaveTheCommittedWay()
    {
        float bossX = boss.transform.position.x;
        PlacePlayer(-5f);
        boss.StartMove(BossMove.Slam); // committed facing: left, toward the player
        yield return new WaitForSeconds(boss.SlamTimings.windup * 0.6f);
        Assert.AreEqual(BossState.Windup, boss.State, "sword raised, pausing");
        Assert.AreEqual(0, Waves().Length, "no wave during the tell");

        PlacePlayer(3.5f); // the player slips behind the boss during the pause: the wave still goes left
        yield return new WaitForSeconds(boss.SlamTimings.windup * 0.4f + 0.05f);
        Assert.AreEqual(1, Waves().Length);
        ShockWave wave = Waves()[0];
        float firstX = wave.transform.position.x;
        Assert.Less(firstX, bossX, "spawned at the impact point in front of the boss");
        Assert.AreEqual(-4f, wave.Hitbox.min.y, 0.001f, "sits on the floor");
        Assert.AreEqual(boss.WaveHeight, wave.Hitbox.size.y, 0.001f);
        Assert.AreEqual(boss.WaveWidth, wave.Hitbox.size.x, 0.001f);

        // The visible spikes have exactly the hitbox's height and width.
        Bounds art = new Bounds(wave.transform.position, Vector3.zero);
        bool first = true;
        foreach (SpriteRenderer spike in wave.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!spike.enabled) continue;
            if (first) { art = spike.bounds; first = false; }
            else art.Encapsulate(spike.bounds);
        }
        Assert.AreEqual(wave.Hitbox.max.y, art.max.y, 0.01f, "the tallest spike reaches exactly the hitbox top");
        Assert.AreEqual(wave.Hitbox.min.x, art.min.x, 0.01f);
        Assert.AreEqual(wave.Hitbox.max.x, art.max.x, 0.01f);

        yield return new WaitForSeconds(0.2f);
        Assert.Less(wave.transform.position.x, firstX - 1f, "it travels forward (left)");
        Assert.AreEqual(5, player.Hearts, "it never reaches a player behind the boss");
        yield return WaitUntilWavesAreGone();
    }

    // ---------------- what costs a heart ----------------

    [UnityTest]
    public IEnumerator StandingStillCostsOneHeart()
    {
        PlacePlayer(-5f);
        yield return SlamAndWaitForWave(_ => { });
        yield return WaitUntilWavesAreGone();
        Assert.AreEqual(4, player.Hearts);
    }

    [UnityTest]
    public IEnumerator ParryingCostsOneHeart()
    {
        PlacePlayer(-5f);
        controller.SetFacing(1); // facing the incoming wave
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        bool wasParrying = false;
        while (!wave.IsSpent)
        {
            if (Gap(wave) < 0.15f && !player.IsParrying)
                player.TryParry();
            yield return null;
            if (wave.IsSpent) wasParrying = player.IsParrying || wasParrying;
        }
        Assert.IsTrue(wasParrying, "J was active when the wave hit");
        yield return WaitUntilWavesAreGone();
        Assert.AreEqual(4, player.Hearts, "J cannot parry the wave");
        Assert.AreEqual(boss.MaxHealth, boss.Health, "no parry damage either");
    }

    [UnityTest]
    public IEnumerator GroundLevelShadowDashCostsOneHeart()
    {
        PlacePlayer(-6f);
        controller.SetFacing(1); // dash into the incoming wave
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        while (Gap(wave) > 0.3f)
            yield return null;
        controller.TryStartDash();
        bool dashingWhenHit = false;
        while (!wave.IsSpent && controller.IsDashing)
            yield return null;
        dashingWhenHit = wave.IsSpent;
        yield return WaitUntilWavesAreGone();

        Assert.IsTrue(dashingWhenHit, "the hit landed during the dash");
        Assert.AreEqual(4, player.Hearts, "a ground-level shadow dash does not protect");
    }

    [UnityTest]
    public IEnumerator OneWaveCannotTakeTwoHearts()
    {
        float playerX = boss.transform.position.x - 5f;
        PlacePlayer(-5f);
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        while (wave != null && wave.transform.position.x > playerX - 2f)
        {
            PlacePlayer(playerX - boss.transform.position.x); // held in place through the whole wave
            yield return null;
        }
        Assert.AreEqual(4, player.Hearts, "the whole wave passed through the player: exactly 1 heart");
        yield return WaitUntilWavesAreGone();
        Assert.AreEqual(4, player.Hearts);
    }

    // ---------------- jumping over it ----------------

    [UnityTest]
    public IEnumerator TimedJumpClearsTheWave()
    {
        PlacePlayer(-6f);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        while (Gap(wave) > boss.WaveSpeed * 0.2f) // press Space 0.2 s before the wave arrives
            yield return null;
        Press(Key.Space); // a full (held) jump
        bool passedUnder = false;
        float timeout = 1.5f;
        while (wave != null && timeout > 0f)
        {
            passedUnder |= wave.Hitbox.max.x < PlayerBounds.min.x;
            timeout -= Time.deltaTime;
            yield return null;
        }
        ReleaseAll();
        Assert.IsTrue(passedUnder, "the wave went under the player");
        Assert.AreEqual(5, player.Hearts, "a well-timed jump clears it");
    }

    [UnityTest]
    public IEnumerator LateLowJumpStillOverlapsAndCostsOneHeart()
    {
        PlacePlayer(-6f);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        while (Gap(wave) > 0.45f) // about 0.05 s before it arrives: far too late
            yield return null;
        Press(Key.Space);  // a quick tap: short hop
        float highestFeetBeforeHit = PlayerBounds.min.y;
        int frames = 0;
        float timeout = 1f;
        while (!wave.IsSpent && timeout > 0f)
        {
            yield return null;
            if (++frames == 2) ReleaseAll();
            if (!wave.IsSpent) highestFeetBeforeHit = Mathf.Max(highestFeetBeforeHit, PlayerBounds.min.y);
            timeout -= Time.deltaTime;
        }
        ReleaseAll();
        Assert.IsTrue(wave.IsSpent);
        Assert.Greater(highestFeetBeforeHit, -4f + 0.05f, "the player had left the floor...");
        yield return WaitUntilWavesAreGone();
        Assert.AreEqual(4, player.Hearts, "...but was still low enough to overlap it");
    }

    [UnityTest]
    public IEnumerator AerialDashCarriesThePlayerOverTheWave()
    {
        PlacePlayer(-7f); // far enough that the 4-unit dash ends clear of the boss's body
        ShockWave wave = null;
        yield return SlamAndWaitForWave(w => wave = w);
        while (Gap(wave) > 1f)
            yield return null;

        // Airborne with the body already above the wave, then dash toward (and over) it.
        float y = -4f + boss.WaveHeight + PlayerBounds.extents.y + 0.5f;
        PlacePlayer(PlayerBounds.center.x - boss.transform.position.x, y);
        controller.SetFacing(1);
        controller.TryStartDash();
        while (controller.IsDashing)
            yield return null;
        Assert.Less(wave.Hitbox.max.x, PlayerBounds.min.x, "the dash carried the player past the wave");
        yield return WaitUntilWavesAreGone();
        Assert.AreEqual(5, player.Hearts);
    }

    // ---------------- clearing ----------------

    [UnityTest]
    public IEnumerator WaveIsClearedOnRestartAndWhenTheFightEnds()
    {
        PlacePlayer(3.5f); // behind the boss: the waves go the other way
        yield return SlamAndWaitForWave(_ => { });
        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false;
        Assert.AreEqual(0, Waves().Length, "cleared on restart");

        PlacePlayer(3.5f);
        yield return SlamAndWaitForWave(_ => { });
        boss.TakeDamage(boss.Health, false);
        yield return null;
        yield return null;
        Assert.AreEqual(FightState.Victory, game.State);
        Assert.AreEqual(0, Waves().Length, "cleared on victory");

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false;
        PlacePlayer(3.5f);
        yield return SlamAndWaitForWave(_ => { });
        for (int i = 0; i < 5; i++)
            player.ResolveSwordHit(boss);
        yield return null;
        yield return null;
        Assert.AreEqual(FightState.Defeat, game.State);
        Assert.AreEqual(0, Waves().Length, "cleared on defeat");
    }

    private void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    private void ReleaseAll() => InputSystem.QueueStateEvent(keyboard, new KeyboardState());
}
