# Part 13 – Polish pass

Five changes. Balance is unchanged: 60 boss HP, 10 sword-parry damage, 3 reflected-fireball damage, 5 rear-hit damage, 0.65 s rear opening, 0.40 s swing cooldown.

## 1. Close-range variety: the backstep

`BossController`, Inspector header **Backstep (variety when the player stays close)**:

| Setting | Value | Meaning |
|---|---|---|
| Slashes Before Backstep | 2 | quick slashes in a row needed first |
| Backstep Chance | 0.5 | rolled once when that slash's recovery ends |
| Backstep Distance | 1.6 | units stepped back (2.2 → 3.8, just past the 3.0 slash range) |
| Backstep Speed | 6 | units/s, so a full backstep takes about 0.27 s |

How it works:
- When a slash recovery ends with a streak of 2 and the roll succeeds, the boss plans a backstep.
- At the next Idle it steps straight back, still facing the player. It only does this if the player is still within slash range and the lunge or the slam is off cooldown.
- The backstep ends after 1.6 units, at the arena edge, or as soon as the player closes in. The normal choice then runs at once:
  - at mid range, a lunge (or a slam if the lunge is cooling down);
  - if the player followed, a slash.
- The boss stands still, and any planned backstep is cancelled, during the opening pause, the rear opening and the player's dash.
- During a parry stagger the boss is in Recover, so it can't start a backstep. Any other move resets the streak.
- Long-range volleys and pursuit are unchanged.

## 2. Slash visuals

- **Boss slash arc:** `Boss/SlashArc`, sprite `Art/Effects/BossSlashArc.png`, 28×26 px at 10 PPU, so 2.8×2.6 units, exactly the slash hitbox.
  - `BossAnimator` shows it only while `BossController.IsSwordHitboxLive` is true for a slash, centred on the live hitbox. It reaches the full 3.3 units.
  - It is a child of the boss, so it mirrors with it. The sword frames and the yellow windup are unchanged.
- **Hero sword trail:** the white rectangle `SwingArc` is now `Visual/SwordTrail`, sprite `Hero_FxSwingTrail`.
  - The frame builder draws a pale crescent behind the strike blade, on the same canvas as the hero frames, so it lines up with the sword and mirrors with the hero.
  - It still appears only when `TrySwing` accepts a swing, for `swingVisualTime` (0.1 s). Melee range, hit timing and the 0.40 s cooldown are untouched.
- **Debug outlines:** the in-game red hitbox box (`BossAttackHitbox`) is gone. `BossController.OnDrawGizmos` draws the live sword hitbox in the Scene view only, and `PlayerWeapon.OnDrawGizmosSelected` draws the swing area.

## 3. Rear opening

- The orange body panel and its colour setting were removed. The open back is shown only by the boss still facing away; when the window ends, it turns.
- The 0.65 s window, 5 damage, "REAR HIT!", "BOSS PARRY!" and the white hit flash are unchanged.

## 4. HUD hearts and parry shield

- **Hearts:** five `Image`s now use the pixel-art sprites `HeartFull` and `HeartEmpty` (`GameUI.heartFull` / `heartEmpty`). The old placeholder squares had been turned 45° to look like diamonds; that rotation has been removed.
- **Shield:** the J line (`ParryFlash`) is now `Visual/ParryShield`.
  - It shows the `Shield` sprite exactly while `PlayerCombat.IsParrying` is true, in front of the hero, and mirrors with the hero.
  - On a successful parry it switches to `ShieldFlash` for 0.12 s (`shieldFlashTime`).
  - The directional parry rules are unchanged.

## 5. Fireball art

- `Fireball.prefab` uses `Art/Effects/Fireball.png`: a 24×12 px teardrop with a bright core, orange edges and a short tail. At 24 PPU it is 1×0.5 units, so its 0.43-unit head fits the 0.45 collision box. The prefab scale is now 1.
- The fireball turns to point along its velocity every frame.
- A parried fireball switches to `FireballReflected` (blue-white) and turns toward the boss in the same frame.
- The Shadow Ball (violet) is unchanged. Volley timing, speed and damage are unchanged.

## Rebuilding the art

- **Tools → Build Character Frames** redraws the hero and boss frames, including `Hero_FxSwingTrail`.
- **Tools → Build Effect Sprites** (new, `Assets/Editor/EffectSpriteBuilder.cs`) redraws everything in `Assets/Art/Effects` with Point filtering, no compression and fixed pivots.

## Checks

The Play-mode suite was run on a copy of the project with the saved Arena scene: **116/116 passed**, with no compiler warnings. That is the 105 earlier tests plus 11 new ones in `PolishTests.cs`:

| Test | What it checks |
|---|---|
| TwoSlashesInARowCanLeadToABackstepAndALungeOrSlam | slash, slash, a full 1.6 backstep, then a lunge or slam from mid range; the streak resets |
| BackstepEndsWhenThePlayerFollowsAndTheBossSlashes | following cuts the backstep short (< 0.8); the next move is a slash |
| BackstepEndsAtTheWall | it stops exactly at the arena edge and slashes |
| NoBackstepDuringTheRearOpening | the rear opening cancels the backstep and the boss stands still |
| SlashArcShowsExactlyWhileTheHitboxIsLiveFacingBothWays | the arc shows every frame the hitbox is live and only then, matches its bounds, reaches 3.3 and mirrors |
| SlashHitsInsideTheOldGapAndMissesJustOutsideBothWays | a front edge at 2.6 is hit and at 3.35 is missed, on both sides |
| SwordTrailShowsOnlyOnAnAcceptedSwingAndFlipsWithTheHero | the trail shows at once on an accepted swing, faces the hero's way, and a refused press shows nothing |
| ParryShieldLastsTheParryWindowFlipsAndFlashesOnSuccess | the shield shows for the 0.2 s window in front of the hero on both sides, a refused J shows nothing, and a real slash parry flashes it |
| RearOpeningShowsNoPanelAndARearHitStillDealsFive | the dash opening has no panel; a rear hit deals 5 and adds 1 charge; the boss turns when the window ends |
| HeartIconsFollowDamageHealingAndRestart | upright hearts; icons follow 5 → 3 → healed 4 → restart 5 |
| FireballsPointAlongTheirTravelAndReflectInBlueWhite | orange art along the velocity, sized to the collision box; blue-white and aimed at the boss on reflect; the Shadow Ball looks different |

Earlier tests changed:
- `AnimationTests` reads `IsSwordHitboxLive` instead of the removed hitbox view.
- `BossSpriteTests` now expects no panel while the back is open.
- `AnimationPartBTests` renamed its glow test to `HitFlashStaysVisibleBehindAnAttackPose`.

A rendered Play run at game zoom (1280×720, ortho size 6) produced the previews below, with no errors logged:
- `Part13-Preview-SlashArc.png`
- `Part13-Preview-Backstep.png`
- `Part13-Preview-TrailShield.png`
- `Part13-Preview-RearHearts.png`
- `Part13-Preview-Fireballs.png`

## Still to judge at full speed

- Whether a 50% backstep chance feels varied enough without becoming predictable.
- The hero trail is only 0.1 s on screen.
- The boss's white hit flash is still a rectangle behind the art. It is the existing hit feedback, which was kept as asked.
