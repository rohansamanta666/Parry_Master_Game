# Part 8: Shadow Ball

The meter is unchanged: 2 rear hits fill it, and parries add nothing. A full meter can now be spent in one of two ways:

| Key | Needs | Effect |
|---|---|---|
| H | Full meter and a missing heart | +1 heart |
| L | Full meter (works at 5 hearts too) | Fires a Shadow Ball in the facing direction |

Either action spends the whole charge. With a partial meter both do nothing and keep the charge.

## Rules (`PlayerCombat.TryCastShadowBall`, `ShadowBall.cs`)

- The ball flies horizontally at 14 units/s from the player's centre, in the direction the player faced when L was pressed.
- When it overlaps the boss's body it deals **20** damage once (no stagger) and disappears. If it leaves the arena it disappears too.
- It hits from the front or the back. The boss's frontal parry belongs to the K swing (`PlayerWeapon.ResolveSwing`) and is never involved.
- The charge is spent the moment the ball is fired, so a miss still costs it.
- **H + L in the same frame:** `PlayerCombat.Update` tries H first. If H spends the meter, L finds it empty. At 5 hearts H does nothing, so L fires.
- Balls in flight are removed when the fight ends (`PlayerCombat.Freeze`, on victory or defeat) and by the scene reload on restart.

**Look:** a dark, pulsing core inside a violet glow, about twice the size of the boss's small orange fireballs.

**HUD:**
- The meter caption reads "CHARGE: 2 REAR HITS (K)".
- When the meter is full, a pulsing line under it shows "FULL:  [H] HEAL  or  [L] SHADOW BALL". At 5 hearts it shows "FULL:  [L] SHADOW BALL   (hearts full)".
- Casting shows a "SHADOW BALL!" popup, and the controls line lists L.

**Tuning:** Player → PlayerCombat → "Meter: heal (H) or Shadow Ball (L)": Shadow Ball Damage (20), Charges To Fill Meter (2). Speed is on the ShadowBall prefab.

## Checks: 69/69 Play-mode tests pass, run twice

7 new tests in `WeaponTests.cs`:

- **Front hit:** from in front, the boss goes 60 → 40. No heart is lost, there's no BOSS PARRY!, the charge is spent on firing, and casting works at 5 hearts.
- **From behind** with no opening, where a K swing would be BLOCKED: 60 → 40.
- **Miss:** facing away, the boss stays at 60, the charge is still spent, and there is no second ball.
- **Partial meter:** after 1 real rear hit, L (both the method and the real key) fires nothing, keeps 1 charge, and the HUD shows no full-meter label.
- **Cast, then refill:** at 4 hearts, 2 real rear hits fill the meter and the HUD offers both H and L. After a cast, H right away does nothing. 2 more real rear hits in the next opening refill the meter, and H then heals.
- **H + L together** on the real keyboard: with a heart missing, it heals and fires nothing. At full hearts it fires one ball. Either way the charge is spent once.
- **Clearing:** a ball in flight is removed on restart, on victory and on defeat.

All 62 earlier tests still pass. Their meter checks only needed the rename from `HealCharge` to `MeterCharge`.
