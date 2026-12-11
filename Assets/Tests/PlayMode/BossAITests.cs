using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for Part 7: the boss pursues the player and picks its move by horizontal distance.
// Unlike the other test files, the boss's AI is left ON here (AutoAttack = true).
public class BossAITests
{
    private PlayerCombat player;
    private PlayerController controller;
    private BossController boss;
    private GameManager game;

    private readonly List<BossMove> movesStarted = new List<BossMove>();
    private BossState lastState;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null;
        FindFightObjects();
        movesStarted.Clear();
        lastState = boss.State;
    }

    private void FindFightObjects()
    {
        player = Object.FindAnyObjectByType<PlayerCombat>();
        controller = Object.FindAnyObjectByType<PlayerController>();
        boss = Object.FindAnyObjectByType<BossController>();
        game = Object.FindAnyObjectByType<GameManager>();
    }

    // ---------------- helpers ----------------

    private void PlaceBoss(float x) => boss.transform.position = new Vector3(x, -4f, 0f);

    private void PlacePlayer(float x, float y = -3.4f)
    {
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = new Vector2(x, y);
        body.linearVelocity = Vector2.zero;
        controller.transform.position = new Vector3(x, y, 0f);
        Physics2D.SyncTransforms();
    }

    // Same as the cooldown running in the game; used to make the boss walk instead of lunging.
    private void SetLungeCooldown(float seconds)
    {
        typeof(BossController)
            .GetField("lungeCooldownLeft", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(boss, seconds);
    }

    private void SetSlamCooldown(float seconds)
    {
        typeof(BossController)
            .GetField("slamCooldownLeft", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(boss, seconds);
    }

    // Holds both mid-range moves on cooldown, so the boss can only walk in (or slash up close).
    private void HoldMidRangeMoves()
    {
        SetLungeCooldown(100f);
        SetSlamCooldown(100f);
    }

    // These tests are about the boss's movement, so its fireballs are removed before they can hurt the player.
    private static void ClearFireballs()
    {
        foreach (Fireball fireball in Object.FindObjectsByType<Fireball>())
            Object.Destroy(fireball.gameObject);
    }

    // Call once per frame: records each move the boss starts (when it enters Windup).
    private void RecordMoves()
    {
        if (boss.State == BossState.Windup && lastState != BossState.Windup)
            movesStarted.Add(boss.CurrentMove);
        lastState = boss.State;
    }

    private IEnumerator WaitForMoves(int count, float timeout)
    {
        while (movesStarted.Count < count && timeout > 0f)
        {
            yield return null;
            RecordMoves();
            ClearFireballs();
            timeout -= Time.deltaTime;
        }
        Assert.GreaterOrEqual(movesStarted.Count, count, "the boss did not start enough moves in time");
    }

    // ---------------- tuning ----------------

    [UnityTest]
    public IEnumerator ThresholdsAreBasedOnMoveReach()
    {
        Assert.AreEqual(3.3f, boss.SlashReach, 0.001f, "slash hitbox: offset 1.9 + half width 1.4");
        Assert.AreEqual(9.0f, boss.LungeReach, 0.001f, "lunge: 18 x 0.35 travel + offset 1.3 + half width 1.4");
        Assert.AreEqual(3f, boss.SlashRange, 0.001f);
        Assert.AreEqual(8f, boss.LungeRange, 0.001f);
        Assert.AreEqual(2.2f, boss.CloseStopDistance, 0.001f);
        Assert.AreEqual(3f, boss.WalkSpeed, 0.001f);

        Assert.Less(boss.SlashRange, boss.SlashReach, "the boss only slashes when the slash can reach");
        Assert.Less(boss.LungeRange, boss.LungeReach, "the boss only lunges at mid range when the lunge can reach");
        float contactDistance = boss.Hurtbox.extents.x + controller.GetComponent<Collider2D>().bounds.extents.x;
        Assert.Greater(boss.CloseStopDistance, contactDistance, "walking stops before body contact");
        Assert.Less(boss.CloseStopDistance, boss.SlashRange, "from the stop distance the slash is in range");
        yield break;
    }

    [UnityTest]
    public IEnumerator ChooseMoveFollowsTheDistanceRules()
    {
        boss.AutoAttack = false; // only the decision is tested here

        Assert.AreEqual(BossMove.Slash, boss.ChooseMove(2.2f));
        Assert.AreEqual(BossMove.Slash, boss.ChooseMove(3f));
        Assert.AreEqual(BossMove.Lunge, boss.ChooseMove(5f), "mid range, lunge ready");
        Assert.AreEqual(BossMove.Lunge, boss.ChooseMove(8f));
        Assert.AreEqual(BossMove.Volley, boss.ChooseMove(12f), "very far, no recent volley");

        SetLungeCooldown(2f);
        Assert.AreEqual(BossMove.Slam, boss.ChooseMove(5f), "mid range, lunge cooling down, slam ready: slam");
        SetSlamCooldown(2f);
        Assert.IsNull(boss.ChooseMove(5f), "mid range, both cooling down: walk");
        Assert.AreEqual(BossMove.Slash, boss.ChooseMove(2.5f), "the slash has no cooldown");
        SetSlamCooldown(0f);
        Assert.AreNotEqual(BossMove.Slam, boss.ChooseMove(12f), "the slam is a mid-range move only");

        boss.StartMove(BossMove.Volley, 1);
        Assert.IsTrue(boss.IsVolleyLocked);
        Assert.IsNull(boss.ChooseMove(12f), "just cast a volley and the lunge is cooling down: walk");
        SetLungeCooldown(0f);
        Assert.AreEqual(BossMove.Lunge, boss.ChooseMove(12f), "still far after a volley: lunge to make progress");

        boss.StartMove(BossMove.Lunge);
        Assert.IsFalse(boss.IsVolleyLocked, "a lunge re-allows the volley");
        Assert.AreEqual(BossMove.Volley, boss.ChooseMove(12f));
        Assert.Greater(boss.LungeCooldownLeft, 2.9f, "starting a lunge starts its cooldown");
        yield return null;
        ClearFireballs();
    }

    // ---------------- far range ----------------

    [UnityTest]
    public IEnumerator FromAcrossTheArenaBossCastsVolleyThenAdvances()
    {
        PlaceBoss(8.2f);
        PlacePlayer(-8.5f);
        yield return WaitForMoves(1, 3f);
        Assert.AreEqual(BossMove.Volley, movesStarted[0], "very far: the boss opens with a volley");

        while (boss.State != BossState.Idle) // the volley and its recovery
        {
            yield return null;
            RecordMoves();
            ClearFireballs();
        }
        float xAfterVolley = boss.transform.position.x;

        float timeLeft = 3f;
        while (timeLeft > 0f)
        {
            yield return null;
            RecordMoves();
            ClearFireballs();
            timeLeft -= Time.deltaTime;
        }

        Assert.GreaterOrEqual(movesStarted.Count, 2);
        Assert.AreNotEqual(BossMove.Volley, movesStarted[1], "no second volley straight away");
        Assert.Less(boss.transform.position.x, xAfterVolley - 3f, "the boss visibly advanced after the volley");
    }

    [UnityTest]
    public IEnumerator AfterVolleyWithLungeOnCooldownBossWalksInUntilMidRange()
    {
        PlaceBoss(8.2f);
        PlacePlayer(-8.5f);
        yield return WaitForMoves(1, 3f);
        Assert.AreEqual(BossMove.Volley, movesStarted[0]);
        while (boss.State != BossState.Idle)
        {
            yield return null;
            RecordMoves();
            ClearFireballs();
        }
        HoldMidRangeMoves(); // force walking
        float xAfterVolley = boss.transform.position.x;

        bool sawWalking = false;
        float timeLeft = 6f;
        while (boss.IsVolleyLocked && timeLeft > 0f)
        {
            yield return null;
            RecordMoves();
            ClearFireballs();
            sawWalking |= boss.IsWalking;
            timeLeft -= Time.deltaTime;
        }

        Assert.IsTrue(sawWalking);
        Assert.AreEqual(1, movesStarted.Count, "no new volley (or any move) while walking in from far away");
        Assert.IsFalse(boss.IsVolleyLocked, "the volley lock is cleared on reaching mid range");
        Assert.LessOrEqual(boss.DistanceToPlayer, boss.LungeRange + 0.1f);
        Assert.Less(boss.transform.position.x, xAfterVolley - 8f, "walked most of the arena");
    }

    // ---------------- mid and close range ----------------

    [UnityTest]
    public IEnumerator AtMidRangeBossLunges()
    {
        float bossX = boss.transform.position.x;
        PlacePlayer(bossX - 5.5f);
        yield return WaitForMoves(1, 3f);

        Assert.AreEqual(BossMove.Lunge, movesStarted[0]);
        Assert.AreEqual(bossX, boss.transform.position.x, 0.01f, "the boss stands still during the opening pause and the tell");
    }

    [UnityTest]
    public IEnumerator UpCloseBossSlashes()
    {
        PlacePlayer(boss.transform.position.x - 2.6f);
        yield return WaitForMoves(1, 3f);
        Assert.AreEqual(BossMove.Slash, movesStarted[0]);
    }

    [UnityTest]
    public IEnumerator BossWalksInAndStopsJustOutsideContactWithRoomToDashThrough()
    {
        HoldMidRangeMoves();
        float playerX = boss.transform.position.x - 6f;
        float closest = float.MaxValue;
        float timeLeft = 4f;
        while (timeLeft > 0f)
        {
            PlacePlayer(playerX, 2f); // held in the air: above the slash, so its whiffs do not move the player
            yield return null;
            RecordMoves();
            if (boss.State == BossState.Idle)
                closest = Mathf.Min(closest, boss.DistanceToPlayer);
            timeLeft -= Time.deltaTime;
        }

        Assert.Contains(BossMove.Slash, movesStarted, "up close it slashed");
        Assert.IsFalse(movesStarted.Contains(BossMove.Lunge), "the lunge was cooling down");
        Assert.IsFalse(movesStarted.Contains(BossMove.Slam), "the slam was cooling down");
        Assert.GreaterOrEqual(closest, boss.CloseStopDistance - 0.001f, "never walked closer than the stop distance");
        Assert.LessOrEqual(closest, boss.CloseStopDistance + 0.05f, "walked right up to it");
        Assert.AreEqual(5, player.Hearts);

        // From exactly that distance, a shadow dash goes through the boss and ends clear of it.
        boss.AutoAttack = false;
        while (boss.State != BossState.Idle) // let a slash in progress finish, still holding the player above it
        {
            PlacePlayer(playerX, 2f);
            yield return null;
        }
        PlacePlayer(boss.transform.position.x + boss.Facing * boss.CloseStopDistance);
        controller.SetFacing(-boss.Facing);
        controller.TryStartDash();
        while (controller.IsDashing)
            yield return null;

        Assert.IsTrue(boss.IsRearWindowOpen, "room to dash through from the stop distance");
        Assert.IsFalse(boss.PlayerOverlapsBody);
        Assert.AreEqual(5, player.Hearts);
    }

    // ---------------- Sword Slam in the AI (Part 9) ----------------

    [UnityTest]
    public IEnumerator AtMidRangeWithTheLungeCoolingDownBossSlams()
    {
        SetLungeCooldown(100f);
        float playerX = boss.transform.position.x - 5.5f;
        float timeLeft = 3f;
        while (movesStarted.Count == 0 && timeLeft > 0f)
        {
            PlacePlayer(playerX, 2f); // held above the wave
            yield return null;
            RecordMoves();
            timeLeft -= Time.deltaTime;
        }
        Assert.AreEqual(BossMove.Slam, movesStarted[0]);
        Assert.Greater(boss.SlamCooldownLeft, 5f, "the slam starts its own cooldown");
        Assert.Greater(boss.LungeCooldownLeft, 90f, "and leaves the lunge's alone");
    }

    [UnityTest]
    public IEnumerator BossStillUsesAllFourMovesAndClosesInAfterAVolley()
    {
        // The player hovers above every attack (fireballs are removed), starting at the far left.
        // Whether the boss slams or walks into slash range after its lunge depends on its random idle
        // pause, so once it has slashed, the player steps back to mid range to give the slam its chance.
        float playerX = -8.5f;
        float xAfterVolley = float.NaN;
        float bestAdvance = 0f;
        float timeLeft = 25f;
        while (timeLeft > 0f && !(movesStarted.Contains(BossMove.Slash) && movesStarted.Contains(BossMove.Slam)))
        {
            PlacePlayer(playerX, 2f);
            yield return null;
            ClearFireballs();
            RecordMoves();
            if (float.IsNaN(xAfterVolley) && movesStarted.Count == 1 && boss.State == BossState.Idle)
                xAfterVolley = boss.transform.position.x; // the volley and its recovery are over
            if (!float.IsNaN(xAfterVolley))
                bestAdvance = Mathf.Max(bestAdvance, xAfterVolley - boss.transform.position.x);

            if (movesStarted.Contains(BossMove.Slash) && boss.State == BossState.Idle && boss.DistanceToPlayer < 4f)
            {
                float bossX = boss.transform.position.x;
                playerX = bossX - 6f >= -8.8f ? bossX - 6f : bossX + 6f; // step back to mid range
            }
            timeLeft -= Time.deltaTime;
        }
        Debug.Log("[Part9] moves: " + string.Join(", ", movesStarted));

        Assert.AreEqual(BossMove.Volley, movesStarted[0], "very far: volley first");
        Assert.AreNotEqual(BossMove.Volley, movesStarted[1], "then it closes in instead of casting again");
        Assert.Greater(bestAdvance, 5f, "it advanced across the arena after the volley");
        Assert.Contains(BossMove.Lunge, movesStarted);
        Assert.Contains(BossMove.Slam, movesStarted);
        Assert.Contains(BossMove.Slash, movesStarted);
        Assert.AreEqual(5, player.Hearts);
    }

    // ---------------- retreating player ----------------

    [UnityTest]
    public IEnumerator RetreatingPlayerIsPursued()
    {
        // Every time the boss gets within 6 units, the player jumps to the far side of the arena.
        int retreats = 0;
        bool closedInSinceLastVolley = true;
        float timeLeft = 25f; // one volley + lunge cycle takes about 6 s
        while (timeLeft > 0f && game.State == FightState.Fighting)
        {
            yield return null;
            ClearFireballs();

            if (boss.DistanceToPlayer <= boss.LungeRange)
                closedInSinceLastVolley = true;
            if (boss.State == BossState.Windup && lastState != BossState.Windup)
            {
                if (boss.CurrentMove == BossMove.Volley)
                {
                    Assert.IsTrue(closedInSinceLastVolley, "a second volley before the boss lunged or reached mid range");
                    closedInSinceLastVolley = false;
                }
                else if (boss.CurrentMove == BossMove.Lunge)
                {
                    closedInSinceLastVolley = true;
                }
            }
            RecordMoves();

            Assert.LessOrEqual(Mathf.Abs(boss.transform.position.x), 8.2f + 0.001f, "the boss stays in the arena");

            if (boss.DistanceToPlayer < 6f && boss.State == BossState.Idle)
            {
                PlacePlayer(boss.transform.position.x > 0f ? -8.8f : 8.8f);
                retreats++;
            }
            timeLeft -= Time.deltaTime;
        }

        Assert.AreEqual(FightState.Fighting, game.State);
        Assert.GreaterOrEqual(retreats, 2, "the boss kept catching up");
        Assert.Contains(BossMove.Lunge, movesStarted, "it used the lunge to make progress");
        Debug.Log("[Part7] moves while the player kept retreating: " + string.Join(", ", movesStarted) + $"  (retreats: {retreats})");
    }

    // ---------------- rear opening and stagger ----------------

    [UnityTest]
    public IEnumerator WalkingNeverInterruptsTheRearOpening()
    {
        HoldMidRangeMoves();
        PlacePlayer(boss.transform.position.x - 6f);
        yield return new WaitForSeconds(1.5f); // past the opening pause: the boss is walking in
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.Less(boss.DistanceToPlayer, 5.5f, "the boss was approaching");

        PlacePlayer(boss.transform.position.x - 2f); // in slash range, but the dash starts first
        controller.SetFacing(1);
        controller.TryStartDash();
        float xAtDash = boss.transform.position.x;
        bool sawWindow = false;
        while (true)
        {
            yield return null;
            if (!controller.IsDashing && !boss.IsRearWindowOpen)
                break; // the opening just ended (the boss may act from this frame on)
            sawWindow |= boss.IsRearWindowOpen;
            Assert.AreEqual(xAtDash, boss.transform.position.x, 0.0001f, "no walking during the dash or the opening");
            Assert.AreEqual(BossState.Idle, boss.State, "no attack during the dash or the opening");
            Assert.AreEqual(-1, boss.Facing, "no turning during the dash or the opening");
        }
        Assert.IsTrue(sawWindow);
        Assert.AreEqual(1, boss.Facing, "turns to the player when the opening ends");
    }

    [UnityTest]
    public IEnumerator WalkingNeverInterruptsAParryStagger()
    {
        HoldMidRangeMoves();
        PlacePlayer(boss.transform.position.x - 6f);
        yield return new WaitForSeconds(1.5f); // the boss is walking in

        PlacePlayer(boss.transform.position.x - 2.9f); // in slash range: the boss slashes on its next frame
        controller.SetFacing(1);
        yield return new WaitForSeconds(boss.SlashTimings.windup - 0.08f);
        Assert.AreEqual(BossMove.Slash, boss.CurrentMove);
        player.TryParry();
        while (boss.State != BossState.Recover)
            yield return null;
        Assert.Less(boss.Health, boss.MaxHealth, "the slash was parried");

        float xInStagger = boss.transform.position.x;
        while (boss.State == BossState.Recover)
        {
            Assert.AreEqual(xInStagger, boss.transform.position.x, 0.0001f, "no walking during the stagger");
            yield return null;
        }
    }

    // ---------------- restart ----------------

    [UnityTest]
    public IEnumerator RestartClearsPursuitAndCooldownState()
    {
        Vector3 bossStart = boss.transform.position;
        boss.AutoAttack = false;
        boss.StartMove(BossMove.Slam);  // 6 s cooldown: still running after the lunge below
        while (boss.State != BossState.Idle)
            yield return null;
        boss.StartMove(BossMove.Lunge); // 3 s cooldown
        while (boss.State != BossState.Idle)
            yield return null;
        boss.StartMove(BossMove.Volley, 1);
        yield return null;
        Assert.Greater(boss.LungeCooldownLeft, 0f);
        Assert.Greater(boss.SlamCooldownLeft, 0f);
        Assert.IsTrue(boss.IsVolleyLocked);
        Assert.Greater(Vector3.Distance(bossStart, boss.transform.position), 1f, "the boss moved");

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();

        Assert.AreEqual(0f, boss.LungeCooldownLeft, "lunge ready again");
        Assert.AreEqual(0f, boss.SlamCooldownLeft, "slam ready again");
        Assert.IsFalse(boss.IsVolleyLocked);
        Assert.IsFalse(boss.IsWalking);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(bossStart.x, boss.transform.position.x, 0.01f, "back at its start position");
        Assert.AreEqual(0, Object.FindObjectsByType<Fireball>().Length);
        Assert.AreEqual(0, Object.FindObjectsByType<ShockWave>().Length);

        yield return new WaitForSeconds(0.8f);
        Assert.AreEqual(bossStart.x, boss.transform.position.x, 0.01f, "still in its opening pause: no walking yet");
    }
}
