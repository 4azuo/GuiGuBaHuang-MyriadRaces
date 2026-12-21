# Bloodlines, essences, inheritance, race fortune, cohesion, elders

How each race grows (section 5 of [00-Ideas.md](00-Ideas.md); made 2026-12-14). Everything is in the game, for the
player and the NPCs; the numbers are in `ModConf/bloodline_configs.json` (`Object/RaceBloodline.cs`, no game types: the
unit tests `RaceBloodlineTests` read it).

- Code: `Mod/RaceBloodlineEvent.cs` (`MR_RaceBloodlineEvent`: the bloodline of every unit, the essences, the devouring,
  the impurity, the inheritance, the bloodline window), `Mod/RaceFortuneEvent.cs` (`MR_RaceFortuneEvent`: the fortune of
  the races; `RaceFortuneEvent.Cohesion.cs`: the cohesion and the council of elders; `RaceFortuneEvent.Affairs.cs`: the Race
  affairs window). The cohesion: `Object/RaceCohesion.cs` (`Cohesion` of `bloodline_configs.json`). What they give goes through the race: `RaceEvent.RaceStatOf` (special stats of Taoist), `RaceEvent.ResistsOf`
  (resistances to the statuses of Dao of Creation), `RaceEvent.ApplyRace` (lifespan), `RaceEvent.SocialBonus` (intimacy).
- Items: `blood_itemProps.json` (the blood essence of each race, ids `384955301`..`384955306`).
- Texts: `bloodline_localText.json` (`mr_blood_*`, ids `-1300007000`..`-1300007999`), `cohesion_localText.json`
  (`mr_coh_*`, ids `-1300009000`..`-1300009999`) and their locales.
- Tests: unit tests `RaceBloodlineTests`, `RaceCohesionTests`; autotests TG-12, TG-13.

## Bloodline (血脉)

Every unit of a race has a bloodline of its own race: a level 0..9 from points (`LevelPoints`: 100, 250, 450, 700, 1000,
1400, 1900, 2500, 3200).

| Points from | How much |
|---|---|
| A new realm | `RealmPoints` (20) x the realm (realms 1..10 together: 1100 = level 5) |
| An awakening (every year, realm 2 and up) | `AwakenPoints` (80), chance `AwakenChance` (6 %) x realm / 10 |
| An ancestral return (返祖, an awakening by chance `AncestralChance` 5 %) | `AncestralTimes` (4) x the points of an awakening |
| An essence of the own race devoured (purity) | `SameRacePoints` (60) |
| An inheritance of an elder of the race | `InheritPoints` (150) |

A level adds `StatPerLevel` (5 %) of the **strengths of the own race** (its special stats of Taoist and its resistances
to the statuses of Dao of Creation: +45 % at level 9) and `LifePerLevel` (0.5 %) x level of the lifespan of every realm
reached (any race). The weaknesses of the race do not grow. The levels 3, 6 and 9 are **awakenings**: a tip, an entry
`bloodline` in the journal of the website (`<race>|<level>`), the achievements `bl_awaken`, `bl_six`, `bl_pure`.

The NPCs get their points every year (realms, awakenings); the player's realms count every month. The dead keep no
bloodline (taken out of the save every year).

## Traits of the bloodline (血脉天赋)

A level of the bloodline may open a **trait** of the race (`Traits` of `bloodline_configs.json`: `Id`, `Race`, `Level`,
`TaoistStats` as in `races_configs.json`, `StatusResist` (%), `IntimRate` (% of the rate of intimacy)). A trait is for
the own race only (never from a foreign blood), for the player and the NPCs, not scaled by the level (the options
`StatScale`, `ResistScale`, `SocialScale` do scale it). Opened: a tip with its name and what it gives
(`mr_blood_trait_open`); the bloodline window lists the traits of the race, the open ones in color, the others with the
level that opens them. Texts: `mr_blood_trait_<Id>` (name), `mr_blood_trait_<Id>_desc`.

Three a race, at the awakenings (levels 3, 6, 9):

| Race | Level 3 | Level 6 | Level 9 |
|---|---|---|---|
| Human | Broad Learning: SkillDamage +3 | Harmony of Men: intimacy +10 % | Heart of Myriad Ways: SkillCD 3, every status RES 10 % |
| Demon Beast | Iron Hide: BlockDmg 0.2 x base | Wild Vigor: RHp 0.3 x base | Body of a Demon King: Stun, Knockback, Weaken RES 20 % |
| Devil | Bloodthirst: StealHp 0.2 x base | Devil Heart: SCritDamage 0.2 x base | Heavenly Devil: SCritChanceMax 0.3 x base, Seal RES 25 % |
| Spirit | Spirit Spring: RMp 0.3 x base | Spirit Ward: Manashield 0.15 x base | One with Heaven: SkillCD 3, Blind RES 25 %, Paralyze RES 10 % |
| Dragon | Dragon Scales: BlockChanceMax 0.2 x base | Dragon Might: SkillDamage +5 | True Dragon: Nullify +1, Burn RES 20 % |
| Ghost | Shade Body: EvadeChance 0.15 x base | Soul Siphon: StealMp 0.3 x base | Ghost King: SCritChance 0.2 x base, Chill, Freeze RES 20 % |

