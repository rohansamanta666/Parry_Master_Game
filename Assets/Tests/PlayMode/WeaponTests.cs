using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for Part 5: the K swing, the rear opening after a shadow dash through the boss,
// and the boss parrying swings into its front. Most tests call the same methods the keys call
// (TrySwing, TryStartDash). The "holding K" and "walking past" tests press keys on a virtual
// keyboard instead, so they go through the real input code.
public class WeaponTests
{
    private PlayerCombat player;
    private PlayerController controller;
    private PlayerWeapon weapon;
    private BossController boss;
    private GameManager game;
    private GameUI ui;

    private Keyboard keyboard;
    private InputSettings.BackgroundBehavior savedBackgroundBehavior;
    private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        // A virtual keyboard that receives input even when the editor window is not focused.
        // The two settings are put back in TearDown.
        InputSettings settings = InputSystem.settings;
        savedBackgroundBehavior = settings.backgroundBehavior;
        savedEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();

        highestPlayerY = float.MinValue;
        SceneManager.LoadScene("Arena");
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false; // the boss only does what a test asks for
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
        weapon = Object.FindAnyObjectByType<PlayerWeapon>();
        boss = Object.FindAnyObjectByType<BossController>();
        game = Object.FindAnyObjectByType<GameManager>();
        ui = Object.FindAnyObjectByType<GameUI>();
    }

    private void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    private void ReleaseAll() => InputSystem.QueueStateEvent(keyboard, new KeyboardState());

    // Puts the player on the floor at the given distance from the boss (negative = left of it).
    private void PlacePlayer(float offsetFromBoss, float y = -3.4f)
    {
        Vector2 at = new Vector2(boss.transform.position.x + offsetFromBoss, y);
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = at;
        body.linearVelocity = Vector2.zero;
        controller.transform.position = at;
        Physics2D.SyncTransforms();
    }

    private float PlayerX => controller.GetComponent<Collider2D>().bounds.center.x;

    private IEnumerator DashAndWaitUntilItEnds()
    {
        controller.TryStartDash();
        Assert.IsTrue(controller.IsDashing, "dash started");
        while (controller.IsDashing)
            yield return null;
    }

    // Stands 2 units in front of the boss (whichever way it faces) and dashes 4 units through it,
    // ending 2 units behind it, clear of its body. The boss starts the fight facing left (-1).
    private IEnumerator CrossBossWithDash()
    {
        PlacePlayer(2f * boss.Facing);
        controller.SetFacing(-boss.Facing);
        yield return DashAndWaitUntilItEnds();
    }

    // From behind, face the boss's back: the same direction the boss faces.
    private void FaceBossBack() => controller.SetFacing(boss.Facing);

    // ---------------- Tuning values ----------------

    [UnityTest]
    public IEnumerator TuningMatchesSpec()
    {
        Assert.AreEqual(2, player.ChargesToFill, "2 rear hits fill the meter");
        Assert.AreEqual(20, player.ShadowBallDamage);
        Assert.AreEqual(60, boss.MaxHealth);
        Assert.AreEqual(60, boss.Health);
        Assert.AreEqual(10, player.SwordParryDamage);
        Assert.AreEqual(3, player.FireballReflectDamage);
        Assert.AreEqual(5, weapon.RearHitDamage);
        Assert.AreEqual(0.40f, weapon.SwingCooldown, 0.0001f);
        Assert.AreEqual(0.65f, boss.RearWindowDuration, 0.0001f);
        yield break;
    }

    // ---------------- Rear opening ----------------

    [UnityTest]
    public IEnumerator TwoRearHitsInOneOpening()
    {
        yield return CrossBossWithDash();
        float openedAt = Time.time;

        Assert.IsTrue(boss.IsBehind(PlayerX), "the player ended behind the boss");
        Assert.IsTrue(boss.IsRearWindowOpen, "crossing through the boss opens its back");
        Assert.Greater(boss.RearWindowLeft, boss.RearWindowDuration - 0.05f, "timer started when the dash ended");
        Assert.AreEqual(-1, boss.Facing, "boss keeps its original facing through the crossing");

        controller.SetFacing(-1); // turn around toward the boss's back
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(55, boss.Health);
        float windowAfterFirstHit = boss.RearWindowLeft;

        yield return new WaitForSeconds(weapon.SwingCooldown + 0.02f);
        Assert.IsTrue(boss.IsRearWindowOpen, "still open after one swing cooldown");
        Assert.Less(boss.RearWindowLeft, windowAfterFirstHit, "a rear hit does not refill or pause the timer");
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing(), "second hit in the same opening");
        Assert.AreEqual(50, boss.Health, "two rear hits = 2 x 5 damage");

        Assert.AreEqual(5, player.Hearts, "rear hits never cost hearts");
        Assert.AreEqual(2, player.MeterCharge, "each rear hit adds 1 heal charge");
        Assert.AreEqual(-1, boss.Facing, "still facing away while the window is open");

        while (boss.IsRearWindowOpen)
            yield return null;
        float openFor = Time.time - openedAt;
        Assert.AreEqual(boss.RearWindowDuration, openFor, 0.05f, "rear hits leave the 0.65 s timer running");
        Assert.AreEqual(1, boss.Facing, "when the window ends the boss turns to face the player");
    }

    [UnityTest]
    public IEnumerator FrontalSwingAfterBossTurnsIsParriedAndCostsOneHeart()
    {
        yield return CrossBossWithDash();
        while (boss.IsRearWindowOpen)
            yield return null;
        Assert.AreEqual(1, boss.Facing, "boss turned to the player");
        Assert.IsTrue(boss.IsInFront(PlayerX));

        controller.SetFacing(-1);
        Assert.AreEqual(SwingResult.BossParried, weapon.TrySwing());
        Assert.AreEqual(4, player.Hearts, "a boss parry costs exactly 1 heart");
        Assert.AreEqual(60, boss.Health, "no damage to the boss");
        Assert.AreEqual(FightState.Fighting, game.State);
        yield return null;
        Assert.AreEqual("BOSS PARRY!", ui.VisiblePopup);

        // Another frontal swing after the cooldown costs exactly one more heart.
        yield return new WaitForSeconds(weapon.SwingCooldown + 0.05f);
        PlacePlayer(1.9f); // close, but clear of the body
        controller.SetFacing(-1);
        Assert.AreEqual(SwingResult.BossParried, weapon.TrySwing());
        Assert.AreEqual(3, player.Hearts);
        Assert.AreEqual(0, player.MeterCharge, "a countered swing adds no charge");
    }

    [UnityTest]
    public IEnumerator FrontalSwingOnLastHeartCausesDefeat()
    {
        for (int i = 0; i < 4; i++)
            Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        Assert.AreEqual(1, player.Hearts);

        PlacePlayer(-1.9f); // in front of the boss (it faces left)
        controller.SetFacing(1);
        Assert.AreEqual(SwingResult.BossParried, weapon.TrySwing());
        yield return null;

        Assert.AreEqual(0, player.Hearts);
        Assert.AreEqual(FightState.Defeat, game.State);
        Assert.IsTrue(ui.IsEndScreenVisible);
    }

    [UnityTest]
    public IEnumerator SwingFromBehindWithoutOpeningIsBlocked()
    {
        PlacePlayer(2f); // behind the boss, but no dash crossed it
        controller.SetFacing(-1);
        Assert.AreEqual(SwingResult.Blocked, weapon.TrySwing());
        Assert.AreEqual(60, boss.Health);
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(0, player.MeterCharge, "a blocked swing adds no charge");
        yield break;
    }

    // Since Part 6 the body hurts, so walking or jumping into it costs hearts; it must still never open the back.
    [UnityTest]
    public IEnumerator WalkingIntoTheBossNeverOpensItsBack()
    {
        PlacePlayer(-2.5f);
        yield return HoldKeysAndWatchForOpening(0.5f, Key.D);
        Assert.Less(player.Hearts, 5, "the player reached the body");
    }

    [UnityTest]
    public IEnumerator JumpingAtTheBossNeverOpensItsBack()
    {
        PlacePlayer(-2.5f);
        yield return new WaitForFixedUpdate(); // let physics see the player standing on the floor
        yield return new WaitForFixedUpdate();
        yield return HoldKeysAndWatchForOpening(0.75f, Key.D, Key.Space);
        Assert.Greater(highestPlayerY, -2f, "the player jumped");
    }

    [UnityTest]
    public IEnumerator NoOpeningFromDashesThatDoNotCrossTheBody()
    {
        // 1. A dash that stops short of the boss.
        PlacePlayer(-6.5f);
        controller.SetFacing(1);
        yield return DashAndWaitUntilItEnds();
        Assert.IsTrue(boss.IsInFront(PlayerX));
        Assert.IsFalse(boss.IsRearWindowOpen, "dash that does not cross");
        yield return new WaitForSeconds(0.7f); // dash cooldown

        // 2. A dash over the boss's head.
        PlacePlayer(-2f, 1.6f);
        controller.SetFacing(1);
        yield return DashAndWaitUntilItEnds();
        Assert.IsTrue(boss.IsBehind(PlayerX));
        Assert.IsFalse(boss.IsRearWindowOpen, "dash above the body");
        yield return new WaitForSeconds(0.7f);

        // 3. A dash from behind to the front.
        PlacePlayer(2f);
        controller.SetFacing(-1);
        yield return DashAndWaitUntilItEnds();
        Assert.IsTrue(boss.IsInFront(PlayerX));
        Assert.IsFalse(boss.IsRearWindowOpen, "dash from back to front");

        Assert.AreEqual(-1, boss.Facing, "boss never turned");
    }

    private float highestPlayerY = float.MinValue;

    private IEnumerator HoldKeysAndWatchForOpening(float seconds, params Key[] keys)
    {
        Press(keys);
        float timeLeft = seconds;
        while (timeLeft > 0f)
        {
            yield return null;
            highestPlayerY = Mathf.Max(highestPlayerY, controller.transform.position.y);
            Assert.IsFalse(boss.IsRearWindowOpen, "rear window opened without a dash crossing");
            timeLeft -= Time.deltaTime;
        }
        ReleaseAll();
        yield return null;
    }

    // ---------------- Body contact (Part 6) ----------------

    // Holds the player at a spot for some time (re-placing it every frame, so knockback cannot move it).
    private IEnumerator HoldPlayerAt(float offsetFromBoss, float seconds)
    {
        float timeLeft = seconds;
        while (timeLeft > 0f)
        {
            PlacePlayer(offsetFromBoss);
            yield return null;
            timeLeft -= Time.deltaTime;
        }
    }

    [UnityTest]
    public IEnumerator BodyContactCostsOneHeartPerTouch()
    {
        yield return HoldPlayerAt(-1.2f, 0.5f); // inside the body for half a second
        Assert.IsTrue(boss.PlayerOverlapsBody);
        Assert.AreEqual(4, player.Hearts, "touching costs 1 heart; a continuous overlap costs no more");

        yield return HoldPlayerAt(-4f, 0.1f);   // step out
        Assert.IsFalse(boss.PlayerOverlapsBody);
        Assert.AreEqual(4, player.Hearts);

        yield return HoldPlayerAt(-1.2f, 0.5f); // touch again
        Assert.AreEqual(3, player.Hearts, "re-entering costs another heart");
    }

    [UnityTest]
    public IEnumerator ShadowDashThroughTheBossIsSafeAndOpensItsBack()
    {
        PlacePlayer(-2f);
        controller.SetFacing(1);
        controller.TryStartDash();
        bool wasInsideBody = false;
        while (controller.IsDashing)
        {
            wasInsideBody |= boss.PlayerOverlapsBody;
            yield return null;
        }

        Assert.IsTrue(wasInsideBody, "the dash really went through the body");
        Assert.IsFalse(boss.PlayerOverlapsBody, "and ended clear of it");
        Assert.IsTrue(boss.IsRearWindowOpen);
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(5, player.Hearts, "passing through during a dash costs nothing");
    }

    [UnityTest]
    public IEnumerator DashEndingInsideTheBodyCostsOneHeartAndOpensNoWindow()
    {
        PlacePlayer(-3.5f); // too far: the 4-unit dash stops inside the body
        controller.SetFacing(1);
        yield return DashAndWaitUntilItEnds();

        Assert.AreEqual(4, player.Hearts, "contact damage once, when the dash ends inside the body");
        Assert.IsFalse(boss.IsRearWindowOpen, "did not make it through, so no rear opening");
        yield return new WaitForSeconds(0.6f);
        Assert.AreEqual(4, player.Hearts, "the knockback pushed the player out: still only one heart");
        Assert.IsFalse(boss.PlayerOverlapsBody);
    }

    [UnityTest]
    public IEnumerator StandingJustOutsideTheBodyIsSafeAndInReach()
    {
        float playerHalfWidth = controller.GetComponent<Collider2D>().bounds.extents.x;
        float justOutside = boss.Hurtbox.extents.x + playerHalfWidth + 0.05f; // 0.05 gap to the body

        // In front: no contact damage, and K reaches the boss (it parries the swing).
        yield return HoldPlayerAt(-justOutside, 0.3f);
        Assert.IsFalse(boss.PlayerOverlapsBody);
        Assert.AreEqual(5, player.Hearts, "standing next to the body is safe");
        controller.SetFacing(1);
        Assert.AreEqual(SwingResult.BossParried, weapon.TrySwing(), "the swing reached the boss");

        // Behind, during an opening: K reaches the boss's back.
        yield return new WaitForSeconds(0.5f);
        yield return CrossBossWithDash();
        Assert.IsTrue(boss.IsRearWindowOpen);
        PlacePlayer(justOutside);
        yield return null;
        Assert.IsFalse(boss.PlayerOverlapsBody);
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing(), "the swing reached the boss's back");
        Assert.AreEqual(4, player.Hearts, "only the one boss parry from the front");
    }

    // ---------------- Heal charge from rear hits (Part 6) ----------------

    [UnityTest]
    public IEnumerator TwoRearHitsAcrossSeparateOpeningsChargeAHeal()
    {
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        Assert.AreEqual(4, player.Hearts);
        yield return new WaitForSeconds(0.3f); // knockback ends

        // Opening 1 (boss facing left): one rear hit.
        yield return CrossBossWithDash();
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(1, player.MeterCharge);
        Assert.IsFalse(player.CanHeal, "1 of 2 charges");
        Assert.IsFalse(player.TryHeal());
        Assert.AreEqual(4, player.Hearts);

        while (boss.IsRearWindowOpen)
            yield return null;
        Assert.AreEqual(1, boss.Facing, "boss turned around");
        Assert.AreEqual(1, player.MeterCharge, "the charge carries over between openings");
        yield return new WaitForSeconds(0.2f); // dash cooldown

        // Opening 2 (boss now facing right): the second rear hit fills the meter.
        yield return CrossBossWithDash();
        Assert.IsTrue(boss.IsRearWindowOpen);
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(2, player.MeterCharge);
        Assert.IsTrue(player.CanHeal);
        yield return null;
        Assert.IsTrue(ui.IsHealReadyShown, "HUD shows HEAL READY");

        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(5, player.Hearts, "exactly one heart back");
        Assert.AreEqual(0, player.MeterCharge, "meter emptied");
        Assert.AreEqual(50, boss.Health);
        Assert.AreEqual(FightState.Fighting, game.State);
    }

    // ---------------- Shadow Ball (Part 8) ----------------

    private static ShadowBall[] ShadowBalls() => Object.FindObjectsByType<ShadowBall>();

    // Charges the meter with the same method every rear hit calls (real rear hits are used where it matters).
    private void FillMeter()
    {
        while (!player.IsMeterFull)
            player.AddMeterCharge();
    }

    private IEnumerator WaitUntilShadowBallsAreGone()
    {
        float timeout = 3f;
        while (ShadowBalls().Length > 0 && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(0, ShadowBalls().Length, "the Shadow Ball hit or left the arena");
    }

    [UnityTest]
    public IEnumerator ShadowBallFromTheFrontTakesBossFrom60To40AndIsNeverCountered()
    {
        PlacePlayer(-5f);          // in front of the boss (it faces left)...
        controller.SetFacing(1);   // ...facing it
        Assert.IsTrue(boss.IsInFront(PlayerX));
        FillMeter();
        yield return null;
        Assert.AreEqual("FULL:  [L] SHADOW BALL   (hearts full)", ui.MeterLabel, "at 5 hearts only L is offered");
        Assert.IsTrue(player.CanCastShadowBall, "casting is allowed at full health");

        Assert.IsNotNull(player.TryCastShadowBall());
        Assert.AreEqual(0, player.MeterCharge, "the whole charge is spent on firing");
        Assert.AreEqual(1, ShadowBalls().Length);
        yield return WaitUntilShadowBallsAreGone();

        Assert.AreEqual(60, boss.MaxHealth);
        Assert.AreEqual(40, boss.Health, "20 damage, once");
        Assert.AreEqual(5, player.Hearts, "the boss's frontal parry never counters a Shadow Ball");
        Assert.AreNotEqual("BOSS PARRY!", ui.VisiblePopup);
    }

    [UnityTest]
    public IEnumerator ShadowBallAlsoHitsTheBossFromBehind()
    {
        PlacePlayer(3.5f);         // behind the boss, no rear opening (a K swing here would be BLOCKED)
        Assert.IsTrue(boss.IsBehind(PlayerX));
        controller.SetFacing(-1);
        FillMeter();
        Assert.IsNotNull(player.TryCastShadowBall());
        yield return WaitUntilShadowBallsAreGone();
        Assert.AreEqual(40, boss.Health);
        Assert.AreEqual(5, player.Hearts);
    }

    [UnityTest]
    public IEnumerator MissedShadowBallStillSpendsTheCharge()
    {
        PlacePlayer(-5f);
        controller.SetFacing(-1); // facing away from the boss
        FillMeter();
        Assert.IsNotNull(player.TryCastShadowBall());
        Assert.AreEqual(0, player.MeterCharge);
        yield return WaitUntilShadowBallsAreGone();

        Assert.AreEqual(60, boss.Health, "it missed");
        Assert.AreEqual(0, player.MeterCharge, "the charge is still gone");
        Assert.IsNull(player.TryCastShadowBall(), "no second ball from the same charge");
    }

    [UnityTest]
    public IEnumerator OneRearHitIsNotEnoughToCast()
    {
        yield return CrossBossWithDash();
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(1, player.MeterCharge);

        Assert.IsNull(player.TryCastShadowBall(), "partial meter: nothing is fired");
        Assert.AreEqual(1, player.MeterCharge, "and the charge is kept");

        Press(Key.L); // the real key as well
        yield return null;
        yield return null;
        ReleaseAll();
        Assert.AreEqual(0, ShadowBalls().Length);
        Assert.AreEqual(1, player.MeterCharge);
        Assert.IsFalse(ui.IsShadowBallReadyShown);
        Assert.IsNull(ui.MeterLabel, "no full-meter label yet");
    }

    [UnityTest]
    public IEnumerator CannotHealRightAfterCastingAndTwoMoreRearHitsRefill()
    {
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        Assert.AreEqual(4, player.Hearts);
        yield return new WaitForSeconds(0.3f);

        // Fill the meter with two real rear hits in one opening.
        yield return CrossBossWithDash();
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        yield return new WaitForSeconds(weapon.SwingCooldown + 0.02f);
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.IsTrue(player.IsMeterFull);
        yield return null;
        Assert.AreEqual("FULL:  [H] HEAL  or  [L] SHADOW BALL", ui.MeterLabel, "a heart is missing: both choices shown");

        Assert.IsNotNull(player.TryCastShadowBall()); // into the boss's back
        Assert.IsFalse(player.TryHeal(), "the cast spent the charge: no heal right after");
        Assert.AreEqual(4, player.Hearts);
        yield return WaitUntilShadowBallsAreGone();
        Assert.AreEqual(60 - 2 * 5 - 20, boss.Health);

        // Two more rear hits (next opening) refill the meter.
        while (boss.IsRearWindowOpen)
            yield return null;
        yield return CrossBossWithDash();
        FaceBossBack();
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.IsFalse(player.IsMeterFull, "1 of 2");
        yield return new WaitForSeconds(weapon.SwingCooldown + 0.02f);
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.IsTrue(player.IsMeterFull, "refilled by two more rear hits");

        Assert.IsTrue(player.TryHeal());
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(0, player.MeterCharge);
    }

    [UnityTest]
    public IEnumerator HAndLPressedTogetherSpendTheChargeOnlyOnce()
    {
        // Missing a heart: H wins, nothing is fired.
        Assert.AreEqual(HitResult.Taken, player.ResolveSwordHit(boss));
        yield return new WaitForSeconds(0.3f);
        FillMeter();
        Press(Key.H, Key.L);
        yield return null;
        yield return null;
        ReleaseAll();
        Assert.AreEqual(5, player.Hearts, "healed");
        Assert.AreEqual(0, ShadowBalls().Length, "and no Shadow Ball");
        Assert.AreEqual(0, player.MeterCharge);
        yield return null;

        // At full hearts H does nothing, so L gets the charge.
        FillMeter();
        Press(Key.H, Key.L);
        yield return null;
        yield return null;
        ReleaseAll();
        Assert.AreEqual(1, ShadowBalls().Length, "one Shadow Ball");
        Assert.AreEqual(5, player.Hearts);
        Assert.AreEqual(0, player.MeterCharge);
    }

    [UnityTest]
    public IEnumerator ShadowBallsAreClearedOnRestartVictoryAndDefeat()
    {
        // Each ball is fired away from the boss, so it is still in flight when the fight changes.
        PlacePlayer(-5f);
        controller.SetFacing(-1);
        FillMeter();
        player.TryCastShadowBall();
        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false;
        Assert.AreEqual(0, ShadowBalls().Length, "cleared on restart");
        Assert.AreEqual(0, player.MeterCharge, "meter empty after restart");

        PlacePlayer(-5f);
        controller.SetFacing(-1);
        FillMeter();
        player.TryCastShadowBall();
        boss.TakeDamage(boss.Health, false);
        yield return null; // GameManager ends the fight
        yield return null; // destroyed objects are gone by the next frame
        Assert.AreEqual(FightState.Victory, game.State);
        Assert.AreEqual(0, ShadowBalls().Length, "cleared on victory");

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false;
        PlacePlayer(-5f);
        controller.SetFacing(-1);
        FillMeter();
        player.TryCastShadowBall();
        for (int i = 0; i < 5; i++)
            player.ResolveSwordHit(boss);
        yield return null;
        yield return null;
        Assert.AreEqual(FightState.Defeat, game.State);
        Assert.AreEqual(0, ShadowBalls().Length, "cleared on defeat");
    }

    // ---------------- Swing cooldown ----------------

    [UnityTest]
    public IEnumerator EverySwingIncludingAMissStartsTheCooldown()
    {
        PlacePlayer(-8f); // far from the boss: every swing misses
        Assert.AreEqual(SwingResult.Miss, weapon.TrySwing());
        Assert.AreEqual(5, player.Hearts, "a miss costs nothing");
        Assert.AreEqual(0, player.MeterCharge, "and charges nothing");
        Assert.AreEqual(weapon.SwingCooldown, weapon.CooldownLeft, 0.0001f);

        Assert.AreEqual(SwingResult.NotReady, weapon.TrySwing(), "no swing straight away");
        yield return new WaitForSeconds(0.2f);
        Assert.AreEqual(SwingResult.NotReady, weapon.TrySwing(), "no swing at 0.2 s");
        Assert.Greater(weapon.CooldownLeft, 0.1f, "a refused press does not restart the cooldown...");
        Assert.Less(weapon.CooldownLeft, 0.25f, "...or extend it");

        yield return new WaitForSeconds(0.22f);
        Assert.AreEqual(SwingResult.Miss, weapon.TrySwing(), "ready again after 0.40 s");
    }

    [UnityTest]
    public IEnumerator HoldingKSwingsOnceAndPressesDuringRecoveryAreDropped()
    {
        PlacePlayer(-8f);
        int swings = 0;
        weapon.Swung += _ => swings++;

        Press(Key.K); // hold K well past the cooldown
        yield return new WaitForSeconds(0.7f);
        Assert.AreEqual(1, swings, "holding K gives one swing");

        ReleaseAll();
        yield return null;
        Press(Key.K); // fresh press after recovery
        yield return null;
        yield return null;
        Assert.AreEqual(2, swings, "a fresh press swings again");

        ReleaseAll();
        yield return new WaitForSeconds(0.1f);
        Press(Key.K); // pressed during recovery
        yield return null;
        yield return null;
        ReleaseAll();
        Assert.AreEqual(2, swings, "press during recovery is ignored");

        yield return new WaitForSeconds(0.5f); // recovery ends with K released
        Assert.AreEqual(2, swings, "the ignored press was not queued");

        Press(Key.K);
        yield return null;
        yield return null;
        ReleaseAll();
        Assert.AreEqual(3, swings);
    }

    // ---------------- Restart ----------------

    [UnityTest]
    public IEnumerator RestartResetsSwingCooldownAndRearWindow()
    {
        yield return CrossBossWithDash();
        controller.SetFacing(-1);
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.IsTrue(boss.IsRearWindowOpen);
        Assert.IsFalse(weapon.CanSwing);
        Assert.AreEqual(1, player.MeterCharge);

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();

        Assert.IsFalse(boss.IsRearWindowOpen);
        Assert.AreEqual(0f, boss.RearWindowLeft);
        Assert.IsTrue(weapon.CanSwing);
        Assert.AreEqual(0f, weapon.CooldownLeft);
        Assert.AreEqual(0, player.MeterCharge, "restart empties the heal meter");
        Assert.AreEqual(-1, boss.Facing);
        Assert.AreEqual(boss.MaxHealth, boss.Health);
    }

    [UnityTest]
    public IEnumerator EndOfFightClosesRearWindowAndStopsSwinging()
    {
        yield return CrossBossWithDash();
        controller.SetFacing(-1);
        for (int i = 0; i < 5; i++)
            player.ResolveSwordHit(boss); // lose while the back is open
        yield return null;

        Assert.AreEqual(FightState.Defeat, game.State);
        Assert.IsFalse(boss.IsRearWindowOpen);
        Assert.AreEqual(SwingResult.NotReady, weapon.TrySwing());
        Assert.AreEqual(60, boss.Health);
    }
}
