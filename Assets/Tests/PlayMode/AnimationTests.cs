using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the Part A animations (hero run / jump / fall / K swing, boss walk / quick slash),
// updated in Part B: the swing has no windup frame, and the boss art is no longer a child of the body box.
// Run, jump and K go through the real input code on a virtual keyboard.
// A FrameRecorder runs after the animators every frame, so each sample pairs the sprite on screen
// with the game state of that same frame.
public class AnimationTests
{
    // Runs after PlayerAnimator and BossAnimator (default order 0), once per frame.
    [DefaultExecutionOrder(1000)]
    private class FrameRecorder : MonoBehaviour
    {
        public System.Action Sample;
        private void LateUpdate() => Sample?.Invoke();
    }

    private struct Frame
    {
        public float time;
        public string player, boss, bossSword;
        public BossState state;
        public bool walking, swingArc, hitbox;
        public Color swordColor;
        public float visorY, bossX, playerX;
    }

    private PlayerController controller;
    private PlayerWeapon weapon;
    private PlayerAnimator playerAnim;
    private BossController boss;
    private BossAnimator bossAnim;
    private SpriteRenderer playerBody, bossArt, bossSwordLayer, swingArc;
    private Transform visor;
    private readonly List<Frame> frames = new List<Frame>();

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
        Application.targetFrameRate = 60; // game-like frame times, so 0.03 s poses get real frames

        SceneManager.LoadScene("Arena");
        yield return null;

        controller = Object.FindAnyObjectByType<PlayerController>();
        weapon = Object.FindAnyObjectByType<PlayerWeapon>();
        playerAnim = Object.FindAnyObjectByType<PlayerAnimator>();
        boss = Object.FindAnyObjectByType<BossController>();
        bossAnim = Object.FindAnyObjectByType<BossAnimator>();
        Assert.IsNotNull(playerAnim, "the saved Player has a PlayerAnimator");
        Assert.IsNotNull(bossAnim, "the saved Boss has a BossAnimator");

        playerBody = controller.transform.Find("Visual/Body").GetComponent<SpriteRenderer>();
        bossArt = boss.transform.Find("Art").GetComponent<SpriteRenderer>();
        bossSwordLayer = boss.transform.Find("Art/SwordLayer").GetComponent<SpriteRenderer>();
        visor = boss.transform.Find("Art/Visor");
        Assert.IsNull(boss.transform.Find("Blade"), "the old floating blade is gone; every sword is drawn into the frames");
        swingArc = (SpriteRenderer)Field(weapon, "swingVisual");