## Devouring blood essence (吞噬精血)

The only way to take what another race can do (5.1 of the ideas).

1. **Essences**: a unit of a race killed by the player in a battle that counts (not a spar) leaves essences of its race in
   the player's bag: chance `DropChance` (15 %) + `DropPerGrade` (5 %) x its realm, `1 + realm / DropCountGrades` (4) of
   them. **Monsters and bosses** leave essences too (not the human-like monsters of MonstType NPC): a common or elite
   monster killed by the player, a boss whoever deals the last blow (the player in the battle); chance `MonsterChance` by
   MonstType (Common 2 %, Elite 10 %, BOSS 60 %) + `MonsterPerGrade` (1 %) x its realm; one essence, a boss `BossCount` (2) plus
   realm / `DropCountGrades`. Of the race of the battle's dungeon (`DungeonRaces`: DungeonBase id), else of the boss
   (`BossRaces`: BattleUnitAttr id), else `MonsterRace` (Demon Beast: the beasts). An essence is an item (sold for 1000 spirit stones, worth 2000; not dropped by the game itself).
2. **Devouring** (the bloodline window): an essence of another race adds **foreign blood** of that race: `DevourPoints` (40)
   / (1 + its points / `DevourHalf` 300), at most `ForeignCapPerGrade` (70) x the realm of the devourer.
3. **Tiers** (`ForeignTiers` 100 / 300 / 600 points): tier 1..3 gives 15 / 30 / 50 % (`ForeignShares`) of the
   **strengths** of that race (its special stats of Taoist, its resistances), never its weaknesses. Tier 3: `bl_foreign`.
4. **Impurity** (`ImpurityPer` 12 a devour, x (1 + |relation| / 100) when the two races are hostile, / the tolerance of the
   devourer's race: Devil 2, Demon Beast 1.3, Ghost 1.2, Human 1, Dragon 0.8, Spirit 0.6). From `ImpurityMax` (100) the
   foreign blood **strikes back** (反噬) every month: `BacklashHealth` (5 %) of the max health (never below 1 health), a
   heart demon told. It fades by `ImpurityDecay` (1.5) a month; the player cleanses `CleanseAmount` (25) for
   `CleansePrice` (300) x realm spirit stones in the window.
5. **Own race**: an essence of one's own race purifies the bloodline (points, no impurity).
6. **World**: a devour lowers the relation of the two races by `DevourRelation` (1). Every year an NPC of realm 3 and up
   may devour an essence of a race hostile to its own (`NpcDevourChance` 2 %, Devil 8 %, Demon Beast 4 %).

## Inheritance (传承)

Every year (`InheritChance` 12 %) an elder of the player's race (an NPC `InheritGrades` (1) realm above or more, never met,
no hatred to the player) offers an inheritance once the map is idle: accepted, `InheritPoints` (150) of the bloodline and
a copy of one of the elder's forged martial arts of Dao of Creation in the bag (DocApi `ArtsOf`, `GiveCopy`; an elder
without one gives the points only). Each elder offers once. `bl_inherit`.

The race manuals of the ideas ("manuals only that race can study") are these copies: Myriad Races gives no art of its
own (the players and the NPCs forge theirs).

## Race fortune (族运)

Points of each race in a world (`RaceFortuneEvent.Fortune`), every year: `x (1 - FortuneDecay)` (0.2) `+ FortuneGain`
(200) `x the strength of the race` (its share of the influence of the living units x the number of races: 1 = an average
race) `+ FortuneClash` (3) a clash won by its NPCs `+ FortunePlayer` (30) a realm reached by the player of that race. An
average race settles at 1000 (tier 3); a new world starts settled. Tiers 1..5 (`FortuneTiers` 300, 600, 900, 1300, 1800)
give **every member** of the race `FortuneStats` a tier (SCritChance 0.2, EvadeChance 0.2) and `FortuneIntim` (1 %) of the
rate of intimacy a tier. Tier 5 of the player's race: `fortune_top`. The fortune is sent with the character code (the
seasons of the factions are counted from it on the website).

The tier counts the fortune **x the factor of the cohesion** of the race (below): `1 + cohesion / 100 x FortuneScale`
(0.3), from x0.7 in a civil war to x1.3 when united (`RaceFortuneEvent.EffectiveFortuneOf`, `TierOf`).

## Cohesion (内聚)

The race against itself (the diagonal of the relations: Human x Human...), from -100 (civil war) to 100 (united); made
2026-12-21. Kept per world (`RaceFortuneEvent.Cohesion`), never pulled towards the other worlds. Its labels: below -50
civil war, below 0 divided, below 50 stable, else united (`Labels`).

