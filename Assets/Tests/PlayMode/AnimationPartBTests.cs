using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the Part B animations in the saved Arena: boss lunge / volley / slam poses, and the
// hero's dash, guard, parry, heal, cast, hurt and defeat. Each check pairs the picture on screen with the
// gameplay state of the same frame, so a pose can only show when its action really happens.
public class AnimationPartBTests
{
    // Runs after PlayerAnimator and BossAnimator, once per frame.
    [DefaultExecutionOrder(1000)]
    private class FrameRecorder : MonoBehaviour
    {
        public System.Action Sample;
        private void LateUpdate() => Sample?.Invoke();
    }

    private struct Frame
    {
        public string player, playerFxBack, playerFxFront, boss, bossSword;
        public BossState state;
        public BossMove move;
        public float stateTimeLeft;
        public int waves, fireballs, hearts;
        public bool dashing, parrying;
        public Color swordColor, visorColor;
    }

    private PlayerController controller;
    private PlayerCombat combat;
    private PlayerAnimator playerAnim;
    private BossController boss;
    private BossAnimator bossAnim;
    private SpriteRenderer bossArt, bossSwordLayer, visor;
    private readonly List<Frame> frames = new List<Frame>();
    private int fireballsSpawned;

    private Keyboard keyboard;
    private InputSettings.BackgroundBehavior savedBackgroundBehavior;
    private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;
    private int savedFrameRate;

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
        savedFrameRate = Application.targetFrameRate;
        Application.targetFrameRate = 60;

        SceneManager.LoadScene("Arena");
        yield return null;

        controller = Object.FindAnyObjectByType<PlayerController>();
        combat = Object.FindAnyObjectByType<PlayerCombat>();
        playerAnim = Object.FindAnyObjectByType<PlayerAnimator>();
        boss = Object.FindAnyObjectByType<BossController>();
        bossAnim = Object.FindAnyObjectByType<BossAnimator>();
        boss.AutoAttack = false;
        bossArt = boss.transform.Find("Art").GetComponent<SpriteRenderer>();
        bossSwordLayer = boss.transform.Find("Art/SwordLayer").GetComponent<SpriteRenderer>();
        visor = boss.transform.Find("Art/Visor").GetComponent<SpriteRenderer>();
        fireballsSpawned = 0;
        boss.FireballFired += () => fireballsSpawned++;

