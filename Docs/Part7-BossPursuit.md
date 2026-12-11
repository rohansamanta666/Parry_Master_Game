# Part 7: boss pursuit and range-based moves

**Before:** the boss never moved between attacks. It picked a move at random: 75% slash when within 4 units, otherwise a volley (45%) or a lunge.

**Now:** it walks toward the player between attacks and picks its move from the horizontal distance to the player. All windups, hitboxes, recoveries, the parry stagger and the rear opening are unchanged.

## Decision (`BossController.ChooseMove`)

| Distance to player | Move |
|---|---|
| ≤ 3.0 (close) | Quick slash |
| 3.0 – 8.0 (mid) | Lunge if off cooldown, otherwise walk in |
| > 8.0 (very far) | Volley, unless one was just cast. Then lunge if ready, otherwise walk in |

- A volley **locks** further volleys. The lock clears when the boss reaches mid range (≤ 8) or starts a lunge.
- If the player keeps retreating, the pattern becomes volley → lunge → volley → lunge.
- Starting a lunge starts a 3 s cooldown. The lunge itself takes 1.75 s, so after one lunge the boss walks for about 1.25 s before it can lunge again.

## Walking (`UpdateIdle` / `WalkTowardPlayer`)

- The boss walks at 3 units/s, only in Idle, between attacks.
- It stops at 2.2 from the player. Body contact starts at 1.6. A 4-unit shadow dash started from 2.4 or closer ends clear of the body, so a dash through still fits.
- It stands still:
  - during the 1.2 s opening pause;
  - during the rear opening;
  - while the player is mid-dash;
  - in test/practice mode (`AutoAttack = false`).
- It never walks during a windup, attack, recovery or parry stagger, because those are not Idle.
- It stays inside the arena: x is kept within ±8.2.

## Tuning (Boss → BossController)

| Inspector field | Value | Based on |
|---|---|---|
| Slash Range | 3.0 | Slash reaches 3.3 from the boss's centre (offset 1.9 + half width 1.4) |
| Lunge Range | 8.0 | Lunge reaches about 9.0 (18 × 0.35 travel + 1.3 + 1.4) |
| Lunge Cooldown | 3.0 s | From the start of a lunge |
| Walk Speed | 3.0 | Player runs at 8, so retreating works but the boss keeps coming |
| Close Stop Distance | 2.2 | Between body contact (1.6) and the 2.4 dash-through limit |

Select the boss in the Scene view to see these distances as vertical lines: white = stop distance, yellow = slash range, red = lunge range.

## Checks: 62/62 Play-mode tests pass, run twice

The 51 earlier tests are unchanged. The 11 new tests are in `BossAITests.cs`:

- **Thresholds:** they are inside the slash and lunge reach, and the stop distance is outside body contact.
- **Decision table:** every distance band, the lunge cooldown and the volley lock.
- **From across the arena:** the boss casts a volley, then its next move is not a volley and it advances more than 3 units within 3 s.
- **After a volley, with the lunge on cooldown:** the boss walks about 8.7 units without casting again, and the volley lock clears at mid range.
- **Mid range (5.5):** the first move is a lunge. **Close (2.6):** the first move is a slash.
- **Walking in:** the boss walks in to exactly 2.2, never closer, and slashes. From that spot a shadow dash goes through cleanly and opens the rear window.
- **Retreating player:** the player jumps to the far side whenever the boss gets within 6. Over 25 s the boss caught up 4 times and used the lunge, never cast two volleys without closing in between, and stayed in the arena.
- **Rear opening and stagger:** no walking, turning or attacking during a dash or the rear opening, and no walking during a parry stagger.
- **Restart:** the lunge cooldown, volley lock, walking and position are all reset, and the boss stands still during the opening pause.
