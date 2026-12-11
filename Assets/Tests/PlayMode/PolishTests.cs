using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Play mode tests for the polish pass: the boss's backstep after two slashes, the slash arc,
// the hero's sword trail and parry shield, the rear opening without the orange panel,
// the heart icons, and the fireball art. All run on the saved Arena scene.
public class PolishTests
{
    private PlayerCombat player;
    private PlayerController controller;
    private PlayerWeapon weapon;
    private BossController boss;
    private GameManager game;
    private GameUI ui;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null;
        FindFightObjects();
        boss.AutoAttack = false; // the AI tests below switch it back on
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

    // ---------------- helpers ----------------

    private static object Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

    private void PlaceBoss(float x) => boss.transform.position = new Vector3(x, -4f, 0f);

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

    private float PlayerHalfWidth => controller.GetComponent<Collider2D>().bounds.extents.x;

    // AI on, no opening pause, and a backstep every time the slash streak is reached.
    private void StartAIWithCertainBackstep()
    {
        SetField(boss, "backstepChance", 1f);
        SetField(boss, "startDelayLeft", 0f);
        boss.AutoAttack = true;
    }

    // Holds the player at a fixed distance from the boss's current position until the boss is
    // backstepping, recording each move the boss starts. Hearts are refilled so slashes can't end the fight.
    private IEnumerator HoldPlayerUntilBackstep(float side, float distance, List<BossMove> moves, float timeout)
    {
        BossState last = boss.State;
        while (!boss.IsBackstepping && timeout > 0f)
        {
            if (boss.State == BossState.Windup && last != BossState.Windup) moves.Add(boss.CurrentMove);
            last = boss.State;
            PlacePlayer(side * distance);
            if (player.Hearts < 3) SetField(player, "<Hearts>k__BackingField", 5);
            timeout -= Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator WaitForNextMove(List<BossMove> moves, float timeout, System.Action eachFrame = null)
    {
        int before = moves.Count;
        BossState last = boss.State;
        while (moves.Count == before && timeout > 0f)
        {
            eachFrame?.Invoke();
            if (boss.State == BossState.Windup && last != BossState.Windup) moves.Add(boss.CurrentMove);
            last = boss.State;
            timeout -= Time.deltaTime;
            yield return null;
        }
    }

    // ---------------- 1. Backstep ----------------

    [UnityTest]
    public IEnumerator TwoSlashesInARowCanLeadToABackstepAndALungeOrSlam()
    {
        PlaceBoss(0f);
        PlacePlayer(-2.2f);
        StartAIWithCertainBackstep();

        var moves = new List<BossMove>();
        yield return HoldPlayerUntilBackstep(-1f, 2.2f, moves, 8f);
        Assert.IsTrue(boss.IsBackstepping, "the boss stepped back");
        CollectionAssert.AreEqual(new[] { BossMove.Slash, BossMove.Slash }, moves, "only after two slashes in a row");
        Assert.AreEqual(-1, boss.Facing, "it keeps facing the player while stepping back");

        float startX = boss.transform.position.x;
        float playerX = controller.transform.position.x;
        yield return WaitForNextMove(moves, 3f, () => PlacePlayer(playerX - boss.transform.position.x));
        Assert.AreEqual(3, moves.Count, "a new move followed the backstep");
        float moved = boss.transform.position.x - startX;
        Assert.AreEqual(1.6f, moved, 0.05f, "a short, full backstep (away from the player, to the right)");
        Assert.Greater(boss.DistanceToPlayer, boss.SlashRange, "now in mid range");
        Assert.That(moves[2] == BossMove.Lunge || moves[2] == BossMove.Slam, $"a different attack follows, not {moves[2]}");
        Assert.AreEqual(0, boss.SlashStreak, "the streak starts over");
    }

    [UnityTest]
    public IEnumerator BackstepEndsWhenThePlayerFollowsAndTheBossSlashes()
    {
        PlaceBoss(0f);
        PlacePlayer(-2.2f);
        StartAIWithCertainBackstep();

        var moves = new List<BossMove>();
        yield return HoldPlayerUntilBackstep(-1f, 2.2f, moves, 8f);
        Assert.IsTrue(boss.IsBackstepping);
        float startX = boss.transform.position.x;

        // Follow: stay 2.1 from the boss wherever it goes (closer than where it started stepping back).
        yield return WaitForNextMove(moves, 3f, () => PlacePlayer(-2.1f));
        Assert.IsFalse(boss.IsBackstepping, "the backstep ended");
        Assert.Less(boss.transform.position.x - startX, 0.8f, "cut short, well before the full 1.6");
        Assert.AreEqual(BossMove.Slash, moves[moves.Count - 1], "still close, so normal choice gives a slash");
    }

    [UnityTest]
    public IEnumerator BackstepEndsAtTheWall()
    {
        float minX = (float)Field(boss, "minX");
        PlaceBoss(minX + 0.3f);
        PlacePlayer(2.2f); // the player is to the right, so the boss steps left into the wall
        StartAIWithCertainBackstep();

        var moves = new List<BossMove>();
        yield return HoldPlayerUntilBackstep(1f, 2.2f, moves, 8f);
        Assert.IsTrue(boss.IsBackstepping);
        float playerX = controller.transform.position.x;

        yield return WaitForNextMove(moves, 3f, () => PlacePlayer(playerX - boss.transform.position.x));
        Assert.IsFalse(boss.IsBackstepping, "the wall ended the backstep");
        Assert.AreEqual(minX, boss.transform.position.x, 0.001f, "stopped at the arena edge, not past it");
        Assert.AreEqual(BossMove.Slash, moves[moves.Count - 1], "still close, so it slashes");
    }

    [UnityTest]
    public IEnumerator NoBackstepDuringTheRearOpening()
    {
        PlaceBoss(0f);
        PlacePlayer(-2.2f);
        StartAIWithCertainBackstep();
        var moves = new List<BossMove>();
        yield return HoldPlayerUntilBackstep(-1f, 2.2f, moves, 8f);
        Assert.IsTrue(boss.IsBackstepping);

        SetField(boss, "rearWindowLeft", 0.65f); // as if the player had just dashed through
        float x = boss.transform.position.x;
        yield return null;
        Assert.IsFalse(boss.IsBackstepping, "the punish window cancels the backstep");
        for (int i = 0; i < 5; i++)
        {
            yield return null;
            Assert.AreEqual(x, boss.transform.position.x, 0.0001f, "the boss stands still while its back is open");
        }
    }

    // ---------------- 2. Slash arc ----------------

    // Samples after BossAnimator.LateUpdate has drawn the frame (batch mode has no WaitForEndOfFrame).
    [DefaultExecutionOrder(1000)]
    private class FrameRecorder : MonoBehaviour
    {
        public System.Action Sample;
        private void LateUpdate() => Sample?.Invoke();
    }

    [UnityTest]
    public IEnumerator SlashArcShowsExactlyWhileTheHitboxIsLiveFacingBothWays()
    {
        var arc = (SpriteRenderer)Field(Object.FindAnyObjectByType<BossAnimator>(), "slashArc");
        var problems = new List<string>();
        int side = 0, liveFrames = 0;
        var recorder = new GameObject("FrameRecorder").AddComponent<FrameRecorder>();
        recorder.Sample = () =>
        {
            if (side == 0) return;
            if (arc.enabled != boss.IsSwordHitboxLive)
                problems.Add($"side {side} {boss.State}: arc {arc.enabled} but hitbox live {boss.IsSwordHitboxLive}");
            if (!boss.IsSwordHitboxLive) return;
            liveFrames++;
            Bounds box = boss.SwordHitbox;
            if (Vector2.Distance(box.center, arc.bounds.center) > 0.01f)
                problems.Add($"side {side}: arc centre {arc.bounds.center} vs hitbox {box.center}");
            if (Mathf.Abs(box.size.x - arc.bounds.size.x) > 0.01f || Mathf.Abs(box.size.y - arc.bounds.size.y) > 0.01f)
                problems.Add($"side {side}: arc size {arc.bounds.size} vs hitbox {box.size}");
            float reach = side > 0 ? arc.bounds.max.x - boss.transform.position.x : boss.transform.position.x - arc.bounds.min.x;
            if (Mathf.Abs(reach - boss.SlashReach) > 0.01f)
                problems.Add($"side {side}: arc reaches {reach}, hitbox {boss.SlashReach}");
            if ((int)Mathf.Sign(arc.transform.lossyScale.x) != -side)
                problems.Add($"side {side}: arc not mirrored with the boss (art faces left at +1)");
        };

        foreach (int s in new[] { -1, 1 })
        {
            PlaceBoss(0f);
            PlacePlayer(s * 7f); // out of reach: this test is only about the picture
            boss.StartMove(BossMove.Slash);
            Assert.AreEqual(s, boss.Facing);
            side = s;
            liveFrames = 0;
            while (boss.State != BossState.Idle) yield return null;
            yield return null;
            side = 0;
            Assert.Greater(liveFrames, 0, $"side {s}: the arc was seen");
        }
        Object.Destroy(recorder.gameObject);
        CollectionAssert.IsEmpty(problems);
        Assert.AreEqual(3.3f, boss.SlashReach, 0.001f, "the quick slash reaches 3.3 units");
    }

    [UnityTest]
    public IEnumerator SlashHitsInsideTheOldGapAndMissesJustOutsideBothWays()
    {
        foreach (int side in new[] { -1, 1 })
        {
            foreach (float frontEdge in new[] { 2.6f, 3.35f })
            {
                PlaceBoss(0f);
                PlacePlayer(side * (frontEdge + PlayerHalfWidth));
                controller.SetFacing(side); // facing away, so it can never be a parry
                int hearts = player.Hearts;
                boss.StartMove(BossMove.Slash);
                while (boss.State != BossState.Idle) yield return null;
                if (frontEdge < boss.SlashReach)
                    Assert.AreEqual(hearts - 1, player.Hearts, $"side {side}: front edge {frontEdge} is inside the arc and is hit");
                else
                    Assert.AreEqual(hearts, player.Hearts, $"side {side}: front edge {frontEdge} is just outside and is missed");
                yield return new WaitForSeconds(0.3f);
            }
        }
    }

    // ---------------- 3. Hero sword trail and parry shield ----------------

    [UnityTest]
    public IEnumerator SwordTrailShowsOnlyOnAnAcceptedSwingAndFlipsWithTheHero()
    {
        var trail = (SpriteRenderer)Field(weapon, "swingVisual");
        PlacePlayer(-7f);
        yield return null;
        Assert.IsFalse(trail.enabled, "hidden at rest");
        Assert.AreEqual("Hero_FxSwingTrail", trail.sprite.name);

        foreach (int side in new[] { 1, -1 })
        {
            while (!weapon.CanSwing) yield return null;
            controller.SetFacing(side);
            yield return null;
            Assert.AreEqual(SwingResult.Miss, weapon.TrySwing(), "an accepted swing (a miss is still a swing)");
            Assert.IsTrue(trail.enabled, "the trail shows at once, with the hit check");
            Assert.AreEqual(side, (int)Mathf.Sign(trail.transform.lossyScale.x), "it faces the way the hero faces");
            float frontX = side > 0 ? trail.bounds.max.x : trail.bounds.min.x;
            Assert.Greater((frontX - controller.transform.position.x) * side, 0.3f, "drawn in front of the hero");

            while (weapon.IsSwingArcShowing) yield return null;
            yield return null;
            Assert.IsFalse(trail.enabled, "gone after the short trail time");
            Assert.Greater(weapon.CooldownLeft, 0f, "still cooling down");
            Assert.AreEqual(SwingResult.NotReady, weapon.TrySwing(), "a refused press");
            yield return null;
            Assert.IsFalse(trail.enabled, "a refused press shows no trail");
        }
        Assert.AreEqual(0.40f, weapon.SwingCooldown, 0.0001f);
    }

    [UnityTest]
    public IEnumerator ParryShieldLastsTheParryWindowFlipsAndFlashesOnSuccess()
    {
        var shield = (SpriteRenderer)Field(player, "parryFlash");
        float window = (float)Field(player, "parryWindow");

        foreach (int side in new[] { -1, 1 })
        {
            PlacePlayer(-7f);
            while (player.IsParrying || (float)Field(player, "parryCooldownLeft") > 0f) yield return null;
            controller.SetFacing(side);
            yield return null;
            player.TryParry();
            yield return null;
            Assert.IsTrue(player.IsShieldShowing, "J shows the shield");
            Assert.AreEqual("Shield", shield.sprite.name);
            Assert.AreEqual(side, (int)Mathf.Sign(shield.bounds.center.x - controller.transform.position.x), "in front of the hero");

            float shown = Time.deltaTime;
            while (player.IsParrying)
            {
                Assert.IsTrue(player.IsShieldShowing, "shown for the whole window");
                yield return null;
                shown += Time.deltaTime;
            }
            Assert.IsFalse(player.IsShieldShowing, "gone when the window ends (no hit, no flash)");
            Assert.AreEqual(window, shown, 0.05f, "lasts the parry window");

            player.TryParry(); // straight after: still in the parry cooldown, so refused
            yield return null;
            Assert.IsFalse(player.IsShieldShowing, "a refused J shows no shield");
        }

        // A real, on-time slash parry: the shield flashes.
        PlaceBoss(0f);
        PlacePlayer(-2.4f);
        controller.SetFacing(1);
        while ((float)Field(player, "parryCooldownLeft") > 0f) yield return null;
        int hearts = player.Hearts, hp = boss.Health;
        boss.StartMove(BossMove.Slash);
        while (boss.State == BossState.Windup && boss.StateTimeLeft > 0.1f) yield return null;
        player.TryParry();
        bool flashed = false;
        while (boss.State != BossState.Idle && !flashed)
        {
            yield return null;
            flashed = player.IsShieldFlashing;
        }
        Assert.IsTrue(flashed, "a successful parry flashes the shield");
        Assert.AreEqual("ShieldFlash", shield.sprite.name);
        Assert.AreEqual(hearts, player.Hearts);
        Assert.Less(boss.Health, hp, "the parry damaged the boss");
        yield return new WaitForSeconds(0.4f);
        Assert.IsFalse(player.IsShieldShowing, "the flash is short");
    }

    // ---------------- 4. Rear opening without the panel ----------------

    [UnityTest]
    public IEnumerator RearOpeningShowsNoPanelAndARearHitStillDealsFive()
    {
        var bodyBox = boss.transform.Find("Body").GetComponent<SpriteRenderer>();
        PlacePlayer(2f * boss.Facing);
        controller.SetFacing(-boss.Facing);
        controller.TryStartDash();
        while (controller.IsDashing) yield return null;
        Assert.IsTrue(boss.IsRearWindowOpen, "the dash through opened the back");
        Assert.AreEqual(0.65f, boss.RearWindowDuration, 0.0001f);

        yield return null;
        Assert.AreEqual(0f, bodyBox.color.a, "no orange panel behind the boss");
        Assert.IsTrue(boss.IsBehind(controller.transform.position.x), "the boss is still facing away");

        controller.SetFacing(boss.Facing);
        int hp = boss.Health, charge = player.MeterCharge;
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(hp - 5, boss.Health, "5 damage per rear hit");
        Assert.AreEqual(charge + 1, player.MeterCharge);
        yield return null;
        Assert.AreEqual("REAR HIT!", ui.VisiblePopup, "the hit feedback is still there");

        while (boss.IsRearWindowOpen)
        {
            Assert.AreEqual(0f, bodyBox.color.a, "no panel (and hits show the amber spark, not a white box)");
            yield return null;
        }
        yield return null;
        Assert.IsTrue(boss.IsInFront(controller.transform.position.x), "the boss turns to face the player when it closes");
    }

    // ---------------- 5. Heart icons ----------------

    [UnityTest]
    public IEnumerator HeartIconsFollowDamageHealingAndRestart()
    {
        var hearts = (Image[])Field(ui, "hearts");
        Assert.AreEqual(5, hearts.Length);
        foreach (Image h in hearts)
            Assert.AreEqual(Quaternion.identity, h.rectTransform.localRotation, "upright hearts");

        yield return null;
        AssertIcons(5);
        player.TakeShockwaveHit(boss.transform.position.x);
        yield return new WaitForSeconds(0.5f);
        player.TakeShockwaveHit(boss.transform.position.x);
        yield return null;
        AssertIcons(3);

        player.AddMeterCharge();
        player.AddMeterCharge();
        Assert.IsTrue(player.TryHeal());
        yield return null;
        AssertIcons(4);

        game.Restart();
        yield return null;
        yield return null;
        FindFightObjects();
        AssertIcons(5);
    }

    private void AssertIcons(int filled)
    {
        Assert.AreEqual(filled, player.Hearts);
        Assert.AreEqual(filled, ui.FilledHeartIcons, "filled hearts");
        Assert.AreEqual(5 - filled, ui.EmptyHeartIcons, "empty outlines");
        var hearts = (Image[])Field(ui, "hearts");
        for (int i = 0; i < hearts.Length; i++)
            Assert.AreEqual(i < filled ? "HeartFull" : "HeartEmpty", hearts[i].sprite.name, $"heart {i + 1}");
    }

    // ---------------- 6. Fireball art ----------------

    [UnityTest]
    public IEnumerator FireballsPointAlongTheirTravelAndReflectInBlueWhite()
    {
        PlaceBoss(4f);
        PlacePlayer(-9f);
        controller.SetFacing(1);
        boss.StartMove(BossMove.Volley, 1);

        Fireball ball = null;
        while (ball == null && boss.State != BossState.Idle)
        {
            yield return null;
            ball = Object.FindAnyObjectByType<Fireball>();
        }
        Assert.IsNotNull(ball, "the volley fired");
        var art = ball.GetComponent<SpriteRenderer>();
        Assert.AreEqual("Fireball", art.sprite.name, "orange flame art");
        Assert.AreEqual(Color.white, art.color, "the art carries the colour, no tint");
        Assert.Greater(Vector2.Dot(ball.transform.right, ball.Velocity.normalized), 0.999f, "the head leads, the tail trails");
        float hitSize = (float)Field(ball, "hitSize");
        Assert.AreEqual(hitSize, art.sprite.bounds.size.y, 0.06f, "the flame is as tall as the collision box");

        // Parry it when it is about to arrive.
        Collider2D body = controller.GetComponent<Collider2D>();
        while (ball != null && !ball.IsReflected)
        {
            if (!player.IsParrying && Vector2.Distance(ball.transform.position, body.bounds.center) < 1.2f)
                player.TryParry();
            yield return null;
        }
        Assert.IsNotNull(ball, "parried, not taken");
        Assert.AreEqual("FireballReflected", art.sprite.name, "blue-white once reflected");
        Vector2 toBoss = ((Vector2)boss.Hurtbox.center - (Vector2)ball.transform.position).normalized;
        Assert.Greater(Vector2.Dot(ball.transform.right, toBoss), 0.99f, "already pointing back at the boss");

        // The hero's Shadow Ball looks different from both.
        player.AddMeterCharge();
        player.AddMeterCharge();
        ShadowBall shadow = player.TryCastShadowBall();
        Assert.IsNotNull(shadow);
        Sprite shadowSprite = shadow.GetComponentInChildren<SpriteRenderer>().sprite;
        Assert.AreNotEqual("Fireball", shadowSprite.name);
        Assert.AreNotEqual("FireballReflected", shadowSprite.name);
    }
}
