# Part 12A: Movement and one attack animated per character

> Updated by [Part 12B](Part12-Animation-PartB.md): the K windup frame, Swing Windup Time and the `Blade` object
> are gone, the boss art moved to `Boss/Art`, and the faint diagonal noted at the end is fixed.

Hero: 4-frame run, jump, fall, and K swing (windup, strike, recover).
Boss: 4-frame walk, and quick slash (windup, swing, recover).
Part B (the other boss moves and the hero's dash, parry, heal, cast, hurt and defeat) is not started.

Previews:
- Frames side by side: [hero](Part12-FramePreview-Hero.png), [boss](Part12-FramePreview-Boss.png). The red line marks the idle boot soles.
- The same poses in Play mode, in the saved Arena: [hero](Part12-InGame-Hero.png), [boss](Part12-InGame-Boss.png).

## How the frames were made

The frames are cut-and-shifted versions of the two idle PNGs, not new drawings. The tool is
`Assets/Editor/CharacterFrameBuilder.cs` (menu **Tools → Build Character Frames**). It rebuilds every frame from
`Assets/Art/PlayerIdle.png` and `Assets/Art/Boss.png`, so you can re-run it after changing an idle sprite.

1. **Split each idle sprite into parts** using fixed pixel regions:
   - hero: cape, tail, back boot, front boot, torso, sword;
   - boss: cape, back boot, front boot, torso, lantern.
2. **Move parts by whole art pixels.** One art pixel is 35.2 image pixels on the hero and 26.5 on the boss, so the pixel-art grid stays intact. Examples:
   - a run frame lifts one boot one block and drops the torso one block;
   - the jump frame tucks both boots up and lifts the cape.
3. **Draw swords as one-block-wide pixel lines** (dark outline, steel, gold guard, red grip), using the palette of the original art:
   - the hero's K windup, strike (with a faint smear) and recovery;
   - the boss's slash sword on its own layer. That layer is tinted with the slash's yellow tell during the windup.
4. **Remove the boss's idle sword** from its slash poses by replacing each sword block with a neighbouring body block.
5. **Keep every frame the same as its idle:** the same canvas, centre pivot, pixels per unit, Point filtering and no compression. Each frame is a transparent PNG.
   - Hero: 1296×1213 at 938 pixels per unit.
   - Boss: 1261×1247 at 300 pixels per unit.

   Because of this, the boots of every grounded frame sit on the same row as the idle's.
6. **Facing.** The hero is drawn facing right and the boss facing left. Mirroring is still done by the existing facing code:
   - `PlayerController.SetFacing` flips `Player/Visual`;
   - `BossController.TurnToPlayer` flips the boss root.

Files: `Assets/Art/Frames/Hero/Hero_*.png` (9) and `Assets/Art/Frames/Boss/Boss_*.png` (10; the 3 `…Sword` files are the sword layer).

## How the animations follow the game

Two small scripts only choose sprites. Movement, hitboxes and timings are unchanged.

**`PlayerAnimator`** (on Player) picks one sprite per frame, using the first rule that applies:

| Priority | Condition | Pose |
|---|---|---|
| 1 | An accepted K swing (`PlayerWeapon.Swung`, which never fires for a refused press), first 0.03 s | Windup |
| 1 | …while the swing arc shows (0.10 s, the existing hit window) | Strike |
| 1 | …until the 0.40 s cooldown ends | Recover |
| 2 | Shadow dash | Keep the current pose (Part B adds a dash pose) |
| 3 | Off the ground and rising, or airborne for 0.1 s or more | Jump while rising, Fall while falling |
| 4 | On the ground, moving faster than 0.5 units/s | Run frame = distance run ÷ 0.6, so the feet keep pace with the ground |
| 5 | Otherwise | Idle |

**`BossAnimator`** (on Boss):

| Boss state | Pose |
|---|---|
| Slash Windup (0.35 s) | Raised sword behind the head, tinted yellow (the slash tell colour) |
| Slash Attack (0.12 s), the same state in which the sword hitbox is live | Swing |
| Slash Recover (0.45 s, or the parry stagger) | Sword lowered |
| Walking (`IsWalking`, only between attacks) | Walk frame = distance walked ÷ 0.35 |
| Otherwise, including a halted or dead boss | Idle art |

The visor box moves one art block with the torso in the frames that shift it, so it stays on the face.
The old animated `Blade` is no longer shown for the slash, because the drawn sword replaces it.
The lunge and the slam still use it until Part B.

### One timing trade-off to know about

The K swing resolves its hit on the frame K is pressed, and that was left unchanged. So the windup pose cannot come
before the hit. It is a 2-frame anticipation that shows while the hit and arc are already live, then the strike pose
holds until the arc disappears. A windup that comes before the hit would need the hit to be delayed, which is a
gameplay change and was not made. Set **Swing Windup Time** to 0 to go straight to the strike pose.

## Inspector values

- **Player → Player Animator:**
  - Run Stride 0.6
  - Run Speed Threshold 0.5
  - Min Air Time 0.1
  - Swing Windup Time 0.03
  - the sprite slots
- **Boss → Boss Animator:**
  - Walk Stride 0.35
  - Art Block 0.0883
  - the sprite slots, the sword layer (`Body/Art/SwordLayer`) and the visor

## What was checked

On a copy of the project, Unity 6000.7.0f1:
- **Saved scene, reopened from disk:** every animator slot holds the right frame. The SwordLayer is order 7 at scale 1. The boss still loads its ShockWave and Fireball prefabs.
- **Rendered Play run** of the saved Arena, driven by a virtual keyboard (D, A, Space, K) and the boss's own walk and slash, in both facings:
  - each pose appeared in game and was screenshotted;
  - no errors were logged.
- **Play-mode tests:** 95/95 passed (88 earlier + 7 new in `AnimationTests.cs`). The new tests:
  - every frame has its idle's canvas, pivot, pixels per unit and Point filtering;
  - holding real D uses all 4 run frames, one per 0.6 units, then idle;
  - real Space shows jump while rising and fall while falling, then idle;
  - holding real K plays one windup → strike → recover. The strike shows only while the arc shows, the recovery ends with the cooldown, and it doesn't repeat;
  - a refused K press during the cooldown does not restart the animation;
  - the boss walk uses all 4 frames, one per 0.35 units, with the visor following the torso;
  - the boss slash pose matches Windup / Attack (hitbox live) / Recover, facing both ways, with the yellow tinted sword in the windup.
- **Fixed during testing:**
  - The run frames reset every few frames, because physics runs at 50 Hz while frames run at 60 Hz. Now "running" is read from the Rigidbody velocity.
  - The Fall pose flashed at the start of the fight, before the first ground check. Now an air pose needs clear rising or 0.1 s airborne.

Not checked: how it feels at full speed by hand.

Known look issue: a faint diagonal remains where the boss's idle sword was removed from the slash body frames.
It is only on screen during the 0.9 s slash.
