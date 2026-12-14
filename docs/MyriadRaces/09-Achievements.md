# Achievements (phase 4)

Myriad Races declares its own achievements in the shared window of ModLib (`AchievementHelper`, ModLib 2.4.0+): a page
"Myriad Races" in the game's Achievements window (the "Mod Achievements" button of ModLib). An achievement is kept for
every game, not for one save; in a save, the player turns each achieved one on or off in that window (on by default).

- Code: `Object/RaceAchievements.cs` (the list, the levels, what each gives: no game types, read by the unit tests),
  `Mod/RaceAchievementEvent.cs` (`MR_RaceAchievementEvent`: the conditions, the counts of the save, what applies),
  `ModMain.DeclareAchievements`.
- Texts: `achievement_localText.json` (`mr_ach_*`, ids `-1300006000`..`-1300006999`) and its 8 locales.
- Tests: unit tests `RaceAchievementTests`, autotest TG-11.

## The list

| Id (`MOD_tzPClH.<id>`) | Group | Level | Condition | Gives |
|---|---|---|---|---|
| `race_human`, `race_demon`, `race_devil`, `race_spirit`, `race_ghost` | Races | 3 | Reach Golden Core (realm 4) with that race | Human: SkillCD, Demon: BlockChanceMax, Devil: StealHp, Spirit: ItemCD, Ghost: EvadeChance |
| `race_dragon` | Races | 4 | Reach Golden Core with the Dragon race | Nullify (1 charge) |
| `race_all` | Races | 6 | All six race achievements | SCritDamage |
| `race_peak` | Races | 5 | Reach Soul Formation (realm 7) with any race | SCritChanceMax |
| `duel_first` | Sects and duels | 2 | Win a duel against a hostile race (or an ambush) | SCritChance |
| `duel_spare` | Sects and duels | 2 | Spare a rival who yielded | intimacy rate |
| `duel_death` | Sects and duels | 4 | Win a duel fought to the death | StealHp |
| `duel_ten` | Sects and duels | 5 | Win 10 duels in one save | SCritChance |
| `sect_master` | Sects and duels | 5 | Be the master of a sect closed to every race but yours | intimacy rate |
| `sect_calm` | Sects and duels | 4 | A sect of at least 3 races, tension below 10 for 5 years in a row | BlockChanceMax |
| `town_kin` | Sects and duels | 1 | Stand in a town whose master is of your race | intimacy rate |
| `ambush_won` | Conflicts | 3 | Win against an ambusher of an enemy race | EvadeChance |
| `war_duel` | Conflicts | 4 | Win a duel or an ambush against a race at war with yours | SkillCD |
| `alliance` | Conflicts | 2 | Your race allied with another | intimacy rate |
| `bl_awaken` | Bloodlines | 2 | Bloodline level 3 ([10-Bloodlines.md](10-Bloodlines.md)) | ItemCD |
| `bl_six` | Bloodlines | 4 | Bloodline level 6 | SCritDamage |
| `bl_pure` | Bloodlines | 6 | Bloodline level 9 | EvadeChanceMax |
| `bl_devour` | Bloodlines | 1 | Devour a blood essence | StealHp |
| `bl_foreign` | Bloodlines | 4 | A foreign blood of tier 3 | BlockChanceMax |
| `bl_inherit` | Bloodlines | 2 | Accept the inheritance of an elder of your race | SkillCD |
| `fortune_top` | Bloodlines | 3 | Your race at fortune tier 5 | intimacy rate |
| `faction` | Bloodlines | 1 | A faction on the website (told by a sync) | intimacy rate |

The group "Myriad Races" (the races) is the shortest one: the window names the page after it.

## When they are checked

- Every month and at a save load (ModLib `AchievementHelper.CheckAll`): the realm and race ones, `duel_ten`, `sect_master`,
  `sect_calm`, `town_kin`, `alliance`, the bloodline levels, `bl_foreign`, `fortune_top`, `faction` (`RaceAchievementEvent.Met`).
- When the player devours an essence (`bl_devour`) or accepts an inheritance (`bl_inherit`): `RaceBloodlineEvent`.
- When a duel ends (`RaceSocietyEvent.OnBattleEndHandler`): the player won when the NPC died or yielded
  (`RaceAchievementEvent.DuelWon`: `duel_first`, `duel_death` when fought to the death, `ambush_won` when the duel was an
  ambush of `RaceConflictEvent`, `war_duel` when the NPC's race is at war with the player's; the count of the save
  `DuelsWon`). A rival spared: `duel_spare`.
- Every year: the calm years of the player's sect (`CalmYears`, `RaceAchievements.NextCalmYears`).
- A tip "Achievement: <name>" when one of Myriad Races is achieved.

## What they give

The player only, while achieved and on in the save (`AchievementHelper.Active`), as much as its level:

- A special stat of Taoist's battle pipeline (`PER_LEVEL` x the level, as the achievements of Taoist: SkillCD / ItemCD /
  BlockChanceMax / EvadeChanceMax 1, EvadeChance / SCritChance / SCritChanceMax 0.5, StealHp 0.3, SCritDamage 0.05,
  Nullify 0.34 in whole charges, at least 1), added to the provider of the races (`RaceEvent.TaoistStatOf`, source
  `MyriadRaces.race`). The key in `AchievementDef.Stats` is `mr.t.<stat>`, never the bare name: Taoist applies the bare
  names of the achievements it turns on itself. Without Taoist these give nothing.
- `mr.intim`: 2 % a level of the player's own rate of intimacy (`RaceEvent.SocialBonus`).

Taoist asks the stats again (`InvalidateStats`) every month and when one is achieved. Taoist counts every achievement
turned on in its new-save cost (the P of its score), those of Myriad Races included.