        frames.Clear();
        var recorder = new GameObject("FrameRecorder").AddComponent<FrameRecorder>();
        recorder.Sample = () => frames.Add(new Frame
        {
            time = Time.time,
            player = playerBody.sprite.name,
            boss = bossArt.sprite.name,
            bossSword = bossSwordLayer.enabled ? bossSwordLayer.sprite.name : null,
            state = boss.State,
            walking = boss.IsWalking,
            swingArc = swingArc.enabled,
            hitbox = boss.IsSwordHitboxLive,
            swordColor = bossSwordLayer.color,
            visorY = visor.localPosition.y,
            bossX = boss.transform.position.x,
            playerX = controller.transform.position.x,
        });
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
        InputSystem.settings.backgroundBehavior = savedBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
        Application.targetFrameRate = savedFrameRate;
    }

    // ---------------- helpers ----------------

    private static object Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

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

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
            yield return null;
    }

    private IEnumerator WaitUntilGrounded()
    {
        float timeLeft = 2f;
        while (!controller.IsGrounded && timeLeft > 0f)
        {
            timeLeft -= Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(controller.IsGrounded, "player landed");
    }

    // Number of times the sprite changed across these frames.
    private static int Changes(List<Frame> run, System.Func<Frame, string> sprite)
    {
        int changes = 0;
        for (int i = 1; i < run.Count; i++)
            if (sprite(run[i]) != sprite(run[i - 1])) changes++;
        return changes;
    }

    // ---------------- the frames themselves ----------------

    [UnityTest]
    public IEnumerator EveryFrameSharesItsCharactersIdleCanvasAndPivot()
    {
        // Hero: 4 run + jump, fall, strike, recover, guard, parry, dash, heal, cast, hurt, defeat + 4 effect layers.
        CheckCanvas(playerAnim, "PlayerIdle", 19);
        // Boss: 4 walk + 13 move poses + 10 sword layers (the volley keeps the art's own sword).
        CheckCanvas(bossAnim, "Boss", 27);
        yield break;
    }

    private static void CheckCanvas(MonoBehaviour animator, string idleName, int expectedFrames)
    {
        var sprites = new List<Sprite>();
        foreach (FieldInfo f in animator.GetType().GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
        {
            object value = f.GetValue(animator);
            if (value is Sprite sprite) sprites.Add(sprite);
            if (value is Sprite[] array) sprites.AddRange(array);
            if (value is BossAnimator.Pose pose) AddPose(sprites, pose);
            if (value is BossAnimator.Pose[] poses) foreach (var x in poses) AddPose(sprites, x);
            if (f.FieldType == typeof(Sprite)) Assert.IsNotNull(value, f.Name + " is filled");
        }
        Sprite idle = sprites.Find(s => s != null && s.name == idleName);
        Assert.IsNotNull(idle, "the idle pose is the imported idle sprite " + idleName);
        var distinct = new HashSet<Sprite>(sprites);
        Assert.AreEqual(expectedFrames + 1, distinct.Count, "idle + the new frames, each used once");
        foreach (Sprite s in distinct)
        {
            Assert.IsNotNull(s, "every frame slot is filled");
            Assert.AreEqual(idle.rect.size, s.rect.size, s.name + " has the idle canvas size");
            Assert.AreEqual(idle.pivot, s.pivot, s.name + " has the idle pivot");
            Assert.AreEqual(idle.pixelsPerUnit, s.pixelsPerUnit, s.name + " has the idle pixels per unit");
            Assert.AreEqual(FilterMode.Point, s.texture.filterMode, s.name + " uses Point filtering");
        }
    }

    private static void AddPose(List<Sprite> sprites, BossAnimator.Pose pose)
    {
        Assert.IsNotNull(pose.body, "every boss pose has a body frame");
        sprites.Add(pose.body);
        if (pose.sword != null) sprites.Add(pose.sword);
    }

    // ---------------- hero ----------------

    [UnityTest]
    public IEnumerator HeroRunFramesFollowTheDistanceRunAndIdleReturnsOnStop()
    {
        boss.AutoAttack = false;
        PlacePlayer(boss.transform.position.x - 9f);
        yield return WaitUntilGrounded();
        yield return Wait(0.1f);
        Assert.AreEqual("PlayerIdle", playerBody.sprite.name, "standing still on the ground shows idle");

        int start = frames.Count;
        Press(Key.D); // the real move key
        yield return Wait(0.6f);
        ReleaseAll();
        int end = frames.Count;
        yield return Wait(0.15f);

        List<Frame> running = frames.GetRange(start, end - start).FindAll(f => f.player.StartsWith("Hero_Run"));
        Assert.Greater(running.Count, 10, "run frames shown while D is held");
        var seen = new HashSet<string>();
        running.ForEach(f => seen.Add(f.player));
        Assert.AreEqual(4, seen.Count, "all 4 run frames were used");

        float distance = running[running.Count - 1].playerX - running[0].playerX;
        float stride = (float)Field(playerAnim, "runStride");
        Assert.AreEqual(distance / stride, Changes(running, f => f.player), 1.5f, "one frame per stride of distance");
        Assert.AreEqual(1f, controller.transform.Find("Visual").localScale.x, "running right: art not mirrored");

        Assert.AreEqual("PlayerIdle", playerBody.sprite.name, "back to idle after letting go");
    }

    [UnityTest]
    public IEnumerator HeroShowsJumpWhileRisingAndFallWhileFalling()
    {
        boss.AutoAttack = false;
        PlacePlayer(boss.transform.position.x - 8f);
        yield return WaitUntilGrounded();

        int start = frames.Count;
        Press(Key.Space); // the real jump key, held for a full jump
        yield return Wait(0.15f);
        bool rising = controller.GetComponent<Rigidbody2D>().linearVelocity.y > 0f;
        Assert.IsTrue(rising && !controller.IsGrounded, "the jump started");
        Assert.AreEqual("Hero_Jump", playerBody.sprite.name, "rising: jump pose");

        while (controller.GetComponent<Rigidbody2D>().linearVelocity.y > -0.5f)
            yield return null;
        yield return null;
        Assert.AreEqual("Hero_Fall", playerBody.sprite.name, "falling: fall pose");

        yield return WaitUntilGrounded();
        ReleaseAll();
        yield return Wait(0.1f);
        Assert.AreEqual("PlayerIdle", playerBody.sprite.name, "landed: idle");

        // Jump comes before fall, and nothing else showed while airborne.
        List<Frame> air = frames.GetRange(start, frames.Count - start).FindAll(f => f.player != "PlayerIdle");
        Assert.AreEqual("Hero_Jump", air[0].player);
        Assert.AreEqual("Hero_Fall", air[air.Count - 1].player);
        Assert.IsTrue(air.TrueForAll(f => f.player == "Hero_Jump" || f.player == "Hero_Fall"));
    }

    [UnityTest]
    public IEnumerator HeldKPlaysOneSwingTimedToTheHitAndArcThenIdle()
    {
        boss.AutoAttack = false;
        PlacePlayer(boss.transform.position.x - 8f); // out of reach: a miss, which still plays the swing
        yield return WaitUntilGrounded();
        yield return Wait(0.1f);

        int start = frames.Count;
        Press(Key.K); // pressed once and held for 0.7 s: one accepted swing only
        yield return Wait(0.7f);
        ReleaseAll();
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        int first = f.FindIndex(x => x.player != "PlayerIdle");
        Assert.GreaterOrEqual(first, 0, "the swing played");
        // No windup: the hit resolves on the accepted press, so the strike shows on that same frame.
        Assert.AreEqual("Hero_SwingStrike", f[first].player, "the strike shows on the frame K was accepted");
        Assert.IsTrue(f[first].swingArc, "on the frame K was accepted, the hit resolved and the arc shows");
        float t0 = f[first].time;

        bool sawStrike = false, sawRecover = false;
        foreach (Frame x in f)
        {
            float t = x.time - t0;
            if (x.player == "Hero_SwingStrike")
            {
                sawStrike = true;
                Assert.IsTrue(x.swingArc, "the strike pose shows only while the swing arc shows (the hit window)");
            }
            if (x.player == "Hero_SwingRecover")
            {
                sawRecover = true;
                Assert.IsFalse(x.swingArc, "recovery comes after the arc");
                Assert.Less(t, weapon.SwingCooldown + 0.001f, "recovery ends when K is ready again");
            }
            if (t >= weapon.SwingCooldown + 0.02f)
                Assert.AreEqual("PlayerIdle", x.player, "holding K does not start a second swing");
        }
        Assert.IsTrue(sawStrike && sawRecover);
        Assert.IsFalse(f.Exists(x => x.player == "Hero_SwingWindup"), "the old windup frame is gone");
    }

    [UnityTest]
    public IEnumerator RefusedSwingDoesNotRestartTheAnimation()
    {
        boss.AutoAttack = false;
        PlacePlayer(boss.transform.position.x - 8f);
        yield return WaitUntilGrounded();

        Assert.AreNotEqual(SwingResult.NotReady, weapon.TrySwing());
        yield return Wait(0.2f);
        Assert.AreEqual("Hero_SwingRecover", playerBody.sprite.name);

        int start = frames.Count;
        Assert.AreEqual(SwingResult.NotReady, weapon.TrySwing(), "pressed during the cooldown: refused");
        yield return null;
        yield return null;
        Assert.IsFalse(frames.GetRange(start, frames.Count - start).Exists(x => x.player == "Hero_SwingStrike"),
            "a refused press shows no new strike");
        Assert.AreEqual("Hero_SwingRecover", playerBody.sprite.name, "the first swing's recovery carries on");
    }

    // ---------------- boss ----------------

    [UnityTest]
    public IEnumerator BossWalkFramesFollowTheDistanceWalkedAndVisorStaysOnTheFace()
    {
        // As in BossAITests: the lunge and slam are cooling down, so at mid range the boss walks in.
        SetField(boss, "lungeCooldownLeft", 100f);
        SetField(boss, "slamCooldownLeft", 100f);
        float playerX = boss.transform.position.x - 7f;
        float visorRestY = visor.localPosition.y;
        float artBlock = (float)Field(bossAnim, "artBlock");

        int start = frames.Count;
        float timeLeft = 5f; // opening pause, then about 1.6 s of walking
        while (timeLeft > 0f && boss.State == BossState.Idle)
        {
            PlacePlayer(playerX, 2f); // held in the air, out of the way
            timeLeft -= Time.deltaTime;
            yield return null;
        }
        List<Frame> f = frames.GetRange(start, frames.Count - start);

        Assert.IsTrue(f.TrueForAll(x => x.walking || x.boss == "Boss"), "standing (opening pause): idle art");
        List<Frame> walking = f.FindAll(x => x.walking);
        Assert.Greater(walking.Count, 10, "the boss walked");
        Assert.IsTrue(walking.TrueForAll(x => x.boss.StartsWith("Boss_Walk")), "walking: only walk frames");
        var seen = new HashSet<string>();
        walking.ForEach(x => seen.Add(x.boss));
        Assert.AreEqual(4, seen.Count, "all 4 walk frames were used");

        float distance = Mathf.Abs(walking[walking.Count - 1].bossX - walking[0].bossX);
        float stride = (float)Field(bossAnim, "walkStride");
        Assert.AreEqual(distance / stride, Changes(walking, x => x.boss), 1.5f, "one frame per stride of distance");

        // Walk1 and Walk3 lower the torso one art block; the visor moves with it.
        foreach (Frame x in walking)
        {
            bool down = x.boss == "Boss_Walk1" || x.boss == "Boss_Walk3";
            Assert.AreEqual(visorRestY - (down ? artBlock : 0f), x.visorY, 0.0001f, x.boss + " visor height");
        }
    }

    [UnityTest]
    public IEnumerator BossSlashPosesMatchWindupLiveHitboxAndRecoveryBothFacings()
    {
        boss.AutoAttack = false;
        boss.transform.position = new Vector3(0f, -4f, 0f); // centre of the arena: room on both sides
        foreach (float side in new[] { -6f, 6f }) // player on the left, then on the right of the boss
        {
            PlacePlayer(boss.transform.position.x + side, 2f);
            yield return null;
            int start = frames.Count;
            boss.StartMove(BossMove.Slash);
            Assert.AreEqual(side < 0f ? 1f : -1f, boss.transform.localScale.x, "faces the player (art drawn facing left)");

            while (boss.State != BossState.Idle)
            {
                PlacePlayer(boss.transform.position.x + side, 2f);
                yield return null;
            }
            yield return null;
            List<Frame> f = frames.GetRange(start, frames.Count - start);

            Assert.IsTrue(f.Exists(x => x.state == BossState.Windup));
            Assert.IsTrue(f.Exists(x => x.state == BossState.Attack));
            Assert.IsTrue(f.Exists(x => x.state == BossState.Recover));
            foreach (Frame x in f)
            {
                switch (x.state)
                {
                    case BossState.Windup:
                        Assert.AreEqual("Boss_SlashWindup", x.boss);
                        Assert.AreEqual("Boss_SlashWindupSword", x.bossSword);
                        Assert.AreEqual(boss.SlashTellColor, x.swordColor, "the raised sword glows in the slash tell colour");
                        Assert.IsFalse(x.hitbox);
                        break;
                    case BossState.Attack:
                        Assert.AreEqual("Boss_SlashSwing", x.boss, "the swing pose shows exactly while the hitbox is live");
                        Assert.AreEqual("Boss_SlashSwingSword", x.bossSword);
                        Assert.AreEqual(Color.white, x.swordColor);
                        Assert.IsTrue(x.hitbox);
                        break;
                    case BossState.Recover:
                        Assert.AreEqual("Boss_SlashRecover", x.boss);
                        Assert.AreEqual("Boss_SlashRecoverSword", x.bossSword);
                        Assert.IsFalse(x.hitbox);
                        break;
                    default:
                        Assert.AreEqual("Boss", x.boss, "after the move: idle art");
                        Assert.IsNull(x.bossSword, "and no extra sword");
                        break;
                }
            }
        }
    }
}

