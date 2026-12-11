# Part 4: parry energy and healing

> **Changed in Part 6:** parries no longer charge the meter. It is now a heal meter charged only by **rear weapon hits** (1 charge each, 2 to fill). H, the 1-heart heal, and the rules about full health and restart are unchanged. See `Part6-Directional-Contact-RearCharge.md`. The rest of this page records Part 4 as it was.

Recorded 2026-12-11, Unity 6000.7.0f1. This is the improvement over the Part 3 baseline (`Part3-Baseline.md`).

## Before and after

| | Part 3 (baseline) | Part 4 |
|---|---|---|
| Lost hearts | Gone for the rest of the fight | Can be won back, 1 at a time |
| A successful parry gives | Damage (sword 3, reflected fireball 1) | The same damage **plus 1 energy** |
| Energy meter | None | Under the hearts. Fills with each parry, threshold 4 (tunable) |
| H key | Nothing | Spends a full meter to heal exactly 1 heart |
| Heal at 5 hearts, or meter not full | – | Nothing happens. Meter and hearts unchanged |
| HUD | Hearts, boss bar, "PARRY!" popup | Adds the meter, a pulsing **HEAL READY [H]** label, and a "+1 HEART" popup. The controls hint now lists H |
| Restart (R) | Resets hearts, boss and fireballs | Also resets energy to 0 |

### Rules

- **Where energy comes from:** energy is added in `PlayerCombat.OnParrySuccess`. That method runs exactly once per successful parry, for both attack types:
  - **Sword parry:** it runs when the parry happens.
  - **Fireball:** it runs at the moment of deflection, not when the reflected fireball later hits the boss.
- **Meter cap:** energy stops at the threshold. Extra parries while the meter is full are not stored.
- **When `TryHeal` (H) works:** the meter is full, at least one heart is missing, the player is alive, and the fight is still running. A successful heal sets energy to 0 and adds exactly 1 heart. Otherwise it changes nothing.
- **Instant heal:** there is no channel time and nothing can interrupt it. A hit during the parry hit-stop doesn't block it.
- **Threshold:** set on Player → PlayerCombat → *Parries To Fill Meter*, default 4, minimum 1.

With the current numbers, filling the meter takes, for example:

- one perfectly parried 4-shot volley, or
- 4 sword parries, which also deal 12 of the boss's 30 HP, or
- any mix of the two.

## Checks performed

Run in batch mode on a copy of the project, using the real Arena scene. The tests call the same methods the keys call: J is `TryParry`, Left Shift is `TryStartDash`, H is `TryHeal`.

- **Compile:** game and test assemblies build with 0 warnings and 0 errors.
- **Play-mode tests:** 30 of 30 pass: the 18 from Parts 2–3 and 12 new ones.

| New test | What it checks |
|---|---|
| MeterStartsEmptyWithDefaultThresholdOfFour | Energy starts at 0, the threshold is 4, HEAL READY is not shown |
| RealSlashParryAddsExactlyOneEnergy | A real slash, parried on time, gives exactly 1 energy |
| FireballParryAddsEnergyWhenDeflectedNotWhenItHitsBoss | Energy is 1 at the moment of deflection, before the boss is hit. Still 1 after the boss takes the damage |
| MixedSwordAndFireballParriesFillMeterAndClampAtFull | 2 real slash parries make 2 energy, not full. Then 3 fireball parries make 4 (capped), and the meter is full |
| Checkpoint_TakeHitFillMeterWithVolleyThenHealMidFight | Hit by a slash (4 hearts), then a fully parried 4-shot volley fills the meter and shows HEAL READY. H gives 5 hearts and 0 energy, the fight continues, and the label hides |
| HealRestoresExactlyOneHeart | From 3 hearts, a heal gives 4, not 5. A second heal without refilling fails |
| HealStopsAtFiveHearts | Heal to 5, refill, heal again: refused, energy stays at 4 |
| HealAtFullHealthLeavesMeterUnchanged | Full meter at 5 hearts: refused, energy 4, not shown as ready |
| HealWithoutFullMeterLeavesMeterUnchanged | 3 energy at 4 hearts: refused, energy 3, hearts 4 |
| HealDoesNothingAfterDefeat | Full meter after defeat: refused |
| ThresholdIsTunable | Threshold set to 2: two parries fill the meter and a heal works |
| RestartResetsMeter | Full meter, then R: energy 0 and the label is hidden |

**Fixed along the way:** `BossPicksAndRunsAttacksOnItsOwn` (from Part 2) had been flaky since Part 3. If the boss's random first move was a volley, a fireball hit before the boss reached Recover, and the test stopped too early. It passed in the Part 3 run only because that run rolled a lunge first. The test now waits for a full cycle *and* a hit. A temporary sweep over 8 fixed random seeds (kept outside the project) passed with both openings: lunge first on 5 seeds, volley first on 3.

**Not verified automatically:**

- Pressing the H key itself.
- How readable the meter is.
- How healing feels in a real fight, for example whether 4 parries is the right cost.
