# Part 3 baseline: boss fight behaviour and checks

Recorded 2026-12-11, Unity 6000.7.0f1, after adding the fireball volley.
This is the reference point for the next round of improvements: what the fight does now, the numbers behind it, and what has (and has not) been verified.

## 1. Fight flow

The boss runs one state machine (`BossController`): **Idle → Windup (tell) → Attack → Recover → Idle**.
It picks a move at the end of Idle, faces the player, and does not turn again until the next move.

| Move | Tell (what the player sees) | Attack | Player responses |
|---|---|---|---|
| Quick Slash | Yellow visor, sword raised behind head | Sword hitbox in front of the boss, drawn as a translucent box | Parry, dash through, or step out of range |
| Forward Lunge | Red visor, boss crouches, sword points forward | Boss travels forward with a live hitbox | Parry, dash through, or jump over |
| Fireball Volley | Violet visor, orange orb grows in front of the boss | 3 or 4 fireballs, one at a time, each aimed at the player's position when fired | Parry each shot separately, dash through, or avoid |

**How the boss chooses a move:**

| Player distance | Slash | Lunge | Volley |
|---|---|---|---|
| Closer than 4 units | 75% | 13.75% | 11.25% |
| 4 units or more | 0% | 55% | 45% |

### Where hits are decided

- **Sword hits:** `BossController.CheckSwordHit` detects the overlap, then `PlayerCombat.ResolveSwordHit` decides the result.
- **Fireball hits:** `Fireball.Update` detects the overlap, then `PlayerCombat.ResolveFireballHit` decides the result.
- **Order of checks, same for both:**
  1. **Parried** if the parry window is open.
  2. **Dodged** if the player is dashing.
  3. **Taken** otherwise.
- **What each result does:**
  - **Sword parry:** 3 damage to the boss, the attack is cancelled, and the boss is staggered for 0.7s.
  - **Fireball parry:** only that fireball is reflected. It turns blue-white and homes in on the boss. It ignores the player from then on, deals 1 damage on contact, and is then destroyed, so it can only hit once. The boss is not interrupted.
  - **Dodged:** nothing happens and the hit is checked again next frame. If the dash ends while the player is still inside the hitbox, the hit lands.
  - **Taken:** −1 heart and a knockback. A sword attack can land at most once per swing. A fireball is destroyed when it lands.
- **Parry window:** a success closes the window, so every shot needs its own press. A success has no recovery, so the next press works immediately.

## 2. Current tuning

All values can be edited in the Inspector. The damage values are both on **Player → PlayerCombat → Parry damage to the boss**.

**Player**

| Setting | Value |
|---|---|
| Hearts | 5 |
| Move speed / jump speed / gravity scale | 8 / 17 / 4 (jump height ≈ 3.7 units) |
| Parry window | 0.20 s |
| Recovery after a missed parry | 0.35 s (J is locked 0.55 s after a whiffed press) |
| Recovery after a successful parry | 0 s |
| Parry hit-stop | 0.08 s, real time |
| Sword parry damage | **3** |
| Reflected fireball damage | **1** |
| Shadow dash | speed 20, 0.20 s (≈ 4 units, protected the whole time), 0.6 s cooldown |
| Knockback when hit | (7, 7), 0.2 s without control |

**Boss** (30 HP: 10 sword parries, or 30 reflected fireballs, or any mix)

| Setting | Value |
|---|---|
| Start delay / idle between moves | 1.2 s / 0.4–0.9 s random |
| Slash: windup / active / recovery | 0.35 / 0.12 / 0.45 s |
| Lunge: windup / active / recovery | 0.80 / 0.35 / 0.60 s, speed 18 (≈ 6.3 units travelled) |
| Volley: windup / time between shots / recovery | 0.90 / 0.45 / 0.80 s, 3–4 shots |
| Stagger after a sword parry | 0.70 s |
| Fireball speed / reflected speed / hit size | 9 / 16 (homing) / 0.45 |

### Volley timing in practice

