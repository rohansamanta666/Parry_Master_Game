using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the boss attacks, parries (directional since Part 6), healing and restart.
// The weapon, rear opening and body contact are in WeaponTests. They load the real Arena scene and drive the fight
// through the same public methods the keyboard input uses (TryParry, TryStartDash).
public class BossFightTests
{
    private PlayerCombat player;
    private PlayerController controller;
    private BossController boss;
    private GameManager game;
    private GameUI ui;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null; // the scene finishes loading on the next frame
        FindFightObjects();
        boss.AutoAttack = false; // tests start the moves they want; one test turns this back on
    }

    private void FindFightObjects()
    {
        player = Object.FindAnyObjectByType<PlayerCombat>();
        controller = Object.FindAnyObjectByType<PlayerController>();
        boss = Object.FindAnyObjectByType<BossController>();
        game = Object.FindAnyObjectByType<GameManager>();
        ui = Object.FindAnyObjectByType<GameUI>();
    }

    // Stands the player inside the quick-slash hitbox (facing the boss), then forces the boss to slash.
    private void StartSlashOnPlayer(float distance = 2.5f)
    {
        PlacePlayer(-distance);
        controller.SetFacing(1);
        boss.StartMove(BossMove.Slash);
    }

    // Puts the player on the floor at the given distance from the boss (negative = left of it).
    private void PlacePlayer(float offsetFromBoss)
    {
        Vector2 standHere = new Vector2(boss.transform.position.x + offsetFromBoss, -3.4f);
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = standHere;
        body.linearVelocity = Vector2.zero;
        controller.transform.position = standHere;
        Physics2D.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator SceneStartsWithFullHealthAndNoEndScreen()
    {
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
        Assert.AreEqual(FightState.Fighting, game.State);
        Assert.IsFalse(ui.IsEndScreenVisible);
        yield break;
    }

    [UnityTest]
    public IEnumerator UnprotectedSlashCostsOneHeart()
    {
        StartSlashOnPlayer();
        yield return new WaitForSeconds(boss.SlashTimings.windup + boss.SlashTimings.active + 0.1f);

        Assert.AreEqual(4, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
    }

    [UnityTest]
    public IEnumerator TimedParryCancelsSlashAndDamagesBoss()
    {
        StartSlashOnPlayer();
        yield return new WaitForSeconds(boss.SlashTimings.windup - 0.08f);
        player.TryParry(); // window opens just before the hitbox goes live
        yield return new WaitForSeconds(0.3f);

        Assert.AreEqual(5, player.Hearts, "a parried hit must not cost a heart");
        Assert.AreEqual(boss.MaxHealth - player.SwordParryDamage, boss.Health, "a sword parry damages the boss");
        Assert.AreEqual(BossState.Recover, boss.State, "a parry interrupts the attack");
    }

    [UnityTest]
    public IEnumerator MistimedParryStillTakesHit()
    {
        StartSlashOnPlayer();
        player.TryParry(); // far too early: the window closes long before the hitbox is live
        yield return new WaitForSeconds(boss.SlashTimings.windup + boss.SlashTimings.active + 0.1f);

        Assert.AreEqual(4, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
    }

    [UnityTest]
    public IEnumerator ShadowDashAvoidsSlash()
    {
        // 2 units out (still inside the slash), so the 4-unit dash ends clear of the boss's body.
        StartSlashOnPlayer(2f);
        yield return new WaitForSeconds(boss.SlashTimings.windup - 0.05f);
        controller.TryStartDash(); // dashes through the boss while the hitbox is live
        yield return new WaitForSeconds(0.4f);

        Assert.AreEqual(5, player.Hearts);
    }

    [UnityTest]
    public IEnumerator LungeTravelsAndHitsDistantPlayer()
    {
        float bossStartX = boss.transform.position.x;
        Vector2 standHere = new Vector2(bossStartX - 6f, -3.4f); // well outside slash range
        controller.GetComponent<Rigidbody2D>().position = standHere;
        controller.transform.position = standHere;
        Physics2D.SyncTransforms();

        boss.StartMove(BossMove.Lunge);
        yield return new WaitForSeconds(boss.LungeTimings.windup * 0.5f);
        Assert.AreEqual(BossState.Windup, boss.State, "the lunge has a long tell");
        Assert.AreEqual(bossStartX, boss.transform.position.x, 0.01f, "no movement during the tell");

        yield return new WaitForSeconds(boss.LungeTimings.windup * 0.5f + boss.LungeTimings.active + 0.1f);
        Assert.Less(boss.transform.position.x, bossStartX - 2.5f, "the boss lunged toward the player");
        Assert.AreEqual(4, player.Hearts, "one heart: the lunge stops on impact, so no extra body-contact hit");
        Assert.IsFalse(boss.PlayerOverlapsBody);
    }

    [UnityTest]
    public IEnumerator BossPicksAndRunsAttacksOnItsOwn()
    {
        boss.AutoAttack = true;
        bool sawWindup = false, sawAttack = false, sawRecover = false;
        float timeLeft = 8f;
        // Keep watching until a full cycle has been seen AND the player was hit.
        // (A volley can hit during its Attack phase, before Recover is reached.)
        while (timeLeft > 0f && !(sawRecover && player.Hearts < 5))
        {
            sawWindup |= boss.State == BossState.Windup;
            sawAttack |= boss.State == BossState.Attack;
            sawRecover |= boss.State == BossState.Recover;
            timeLeft -= Time.deltaTime;
            yield return null;
        }

        Assert.IsTrue(sawWindup && sawAttack && sawRecover, "boss cycles Windup -> Attack -> Recover");
        Assert.Less(player.Hearts, 5, "an idle player eventually gets hit");
    }

    [UnityTest]
    public IEnumerator LosingFiveHeartsShowsDefeat()
    {
        for (int i = 0; i < 5; i++)
            Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        yield return null;

        Assert.IsTrue(player.IsDead);
        Assert.AreEqual(FightState.Defeat, game.State);
        Assert.IsTrue(ui.IsEndScreenVisible);
    }

    [UnityTest]
    public IEnumerator ParryingBossToZeroShowsVictory()
    {
        yield return ParryUntilBossDies();

        Assert.IsTrue(boss.IsDead);
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(FightState.Victory, game.State);
        Assert.IsTrue(ui.IsEndScreenVisible);
    }

    [UnityTest]
    public IEnumerator RestartAfterDefeatResetsFight()
    {
        Vector3 playerStart = player.transform.position;
        Vector3 bossStart = boss.transform.position;
        for (int i = 0; i < 5; i++)
            player.ResolveSwordHit(boss);
        yield return null;
        Assert.AreEqual(FightState.Defeat, game.State);

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();

        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
        Assert.AreEqual(FightState.Fighting, game.State);
        Assert.IsFalse(ui.IsEndScreenVisible);
        Assert.AreEqual(playerStart.x, player.transform.position.x, 0.05f);
        Assert.AreEqual(bossStart.x, boss.transform.position.x, 0.05f);
        Assert.IsTrue(controller.enabled, "player controls work again");
    }

    [UnityTest]
    public IEnumerator RestartDuringParryHitStopRestoresTime()
    {
        player.TryParry();
        Assert.AreEqual(HitResult.Parried, player.ResolveSwordHit(boss));
        Assert.AreEqual(0f, Time.timeScale, "a parry starts a hit-stop");

        game.Restart(); // restart while time is still frozen
        yield return null;
        yield return null;
        FindFightObjects();
        yield return new WaitForSecondsRealtime(0.2f);

        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
        Assert.AreEqual(FightState.Fighting, game.State);
    }

    // ---------------- Part 3: fireball volleys ----------------

    private static Fireball[] Fireballs() => Object.FindObjectsByType<Fireball>();
    private Vector2 PlayerCenter => controller.GetComponent<Collider2D>().bounds.center;

    // Forces a volley and calls respond(shotIndex) once per fireball, when that fireball is
    // about 0.1 s from touching the player (the moment a well-timed press would happen).
    // Returns when the volley is over and every fireball is gone.
    private IEnumerator RunVolley(int shots, System.Action<int> respond)
    {
        boss.StartMove(BossMove.Volley, shots);
        var handled = new System.Collections.Generic.HashSet<Fireball>();
        int shotIndex = 0;
        float timeout = 10f;

        while (timeout > 0f)
        {
            foreach (Fireball fireball in Fireballs())
            {
                if (fireball.IsReflected || handled.Contains(fireball)) continue;
                if (Vector2.Distance(fireball.transform.position, PlayerCenter) < 1.5f)
                {
                    handled.Add(fireball);
                    respond(shotIndex++);
                }
            }

            bool volleyRunning = boss.CurrentMove == BossMove.Volley &&
                                 (boss.State == BossState.Windup || boss.State == BossState.Attack);
            if (!volleyRunning && Fireballs().Length == 0)
                yield break;

            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Fail("volley did not finish in time");
    }

    [UnityTest]
    public IEnumerator VolleyShowsTellThenFiresEachShotSeparately()
    {
        // Opposite ends of the arena, so all four shots are still in flight when counted.
        boss.transform.position = new Vector3(8.2f, -4f, 0f);
        controller.GetComponent<Rigidbody2D>().position = new Vector2(-8.5f, -3.4f);
        yield return new WaitForFixedUpdate();

        boss.StartMove(BossMove.Volley, 4);
        yield return new WaitForSeconds(boss.VolleyTimings.windup * 0.5f);
        Assert.AreEqual(BossState.Windup, boss.State, "the volley has a tell");
        Assert.AreEqual(0, Fireballs().Length, "nothing is fired during the tell");

        yield return new WaitForSeconds(boss.VolleyTimings.windup * 0.5f + 0.1f);
        Assert.AreEqual(1, Fireballs().Length, "first shot right after the tell");

        yield return new WaitForSeconds(boss.VolleyTimings.active * 3f + 0.05f);
        Assert.AreEqual(4, Fireballs().Length, "one shot per interval");
        Assert.AreEqual(BossState.Recover, boss.State);
    }

    [UnityTest]
    public IEnumerator EveryFireballCanBeParriedWithSeparatePresses()
    {
        var pressTimes = new System.Collections.Generic.List<float>();
        yield return RunVolley(4, shot =>
        {
            player.TryParry();
            Assert.IsTrue(player.IsParrying, $"press for shot {shot + 1} was blocked by parry recovery");
            pressTimes.Add(Time.unscaledTime);
        });

        Assert.AreEqual(4, pressTimes.Count);
        Assert.AreEqual(5, player.Hearts, "no fireball got through");
        Assert.AreEqual(boss.MaxHealth - 4 * player.FireballReflectDamage, boss.Health, "all 4 reflected fireballs hit the boss");

        string gaps = "";
        for (int i = 1; i < pressTimes.Count; i++)
        {
            float gap = pressTimes[i] - pressTimes[i - 1];
            gaps += gap.ToString("0.000") + "s ";
            Assert.Greater(gap, 0.3f, "presses must be clearly separate");
        }
        Debug.Log("[Baseline] gaps between parry presses in a 4-shot volley (real time): " + gaps);
    }

    [UnityTest]
    public IEnumerator MixedVolleyTwoParriedRestDodgedStillDamagesBoss()
    {
        yield return RunVolley(3, shot =>
        {
            if (shot < 2) player.TryParry();     // parry the first two
            else controller.TryStartDash();       // shadow dash through the third
        });

        Assert.AreEqual(5, player.Hearts, "dodged shot did no damage");
        Assert.AreEqual(boss.MaxHealth - 2 * player.FireballReflectDamage, boss.Health, "both reflected fireballs hit the boss");
    }

    [UnityTest]
    public IEnumerator UnansweredFireballCostsOneHeartEach()
    {
        yield return RunVolley(3, shot => { });

        Assert.AreEqual(2, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
    }

    [UnityTest]
    public IEnumerator ReflectedFireballHurtsBossOnceAndNeverThePlayer()
    {
        yield return RunVolley(1, shot =>
        {
            player.TryParry();
        });
        Assert.AreEqual(boss.MaxHealth - player.FireballReflectDamage, boss.Health);

        // Now parry one and keep the player on top of it the whole way back to the boss.
        int healthBefore = boss.Health;
        bool pressed = false;
        Fireball reflected = null;
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        boss.StartMove(BossMove.Volley, 1);
        float timeout = 6f;
        while (timeout > 0f)
        {
            if (!pressed)
            {
                Fireball[] all = Fireballs();
                if (all.Length == 1 && Vector2.Distance(all[0].transform.position, PlayerCenter) < 1.5f)
                {
                    player.TryParry();
                    reflected = all[0];
                    pressed = true;
                }
            }
            else if (reflected == null) // Unity reports destroyed objects as null
            {
                break;
            }
            // Follow it until just short of the boss's body (touching the body itself now costs a heart).
            else if (reflected.IsReflected && reflected.transform.position.x < boss.Hurtbox.min.x - 1f)
            {
                body.position = reflected.transform.position;
                body.linearVelocity = Vector2.zero;
            }
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(0.5f);
        Assert.AreEqual(5, player.Hearts, "a reflected fireball never hurts the player");
        Assert.AreEqual(healthBefore - player.FireballReflectDamage, boss.Health, "it damages the boss exactly once");
    }

    [UnityTest]
    public IEnumerator RestartMidVolleyClearsFireballsAndAttackState()
    {
        boss.StartMove(BossMove.Volley, 4);
        yield return new WaitForSeconds(boss.VolleyTimings.windup + boss.VolleyTimings.active + 0.05f);
        Assert.GreaterOrEqual(Fireballs().Length, 2, "fireballs are in flight");
        Assert.AreEqual(BossState.Attack, boss.State);

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();

        Assert.AreEqual(0, Fireballs().Length, "no fireballs survive a restart");
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
        Assert.AreEqual(5, player.Hearts);

        yield return new WaitForSeconds(0.5f); // still inside the boss's start delay
        Assert.AreEqual(0, Fireballs().Length, "the old volley does not resume");
        Assert.AreEqual(BossState.Idle, boss.State);
    }

    [UnityTest]
    public IEnumerator EndOfFightRemovesFireballsInFlight()
    {
        boss.StartMove(BossMove.Volley, 4);
        yield return new WaitForSeconds(boss.VolleyTimings.windup + boss.VolleyTimings.active + 0.05f);
        Assert.Greater(Fireballs().Length, 0);

        yield return ParryUntilBossDies();
        Assert.AreEqual(FightState.Victory, game.State);
        Assert.AreEqual(0, Fireballs().Length);
    }

    // ---------------- Heal meter (Part 4; charged by rear hits since Part 6) ----------------
    // The rear hits themselves are tested in WeaponTests. Here the meter is charged with
    // AddMeterCharge (the method every rear hit calls) to check the healing rules quickly.

    private void ParrySwordNow()
    {
        player.TryParry();
        Assert.AreEqual(HitResult.Parried, player.ResolveSwordHit(boss));
    }

    private void FillMeter()
    {
        while (!player.IsMeterFull)
            player.AddMeterCharge();
    }

    private void SetMeterThreshold(int charges)
    {
        typeof(PlayerCombat)
            .GetField("chargesToFillMeter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(player, charges); // same as changing it in the Inspector
    }

    private void TakeUnparriedHit()
    {
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
    }

    [UnityTest]
    public IEnumerator MeterStartsEmptyAndFillsAtTwoCharges()
    {
        Assert.AreEqual(0, player.MeterCharge);
        Assert.AreEqual(2, player.ChargesToFill);
        player.AddMeterCharge();
        Assert.IsFalse(player.IsMeterFull, "1 of 2");
        player.AddMeterCharge();
        Assert.IsTrue(player.IsMeterFull, "2 of 2");
        player.AddMeterCharge();
        Assert.AreEqual(2, player.MeterCharge, "capped at the threshold");
        yield return null;
        Assert.IsFalse(ui.IsHealReadyShown, "full meter but nothing to heal: not shown as ready");
    }

    [UnityTest]
    public IEnumerator RealSlashParryAddsNoCharge()
    {
        StartSlashOnPlayer();
        yield return new WaitForSeconds(boss.SlashTimings.windup - 0.08f);
        player.TryParry();
        yield return new WaitForSeconds(0.3f);

        Assert.AreEqual(boss.MaxHealth - player.SwordParryDamage, boss.Health, "the parry happened");
        Assert.AreEqual(0, player.MeterCharge);
    }

    [UnityTest]
    public IEnumerator SwordAndFireballParriesAddNoCharge()
    {
        for (int i = 0; i < 2; i++) // two real slash parries
        {
            StartSlashOnPlayer();
            yield return new WaitForSeconds(boss.SlashTimings.windup - 0.08f);
            player.TryParry();
            yield return new WaitForSeconds(0.3f);
        }
        yield return RunVolley(3, shot => player.TryParry()); // three fireball parries

        Assert.AreEqual(boss.MaxHealth - 2 * player.SwordParryDamage - 3 * player.FireballReflectDamage, boss.Health,
            "all five parries happened");
        Assert.AreEqual(0, player.MeterCharge, "parries never charge the heal meter");
        Assert.IsFalse(player.IsMeterFull);
    }

    [UnityTest]
    public IEnumerator TakeHitThenHealMidFight()
    {
        StartSlashOnPlayer();
        yield return new WaitForSeconds(boss.SlashTimings.windup + boss.SlashTimings.active + 0.1f);
        Assert.AreEqual(4, player.Hearts, "took a hit");
        Assert.IsFalse(player.CanHeal);

        FillMeter();
        Assert.IsTrue(player.CanHeal);
        yield return null;
        Assert.IsTrue(ui.IsHealReadyShown, "HUD shows HEAL READY");

        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(5, player.Hearts, "exactly one heart back");
        Assert.AreEqual(0, player.MeterCharge, "meter emptied");
        Assert.AreEqual(FightState.Fighting, game.State, "still fighting");
        yield return null;
        Assert.IsFalse(ui.IsHealReadyShown);
    }

    [UnityTest]
    public IEnumerator HealRestoresExactlyOneHeart()
    {
        TakeUnparriedHit();
        TakeUnparriedHit();
        Assert.AreEqual(3, player.Hearts);
        FillMeter();

        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(4, player.Hearts, "one heart, not all missing hearts");
        Assert.AreEqual(0, player.MeterCharge);
        Assert.IsFalse(player.TryHeal(), "a second heal needs a new full meter");
        Assert.AreEqual(4, player.Hearts);
        yield return null;
    }

    [UnityTest]
    public IEnumerator HealStopsAtFiveHeartsAndKeepsTheCharge()
    {
        TakeUnparriedHit();
        FillMeter();
        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(5, player.Hearts);

        FillMeter();
        Assert.IsFalse(player.TryHeal(), "no heal above 5 hearts");
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(2, player.MeterCharge, "the player keeps the charge");

        TakeUnparriedHit();
        Assert.IsTrue(player.TryHeal(), "the kept charge heals the next lost heart");
        Assert.AreEqual(5, player.Hearts);
        yield return null;
    }

    [UnityTest]
    public IEnumerator HealWithoutFullMeterLeavesMeterUnchanged()
    {
        TakeUnparriedHit();
        player.AddMeterCharge();
        Assert.AreEqual(1, player.MeterCharge);

        Assert.IsFalse(player.TryHeal());
        Assert.AreEqual(1, player.MeterCharge);
        Assert.AreEqual(4, player.Hearts);
        yield return null;
    }

    [UnityTest]
    public IEnumerator HealDoesNothingAfterDefeat()
    {
        FillMeter();
        for (int i = 0; i < 5; i++)
            TakeUnparriedHit();
        yield return null;
        Assert.AreEqual(FightState.Defeat, game.State);

        Assert.IsFalse(player.TryHeal());
        Assert.AreEqual(0, player.Hearts);
        Assert.AreEqual(2, player.MeterCharge);
    }

    [UnityTest]
    public IEnumerator ThresholdIsTunable()
    {
        SetMeterThreshold(3);

        TakeUnparriedHit();
        player.AddMeterCharge();
        player.AddMeterCharge();
        Assert.IsFalse(player.IsMeterFull, "2 of 3");
        player.AddMeterCharge();
        Assert.IsTrue(player.IsMeterFull, "3 charges fill a meter with threshold 3");
        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(5, player.Hearts);
        yield return null;
    }

    [UnityTest]
    public IEnumerator RestartResetsMeter()
    {
        FillMeter();
        Assert.IsTrue(player.IsMeterFull);

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();

        Assert.AreEqual(0, player.MeterCharge);
        Assert.IsFalse(player.IsMeterFull);
        yield return null;
        Assert.IsFalse(ui.IsHealReadyShown);
    }

    // ---------------- Part 6: directional parries ----------------

    [UnityTest]
    public IEnumerator SwordParryWorksFacingTheBossFromEitherSide()
    {
        PlacePlayer(-2.5f);          // left of the boss...
        controller.SetFacing(1);     // ...facing right, at it
        ParrySwordNow();
        yield return new WaitForSecondsRealtime(0.2f); // hit-stop

        PlacePlayer(2.5f);           // right of the boss...
        controller.SetFacing(-1);    // ...facing left, at it
        ParrySwordNow();
        yield return new WaitForSecondsRealtime(0.2f);

        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(boss.MaxHealth - 2 * player.SwordParryDamage, boss.Health);
    }

    [UnityTest]
    public IEnumerator SwordParryFacingAwayFromTheBossIsTakenNormally()
    {
        PlacePlayer(-2.5f);
        controller.SetFacing(-1); // back to the boss
        player.TryParry();
        Assert.IsTrue(player.IsParrying, "J is active");
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        Assert.AreEqual(4, player.Hearts);

        yield return new WaitForSeconds(0.6f); // parry cooldown after a miss
        PlacePlayer(2.5f);
        controller.SetFacing(1);  // back to the boss, other side
        player.TryParry();
        Assert.IsTrue(player.IsParrying);
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        Assert.AreEqual(3, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health, "no parry damage");
    }

    [UnityTest]
    public IEnumerator RealSlashParriedFacingAwayCostsAHeart()
    {
        StartSlashOnPlayer();
        controller.SetFacing(-1);
        yield return new WaitForSeconds(boss.SlashTimings.windup - 0.08f);
        player.TryParry(); // perfect timing, wrong direction
        yield return new WaitForSeconds(0.3f);

        Assert.AreEqual(4, player.Hearts);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
    }

    [UnityTest]
    public IEnumerator DashStillProtectsWhenFacingAwayWithJActive()
    {
        PlacePlayer(-2.5f);
        controller.SetFacing(-1);
        controller.TryStartDash();
        player.TryParry();
        Assert.AreEqual(HitResult.Dodged, player.ResolveSwordHit(boss));
        Assert.AreEqual(5, player.Hearts);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FireballParryNeedsFacingTheShot()
    {
        // Player left of the boss, so both shots fly left (arrive from the right).
        yield return RunVolley(2, shot =>
        {
            controller.SetFacing(shot == 0 ? 1 : -1); // shot 1: facing it; shot 2: facing away
            player.TryParry();
            Assert.IsTrue(player.IsParrying, "J is active for shot " + (shot + 1));
        });

        Assert.AreEqual(4, player.Hearts, "the shot parried facing away still hit");
        Assert.AreEqual(boss.MaxHealth - player.FireballReflectDamage, boss.Health, "only the faced shot was reflected");
    }

    [UnityTest]
    public IEnumerator FireballFromTheSideOppositeTheBossUsesItsApproach()
    {
        // Boss on the right; the fireball comes in from the left.
        yield return FireballFromLeft(faceLeft: true);
        Assert.AreEqual(5, player.Hearts, "facing the fireball (away from the boss) parries it");
        Assert.AreEqual(boss.MaxHealth - player.FireballReflectDamage, boss.Health, "and it was reflected into the boss");

        yield return new WaitForSeconds(0.6f);
        yield return FireballFromLeft(faceLeft: false);
        Assert.AreEqual(4, player.Hearts, "facing the boss (away from the fireball) does not parry it");
        Assert.AreEqual(boss.MaxHealth - player.FireballReflectDamage, boss.Health);
    }

    // Fires one fireball, then re-launches it from 4 units left of the player, flying right.
    private IEnumerator FireballFromLeft(bool faceLeft)
    {
        PlacePlayer(-7.5f);
        boss.StartMove(BossMove.Volley, 1);
        float timeout = 5f;
        while (Fireballs().Length == 0 && timeout > 0f) { timeout -= Time.deltaTime; yield return null; }
        Fireball fireball = Fireballs()[0];
        fireball.transform.position = PlayerCenter + Vector2.left * 4f;
        fireball.Launch(boss, player, controller.GetComponent<Collider2D>(), Vector2.right);
        controller.SetFacing(faceLeft ? -1 : 1);
        Assert.Less(PlayerCenter.x, boss.transform.position.x, "the boss is on the player's right");

        bool pressed = false;
        timeout = 5f;
        while (fireball != null && timeout > 0f)
        {
            if (!pressed && !fireball.IsReflected && Vector2.Distance(fireball.transform.position, PlayerCenter) < 1.5f)
            {
                player.TryParry();
                pressed = true;
            }
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(pressed);
        Assert.IsTrue(fireball == null, "fireball finished (hit the player or was reflected into the boss)");
        yield return new WaitForSecondsRealtime(0.15f);
    }

    private IEnumerator ParryUntilBossDies()
    {
        int safety = 0;
        while (!boss.IsDead && safety++ < 50)
        {
            player.TryParry();
            Assert.AreEqual(HitResult.Parried, player.ResolveSwordHit(boss));
            yield return new WaitForSecondsRealtime(0.1f); // let the hit-stop finish
        }
        yield return null; // GameManager notices the boss is dead
    }
}
