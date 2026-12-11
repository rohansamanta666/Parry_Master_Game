using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the boss artwork (Art, a sibling of the body box since Part B). The art is visual only: hits, contact and
// reflected fireballs still use the 2.4 x 3.5 body box (Hurtbox / body collider).
public class BossSpriteTests
{
    // Boss.png measurements (pixels from the top): image centre row 623.5, boot soles' bottom edge row 1144; 300 px per unit.
    private const float SolesBelowArtCentre = (1144f - 623.5f) / 300f;

    private BossController boss;
    private PlayerController player;
    private SpriteRenderer art, bodyBox, swordLayer, visor;

    [UnitySetUp]
    public IEnumerator LoadSavedArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null;
        boss = Object.FindAnyObjectByType<BossController>();
        player = Object.FindAnyObjectByType<PlayerController>();
        boss.AutoAttack = false;
        art = boss.transform.Find("Art").GetComponent<SpriteRenderer>();
        bodyBox = boss.transform.Find("Body").GetComponent<SpriteRenderer>();
        swordLayer = boss.transform.Find("Art/SwordLayer").GetComponent<SpriteRenderer>();
        visor = boss.transform.Find("Art/Visor").GetComponent<SpriteRenderer>();
    }

    private float SolesY => art.transform.TransformPoint(new Vector3(0f, -SolesBelowArtCentre, 0f)).y;
    private float FloorTop => GameObject.Find("Floor").GetComponent<Collider2D>().bounds.max.y;

    [UnityTest]
    public IEnumerator SavedArenaBossUsesTheSpriteOverTheUnchangedBodyBox()
    {
        Assert.AreEqual("Boss", art.sprite.name);
        Assert.AreEqual(FilterMode.Point, art.sprite.texture.filterMode);
        Assert.AreEqual(new Vector3(1.2f, 1.75f, 0.1f), boss.Hurtbox.extents, "the hurtbox is still the 2.4 x 3.5 body box");
        Assert.AreEqual(0f, bodyBox.color.a, "the body box is clear at rest");
        Assert.IsFalse(swordLayer.enabled, "the sword layer is hidden at rest; the idle art holds its own sword");
        Assert.AreEqual(boss.Hurtbox.center.x, art.transform.TransformPoint(new Vector3((700f - 630.5f) / 300f, 0f, 0f)).x, 0.001f,
                        "the torso is centred on the body box");
        yield return null;
    }

    [UnityTest]
    public IEnumerator BossArtMirrorsWithFacingAndKeepsItsBootsOnTheFloor()
    {
        Assert.AreEqual(-1, boss.Facing, "the player starts on the left");
        Assert.Greater(art.transform.lossyScale.x, 0f, "facing left shows the art as drawn");
        Assert.AreEqual(FloorTop, SolesY, 0.01f);

        // Put the player on the right; starting a move turns the boss toward them.
        var body = player.GetComponent<Rigidbody2D>();
        body.position = new Vector2(boss.transform.position.x + 4f, -3.4f);
        player.transform.position = body.position;
        Physics2D.SyncTransforms();
        boss.StartMove(BossMove.Slash);
        yield return null;

        Assert.AreEqual(1, boss.Facing);
        Assert.Less(art.transform.lossyScale.x, 0f, "facing right mirrors the art");
        Assert.AreEqual(FloorTop, SolesY, 0.01f);
    }

    [UnityTest]
    public IEnumerator SwordMovesShowTheSwordInTheTellColourAndTheOpenBackHasNoPanel()
    {
        boss.StartMove(BossMove.Slam);
        yield return null;
        Assert.IsTrue(swordLayer.enabled, "the slam's windup shows the raised sword");
        Assert.AreEqual(visor.color, swordLayer.color, "in the same tell colour as the visor (cyan)");
        Assert.AreEqual(boss.TellColor(BossMove.Slam), visor.color);

        while (boss.State != BossState.Idle) yield return null;
        yield return null; // BossAnimator updates the picture in LateUpdate
        Assert.IsFalse(swordLayer.enabled, "hidden again after the move");
        Assert.AreEqual(1f, art.transform.lossyScale.y, 0.0001f, "the art is never squashed by the body box");

        boss.StartMove(BossMove.Volley, 1);
        yield return null;
        Assert.IsFalse(swordLayer.enabled, "the volley's cue is the lantern and the orb, not the sword");
        while (boss.State != BossState.Idle) yield return null;

        // Open the rear window directly (the dash-through itself is covered by WeaponTests).
        typeof(BossController).GetField("rearWindowLeft", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(boss, 0.65f);
        yield return null;
        Assert.AreEqual(0f, bodyBox.color.a, "no orange panel: the open back is shown only by the boss facing away");
    }
}
