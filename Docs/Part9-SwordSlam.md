# Part 9: Sword Slam

> **Hotfix:** if a slam throws "The Object you want to instantiate is null", see [Part9-Hotfix-ShockWaveReference.md](Part9-Hotfix-ShockWaveReference.md).

A fourth boss move. The boss raises its sword overhead, pauses, then strikes the floor. One low, jagged shockwave slides along the floor away from the impact point. The art is original: diamond spikes made from the project's square placeholder sprite.

## Timings and tuning (Boss → BossController → "Sword Slam")

| Setting | Value | Notes |
|---|---|---|
| Slam windup | 0.85 s | Cyan visor. The sword rises overhead during the first 40% (with the body stretching up), then holds still for the pause |
| Slam active | 0.15 s | Sword strikes the floor and the shockwave spawns |
| Slam recovery | 0.70 s | |
| Slam cooldown | 6 s | From the start of a slam. Separate from the lunge's 3 s cooldown |
| Wave speed | 9 units/s | |
| Wave height | 1.0 | Both the hitbox and the tallest spike |
| Wave width | 1.2 | Both the hitbox and the art |
| Impact offset | 1.8 | The wave starts 1.8 in front of the boss's centre, on the floor |

**Tuned against the existing jump** (jump speed 17, gravity 4 × 9.81, player 0.8 × 1.2):
- A held jump keeps the player's feet above 1.0 from about 0.06 s to 0.80 s after the press.
- The wave overlaps a standing player for (1.2 + 0.8) / 9 ≈ 0.22 s.
- So pressing Space roughly 0.1 to 0.55 s before the wave arrives clears it. Pressing it as the wave arrives does not.

## Rules

- **Direction:** the wave travels in the direction the boss faced when the windup started (`slamDirection`), even if the boss is turned before the strike.
- **Floor only:** the hitbox runs from the floor up to the wave height, and the spikes are built from the same numbers. A diamond's lower half hides behind the floor sprite, so you see a triangle from the floor to exactly the wave height.
- **Damage:** 1 heart per wave (`PlayerCombat.TakeShockwaveHit`). After its hit the wave is spent: it dims, keeps moving, and can't hit again, even if knockback carries the player back into it.
- **No parry, no ground dash:** J does nothing against it, and neither does a shadow dash at ground level. The only answer is to be above it: a jump, or a dash while already airborne with the body above the wave.
- **Removal:** at the walls (x = ±9.5), when the fight ends (`BossController.Halt`, on victory or defeat), and on restart (scene reload).

## In the AI (`ChooseMove`)

Mid range (3 – 8): **lunge if ready → else slam if ready → else walk in.** Close and far range are unchanged: slash up close, volley from very far, and after a volley the boss pursues instead of casting again.

The slam is only started from Idle, so it respects the rear opening and the parry stagger like every other move. It has no sword hitbox of its own, so it can't be parried and never staggers the boss.

## Checks: 81/81 Play-mode tests pass, three runs in a row

New tests in `SwordSlamTests.cs` (jumps use the real Space key):

- **Tuning:** windup 0.85, speed 9, height 1, width 1.2, cooldown 6.
- **Tell and wave:** during the tell there's no wave yet. Then exactly one wave spawns in front of the boss, on the floor, and travels the committed way even though the player moved behind the boss mid-windup. The spikes' outline matches the hitbox top and edges to within 0.01.
- **What costs a heart:**
  - Standing still: 1 heart.
  - Pressing J facing the wave, with J active when it hits: 1 heart, and the boss takes no damage.
  - A ground-level shadow dash into it, hit mid-dash: 1 heart.
- **One wave, one heart:** a player held in place through the whole wave loses exactly 1 heart.
- **Jumps:**
  - A held jump pressed 0.2 s before arrival: the wave passes under and no heart is lost.
  - A tapped hop about 0.05 s before arrival: the player has left the floor but still overlaps, and loses 1 heart.
- **Aerial dash:** with the body above the wave, the dash carries the player past it and no heart is lost.
- **Removal:** the wave is removed at the wall, on restart, on victory and on defeat.

New tests in `BossAITests.cs`:

- **Mid range with the lunge cooling down:** the boss slams, which starts the slam cooldown and leaves the lunge's alone.
- **All four moves:** starting from very far, the boss opens with a volley, then closes in (its next move isn't a volley, and it advances more than 5 units), and goes on to use lunge, slam and slash.
- **Restart** clears the slam cooldown and any wave.

Part 7 tests that isolate walking now hold both mid-range cooldowns. The walk-in test also keeps the player above the slash while it waits for the boss to finish a move; before, a slash in progress could catch the falling player.
