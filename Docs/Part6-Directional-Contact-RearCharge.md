# Part 6: directional parries, body contact, rear-hit healing

Balance is unchanged: boss 60 HP, sword parry 10, reflected fireball 3, rear hit 5, rear opening 0.65 s, swing cooldown 0.40 s.

## 1. Directional parries (`PlayerCombat.ResolveSwordHit` / `ResolveFireballHit`)

| Attack | J counts only if the player faces... | Check |
|---|---|---|
| Sword (slash or lunge) | the boss | `(boss.x - player.x) * facing > 0` |
| Fireball | the side the fireball comes from | `fireball.Velocity.x * facing <= 0` (a shot moving right comes from the left) |

- With J active but facing the wrong way, the hit is resolved as if J had not been pressed: a dash still dodges it, otherwise it costs 1 heart.
- The fireball rule uses the shot's direction of travel, not where the boss is, so it still works when the boss and the shot are on different sides of the player.

## 2. Body contact (`BossController.CheckBodyContact`)

- The boss's **Body** has a trigger `BoxCollider2D`. Because it is a trigger, it never pushes the player. It is only used for this check.
- Each frame: `bodyCollider.Distance(playerCollider).isOverlapped`.
  - When an overlap starts, the player loses 1 heart, and the knockback pushes them out.
  - The same continuous overlap costs nothing more. After the player separates, the next touch costs another heart.
  - During a shadow dash, overlap is ignored. If the dash ends inside the body, the next frame is no longer a dash, so that touch costs 1 heart (once).
- A dash that ends inside the body does **not** open the rear window. The player has to end the dash clear of the body.
- **Side change:** the lunge now stops moving when its sword hits the player. Otherwise the body kept going into the knocked-back player and added a second, contact hit from the same attack.

**Dash geometry with the current numbers:** a dash covers about 4 units, and the boss body is 2.4 wide (the player is 0.8). To end clear of the body, the dash has to start no more than about 2.4 units from the boss's centre, so within about 0.8 units of the front of its body. Starting further away ends inside the body: 1 heart and no opening. To make this easier, raise Dash Duration or Dash Speed on PlayerController.

## 3. Heal meter charged by rear hits

| Source | Heal charge |
|---|---|
| Rear weapon hit (during an opening) | **+1** |
| Sword parry, fireball parry | 0 |
| Miss, BLOCKED, BOSS PARRY! | 0 |

- 2 charges fill the meter: Player → PlayerCombat → Heal meter → **Charges To Fill Meter**. The 2 hits can land in one opening or in separate openings, because the charge carries over.
- H spends a full meter to restore exactly 1 heart.
  - At 5 hearts the heal is refused and the player **keeps** the charge for later.
  - Restart empties the meter.
- HUD: the meter's caption now reads **HEAL CHARGE: 2 REAR HITS (K)**. It is half full after one rear hit and pulses **HEAL READY [H]** when a heal is possible.

## Checks: 51/51 Play-mode tests pass, run twice

- **Directional parries:**
  - A sword parry works facing the boss from either side. Facing away with J active, it is taken.
  - A real, perfectly timed slash parry facing away costs a heart.
  - A dash with J active while facing away still dodges.
  - A volley shot parried facing it is reflected; a shot parried facing away hits.
  - A fireball re-launched from the side opposite the boss is parried facing it (away from the boss), and taken when facing the boss.
- **Body contact:**
  - 1 heart while held inside for 0.5 s; separate and re-enter for another heart.
  - A dash through the body costs nothing and opens the window.
  - A dash ending inside costs 1 heart and opens no window.
  - Standing 0.05 units outside the body is safe, and K reaches it from the front (boss parry) and from behind (rear hit).
  - A lunge hit costs exactly 1 heart.
- **Heal charge:**
  - 2 rear hits in one opening give 2 charges.
  - 1 rear hit in each of two separate openings fills the meter. The HUD shows HEAL READY, and H heals 1 heart and empties the meter.
  - Sword and fireball parries, misses, blocked swings and boss parries add 0.
  - At 5 hearts the charge is kept; restart resets it.
- **Earlier parts:** all earlier tests pass. Four were adjusted for the new rules:
  - Tests that assumed parries charge the meter were rewritten.
  - The slash-dodge test now dashes from 2 units out so the dash ends clear of the body.
  - The lunge test now expects the lunge to stop on impact.
  - The reflected-fireball test no longer drags the player into the boss's body.
