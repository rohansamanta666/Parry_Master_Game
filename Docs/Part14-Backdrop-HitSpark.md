# Part 14 – Arena backdrop and hit spark

## Backdrop

**Asset:** `Assets/Art/Arena_Backdrop.png`, imported unchanged from the supplied file (1672×941, ratio 1.777:1).

| Setting | Value |
|---|---|
| Type | Single Sprite |
| Filter | Bilinear |
| Compression | None |
| Mipmaps | Off |
| Wrap | Clamp |

Bilinear suits a soft painting shown at a non-integer scale. Every character, effect and HUD sprite keeps Point filtering.

**Scene object:** `Backdrop`, a top-level object in `Arena.unity`.
- It has a SpriteRenderer at sorting order −100, behind everything else, which starts at order 0 with the floor and walls.
- It has no collider.

**`BackdropFitter.cs`:**
- It scales the sprite uniformly, so the picture never stretches, until it covers the whole camera view.
- It centres the picture on the camera and refits whenever the Game view's aspect or the camera size changes.
- The scene is saved already fitted to 16:9: 21.33 × 12.006 units against a 21.33 × 12 view.
- If the Game view isn't 16:9, it crops the overflow instead of showing bars.

**Floor and walls:** `Floor`, `LeftWall`, `RightWall` and `Ceiling` are untouched (transforms, colours, sorting and colliders). They are still the arena's geometry and draw over the backdrop.

## Hit spark

- **Replaces:** the white rectangle flash behind the boss. The boss's body box (`Boss/Body`) is now always clear; its bounds are still the hurtbox.
- **Object:** `Boss/HitSpark` uses `Art/Effects/HitSpark.png`, an 11×11 px amber star at 20 PPU (0.55 units) drawn by **Tools → Build Effect Sprites**. It draws over both characters and every effect.
- **Position:** `BossController.TakeDamage(damage, interruptAttack, hitFrom)` shows the spark at the point of the body box nearest to where the hit came from, nudged 0.2 units inside:

  | Hit | Comes from |
  |---|---|
  | Sword parry | the player |
  | Rear hit | the player |
  | Reflected fireball | the fireball |
  | Shadow Ball | the ball |

  The two-argument `TakeDamage` (used by tests) puts it at the body's centre.
- **Timing:** `HitSpark.cs` hides it after `showTime` = 0.12 s of real time. A parry's hit-stop (`Time.timeScale = 0`) shows the spark through the freeze without stretching it.
- **Unchanged:** damage, stagger, hit-stop, attack tells and popups.

## Checks

**Saved scene, reopened from disk:**
- The backdrop sprite, order and scale are as above, and the backdrop has no collider.
- `Floor`, `LeftWall`, `RightWall` and `Ceiling` are identical before and after.
- The boss's `hitSpark`, `shockWavePrefab` and `fireballPrefab` references load.

**Rendered Play run** (1280×720, orthographic size 6):
- **Same frame with and without the backdrop:**
  - 0 differing pixels in the floor and both walls.
  - The only change is the 10 px strips outside the walls, which used to show the bare camera colour.
  - Bare camera colour across the frame dropped from 40,860 to 45 of 57,600 sampled pixels.
- **Fit:** the backdrop covers the view at 16:9, 16:10, 4:3, 5:4 and 21:9, always at its 1.7768 ratio.
- **Walls:** the hero stops 0.015 units from each wall face.
- **Spark:** it shows on the body, on the side each hit came from, for 0.110–0.127 s, with no errors logged.

**Play-mode suite:** 122/122 passed, with no compiler warnings. That is the 116 earlier tests plus 6 new ones in `BackdropSparkTests.cs`:
- the backdrop is behind every renderer and has no collider;
- the characters stay Point-filtered;
- it covers the camera at its own aspect ratio;
- the floor and walls are unchanged and solid: you land on y −4 and stop at x ±9.5;
- a rear hit shows the spark on the back for about 0.12 s, with no white box;
- a parry shows the spark through the hit-stop, with 10 damage and the stagger unchanged;
- a miss and a countered swing show no spark.

Two earlier tests were updated for the spark:
- `AnimationPartBTests.HitSparkShowsOverAnAttackPose`
- the rear-opening check in `PolishTests`

**Images:**
- `Part14-Gameplay.png`, the gameplay screenshot;
- `Part14-Preview-HitSpark.png`, the spark for each kind of hit.
