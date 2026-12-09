using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-03 (RaceEvent): every NPC has a race and its destiny; the choice window of the player (a race page, back to the
    /// list, choose) gives the race once and never changes it; the relations of the races are counted.
    /// </summary>
    public class TG03_Races : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-03";

        /// <summary>Opens the queued drama and clicks one of its options (true when clicked).</summary>
        private static bool Click(string label)
        {
            DramaHelper.OpenQueuedNow();
            return DramaHelper.ChooseDramaOption(label);
        }

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-03", Feature = "RaceEvent", Title = "Races of the NPCs and of the player, relations of the races" }
                .Step("npcs", c =>
                {
                    var conf = RaceEvent.Conf;
                    c.AssertEqual(6, conf.Races.Count, "the 6 races of races_configs.json");
                    var npcs = ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer()).ToList();
                    var without = npcs.Where(x => RaceEvent.GetRaceId(x) == null).Select(x => x.GetName()).ToList();
                    c.Assert(without.Count == 0, $"every NPC has a race ({npcs.Count} NPCs; without: {string.Join(", ", without.Take(5))})");
                    var wrong = npcs.Take(60).Where(x =>
                    {
                        var race = RaceEvent.GetRace(x);
                        return race == null || x.GetLuck(race.Destiny) == null || conf.Races.Any(o => o.Id != race.Id && x.GetLuck(o.Destiny) != null);
                    }).Select(x => x.GetName()).ToList();
                    c.Assert(wrong.Count == 0, $"the NPCs have the destiny of their race and no other race destiny (60 checked; wrong: {string.Join(", ", wrong.Take(5))})");
                    c.Info("races of the NPCs: " + string.Join(", ", npcs.GroupBy(RaceEvent.GetRaceId).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
                })
                .Step("lifespan and social traits", c =>
                {
                    var npcs = ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRace(x) != null).ToList();
                    c.Info("lifespan of the realms (months): " + string.Join(", ", RaceEvent.LifeByGrade.Skip(1).Take(10)));
                    var wrong = npcs.Where(x =>
                    {
                        var want = RaceConfigs.LifeBonus(RaceEvent.GetRace(x), RaceEvent.LifeByGrade, x.GetGradeLvl());
                        var given = RaceEvent.Instance.LifeGiven.TryGetValue(x.GetUnitId(), out var v) ? v : 0;
                        // a race that takes lifespan stops at MinLifeLeft months left
                        var left = x.GetProperty<int>(UnitPropertyEnum.Life) - x.GetProperty<int>(UnitPropertyEnum.Age);
                        return want != given && !(given > want && left <= RaceEvent.Conf.MinLifeLeft);
                    }).Select(x => x.GetName()).ToList();
                    c.Assert(wrong.Count == 0, $"every NPC has the lifespan of its race and realm ({npcs.Count} NPCs; wrong: {string.Join(", ", wrong.Take(5))})");
                    var ghosts = npcs.Where(x => RaceEvent.GetRaceId(x) == "ghost").ToList();
                    var lefts = ghosts.Select(x => (x.GetProperty<int>(UnitPropertyEnum.Life) - x.GetProperty<int>(UnitPropertyEnum.Age)) / 12).OrderBy(x => x).ToList();
                    c.Info($"ghosts: {ghosts.Count}, years left min {lefts.FirstOrDefault()} / median {(lefts.Count > 0 ? lefts[lefts.Count / 2] : 0)}; lifespan held at {RaceEvent.Conf.MinLifeLeft} months left since the load: {RaceEvent.LifeHeld}; by realm: "
                        + string.Join(", ", ghosts.GroupBy(x => x.GetGradeLvl()).OrderBy(gr => gr.Key).Select(gr => $"{gr.Key}: {gr.Count()}")));
                    c.Assert(ghosts.All(x => x.GetProperty<int>(UnitPropertyEnum.Life) - x.GetProperty<int>(UnitPropertyEnum.Age) > 0), "no ghost is left without lifespan by its race");
                    var dragon = npcs.Where(x => RaceEvent.GetRaceId(x) == "dragon").OrderByDescending(x => x.GetGradeLvl()).FirstOrDefault();
                    if (dragon != null)
                        c.Info($"dragon {dragon.GetName()}, realm {dragon.GetGradeLvl()}: +{(RaceEvent.Instance.LifeGiven.TryGetValue(dragon.GetUnitId(), out var lg) ? lg : 0)} months, lifespan {dragon.GetProperty<int>(UnitPropertyEnum.Life) / 12} years");
                    foreach (var race in RaceEvent.Conf.Races.Where(x => x.StatusResist != null && x.StatusResist.Count > 0))
                    {
                        var w = npcs.FirstOrDefault(x => RaceEvent.GetRaceId(x) == race.Id);
                        if (w == null) continue;
                        var got = race.StatusResist.ToDictionary(s => s.Key, s => DocBridge.Call<int>("GetStatusResist", DocBridge.RESIST_SOURCE, w.GetUnitId(), s.Key));
                        c.Assert(race.StatusResist.All(s => got[s.Key] == s.Value), $"{race.Id} {w.GetName()}: resistances of the race (its source) in Dao of Creation {string.Join(", ", got.Select(s => $"{s.Key} {s.Value}"))}");
                    }
                    if (TaoistBridge.ApiVersion < 1) c.Info("Taoist without its TaoistApi: no special stats of the races");
                    else foreach (var race in RaceEvent.Conf.Races)
                    {
                        var w = npcs.FirstOrDefault(x => RaceEvent.GetRaceId(x) == race.Id);
                        if (w == null) continue;
                        // the part of the race: Taoist adds its own sources (constitutions, body refining...) to GetStatBonus
                        var got = race.TaoistStats.ToDictionary(s => s.Key, s => RaceEvent.TaoistStatOf(w.GetUnitId(), s.Key));
                        var total = race.TaoistStats.ToDictionary(s => s.Key, s => TaoistBridge.GetStatBonus(w.GetUnitId(), s.Key));
                        var want = race.TaoistStats.ToDictionary(s => s.Key, s => RaceConfigs.TaoistValue(s.Value, s.Value.Base != 0d ? TaoistBridge.GetStatBase(w.GetUnitId(), s.Key) : 0d, w.GetGradeLvl()));
                        c.Assert(want.All(s => System.Math.Abs(got[s.Key] - s.Value) < 1e-6), $"{race.Id} {w.GetName()} (realm {w.GetGradeLvl()}): special stats of the race {string.Join(", ", got.Select(s => $"{s.Key} {s.Value:0.##}"))}; every source in Taoist: {string.Join(", ", total.Select(s => $"{s.Key} {s.Value:0.##}"))}");
                        var inTaoist = race.TaoistStats.ToDictionary(s => s.Key, s => TaoistBridge.GetStatBonus(RaceEvent.TAOIST_SOURCE, w.GetUnitId(), s.Key));
                        if (inTaoist.Values.Any(x => x == null)) c.Info("Taoist without GetStatBonus(source, ...): the part of the races not read back");
                        else c.Assert(got.All(s => System.Math.Abs(inTaoist[s.Key].Value - s.Value) < 1e-6), $"{race.Id}: Taoist counts the values of the race (source {RaceEvent.TAOIST_SOURCE})");
                    }
                    foreach (var (race, intim) in new[] { ("human", true), ("devil", false) })
                    {
                        var w = npcs.FirstOrDefault(x => RaceEvent.GetRaceId(x) == race);
                        if (w == null) continue;
                        var d = w.GetDynProperty(intim ? UnitDynPropertyEnum.IntimRate : UnitDynPropertyEnum.HateRate);
                        c.Info($"{race} {w.GetName()}: {(intim ? "intimacy" : "hatred")} rate {d.baseValue} -> {d.value}");
                        var pct = intim ? RaceEvent.Conf.Get(race).IntimRate : RaceEvent.Conf.Get(race).HateRate;
                        c.AssertEqual((int)System.Math.Round(d.baseValue * (1 + pct / 100d)), d.value, $"{race}: the rate of {(intim ? "intimacy" : "hatred")} raised once by {pct}%");
                    }
                })
                .Step("percent bases of a destiny", c =>
                {
                    // the bases in % of the race destiny (basWpAll_0_8): the blade basis of a demon beast with and without it
                    var w = ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) == "demon")
                        .OrderByDescending(x => System.Math.Min(x.GetDynProperty(UnitDynPropertyEnum.BasisBlade).value, x.GetDynProperty(UnitDynPropertyEnum.BasisFire).value)).FirstOrDefault();
                    if (w == null) { c.Info("no demon beast NPC"); return; }
                    var destiny = RaceEvent.Conf.Get("demon").Destiny;
                    var with = w.GetDynProperty(UnitDynPropertyEnum.BasisBlade).value;
                    var spiritWith = w.GetDynProperty(UnitDynPropertyEnum.BasisFire).value;
                    w.DelLuck(destiny);
                    var without = w.GetDynProperty(UnitDynPropertyEnum.BasisBlade).value;
                    var spiritWithout = w.GetDynProperty(UnitDynPropertyEnum.BasisFire).value;
                    w.AddLuck(destiny);
                    c.Info($"demon {w.GetName()}: blade basis {without} -> {with}, fire basis {spiritWithout} -> {spiritWith}");
                    c.Assert(with > without && spiritWith < spiritWithout, "the race destiny raises the martial bases and lowers the spirit bases in %");
                    c.Assert(w.GetLuck(destiny) != null, "the destiny given back");
                })
                .Step("ask the player", c =>
                {
                    // the race of the player before the test, given back at the end
                    c.Bag["race"] = RaceEvent.GetRaceId(Player);
                    var race = RaceEvent.GetRace(Player);
                    if (race != null) Player.DelLuck(race.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    c.Assert(RaceEvent.GetRaceId(Player) == null, "the player has no race (test)");
                    RaceEvent.AskPlayer();
                    c.Assert(RaceEvent.Choosing, "the choice window is asked for");
                })
                // one step for the whole way through the window: the runner closes the open dramas between two steps
                .Wait("dragons, back, demon beasts, choose, continue", c =>
                {
                    var labels = new[] { RaceEvent.RaceName("dragon"), GameTool.LS("mr_race_back"), RaceEvent.RaceName("demon"), LocalTextHelper.LSF("mr_race_confirm", RaceEvent.RaceName("demon")), GameTool.LS("mr_race_ok") };
                    var stage = c.Bag.TryGetValue("stage", out var s) ? (int)s : 0;
                    DramaHelper.OpenQueuedNow();
                    var text = DramaHelper.GetDramaText() ?? string.Empty;
                    // the page of the dragons read once its text is there (it may still be empty right after it opened)
                    if (stage == 1 && !System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty).Contains(GameTool.LS(RaceEvent.RaceText("dragon", "_tips"))))
                        return false;
                    if (stage < labels.Length && Click(labels[stage]))
                    {
                        // the drama writes its text letter by letter: the letters not shown yet are in <color> tags
                        if (stage == 1) c.Bag["dragonPage"] = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty);
                        if (stage == 1) c.Bag["chosenOnPage"] = RaceEvent.GetRaceId(Player);
                        c.Bag["stage"] = ++stage;
                    }
                    return stage >= labels.Length;
                }, 30000)
                .Step("chosen", c =>
                {
                    var page = c.Bag.TryGetValue("dragonPage", out var p) ? p as string : null;
                    c.Assert(page != null && page.Contains(GameTool.LS(RaceEvent.RaceText("dragon", "_tips"))), $"the page of the dragons shows their strengths and weaknesses: {page}");
                    c.Assert(c.Bag.TryGetValue("chosenOnPage", out var b) && b == null, "nothing chosen on a race page before the confirmation");
                    c.AssertEqual("demon", RaceEvent.GetRaceId(Player), "the player is a demon beast");
                    c.Assert(Player.GetLuck(RaceEvent.Conf.Get("demon").Destiny) != null, "the destiny of the demon beasts");
                    c.Assert(!RaceEvent.Choosing, "the choice window is done");
                    RaceEvent.Choose("devil");
                    c.AssertEqual("demon", RaceEvent.GetRaceId(Player), "the race is never changed");
                    c.Assert(Player.GetLuck(RaceEvent.Conf.Get("devil").Destiny) == null, "no destiny of another race");
                })
                .Step("relations", c =>
                {
                    RaceEvent.Instance.CountRelations();
                    var rel = RaceEvent.Instance.Relations;
                    c.AssertEqual(15, rel.Count, "a relation for each pair of the 6 races");
                    c.Assert(rel.Values.All(v => v >= -100f && v <= 100f), "relations within -100..100");
                    c.Info("relations: " + string.Join(", ", rel.Select(x => $"{x.Key} {x.Value}")));
                })
                .Step("restore", c =>
                {
                    DramaHelper.DismissDramas();
                    foreach (var r in RaceEvent.Conf.Races) if (Player.GetLuck(r.Destiny) != null) Player.DelLuck(r.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    var before = c.Bag["race"] as string;
                    if (before != null) RaceEvent.SetRace(Player, before);
                    c.AssertEqual(before, RaceEvent.GetRaceId(Player), "the race of the player before the test");
                });
        }
    }
}
