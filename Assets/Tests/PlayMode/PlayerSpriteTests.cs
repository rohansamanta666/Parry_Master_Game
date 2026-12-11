using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play mode tests for the player's idle sprite. The sprite is visual only:
// movement, hits and attacks still use the Player's BoxCollider2D.
public class PlayerSpriteTests
{
    private PlayerController controller;
    private SpriteRenderer body;

    [UnitySetUp]
    public IEnumerator LoadSavedArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null;
        controller = Object.FindAnyObjectByType<PlayerController>();
        body = controller.transform.Find("Visual/Body").GetComponent<SpriteRenderer>();
    }

    [UnityTest]
    public IEnumerator SavedArenaPlayerUsesTheIdleSprite()
    {
        Assert.AreEqual("PlayerIdle", body.sprite.name);
        Assert.AreEqual(FilterMode.Point, body.sprite.texture.filterMode);
        Assert.IsFalse(controller.transform.Find("Visual/Eye").gameObject.activeSelf, "the old eye should be hidden");

        var collider = controller.GetComponent<BoxCollider2D>();
        Assert.AreEqual(new Vector2(0.8f, 1.2f), collider.size, "the collider is unchanged");
        Assert.AreEqual(Vector2.zero, collider.offset);
        yield return null;
    }

    [UnityTest]
    public IEnumerator KnightMirrorsWithFacing()
    {
        controller.SetFacing(-1); // the same call that running and dashing make
        yield return null;
        Assert.Less(body.transform.lossyScale.x, 0f, "facing left mirrors the knight");

        controller.SetFacing(1);
        yield return null;
        Assert.Greater(body.transform.lossyScale.x, 0f, "facing right shows the art as drawn");
    }
}
