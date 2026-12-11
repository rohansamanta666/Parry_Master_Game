# Part 9 hotfix: "The Object you want to instantiate is null" on Sword Slam

## Symptom

In the open editor, every Sword Slam threw an exception when the sword struck the floor:

```
ArgumentException: The Object you want to instantiate is null.
  at BossController.SpawnShockWave () BossController.cs:498
  at BossController.EnterAttack ()    BossController.cs:452
  at BossController.Update ()         BossController.cs:227
```

No wave appeared. The slam's windup and recovery still played out.

## The argument passed to Instantiate

```csharp
ShockWave wave = Instantiate(shockWavePrefab, impact, Quaternion.identity);
```

`shockWavePrefab` is the boss's private Inspector field "Shock Wave Prefab". In the editor's loaded copy of Arena, that field was empty (`{fileID: 0}`).

## What the saved files contain (correct the whole time)

| Check | Result |
|---|---|
| `Assets/Scenes/Arena.unity`, Boss → BossController | `shockWavePrefab: {fileID: 3011318373593388992, guid: eda80818e126bd94b8836a8dfce00bcd, type: 3}` |
| `ShockWave.prefab.meta` guid | `eda80818e126bd94b8836a8dfce00bcd`: matches |
| Object `3011318373593388992` inside `ShockWave.prefab` | `--- !u!114`, the ShockWave MonoBehaviour: matches |
| That component's script | `068e377c…` = `Assets/Scripts/ShockWave.cs`: matches |
| Opened in a fresh editor with `EditorSceneManager.OpenScene` | Field → `Assets/Prefabs/ShockWave.prefab`, the same object as the prefab's ShockWave component |

## Cause

The Part 9 scene and prefab were copied into the project while the editor was in **Play mode**. The project's `Logs/Editor.log` shows the sequence:

1. Line 22518: the new `Arena.unity` and `ShockWave.prefab` are imported, during Play mode.
2. Line 22600: Play mode ends. Unity restores its pre-Play backup, `Loaded scene 'Temp/__Backupscenes/0.backup'`. That backup was the Part 8 scene, from before the slam reference existed.
3. Unity did not reload `Arena.unity` from disk after that. In Part 8, when the files arrived outside Play mode, the log shows `Opening scene 'Assets/Scenes/Arena.unity'` straight after the import.
4. Every later Play and every R restart used that backup, with the field empty. That produced the exceptions at log lines 22791–23007.

So the missing reference was in the editor's in-memory copy of the scene, not in the saved file. The tests never saw it because they load the saved file. The Part 9 slam settings in the scene (timings, cooldown, wave size) equal the script defaults, so the empty prefab field was the only difference.

## Fix

1. **Scene:** no change needed. The saved `Arena.unity` already holds the reference and is unchanged.
2. **Editor:** reopen the saved scene (double-click `Assets/Scenes/Arena.unity`; choose *Don't Save* if Unity asks). Don't save the stale copy first: that would overwrite the good file with the empty field. Dragging `ShockWave.prefab` onto the field and saving gives the same result.
3. **Guard in `BossController`:**
   - `Awake` now logs a clear error if the field is empty: *"Boss: 'Shock Wave Prefab' is empty, so Sword Slam cannot spawn its wave. Drag Assets/Prefabs/ShockWave.prefab onto it in the Inspector and save the scene."*
   - `SpawnShockWave` skips the wave instead of throwing mid-attack.
4. **Regression tests:** `SavedSceneTests.cs` loads the saved Arena and changes nothing in it. Any logged error fails a Unity test, so an empty field now fails the suite.

## Before and after

All runs used Unity 6000.7.0f1 in batch mode, on a copy of the project synced from the real one. Each run opened the scene with `EditorSceneManager.OpenScene`, pressed Play, and let the fight run with no input and no wiring.

| Run | Scene | Code | What happened |
|---|---|---|---|
| Before | Arena with the field emptied (= the editor's stale copy) | original | Slam at 7.00 s → the exact error: `ArgumentException … BossController.cs:498 ← :452 ← :227`. No wave |
| Before, guarded | same | with guard | The new error appears at load; slam at 7.61 s with no exception and no wave |
| After | saved `Arena.unity`, untouched | with guard | Slam at 7.43 s → ShockWave spawned at x = −6.95, in front of the boss (x = −5.15, facing left). No game errors |

The only other exception in these logs comes from Unity's own search indexer starting up in batch mode (`UnityEditor.Search.SearchDatabase`). It isn't game code.

Full Play-mode suite after the fix: **83/83 passed**, the 81 earlier tests plus 2 new ones:

- `SavedArenaBossReferencesTheShockWavePrefab`: the field is set, it is the prefab asset (not a scene object), and it has the ShockWave component.
- `SavedArenaSlamSpawnsAShockWave`: the AI's own `StartMove(Slam)` call on the untouched scene spawns a wave in front of the boss, with no errors.