- Shots leave the orb 0.45 s apart, so they are 4.05 units apart in flight.
- **Standing still:** shots arrive 0.45 s apart. Measured gap between the four parry presses in the test: **0.530 s, 0.530 s, 0.530 s** (0.45 s spacing plus the 0.08 s hit-stop from the previous parry).
- **Running toward the boss** (closing speed 17 units/s): shots arrive about 0.24 s apart, which is noticeably harder.
- **Running away:** only 1 unit/s slower than the shots, so they arrive about 4 s apart.
- **A press too early for one shot** (more than 0.2 s before contact) whiffs and locks J for 0.55 s from the press. That shot then hits.
  - When standing still, the lock ends at most 0.35 s after that shot's contact. The next shot arrives 0.45 s after it, so it can still be parried.
  - Pressing too early costs one heart, not the rest of the volley.

## 3. Checks performed

**Compile:** the game assembly (`BossFight`) and the test assembly build with **0 warnings and 0 errors** in Unity 6000.7.0f1.

**Automated Play-mode tests:** 18 of 18 passed, run in batch mode on a copy of the project with the real Arena scene. The tests call the same methods the keys call (`TryParry` for J, `TryStartDash` for Left Shift). The boss's automatic move choice is switched off in all tests except the one marked *.

| Test | What it checks |
|---|---|
| SceneStartsWithFullHealthAndNoEndScreen | 5 hearts, full boss HP, fight running, no end screen |
| UnprotectedSlashCostsOneHeart | A slash on an idle player costs exactly 1 heart |
| TimedParryCancelsSlashAndDamagesBoss | No heart lost, boss loses exactly 3, boss goes to Recover |
| MistimedParryStillTakesHit | An early press doesn't protect |
| ShadowDashAvoidsSlash | Dashing through a live slash costs nothing |
| LungeTravelsAndHitsDistantPlayer | The boss stays still during the tell, travels more than 3 units, and hits |
| BossPicksAndRunsAttacksOnItsOwn * | The boss cycles Windup → Attack → Recover by itself and hits an idle player |
| LosingFiveHeartsShowsDefeat | 5 hits lead to DEFEAT and the end screen |
| ParryingBossToZeroShowsVictory | Sword parries to 0 HP lead to VICTORY |
| RestartAfterDefeatResetsFight | After a restart: hearts, HP, positions, controls and end screen are reset |
| RestartDuringParryHitStopRestoresTime | Restarting mid-hit-stop sets the time scale back to 1 |
| VolleyShowsTellThenFiresEachShotSeparately | Nothing is fired during the tell, then 1 shot, then 4 shots, one per interval |
| EveryFireballCanBeParriedWithSeparatePresses | 4 presses, each one accepted (not blocked by recovery), presses more than 0.3 s apart, 0 hearts lost, boss −4 |
| MixedVolleyTwoParriedRestDodgedStillDamagesBoss | Parry 2 shots and dash the 3rd: 0 hearts lost, boss −2 |
| UnansweredFireballCostsOneHeartEach | 3 unanswered shots cost 3 hearts, boss undamaged |
| ReflectedFireballHurtsBossOnceAndNeverThePlayer | A player kept on top of a reflected fireball isn't hurt, and the boss loses exactly 1 |
| RestartMidVolleyClearsFireballsAndAttackState | No fireballs after a restart, boss back in Idle with full HP, the old volley doesn't resume |
| EndOfFightRemovesFireballsInFlight | Winning clears fireballs that are still flying |

**Not verified automatically:**

- **Real key presses:** the J, Shift and R key handlers themselves are one line each and are not exercised by the tests.
- **Visuals and feel:** readability of the tells, the colours, and whether the fight feels fair are judged by hand play.
- **Frame rate:** behaviour at very low frame rates.

## 4. Known behaviour and candidates for improvement

These are things the fight does now, deliberately or not. None of them is a bug in the tested rules.

1. **No contact damage.** The player can walk through the boss.
2. **A parry doesn't check facing.** You can parry an attack from behind you.
3. **Reflected fireballs always hit.** They home in on the boss and can't miss.
4. **A reflected fireball doesn't interrupt the boss.** Only sword parries stagger it.
5. **The boss turns only at the start of a move.** If the player crosses behind it during a volley tell, shots fly backward through the boss.
6. **Spacing depends on player movement.** Running at the boss compresses it to about 0.24 s (see "Volley timing in practice" above).
7. **No invulnerability after being hit.** Three unanswered fireballs cost three hearts in about 1 s.
8. **Hit-stops can overlap.** Two parries within 0.08 s overlap; the first one to finish sets time back to normal early. Players are unlikely to notice.
9. **R restarts immediately at any time,** including mid-fight. There is no confirmation.
10. **The heal meter isn't implemented yet.** It is planned for a later part.
