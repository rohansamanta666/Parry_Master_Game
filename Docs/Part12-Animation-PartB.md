# Part 12B: Sword polish and the remaining animations

Builds on [Part 12A](Part12-Animation-PartA.md). Everything is reproducible with **Tools → Build Character Frames**
(`Assets/Editor/CharacterFrameBuilder.cs`), which rebuilds every frame from `Assets/Art/PlayerIdle.png` and
`Assets/Art/Boss.png`.

Images:
- [Sword poses before and after](Part12B-SwordBeforeAfter.png)
- New frames: [hero](Part12B-FramePreview-Hero.png), [boss](Part12B-FramePreview-Boss.png). The red line marks the idle boot soles.
- The same poses rendered in Play mode at 1280×720, cropped 1:1 (game zoom): [hero](Part12B-InGame-Hero.png), [boss](Part12B-InGame-Boss.png).

## 1. Sword fixes

| Problem in Part A | Fix |
|---|---|
| Boss: a faint diagonal where the idle sword was erased | The erase now covers the whole blade, guard and hilt, and refills it row by row with the armour on each side. The two sides meet on the blade's centre line, snapped to whole art pixels, so no wedges or stripes are left. |
| Swords were one-pixel white lines | Every sword is now 2 art pixels thick, in the character's own steel: boss light `#9c8a87`, shade `#52403f`, outline `#100a07`, 400 px long like its idle blade; hero light `#84999f`, shade `#566f77` (the armour steel, since the hero's idle shows only a hilt), 330 px long. |
| Hilt drifted off the hand | The boss's sword is drawn from an arm and a gauntlet that sit on the hilt in every pose. The hero's grip is drawn under the fist, and the fist pixels are put back on top. Both facings are mirrors of the same frame, so the hand stays on the hilt either way. |
| Yellow windup looked olive on the darker steel | Windup swords get a thin white halo; the tint still comes from the visor's tell colour. |
| Hero K swing showed a windup after the hit had already landed | The windup frame is gone. The strike shows on the frame K is accepted (the hit resolves on that frame), then recover until the 0.40 s cooldown ends. |

One sword per pose: the slash, lunge and slam draw the sword on a separate layer and remove it from the body
frame. The walk and volley frames keep the art's own sword. The old floating `Blade` object is deleted.

## 2. Boss poses

`BossAnimator` reads `BossController`'s state every frame; it never changes it.

| Move | Windup | Attack | Recover |
|---|---|---|---|
| Slash | sword raised behind the head, yellow | swing with a smear (exactly while the hitbox is live) | sword lowered |
| Lunge | low crouch, sword drawn back, red | forward thrust with speed lines | lowered, still leaning in |
| Volley | lantern lifted, violet visor and orb | release pose for 0.15 s each time a fireball spawns, lantern lifted between shots | lantern lowering |
| Slam | raise (first 40 % of the 0.85 s windup), then hold overhead, cyan | sword in the floor, on the frame the shockwave spawns | sword lowered |

- **Release per fireball:** `BossController` raises `FireballFired` inside `FireFireball()`, right after the
  fireball is created. Each event starts one release pose, so there is never a release without a fireball.
- **Slam impact:** the shockwave spawns in `EnterAttack()`, which also switches the state to Attack. The animator
  runs in `LateUpdate` of that same frame, so the strike pose and the wave appear together.
- **Art no longer squashed:** the boss art (`Boss/Art`) used to be a child of the body box, so the lunge crouch and
  the slam stretch distorted the pixels. It is now a sibling. The body box still squashes and stretches exactly as
  before, so the hurtbox is unchanged. The crouch and stretch are drawn into the frames.
- **Rear glow and hit flash:** they are the body box behind the art (orange while the back is open, white on a hit).
  Both still show around every pose.

## 3. Hero poses

`PlayerAnimator` starts one-off poses only from events that fire when the action really happens:

| Action | Starts on | Shows for |
|---|---|---|
| K swing | `PlayerWeapon.Swung` (accepted swings only) | strike while the arc shows, recover until K is ready |
| Guard | the parry window opening (J accepted) | exactly the parry window |
| Parry success + white/cyan spark | `PlayerCombat.Parried` (an attack was actually stopped) | 0.2 s |
| Heal + green glow | `PlayerCombat.Healed` (a heart was actually restored) | 0.35 s |
| Shadow Ball cast + violet flare | `PlayerCombat.ShadowBallCast` (a ball was actually launched) | 0.25 s |
| Hurt (flinch) | `PlayerCombat.Hurt`, new, raised whenever a heart is lost | 0.25 s |

The newest action wins. Then, in order: defeat (no hearts left; overrides everything), dash lean + violet trail
(exactly while `IsDashing`), jump / fall, run, idle. A refused key press fires no event and so plays nothing.

The effects are on two new layers under `Player/Visual`: `FxBack` (order 9: dash trail, heal glow) and `FxFront`
(order 11: parry spark, cast flare). The swing arc moved behind the knight (order 8), because the drawn sword now
shows the strike.

## Inspector values

- **Player → Player Animator:** Run Stride 0.6, Run Speed Threshold 0.5, Min Air Time 0.1, Hurt Pose Time 0.25,
  Parry Pose Time 0.2, Heal Pose Time 0.35, Cast Pose Time 0.25, the sprite slots and the two Fx renderers.
  (Swing Windup Time from Part A is gone.)
- **Boss → Boss Animator:** Walk Stride 0.35, Release Pose Time 0.15, Art Block 0.0883, and one pose per state.
  Each pose has a body frame, an optional sword layer and a torso shift (in art blocks) that moves the visor.

## What was checked

On a copy of the project with Unity 6000.7.0f1, then copied in:

- **Saved scene, reopened from disk:** every animator slot holds the right frame; `Boss/Art` is a child of the
  Boss at scale 1; there is no `Blade`; FxBack/FxFront are at orders 9/11; the boss still loads its ShockWave and
  Fireball prefabs. Every frame has its idle's canvas, pivot, 938 or 300 pixels per unit, Point filtering and no
  compression.
- **Rendered Play run** of the saved Arena (virtual keyboard for K, Shift, A/D, J, H, L): every pose was rendered
  at the moment it happened, both facings for all four boss moves, a real parry of a real slash, a real hit, heal,
  cast and defeat. No game errors.
- **Play-mode tests:** see the results section below.

## Known limits

- **Slash reach:** the slash hitbox (unchanged) reaches 3.3 units in front of the boss's centre. The sword, kept at
  the idle blade's length and limited by the idle canvas, reaches about 2.2 (the smear too). A player whose
  front edge is between the visible tip and 3.3 units can still be hit.
- **Slam hold:** the sword held overhead is horizontal (pointing it up would leave the canvas), so at game zoom it is
  a thin cyan bar; the cyan visor carries most of the tell.
- **Dash:** the existing dark violet dash tint covers most of the lean pose.
- **Hurt:** the flinch is a small pose change; the existing red flash does most of the work.
