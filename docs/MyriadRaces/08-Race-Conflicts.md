# Myriad Races - Conflicts between the races

Phase 1 (decided 2026-12-13). The relations of the races (-100..100 a pair, counted every game year:
[00-Ideas.md](00-Ideas.md) section 4, [07-Race-Relations.md](07-Race-Relations.md)) start **feuds**, **wars** and
**alliances**. Numbers in `ModConf/conflict_configs.json` (`Object/RaceConflicts.cs`); the event is `RaceConflictEvent`
(`MR_RaceConflictEvent`, order 2200: after `RaceEvent` counted the relations of the year).

## When (every game year)

| State | Starts | Ends |
|---|---|---|
| Feud | relation ≤ `FeudStart` (-50) | relation > `FeudEnd` (-35), after `FeudMinYears` (2) |
| War | relation ≤ `WarStart` (-80), from peace or a feud | after `WarMinYears`..`WarMaxYears` (1..3, drawn at its start), or earlier (after the minimum) when the relation rose above `WarEnd` (-60) |
| Alliance | relation ≥ `AllianceStart` (+50) | relation < `AllianceEnd` (+35) |

The gaps between the thresholds keep a pair from switching every year. A war that ends is a **truce**: the relation of
the pair rises by `WarTruce` (15, an event shift of `RaceEvent.ChangeRelation`); still at `FeudStart` or below, the pair
goes back to a feud. The states are saved (`RaceConflictEvent.States`, "a|b" -> kind, since, until).

## What (every game month)

- **Feud / war**: `FeudClashes` (1) / `WarClashes` (3) clashes between two NPCs of the two races at most `ClashGrades`
  realms apart (the special NPCs of the game left out): the winner by battle power as the duels of the sects
  (`RaceSocietyEvent.BattlePower`, `society_configs.json` `WinPower`, `GearWeight`); the loser wounded (`ClashWound` of
  its max health, never below 1) or killed (`FeudDeath` 2 % / `WarDeath` 10 %); the two and the friends of the loser
  think less of each other (`ClashIntim`). The relations of the next count follow these intimacies.
- **Alliance**: `AlliancePairs` (3) pairs of NPCs of the two races grow closer (`AllianceIntim`).
- **Towns**: the price factor of a town whose master is of the other race of the pair is multiplied by `WarPrice` (x1.3)
  at war, `AlliancePrice` (x0.9) in an alliance (the price provider of Taoist, `RaceSocietyEvent.PriceOf`).
- **Ambush of the player**: when the player's race is at feud / war with a race, a chance a month (`FeudAmbush` 1 % /
  `WarAmbush` 3 %, one ambush a month at most) that an NPC of that race at most `AmbushGrades` realms away, not of the
  player's sect, ambushes them once the map is idle: a drama, then a real battle - the duel of the sects
  (`RaceSocietyEvent.Begin`: the one down yields or fights to the death, a yielding NPC spared or killed).

## What the player sees

No world-wide panel. A tip of the game when **their own race** starts or ends a feud, a war or an alliance (texts
`mr_conf_*` of `conflict_localText.json`); the effects (clashes in the log, the prices of the towns, the ambushes).

## Tests

Unit tests `RaceConflictTests` (thresholds, hysteresis, war years, truce, effects, news keys); autotest TG-10.
