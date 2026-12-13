using ModLib.AutoTest;
using ModLib.Helper;
using ModLib.Object;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System.Collections.Generic;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-11 (RaceAchievementEvent): the achievements of Myriad Races in the shared window of ModLib. Declared (every one,
    /// their texts, the page "Myriad Races"), the conditions of the save read, a duel won and a rival spared unlock theirs,
    /// what they give reaches the player (a special stat of Taoist through the provider of the races, the rate of
    /// intimacy) and stops when turned off in the save; the window with the page of Myriad Races. The achievements, the
    /// counts and the switches of the save are put back at the end.
    /// </summary>
    public class TG11_Achievements : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-11";

        private static readonly ModWindows Windows = new ModWindows();

        private static List<AchievementDef> Mine => AchievementHelper.All().Where(x => x.ModId == RaceAchievements.MOD).ToList();

        private static string Full(string id) => RaceAchievements.FullId(id);

        /// <summary>The bonus of the stat provider of the races for the player (null: no Taoist).</summary>
        private static double? Bonus(string stat) => TaoistBridge.GetStatBonus(RaceEvent.TAOIST_SOURCE, Player.GetUnitId(), stat);

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-11", Feature = "RaceAchievementEvent", Title = "Achievements: declared, conditions, unlocked by a duel, what they give, the window" }
                .Step("declared", c =>
                {
                    var mine = Mine;
                    var specs = RaceAchievements.Specs().ToList();
                    c.AssertEqual(specs.Count, mine.Count, "every achievement of Myriad Races declared to ModLib");
                    c.Assert(mine.All(x => !string.IsNullOrEmpty(x.Name) && !x.Name.StartsWith("mr_") && !string.IsNullOrEmpty(x.Condition) && !x.Condition.StartsWith("mr_")),
                        "names and conditions are texts (not keys)");
                    c.Assert(mine.All(x => !AchievementHelper.DescribeOf(x).StartsWith("mr_")), "what each gives is a text");
                    var page = AchievementWindow.PageName(RaceAchievements.MOD, AchievementHelper.All());
                    c.AssertEqual(GameTool.LS(RaceAchievements.GroupText(RaceAchievements.RACE)), page, "the page of the mod named by its race group");
                    c.Info($"{mine.Count} achievements, {mine.Count(x => AchievementHelper.IsUnlocked(x.Id))} achieved; e.g. {mine[0].Name}: {mine[0].Condition} ({AchievementHelper.DescribeOf(mine[0])})");
                    // the state before the test, put back at the end
                    c.Bag["unlocked"] = mine.Where(x => AchievementHelper.IsUnlocked(x.Id)).Select(x => x.Id).ToList();
                    c.Bag["off"] = mine.Where(x => AchievementHelper.IsOff(x.Id)).Select(x => x.Id).ToList();
                    c.Bag["duels"] = RaceAchievementEvent.Instance?.DuelsWon ?? 0;
                    c.Bag["calm"] = RaceAchievementEvent.Instance?.CalmYears ?? 0;
                    foreach (var d in mine)
                    {
                        AchievementHelper.Lock(d.Id);
                        AchievementHelper.SetOff(d.Id, false);
                    }
                })
                .Step("conditions of the save", c =>
                {
                    var race = RaceEvent.GetRaceId(Player);
                    if (race != null)
                        c.AssertEqual(Player.GetGradeLvl() >= RaceAchievements.RACE_GRADE, RaceAchievementEvent.Met("race_" + race), $"race_{race}: realm {Player.GetGradeLvl()} against {RaceAchievements.RACE_GRADE}");
                    c.Assert(RaceAchievements.RACES.Where(r => r != race).All(r => !RaceAchievementEvent.Met("race_" + r)), "the race achievements of the other races not met");
                    c.Assert(!RaceAchievementEvent.Met("race_all"), "race_all not met (none of the races achieved)");
                    var ev = RaceAchievementEvent.Instance;
                    if (!c.Assert(ev != null, "the event of the achievements is loaded")) return;
                    ev.CalmYears = RaceAchievements.CALM_YEARS - 1;
                    c.Assert(!RaceAchievementEvent.Met("sect_calm"), $"{RaceAchievements.CALM_YEARS - 1} calm years: not yet");
                    ev.CalmYears = RaceAchievements.CALM_YEARS;
                    c.Assert(RaceAchievementEvent.Met("sect_calm"), $"{RaceAchievements.CALM_YEARS} calm years: met");
                    ev.DuelsWon = RaceAchievements.DUELS - 1;
                    c.Assert(!RaceAchievementEvent.Met("duel_ten"), $"{RaceAchievements.DUELS - 1} duels: not yet");
                    var races = RaceAchievementEvent.SectRaces(out var tension);
                    c.Info($"the player's sect: {races} races, tension {tension:0.#}; sect_master {RaceAchievementEvent.Met("sect_master")}, town_kin {RaceAchievementEvent.Met("town_kin")}, alliance {RaceAchievementEvent.Met("alliance")}");
                })
                .Step("a duel won, a rival spared", c =>
                {
                    var npc = ModMain.Store.WUnits.FirstOrDefault(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) != null);
                    if (!c.Assert(npc != null, "an NPC with a race")) return;
                    var before = Bonus("SCritChance");
                    c.Bag["scrit"] = before;
                    RaceAchievementEvent.DuelWon(npc, true, true);
                    c.Assert(AchievementHelper.IsUnlocked(Full("duel_first")), "duel_first achieved");
                    c.Assert(AchievementHelper.IsUnlocked(Full("duel_death")), "duel_death achieved (to the death)");
                    c.Assert(AchievementHelper.IsUnlocked(Full("ambush_won")), "ambush_won achieved (an ambush)");
                    c.Assert(AchievementHelper.IsUnlocked(Full("duel_ten")), $"duel_ten achieved: the {RaceAchievements.DUELS}th duel won (checked at once)");
                    c.AssertEqual(RaceAchievements.DUELS, RaceAchievementEvent.Instance.DuelsWon, "the duels won counted");
                    RaceAchievementEvent.Spared();
                    c.Assert(AchievementHelper.IsUnlocked(Full("duel_spare")), "duel_spare achieved");
                    c.Assert(AchievementHelper.RecordOf(Full("duel_first"))?.Player == Player.GetName(), "the record names the player");
                })
                .Step("what they give", c =>
                {
                    // SCritChance: duel_first (level 2) + duel_ten (level 5) = 0.5 x 7
                    var expected = RaceAchievements.ValueOf("SCritChance", 2) + RaceAchievements.ValueOf("SCritChance", 5);
                    c.AssertEqual(expected, RaceAchievementEvent.TaoistStat(Player.GetUnitId(), "SCritChance"), "the special stat the achievements give the player");
                    c.AssertEqual(0d, RaceAchievementEvent.TaoistStat("not-the-player", "SCritChance"), "nothing for another unit");
                    c.AssertEqual(RaceAchievements.ValueOf("intim", 2), RaceAchievementEvent.IntimPct(), "the rate of intimacy (duel_spare)");
                    var before = (double?)c.Bag["scrit"];
                    var now = Bonus("SCritChance");
                    if (before == null || now == null) c.Info("no Taoist: the special stats are not computed here");
                    else c.Assert(System.Math.Abs(now.Value - before.Value - expected) < 0.001, $"Taoist sees it through the provider of the races ({before:0.##} -> {now:0.##})");
                    AchievementHelper.SetOff(Full("duel_ten"), true);
                    AchievementHelper.SetOff(Full("duel_spare"), true);
                    c.AssertEqual(RaceAchievements.ValueOf("SCritChance", 2), RaceAchievementEvent.TaoistStat(Player.GetUnitId(), "SCritChance"), "duel_ten turned off in the save: its stat gone");
                    c.AssertEqual(0d, RaceAchievementEvent.IntimPct(), "duel_spare turned off: no intimacy");
                })
                .Step("window", c =>
                {
                    var all = AchievementHelper.All();
                    var page = AchievementWindow.Pages(all).IndexOf(RaceAchievements.MOD);
                    if (!c.Assert(page >= 0, "a page for Myriad Races")) return;
                    Windows.Open1(() => AchievementWindow.Create(false, null, null, page));
                }, 1500)
                .Step("window shown", c =>
                {
                    c.Assert(g.ui.HasUI(UIType.TextInfoLong) && AchievementWindow.Window != null, "the achievements window");
                    c.AssertEqual(Mine.Count, AchievementWindow.Total, "the page of Myriad Races: every card");
                    c.Snap("achievements");
                }, 1000)
                // closed in a step of its own: the picture is taken at the end of the frame
                .Step("window closed", c => Windows.CloseMine(true))
                .Step("restore", c =>
                {
                    var unlocked = c.Bag.TryGetValue("unlocked", out var u) ? (List<string>)u : new List<string>();
                    var off = c.Bag.TryGetValue("off", out var o) ? (List<string>)o : new List<string>();
                    foreach (var d in Mine)
                    {
                        if (!unlocked.Contains(d.Id)) AchievementHelper.Lock(d.Id);
                        AchievementHelper.SetOff(d.Id, off.Contains(d.Id));
                    }
                    var ev = RaceAchievementEvent.Instance;
                    if (ev != null)
                    {
                        ev.DuelsWon = c.Bag.TryGetValue("duels", out var dw) ? (int)dw : 0;
                        ev.CalmYears = c.Bag.TryGetValue("calm", out var cy) ? (int)cy : 0;
                    }
                    RaceAchievementEvent.Refresh();
                    c.Info($"{Mine.Count(x => AchievementHelper.IsUnlocked(x.Id))} achieved as before the test");
                });
        }
    }
}
