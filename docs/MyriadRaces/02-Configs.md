# Myriad Races - Configs

Files of `3849553033/ModProject/ModConf/` (copied into `debug/Mod_tzPClH/ModConf/` by the build). Templates of the game
config types: `GuiGuBaHuang-ModLib/3385996759/SampleConfs`; a config of the game is named `<feature>_<original>.json`.

| File | What |
|---|---|
| `mod_configs.json` | settings of the mod (= `Object/ModStts.cs`; sections and keys checked by the unit tests): `BaseConfigs.VerboseLog` (more lines in the log), `Races`, `Website` (the options of `mr_options.json` below) |
| `_EventOrderIndex.json` | order of every event (`MR_` cache ids; checked by the unit tests) |
| `crash_reports.json` | error reports of ModLib (`Endpoint` `https://fpage.site/api/public/crash` of the website, no BugSplat database since ModLib 2.4.8 `fc0c4ca`; name of the mod, log lines) |
| `ui_localText.json` | texts of the title screen (`mr_ui_*`: warnings for ModLib, Dao of Creation, Taoist; ids `-1300000000`..`-1300000999`) |
| `mr_options.json` + `options_localText.json` (`mr_opt_*`, ids `-1300002000`..`-1300002999`) | the options of the player shown by Taoist S&M Configs (ModLib `ModOptionsHelper`): `Races.*` of `mod_configs.json` / `Object/ModStts.cs` - `AskPlayer` (choice window or a random race), `Chance<Race>` (weights of the new NPCs, over `NpcChance`), `StatScale` / `ResistScale` / `LifeScale` / `SocialScale` (x the special stats of Taoist, the resistances, the lifespan of the realms, the rates of intimacy / hatred), `RelationWeight` (over `Relations.PriorWeight`); `Website.YearlySync` (off: the character sent once a game year, silently; turned on, the account linked in the browser when not linked yet), `Website.UsePolicies` (on: the policies of the website applied at each world load); values in `options.json` of the global cache folder; `Levels` of `SocialScale` (ModLib 2.4.8): the Level 0 .. 10 buttons of the S&M Configs of Taoist set it from 0.8 to 2 (Level 2 = 1, the default) |
| `society_configs.json` + `society_localText.json` (`mr_soc_*`, `mr_duel_*`, ids `-1300003000`..`-1300003999`) | the races in the sects and the towns (`Object/RaceSociety.cs`): `ClosedShare`, `LeaveChance`, tension (`TensionGain`, `TensionCalm`, `TensionDecay` flat, `TensionFade` share of the tension a month: a sect settles at (gain - calm - decay) / `TensionFade`, `MinorityShare`, `MinorityWeight`), frictions (`Thresholds` quarrel / insult / duel / infighting / death, `FrictionRate`, intimacy lost: `QuarrelIntim`, `InsultIntim`, `DuelFriendsIntim`), duels of NPCs (`DuelWound`, `GearWeight`, `WinPower`, `AfterDeath`), mediation (`MediateTension`, `MediateCostPerMember`), the duel of the player (`ChallengeChance`, `ChallengeGrades`, `RefuseReputation`, `YieldHp`, `FightOnBase` / `FightOnProud` / `FightOnIntim`, `SpareIntim`, `SpareTension`, `YieldReputation`, `KillRaceIntim`), the towns (TaoistApi 3: `TownPriceBest` / `TownPriceWorst` x the prices at relation 100 / -100, `TownIntimBest` / `TownIntimWorst` % of the intimacy rate of the player) |
| `website_localText.json` | the website window and the sync (`mr_web_*`, ids `-1300004000`..`-1300004999`) |
| `conflict_configs.json` + `conflict_localText.json` (`mr_conf_*`, ids `-1300005000`..`-1300005999`) | the conflicts between the races (`Object/RaceConflicts.cs`, [08-Race-Conflicts.md](08-Race-Conflicts.md)): `FeudStart` / `FeudEnd` / `FeudMinYears`, `WarStart` / `WarEnd` / `WarMinYears` / `WarMaxYears` / `WarTruce`, `AllianceStart` / `AllianceEnd`, `FeudClashes` / `WarClashes`, `FeudDeath` / `WarDeath`, `ClashWound`, `ClashIntim`, `ClashGrades`, `AlliancePairs`, `AllianceIntim`, `FeudAmbush` / `WarAmbush`, `AmbushGrades`, `WarPrice` / `AlliancePrice` |
| `achievement_localText.json` (`mr_ach_*`, ids `-1300006000`..`-1300006999`) | the achievements ([09-Achievements.md](09-Achievements.md)): the groups, a name and a condition each (the race ones share theirs: the race is `{0}`), what each stat gives, the tip |
| `races_configs.json` | the races (`Object/RaceConfigs.cs`): `MinLifeLeft` (months a race that takes lifespan always leaves), id, destiny, chance for the NPCs (weights), `LifePerRealm` (% of the lifespan of each realm reached), `IntimRate` / `HateRate` (% of the unit's own rates), `StatusResist` (status of the forged arts of Dao of Creation -> %, DocApi 3), `TaoistStats` (special stat of Taoist -> `Flat` + `Base` x its base (`GetStatBase`) + `PerRealm` x the realm, `Floor`, `Min`: TaoistApi 1), `Gestation` (months a mother of the race carries a child in the births of Taoist, 1..120: TaoistApi 2); `Relations`: `Prior` of each pair (`a\|b`, -100..100), `PriorWeight`, influence of a unit ((1 + realm) ^ `GradePower` x `PostFactor` of its sect post x its reputation by `ReputationScale`, capped at `ReputationCap`), `WebPullPerMonth` / `WebMinWorlds` (the pull towards the relations across the players' worlds, [07-Race-Relations.md](07-Race-Relations.md)) |
| `race_roleCreateFeature.json` | one destiny a race (ids `384955310`, `320`... `360`, group `384955300`, permanent) |
| `race_roleEffect.json` | the stats of the races (ids `3849553x1`.. of their destiny: `<race destiny> + n`) |
| `race_localText.json` | names, stats (tips), lore of the races, texts of the choice window (`mr_race_*`, ids `-1300001000`..`-1300001999`) |

## Ids and prefixes

| What | Value |
|---|---|
| soleID / namespace | `tzPClH` / `MOD_tzPClH` |
| Event cache ids | `MR_<Name>` |
| LocalText | keys `mr_<feature>_<name>`, ids `-1300000000` and down, a block of 1000 per file (`ui_localText.json`: `-1300000000`..`-1300000999`) |
| Game config ids (destinies, effects, items...) | `384955300`.. (`3849553033` without its last digits; Dao of Creation: `384472301`..) |
| Ids of the other mods (do not use) | Dao of Creation: localText `-1200000000` and down, items `384472301`..; Taoist: localText `500030000`..; ModLib: localText `999990000`.. |