        frames.Clear();
        var recorder = new GameObject("FrameRecorder").AddComponent<FrameRecorder>();
        recorder.Sample = () => frames.Add(new Frame
        {
            player = playerAnim.CurrentSprite.name,
            playerFxBack = playerAnim.CurrentBackFx != null ? playerAnim.CurrentBackFx.name : null,
            playerFxFront = playerAnim.CurrentFrontFx != null ? playerAnim.CurrentFrontFx.name : null,
            boss = bossArt.sprite.name,
            bossSword = bossSwordLayer.enabled ? bossSwordLayer.sprite.name : null,
            state = boss.State,
            move = boss.CurrentMove,
            stateTimeLeft = boss.StateTimeLeft,
            waves = Object.FindObjectsByType<ShockWave>().Length,
            fireballs = fireballsSpawned,
            hearts = combat.Hearts,
            dashing = controller.IsDashing,
            parrying = combat.IsParrying,
            swordColor = bossSwordLayer.color,
            visorColor = visor.color,
        });
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
        InputSystem.settings.backgroundBehavior = savedBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
        Application.targetFrameRate = savedFrameRate;
        Time.timeScale = 1f;
    }

    // ---------------- helpers ----------------

    private void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    private void ReleaseAll() => InputSystem.QueueStateEvent(keyboard, new KeyboardState());

    private void PlacePlayer(float x, float y = -3.4f)
    {
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = new Vector2(x, y);
        body.linearVelocity = Vector2.zero;
        controller.transform.position = new Vector3(x, y, 0f);
        Physics2D.SyncTransforms();
    }

    private static IEnumerator WaitFrames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    private static IEnumerator WaitRealtime(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private IEnumerator WaitUntilGrounded()
    {
        float end = Time.realtimeSinceStartup + 2f;
        while (!controller.IsGrounded && Time.realtimeSinceStartup < end) yield return null;
        Assert.IsTrue(controller.IsGrounded, "player landed");
    }

    // Runs one boss move to its end with the player held in the air at the given side, out of every hitbox.
    private IEnumerator RunMoveWithPlayerAside(BossMove move, float side, int shots = 0)
    {
        PlacePlayer(boss.transform.position.x + side, 2.5f);
        yield return null;
        boss.StartMove(move, shots);
        float end = Time.realtimeSinceStartup + 8f;
        while (boss.State != BossState.Idle)
        {
            Assert.Less(Time.realtimeSinceStartup, end, "the move finished");
            PlacePlayer(boss.transform.position.x + side, 2.5f);
            yield return null;
        }
        yield return null;
    }

    // ---------------- boss ----------------

    [UnityTest]
    public IEnumerator LungePosesFollowItsStatesWithTheRedTellBothFacings()
    {
        foreach (float side in new[] { -7f, 7f })
        {
            boss.transform.position = new Vector3(side < 0f ? 3f : -3f, -4f, 0f);
            int start = frames.Count;
            yield return RunMoveWithPlayerAside(BossMove.Lunge, side);
            List<Frame> f = frames.GetRange(start, frames.Count - start);

            Assert.IsTrue(f.Exists(x => x.state == BossState.Attack), "the lunge reached its thrust");
            foreach (Frame x in f)
            {
                if (x.move != BossMove.Lunge) continue;
                switch (x.state)
                {
                    case BossState.Windup:
                        Assert.AreEqual("Boss_LungeWindup", x.boss, "low crouch while the tell shows");
                        Assert.AreEqual("Boss_LungeWindupSword", x.bossSword);
                        Assert.AreEqual(boss.TellColor(BossMove.Lunge), x.swordColor, "the sword glows red");
                        Assert.AreEqual(x.visorColor, x.swordColor, "same colour as the visor");
                        break;
                    case BossState.Attack:
                        Assert.AreEqual("Boss_LungeThrust", x.boss, "forward thrust exactly while the hitbox is live");
                        Assert.AreEqual(Color.white, x.swordColor, "plain steel on the strike");
                        break;
                    case BossState.Recover:
                        Assert.AreEqual("Boss_LungeRecover", x.boss);
                        break;
                }
            }
        }
    }

    [UnityTest]
    public IEnumerator SlamRaisesHoldsAndStrikesOnTheFrameTheShockwaveSpawns()
    {
        boss.transform.position = new Vector3(2f, -4f, 0f);
        int start = frames.Count;
        yield return RunMoveWithPlayerAside(BossMove.Slam, -7f);
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        float windup = boss.SlamTimings.windup;
        float raiseEnd = windup * (1f - BossController.SlamRaiseFraction); // StateTimeLeft at which the raise ends
        bool sawRaise = false, sawHold = false;
        int spawnFrame = -1;
        for (int i = 0; i < f.Count; i++)
        {
            Frame x = f[i];
            if (x.move != BossMove.Slam) continue;
            if (x.state == BossState.Windup)
            {
                bool raising = x.stateTimeLeft > raiseEnd;
                Assert.AreEqual(raising ? "Boss_SlamRaise" : "Boss_SlamHold", x.boss, "raise for the first 40%, then hold");
                Assert.AreEqual(boss.TellColor(BossMove.Slam), x.swordColor, "the raised sword holds the cyan tell");
                Assert.AreEqual(0, x.waves, "no wave before the strike");
                sawRaise |= raising;
                sawHold |= !raising;
            }
            if (spawnFrame < 0 && x.waves > 0) spawnFrame = i;
        }
        Assert.IsTrue(sawRaise && sawHold, "both windup poses showed");
        Assert.GreaterOrEqual(spawnFrame, 1, "the shockwave spawned");
        Assert.AreEqual("Boss_SlamStrike", f[spawnFrame].boss, "the sword hits the floor on the frame the wave spawns");
        Assert.AreEqual("Boss_SlamHold", f[spawnFrame - 1].boss, "and not a frame earlier");
        Assert.AreEqual(BossState.Attack, f[spawnFrame].state);
        Assert.AreEqual(Color.white, f[spawnFrame].swordColor, "plain steel on impact");
        Assert.IsTrue(f.Exists(x => x.move == BossMove.Slam && x.state == BossState.Recover && x.boss == "Boss_SlamRecover"));
    }

    [UnityTest]
    public IEnumerator VolleyPlaysOneReleasePosePerFireballThatSpawns()
    {
        // One 4-shot volley: the held player takes the shots (4 hearts), so the fight goes on.
        foreach (int shots in new[] { 4 })
        {
            boss.transform.position = new Vector3(4f, -4f, 0f);
            int start = frames.Count;
            int startShots = fireballsSpawned;
            int startReleases = bossAnim.ReleasePosesStarted;
            yield return RunMoveWithPlayerAside(BossMove.Volley, -9f, shots);
            List<Frame> f = frames.GetRange(start, frames.Count - start);

            Assert.AreEqual(shots, fireballsSpawned - startShots, "the volley fired its shots");
            Assert.AreEqual(shots, bossAnim.ReleasePosesStarted - startReleases, "one release per spawned fireball");

            // Every frame a fireball appears shows the release pose, and each release is a separate run of frames.
            int releaseRuns = 0;
            for (int i = 0; i < f.Count; i++)
            {
                Frame x = f[i];
                bool spawnedNow = i > 0 && x.fireballs > f[i - 1].fireballs;
                if (spawnedNow) Assert.AreEqual("Boss_VolleyRelease", x.boss, "release pose on the spawn frame");
                if (x.boss == "Boss_VolleyRelease" && (i == 0 || f[i - 1].boss != "Boss_VolleyRelease")) releaseRuns++;
                if (x.move == BossMove.Volley && x.state == BossState.Windup)
                    Assert.AreEqual("Boss_VolleyCharge", x.boss, "lantern lifted while the violet tell charges");
                Assert.IsNull(x.bossSword, "the volley keeps the art's own sword");
            }
            Assert.AreEqual(shots, releaseRuns, "no release pose without a fireball");
            Assert.AreEqual("Boss", f[f.Count - 1].boss, "idle again after the recovery");
        }
    }

    [UnityTest]
    public IEnumerator HitSparkShowsOverAnAttackPose()
    {
        var bodyBox = boss.transform.Find("Body").GetComponent<SpriteRenderer>();
        var spark = boss.GetComponentInChildren<HitSpark>(true).GetComponent<SpriteRenderer>();
        PlacePlayer(boss.transform.position.x - 7f, 2.5f);
        boss.StartMove(BossMove.Lunge);
        yield return null;
        Assert.AreEqual("Boss_LungeWindup", bossArt.sprite.name);
        Assert.Greater(spark.sortingOrder, bossArt.sortingOrder, "the spark is drawn over the art");

        boss.TakeDamage(1, false);
        yield return null;
        Assert.IsTrue(spark.enabled, "the hit spark shows during the crouch pose");
        Assert.AreEqual(0f, bodyBox.color.a, "no white box any more");
        Assert.AreEqual("Boss_LungeWindup", bossArt.sprite.name, "the pose carries on under the spark");
    }

    // ---------------- hero ----------------

    [UnityTest]
    public IEnumerator GuardShowsExactlyDuringTheParryWindowAndARefusedJShowsNothing()
    {
        PlacePlayer(boss.transform.position.x - 8f);
        yield return WaitUntilGrounded();
        yield return WaitFrames(3);

        int start = frames.Count;
        Press(Key.J);
        yield return null;
        ReleaseAll();
        while (combat.IsParrying) yield return null;
        yield return WaitFrames(3);

        // A second press during the cooldown after a missed parry is refused: no guard.
        int refused = frames.Count;
        Press(Key.J);
        yield return null;
        ReleaseAll();
        yield return WaitFrames(5);
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        Assert.IsTrue(f.Exists(x => x.parrying), "J opened the parry window");
        foreach (Frame x in f)
            Assert.AreEqual(x.parrying, x.player == "Hero_Guard", "guard pose if and only if the window is open");
        Assert.IsFalse(frames.GetRange(refused, frames.Count - refused).Exists(x => x.parrying || x.player == "Hero_Guard"),
            "J during the cooldown opens nothing and shows nothing");
    }

    [UnityTest]
    public IEnumerator ParrySuccessPoseAndSparkShowOnlyWhenTheParryLands()
    {
        PlacePlayer(boss.transform.position.x - 2.5f);
        controller.SetFacing(1);
        yield return WaitUntilGrounded();
        boss.StartMove(BossMove.Slash);
        while (boss.State == BossState.Windup && boss.StateTimeLeft > 0.08f) yield return null;

        int start = frames.Count;
        int hp = boss.Health;
        combat.TryParry();
        yield return WaitRealtime(0.5f);
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        Assert.Less(boss.Health, hp, "the parry landed");
        int landed = f.FindIndex(x => x.player == "Hero_ParrySuccess");
        Assert.Greater(landed, 0, "the parry pose showed");
        Assert.AreEqual("Hero_Guard", f[landed - 1].player, "guard first, during the open window");
        Assert.AreEqual("Hero_FxParry", f[landed].playerFxFront, "with the spark in front");
        Assert.IsFalse(f[landed].parrying, "a landed parry closes the window");
        Assert.IsTrue(f.TrueForAll(x => (x.playerFxFront == "Hero_FxParry") == (x.player == "Hero_ParrySuccess")),
            "the spark only with the parry pose");
        Assert.AreEqual(5, combat.Hearts);
    }

    [UnityTest]
    public IEnumerator MistimedParryShowsGuardThenHurtButNoParryPose()
    {
        PlacePlayer(boss.transform.position.x - 2.5f);
        controller.SetFacing(1);
        yield return WaitUntilGrounded();
        boss.StartMove(BossMove.Slash);
        combat.TryParry(); // far too early

        int start = frames.Count;
        yield return WaitRealtime(boss.SlashTimings.windup + boss.SlashTimings.active + 0.1f);
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        Assert.AreEqual(4, combat.Hearts, "the hit was taken");
        Assert.IsFalse(f.Exists(x => x.player == "Hero_ParrySuccess" || x.playerFxFront == "Hero_FxParry"), "no fake parry");
        int hit = f.FindIndex(x => x.hearts == 4);
        Assert.AreEqual("Hero_Hurt", f[hit].player, "a clear flinch on the frame the heart is lost");
    }

    [UnityTest]
    public IEnumerator DashLeanAndTrailShowOnlyWhileTheDashIsActive()
    {
        PlacePlayer(boss.transform.position.x - 8f);
        yield return WaitUntilGrounded();
        yield return WaitFrames(3);

        int start = frames.Count;
        Press(Key.LeftShift, Key.A); // dash away from the boss
        yield return null;
        ReleaseAll();
        yield return WaitRealtime(0.5f);
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        Assert.IsTrue(f.Exists(x => x.dashing), "the dash happened");
        foreach (Frame x in f)
        {
            Assert.AreEqual(x.dashing, x.player == "Hero_Dash", "lean pose if and only if dashing");
            Assert.AreEqual(x.dashing, x.playerFxBack == "Hero_FxDashTrail", "violet trail if and only if dashing");
        }
        Assert.AreEqual(-1f, controller.transform.Find("Visual").localScale.x, "dashing left mirrors pose and trail");
    }

    [UnityTest]
    public IEnumerator HealPoseOnlyWhenAHeartIsRestoredAndCastOnlyWhenTheBallLaunches()
    {
        PlacePlayer(boss.transform.position.x - 8f);
        controller.SetFacing(1);
        yield return WaitUntilGrounded();
        yield return WaitFrames(3);

        // Refused: H at full hearts with a full meter, then L with a partial meter.
        combat.AddMeterCharge();
        combat.AddMeterCharge();
        int start = frames.Count;
        Press(Key.H);
        yield return null;
        ReleaseAll();
        yield return WaitFrames(5);
        Assert.AreEqual(5, combat.Hearts);
        Assert.IsTrue(combat.IsMeterFull, "the refused heal kept the charge");
        Assert.IsFalse(frames.GetRange(start, frames.Count - start).Exists(x => x.player == "Hero_Heal" || x.playerFxBack == "Hero_FxHeal"),
            "no heal pose when no heart was restored");

        // Lose a heart (flinch), then heal for real.
        combat.TakeContactHit(boss.transform.position.x);
        yield return null;
        Assert.AreEqual("Hero_Hurt", playerAnim.CurrentSprite.name);
        yield return WaitRealtime(1f);
        yield return WaitUntilGrounded();
        start = frames.Count;
        Press(Key.H);
        yield return null;
        ReleaseAll();
        yield return WaitRealtime(0.5f);
        List<Frame> f = frames.GetRange(start, frames.Count - start);
        int healed = f.FindIndex(x => x.hearts == 5);
        Assert.GreaterOrEqual(healed, 0, "H restored the heart");
        Assert.AreEqual("Hero_Heal", f[healed].player, "heal pose on the frame the heart returns");
        Assert.AreEqual("Hero_FxHeal", f[healed].playerFxBack, "with the green glow");

        // L with one charge: refused, nothing plays.
        combat.AddMeterCharge();
        start = frames.Count;
        Press(Key.L);
        yield return null;
        ReleaseAll();
        yield return WaitFrames(5);
        Assert.AreEqual(0, Object.FindObjectsByType<ShadowBall>().Length);
        Assert.IsFalse(frames.GetRange(start, frames.Count - start).Exists(x => x.player == "Hero_Cast" || x.playerFxFront == "Hero_FxCast"),
            "no cast pose when no ball launched");

        // Full meter: L launches, and the cast pose shows on that frame.
        combat.AddMeterCharge();
        Press(Key.L);
        yield return null; // resumes after this frame's Update (the ball launches here), before its LateUpdate
        ReleaseAll();
        yield return null;
        Assert.AreEqual(1, Object.FindObjectsByType<ShadowBall>().Length, "the ball launched");
        Assert.AreEqual("Hero_Cast", playerAnim.CurrentSprite.name, "cast pose on the launch frame");
        Assert.AreEqual("Hero_FxCast", playerAnim.CurrentFrontFx.name, "with the flare at the hand");
    }

    [UnityTest]
    public IEnumerator LastHeartShowsTheDefeatPoseAndItStays()
    {
        PlacePlayer(boss.transform.position.x - 6f);
        yield return WaitUntilGrounded();
        for (int i = 0; i < 4; i++) combat.TakeContactHit(boss.transform.position.x);
        yield return null;
        Assert.AreEqual("Hero_Hurt", playerAnim.CurrentSprite.name, "still alive: flinch");

        combat.TakeContactHit(boss.transform.position.x);
        yield return null;
        Assert.IsTrue(combat.IsDead);
        Assert.AreEqual("Hero_Defeat", playerAnim.CurrentSprite.name);
        yield return WaitRealtime(1f);
        Assert.AreEqual("Hero_Defeat", playerAnim.CurrentSprite.name, "the defeat pose stays");
        Assert.IsNull(playerAnim.CurrentFrontFx);
        Assert.IsNull(playerAnim.CurrentBackFx);
    }
}
