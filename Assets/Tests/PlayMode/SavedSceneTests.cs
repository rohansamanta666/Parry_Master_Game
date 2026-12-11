using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Regression tests for the Sword Slam "instantiate is null" bug.
// They load the Arena scene exactly as it is saved and change nothing in it: no wiring, no settings.
// If the boss ever loses its ShockWave prefab, Awake logs an error and these tests fail.
public class SavedSceneTests
{
    private BossController boss;

    [UnitySetUp]
    public IEnumerator LoadSavedArena()
    {
        SceneManager.LoadScene("Arena");
        yield return null;
        boss = Object.FindAnyObjectByType<BossController>();
    }

    [UnityTest]
    public IEnumerator SavedArenaBossReferencesTheShockWavePrefab()
    {
        // Read-only look at the private Inspector field, to report exactly what Instantiate would receive.
        var prefab = (ShockWave)typeof(BossController)
            .GetField("shockWavePrefab", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(boss);

        Assert.IsNotNull(prefab, "Boss 'Shock Wave Prefab' is empty in the saved Arena scene");
        Assert.AreEqual("ShockWave", prefab.name);
        Assert.IsFalse(prefab.gameObject.scene.IsValid(), "the reference should be the prefab asset, not an object in the scene");
        Assert.IsNotNull(prefab.GetComponent<ShockWave>(), "the prefab needs the ShockWave component");
        yield return null;
    }

    [UnityTest]
    public IEnumerator SavedArenaSlamSpawnsAShockWave()
    {
        boss.StartMove(BossMove.Slam); // the same call the boss AI makes when it picks the slam

        ShockWave wave = null;
        float timeout = 2f;
        while (wave == null && timeout > 0f)
        {
            wave = Object.FindAnyObjectByType<ShockWave>();
            timeout -= Time.deltaTime;
            yield return null;
        }

        Assert.IsNotNull(wave, "no ShockWave spawned when the slam struck");
        Assert.Greater((wave.transform.position.x - boss.transform.position.x) * boss.Facing, 0f,
                       "the wave should start in front of the boss");
        // Any exception or error logged during the slam fails the test automatically.
    }
}
