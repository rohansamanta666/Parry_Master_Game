# Part 5: weapon swing and rear opening

## Rules

| Situation when K connects | Result | Effect |
|---|---|---|
| Nothing within reach in the facing direction | Miss | No cost |
| Player is in front of the boss (the side it faces) | BOSS PARRY! | Player loses exactly 1 heart (defeat on the last one) |
| Player is behind the boss and the rear window is open | REAR HIT! | Boss takes 5 damage; the window timer keeps running |
| Player is behind the boss, no window open | BLOCKED | Nothing (design choice: only a dash-through earns damage) |

- Every swing, including a miss, starts a 0.40 s cooldown. A K press during the cooldown is dropped, not queued. Holding K swings once.
- The rear window opens only when a shadow dash **starts in front of the boss at body height** and **ends behind it**. The 0.65 s timer starts when the dash ends.
- During the window the boss keeps its facing and starts no new attack. When the window ends it turns to face the player.
- The boss also never turns while the player is mid-dash, so a crossing is judged against the facing it had when the dash began.
- Part 5: rear hits added no parry energy. **Since Part 6, each rear hit adds 1 heal charge and parries add none** (see `Part6-Directional-Contact-RearCharge.md`).
- Part 6 also makes a dash that ends inside the boss's body cost 1 heart and open no window.

## Where the decisions live

- `PlayerWeapon.ResolveSwing`: Miss / BossParried / RearHit / Blocked.
- `BossController.TrackDashCrossing`: whether a dash crossed the boss (opens the window).
- `BossController.UpdateRearWindow`: counts the window down and turns the boss at the end.

## Tuning (Inspector)

| Value | Where | Part 5 value |
|---|---|---|
| Rear Window Duration | Boss → BossController → Rear opening | 0.65 s |
| Swing Cooldown | Player → PlayerWeapon → Swing (K) | 0.40 s |
| Melee Range | Player → PlayerWeapon → Swing (K) | 1.6 |
| Rear Hit Damage | Player → PlayerWeapon → Swing (K) | 5 |
| Max Health | Boss → BossController → Health | 60 (was 30) |
| Sword Parry Damage | Player → PlayerCombat | 10 (was 3) |
| Fireball Reflect Damage | Player → PlayerCombat | 3 (was 1) |

## Checks (40/40 Play-mode tests pass)

All 30 earlier tests still pass. `HealStopsAtFiveHearts` now uses a meter threshold of 2, because eight 10-damage parries would kill the 60 HP boss before the test finished.

New tests in `WeaponTests.cs`:

- `TwoRearHitsInOneOpening`: the window opens with the boss still facing left; two swings 0.42 s apart both hit (60 → 50); the window still closes about 0.65 s after the dash ended; the boss then faces the player.
- `FrontalSwingAfterBossTurnsIsParriedAndCostsOneHeart`: a frontal swing costs exactly 1 heart, does no boss damage and shows "BOSS PARRY!".
- `FrontalSwingOnLastHeartCausesDefeat`
- `SwingFromBehindWithoutOpeningIsBlocked`
- `NoOpeningWithoutDashingThroughTheBoss`: walking past (real D key), jumping past (real D + Space), a dash that stops short, a dash over the head, and a dash from back to front never open the window.
- `EverySwingIncludingAMissStartsTheCooldown`: refused at 0 s and 0.2 s, available at 0.42 s.
- `HoldingKSwingsOnceAndPressesDuringRecoveryAreDropped`: uses a virtual keyboard through the real input code.
- `RestartResetsSwingCooldownAndRearWindow`
- `EndOfFightClosesRearWindowAndStopsSwinging`
- `TuningMatchesPart5Spec`

Not checked automatically: visuals, feel, and whether 0.65 s is comfortable for two hits by hand.