- **Drops:**
  - a kinslaying, once per death (`RaceFortuneEvent.Kinslaying`): `Kill` (-4) when an NPC kills a member of its race,
    `PlayerKill` (-8) when the player does (a tip).
    - Seen in the battles (`OnBattleUnitDie`), in the duels of the player (`RaceSocietyEvent.Killed`), in the systems
      of Taoist (TaoistApi 8 `killed`: clan brawls and wars, clan elders, hunts of traitors and of the wanted) and in the
      world outside a battle of the player (`Mod/RaceCohesionPatches.cs`, Harmony: `UnitActionRoleDie.OnCreate`, a death
      in the world and the unit blamed for it, `blamUnit` else `toUnit`; `UnitActionRoleKill.NPCToNPCAction`, an NPC
      killing another; cause `mr_coh_c_world`). ModLib has no event for the deaths in the world.
    - The NPC killer becomes a **kinslayer**, remembered `KinslayerYears` (10) while alive. A kinslayer killed is no
      kinslaying.
  - the endings of the storylines of Taoist that pit the race against itself (TaoistApi 8 `change`, its cause keys
    `race_cause_*`): a clan brawl -3 (-5 with a death), a clan war -8, an elder turning traitor -3.
- **Recovers:**
  - every year it drifts `Drift` (15 %) of the way to its baseline: `Base` (20) `+ KinWeight` (0.5) `x` how much more the
    members of the race like each other than the units of the world do (`RaceEvent.Kin`, counted with the relations);
  - `ClashWon` (+0.5) a clash won by its NPCs against another race;
  - the actions of an elder (below).
- **Effects:**
  - the tier of the fortune (above), so what every member gets from it;
  - below 0 the race is born less: its chance among the new cultivators x `1 + cohesion / 100 x BirthScale` (0.5), x0.5 in
    a full civil war (`RaceEvent.Ensure`, `RaceConfigs.Pick`).
- **Log:** what moved it (year, month, cause, who, delta), `LogSize` (30) lines a race.
- **Website:** the cohesion of every race is reported with the relations, under the key of the race with itself
  ([07-Race-Relations.md](07-Race-Relations.md)).

## Council of elders (族老)

Every year (`RaceFortuneEvent.CountCouncil`) each race has a council of `Seats` (5): its strongest living members by realm,
then bloodline level, then fame.

- The player sits on it when they rank so. The other way: bloodline level `ElderBloodline` (6) and `ElderContribution`
  (60) for the race (`FortunePlayer` 30 a realm reached, `ContributionClash` 3 a member of another race killed in a
  battle); they then take the last seat.
- A tip when the player gains or loses a seat (`PlayerSeat`).

An elder sees a **Race affairs** button in the bloodline window. The window (`RaceFortuneEvent.Affairs.cs`):

- left: the cohesion (a bar, its label, a year ago, what it does to the fortune and the births), the **Mediate** button;
  the council (the player marked);
- right: what moved it (the last 10 lines); the kinslayers of the race with two buttons:
  - **Expel**: it loses `ExpelReputation` (50) fame, the cohesion `+Expel` (4);
  - **Hunt**: a real duel (that of the sects); won (dead or yielded), the cohesion `+Hunt` (10).
- **Mediate**: `MediatePrice` (1500) spirit stones x the realm of the player, `+MediateGain` (8), once in `MediateMonths`
  (12).

Non-elders see the bloodline window as before. In the offline vote of the policies an elder weighs `ElderWeight` (3)
votes ([06-Policies.md](06-Policies.md)).

## The bloodline window

A **Bloodline** button in the player's character window (on the bottom edge of its scroll, at the right, left of the
"Connect" button of the website) opens the bloodline window (`Mod/RaceBloodlineEvent.Window.cs`, a UICustom1 drawn with
ModLib's `UIPanelHelper`):

- left: the level of the bloodline (a pip a level, the awakenings 3, 6, 9 framed in red), a bar of the points to the next
  level, the share of the strengths of the race, the next awakening; the impurity (a bar, red at the backlash; how much it
  fades; the Cleanse button with its price); the fortune of the race (a pip a tier) and the faction of the website;
- right: the foreign blood (a bar a race: its tier and the share of its strengths); the blood essences in the bag (a card
  each: the game's icon of the item, its count, "own race" marked, a Devour button).

Every action (devour, cleanse) draws the window again.

## Website

- Character code (`MR1:`, [04-Website-Sync.md](04-Website-Sync.md)): `Bloodline` (level, points, foreign tiers, impurity,
  devoured, inheritances), `Fortune` (the tier of every race), `Arts` (the forged arts), `Achievements` (unlocked).
- Journal: `bloodline` entries (the awakenings).
- Phase 3: the faction of the character comes back in the answer of a sync (`faction`), shown in the windows, `faction`.
