# Myriad Races - Race relations across the worlds

Phase 2. Every world counts the relations of its races once a game year (`RaceEvent.CountRelations`, -100..100 per
pair). The website (`FPage`, page `/tol/relations`) gathers the worlds of the players and keeps, per pair,
the **median** of the worlds; every world then follows it:

- **A new save** starts at the website's relations (once, `WebStarted`).
- **An older save** is pulled towards them a little every game month: at most `WebPullPerMonth` points per pair
  (`races_configs.json`, default 1), so the world keeps its own history while drifting to the shared one.
- Only pairs of at least `WebMinWorlds` worlds (default 3) are followed: one player cannot steer every world.

## In the save

`RaceEvent.WebShifts` ("a|b" -> -200..200): the web layer, added to the counted relation and its event shift
(`RelationShifts`): `RelationOf = counted (or prior) + shift + web layer`, held in -100..100. The yearly count does not
touch it. `OwnRelationOf` is the world without the web layer: what is sent to the website (so the median is made of
the worlds' own relations, not of the pull).

## The contract

Download (no account; at most once a day: title screen, game months; kept in `relations.json` of the global cache):

`GET <ApiBase>/tol/v1/relations` → `{ "countedAt": 1797000000000, "worlds": 12, "relations": { "devil|human": { "value": -24.5, "worlds": 12 } } }`

Report (once a game year, after the count; only when the player chose to send this save and is signed in through ModLib, permission
`characters:sync`):

`POST <ApiBase>/tol/v1/relations/report {saveId, year, relations: {"a|b": -100..100}}` → `200 {ok, pairs}`.
Since 2026-12-21 `relations` also holds the **cohesion** of every race under the key of the race with itself
(`RaceConfigs.PairKey(a, a)`, e.g. `"human|human": 42.5`, -100..100, one decimal; [10-Bloodlines.md](10-Bloodlines.md)).
The website keeps its median as for the pairs and returns it in the download. The mod never follows those keys: the
cohesion stays per world (`WorldRelations.Targets` skips them). An older mod reads them too and keeps a web layer for them
that it never uses.
Errors:
`409 no_character` when the save was never synced as a character (the website takes no world it cannot tie to a
character), `400 invalid_input`, `403 banned`. One report per account (its latest world); reports older than 180 days
and banned accounts are left out. The website counts the medians in its daily job (03:00 UTC).

## In the mod

- `Object/WorldRelations.cs`: reads the answer; `Targets(minWorlds)`, `StartShifts`, `Pull` (pure, unit tests
  `WorldRelationsTests`).
- `Helper/RelationHelper.cs`: download and cache, the yearly report.
- `Mod/RaceEvent.cs`: `StartWebRelations` (new save, in `Prepare`), `PullWebRelations` (`OnMonthly`), the report in
  `OnYearly` (`ReportedRelations`: the pairs and the cohesion of every race).
