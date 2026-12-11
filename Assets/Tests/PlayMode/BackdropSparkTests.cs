using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the arena backdrop and the boss's hit spark, on the saved Arena scene.
public class BackdropSparkTests
{
    private PlayerCombat player;
    private PlayerController controller;
    private PlayerWeapon weapon;
    private BossController boss;
    private SpriteRenderer backdrop;
    private HitSpark spark;
    private SpriteRenderer sparkRenderer;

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
        player = Object.FindAnyObjectByType<PlayerCombat>();
        controller = Object.FindAnyObjectByType<PlayerController>();
        weapon = Object.FindAnyObjectByType<PlayerWeapon>();
        boss = Object.FindAnyObjectByType<BossController>();
        boss.AutoAttack = false;
        backdrop = GameObject.Find("Backdrop").GetComponent<SpriteRenderer>();
        spark = (HitSpark)Field(boss, "hitSpark");
        Assert.IsNotNull(spark, "the saved Boss references its HitSpark");
        sparkRenderer = spark.GetComponent<SpriteRenderer>();
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
        InputSystem.settings.backgroundBehavior = savedBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
        Time.timeScale = 1f;
    }

    private static object Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

    private void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

    private void PlacePlayer(float x, float y = -3.4f)
    {
        Rigidbody2D body = controller.GetComponent<Rigidbody2D>();
        body.position = new Vector2(x, y);
        body.linearVelocity = Vector2.zero;
        controller.transform.position = new Vector3(x, y, 0f);
        Physics2D.SyncTransforms();
    }

    private Bounds PlayerBox => controller.GetComponent<Collider2D>().bounds;

    // ---------------- Backdrop ----------------

    [UnityTest]
    public IEnumerator BackdropIsBehindEverythingAndHasNoCollider()
    {
        yield return null;
        Assert.AreEqual("Arena_Backdrop", backdrop.sprite.name);
        Assert.AreEqual(0, backdrop.GetComponents<Collider2D>().Length, "background only: no collider");
        int backdropLayer = SortingLayer.GetLayerValueFromID(backdrop.sortingLayerID);
        foreach (SpriteRenderer other in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (other == backdrop) continue;
            int layer = SortingLayer.GetLayerValueFromID(other.sortingLayerID);
            Assert.IsTrue(layer > backdropLayer || (layer == backdropLayer && other.sortingOrder > backdrop.sortingOrder),
                          $"{other.name} draws in front of the backdrop");
        }
        Assert.AreEqual(FilterMode.Bilinear, backdrop.sprite.texture.filterMode, "the soft painting is smoothed");
        var heroBody = controller.transform.Find("Visual/Body").GetComponent<SpriteRenderer>();
        var bossArt = boss.transform.Find("Art").GetComponent<SpriteRenderer>();
        Assert.AreEqual(FilterMode.Point, heroBody.sprite.texture.filterMode, "the characters stay sharp");
        Assert.AreEqual(FilterMode.Point, bossArt.sprite.texture.filterMode);
        Assert.AreEqual(FilterMode.Point, sparkRenderer.sprite.texture.filterMode);
    }

    [UnityTest]
    public IEnumerator BackdropCoversTheCameraAtItsOwnAspectRatio()
    {
        yield return null;
        Camera cam = Camera.main;
        var fitter = backdrop.GetComponent<BackdropFitter>();
        float pictureRatio = backdrop.sprite.rect.width / backdrop.sprite.rect.height;

        // The fitter has already fitted the running Game view.
        AssertCovers(cam, cam.aspect, pictureRatio);
        foreach (float aspect in new[] { 16f / 9f, 16f / 10f, 4f / 3f, 21f / 9f })
        {
            fitter.Fit(aspect);
            AssertCovers(cam, aspect, pictureRatio);
        }
        fitter.Fit(16f / 9f);
        Assert.AreEqual(2f * cam.orthographicSize * 16f / 9f, backdrop.bounds.size.x, 0.01f, "at 16:9 it fits edge to edge");
        Assert.AreEqual(2f * cam.orthographicSize, backdrop.bounds.size.y, 0.02f, "with almost nothing cropped (the picture is 1.777:1)");
    }

    private void AssertCovers(Camera cam, float aspect, float pictureRatio)
    {
        float h = 2f * cam.orthographicSize, w = h * aspect;
        Bounds b = backdrop.bounds;
        Vector3 c = cam.transform.position;
        Assert.LessOrEqual(b.min.x, c.x - w / 2f + 0.001f, $"aspect {aspect}: left edge covered");
        Assert.GreaterOrEqual(b.max.x, c.x + w / 2f - 0.001f, $"aspect {aspect}: right edge covered");
        Assert.LessOrEqual(b.min.y, c.y - h / 2f + 0.001f, $"aspect {aspect}: bottom covered");
        Assert.GreaterOrEqual(b.max.y, c.y + h / 2f - 0.001f, $"aspect {aspect}: top covered");
        Assert.AreEqual(pictureRatio, b.size.x / b.size.y, 0.001f, $"aspect {aspect}: never stretched");
    }

    // ---------------- Floor and walls ----------------

    [UnityTest]
    public IEnumerator CastleFloorAndWallsAreStillSolid()
    {
        var floor = GameObject.Find("Floor").GetComponent<BoxCollider2D>();
        var floorArt = floor.transform.Find("CastleFloorArt").GetComponent<SpriteRenderer>();
        Assert.IsTrue(floor.enabled && !floor.isTrigger);
        Assert.AreEqual(new Vector2(0f, -5f), (Vector2)floor.bounds.center);
        Assert.AreEqual(new Vector2(21f, 2f), (Vector2)floor.bounds.size);
        Assert.IsTrue(floorArt.enabled);
        Assert.AreEqual("RockyCastleFloor", floorArt.sprite.name);
        Assert.AreEqual(floor.bounds.max.y, floorArt.bounds.max.y, 0.01f, "art lines up with the walkable surface");
        float webViewWidth = 2f * Camera.main.orthographicSize * 16f / 9f;
        Assert.AreEqual(webViewWidth, floorArt.bounds.size.x, 0.01f, "art reaches both edges of the Web view");
        AssertBlock("LeftWall", new Vector2(-10f, 1f), new Vector2(1f, 14f), new Color(0.16f, 0.17f, 0.22f, 1f));
        AssertBlock("RightWall", new Vector2(10f, 1f), new Vector2(1f, 14f), new Color(0.16f, 0.17f, 0.22f, 1f));

        // Drop onto the floor (the boss is moved to the middle, out of the way of both wall runs).
        boss.transform.position = new Vector3(0f, -4f, 0f);
        PlacePlayer(-6f, 0f);
        yield return new WaitForSeconds(1.2f);
        Assert.IsTrue(controller.IsGrounded);
        Assert.AreEqual(-4f, PlayerBox.min.y, 0.03f, "stands on the floor top");

        // Run into each wall.
        Press(Key.A);
        yield return new WaitForSeconds(1.6f);
        Press();
        Assert.AreEqual(-9.5f, PlayerBox.min.x, 0.03f, "stopped by the left wall");
        PlacePlayer(6f);
        Press(Key.D);
        yield return new WaitForSeconds(1.6f);
        Press();
        Assert.AreEqual(9.5f, PlayerBox.max.x, 0.03f, "stopped by the right wall");
    }

    private static void AssertBlock(string name, Vector2 position, Vector2 scale, Color colour)
    {
        var go = GameObject.Find(name);
        var sr = go.GetComponent<SpriteRenderer>();
        var col = go.GetComponent<BoxCollider2D>();
        Assert.AreEqual(position, (Vector2)go.transform.position, $"{name} position");
        Assert.AreEqual(scale, (Vector2)go.transform.localScale, $"{name} size");
        Assert.AreEqual(colour, sr.color, $"{name} colour");
        Assert.AreEqual(0, sr.sortingOrder, $"{name} order");
        Assert.IsFalse(sr.enabled, $"{name} is a collision boundary without a visible strip");
        Assert.IsTrue(col.enabled && !col.isTrigger, $"{name} is solid");
        Assert.AreEqual(Vector2.one, col.size);
        var crates = go.transform.Find("BoundaryCrates").GetComponent<SpriteRenderer>();
        Assert.IsTrue(crates.enabled);
        Assert.AreEqual("BoundaryCrates", crates.sprite.name);
        float insideWall = position.x < 0f ? col.bounds.max.x : col.bounds.min.x;
        float insideCrates = position.x < 0f ? crates.bounds.max.x : crates.bounds.min.x;
        Assert.AreEqual(insideWall, insideCrates, 0.01f, $"{name} art lines up with collision");
        Assert.AreEqual(-4f, crates.bounds.min.y, 0.01f, $"{name} crates rest on the floor");
        Assert.AreEqual(5f, crates.bounds.size.y, 0.01f, $"{name} crates are taller than a full jump");
    }

    // ---------------- Hit spark ----------------

    [UnityTest]
    public IEnumerator RearHitShowsTheSparkOnTheBossBackForAbout012Seconds()
    {
        var bodyBox = boss.transform.Find("Body").GetComponent<SpriteRenderer>();
        Assert.IsFalse(sparkRenderer.enabled, "hidden at rest");
        PlacePlayer(boss.transform.position.x + 2f * boss.Facing);
        controller.SetFacing(-boss.Facing);
        controller.TryStartDash();
        while (controller.IsDashing) yield return null;
        Assert.IsTrue(boss.IsRearWindowOpen);
        controller.SetFacing(boss.Facing);

        int hp = boss.Health;
        Assert.AreEqual(SwingResult.RearHit, weapon.TrySwing());
        Assert.AreEqual(hp - 5, boss.Health, "damage unchanged");
        Assert.IsTrue(spark.IsShowing, "the spark shows on the hit");
        Bounds body = boss.Hurtbox;
        Vector2 at = spark.transform.position;
        Assert.IsTrue(at.x > body.min.x && at.x < body.max.x && at.y > body.min.y && at.y < body.max.y, "on the boss's body");
        Assert.AreEqual(Mathf.Sign(controller.transform.position.x - body.center.x), Mathf.Sign(at.x - body.center.x),
                        "on the side the hit came from (the boss's back)");
        Assert.Less(Mathf.Abs(at.x - (controller.transform.position.x > body.center.x ? body.max.x : body.min.x)), 0.3f, "near the edge it struck");
        Assert.AreEqual(0f, bodyBox.color.a, "no white rectangle");

        float shownAt = Time.realtimeSinceStartup;
        while (spark.IsShowing)
        {
            Assert.AreEqual(0f, bodyBox.color.a);
            yield return null;
        }
        Assert.AreEqual(spark.ShowTime, Time.realtimeSinceStartup - shownAt, 0.05f, "about 0.12 s");
        Assert.AreEqual(0.12f, spark.ShowTime, 0.0001f);
    }

    [UnityTest]
    public IEnumerator ParrySparkShowsThroughTheHitStopAndKeepsTheParryRules()
    {
        boss.transform.position = new Vector3(0f, -4f, 0f);
        PlacePlayer(-2.4f);
        controller.SetFacing(1);
        int hp = boss.Health;
        boss.StartMove(BossMove.Slash);
        while (boss.State == BossState.Windup && boss.StateTimeLeft > 0.1f) yield return null;
        player.TryParry();
        while (boss.Health == hp && boss.State != BossState.Idle) yield return null;

        Assert.AreEqual(hp - player.SwordParryDamage, boss.Health, "10 damage, as before");
        Assert.AreEqual(BossState.Recover, boss.State, "the parry still staggers the boss");
        Assert.AreEqual(0f, Time.timeScale, "the hit-stop still freezes the game");
        Assert.IsTrue(spark.IsShowing, "the spark is on screen during the freeze");
        Assert.Less(spark.transform.position.x, boss.transform.position.x, "on the front, where the parried blade met the body");

        float shownAt = Time.realtimeSinceStartup;
        while (spark.IsShowing) yield return null;
        Assert.AreEqual(spark.ShowTime, Time.realtimeSinceStartup - shownAt, 0.05f, "real time: the freeze doesn't stretch it");
        while (Time.timeScale == 0f) yield return null;
        Assert.AreEqual(1f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator NoSparkWithoutDamage()
    {
        // A miss.
        PlacePlayer(boss.transform.position.x - 7f);
        controller.SetFacing(1);
        Assert.AreEqual(SwingResult.Miss, weapon.TrySwing());
        yield return null;
        Assert.IsFalse(spark.IsShowing, "a miss shows no spark");

        // A swing into the boss's front: the boss parries it and nothing is damaged.
        while (!weapon.CanSwing) yield return null;
        PlacePlayer(boss.transform.position.x + 1.9f * boss.Facing);
        controller.SetFacing(-boss.Facing);
        int hp = boss.Health;
        Assert.AreEqual(SwingResult.BossParried, weapon.TrySwing());
        yield return null;
        Assert.AreEqual(hp, boss.Health);
        Assert.IsFalse(spark.IsShowing, "a countered swing shows no spark on the boss");
    }
}
