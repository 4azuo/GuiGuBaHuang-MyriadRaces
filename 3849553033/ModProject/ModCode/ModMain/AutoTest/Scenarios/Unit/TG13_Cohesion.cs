using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-13 (RaceFortuneEvent: the cohesion of the races, 内聚, and the council of elders, 族老): a kinslaying by an NPC (the
    /// cohesion falls once, a kinslayer kept; a kinslayer killed is no kinslaying), a storyline and a kill of Taoist (TaoistApi
    /// 8), a year (the drift towards the baseline, the fortune and the births scaled), the council of every race, the actions
    /// of an elder (mediation, expelling and hunting a kinslayer), the cohesion in the yearly report to the website, the Race
    /// affairs window. The state of the races is put back at the end.
    /// </summary>
    public class TG13_Cohesion : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-13";

        private static RaceCohesion Conf => RaceBloodlineEvent.Conf.Cohesion;
        private static string Mine => RaceEvent.GetRaceId(Player);

        /// <summary>The living NPCs of the player's race, the highest realm first.</summary>
        private static List<WorldUnitBase> Kin() => ModMain.Store.WUnits
            .Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) == Mine).OrderByDescending(x => x.GetGradeLvl()).ToList();

        /// <summary>The state of the races kept by the test (what it changes).</summary>
        private class Saved
        {
            public Dictionary<string, float> Fortune, Cohesion, CohesionBefore, Contribution;
            public Dictionary<string, List<CohesionEntry>> CohesionLog;
            public Dictionary<string, Kinslayer> Kinslayers;
            public Dictionary<string, List<string>> Council;
            public Dictionary<string, int> MediatedAt;
            public string PlayerSeat;
        }

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-13", Feature = "RaceFortuneEvent", Title = "Race cohesion: kinslaying, Taoist, the yearly drift, fortune and births, the council of elders, mediation, kinslayers punished, report, window" }
                .Step("state before", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    if (!c.Assert(fe != null && RaceEvent.Instance != null, "the events are loaded")) return;
                    c.Bag["noRace"] = Mine == null;
                    if (Mine == null) RaceEvent.SetRace(Player, RaceEvent.Conf.Races[0].Id);
                    c.Bag["saved"] = JsonConvert.SerializeObject(new Saved
                    {
                        Fortune = fe.Fortune, Cohesion = fe.Cohesion, CohesionBefore = fe.CohesionBefore, Contribution = fe.Contribution,
                        CohesionLog = fe.CohesionLog, Kinslayers = fe.Kinslayers, Council = fe.Council, MediatedAt = fe.MediatedAt, PlayerSeat = fe.PlayerSeat,
                    });
                    c.Bag["money"] = Player.GetUnitMoney();
                    var kin = Kin();
                    c.Bag["kin"] = kin.Take(5).Select(x => x.GetUnitId()).ToList();
                    c.Bag["fame"] = kin.Take(5).ToDictionary(x => x.GetUnitId(), x => x.GetProperty<int>(UnitPropertyEnum.Reputation));
                    c.Info($"{Mine}: cohesion {RaceFortuneEvent.CohesionOf(Mine):0.#}, {kin.Count} NPCs of the race, seat {fe.PlayerSeat ?? "-"}");
                    fe.Cohesion[Mine] = 0f;
                    fe.Kinslayers.Clear();
                    fe.MediatedAt.Clear();
                    RaceFortuneEvent.ResetHunt();
                })
                .Step("a kinslaying", c =>
                {
                    var kin = (List<string>)c.Bag["kin"];
                    if (kin.Count < 4) { c.Info($"{kin.Count} NPCs of {Mine}: not enough for the kinslayings"); return; }
                    var d = RaceFortuneEvent.Kinslaying(kin[0], kin[1], false, "mr_coh_c_battle");
                    c.AssertEqual(Conf.Kill, d, "the cohesion falls by Kill");
                    c.Assert(RaceFortuneEvent.Instance.Kinslayers.ContainsKey(kin[0]), "the killer is a kinslayer");
                    c.AssertEqual(0f, RaceFortuneEvent.Kinslaying(kin[2], kin[1], false, "mr_coh_c_battle"), "one death counted once");
                    c.AssertEqual(0f, RaceFortuneEvent.Kinslaying(kin[2], kin[0], false, "mr_coh_c_battle"), "a kinslayer killed: no kinslaying");
                    var other = ModMain.Store.WUnits.FirstOrDefault(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) != null && RaceEvent.GetRaceId(x) != Mine);
                    if (other != null) c.AssertEqual(0f, RaceFortuneEvent.Kinslaying(other.GetUnitId(), kin[3], false, "mr_coh_c_battle"), "another race: no kinslaying");
                    var log = RaceFortuneEvent.Instance.CohesionLog[Mine];
                    c.Assert(log[0].Cause == "mr_coh_c_battle" && log[0].Delta == Conf.Kill, "logged");
                    c.Info(RaceFortuneEvent.LogLine(log[0]));
                })
                .Step("Taoist", c =>
                {
                    var before = RaceFortuneEvent.CohesionOf(Mine);
                    RaceFortuneEvent.TaoistChange(Mine, -5, null);
                    c.AssertEqual(RaceCohesion.Clamp(before - 5f), RaceFortuneEvent.CohesionOf(Mine), "a storyline of Taoist: -5");
                    c.AssertEqual(RaceFortuneEvent.CohesionOf(Mine), (float)RaceFortuneEvent.TaoistCohesionOf(Mine), "the cohesion Taoist reads (rounded)");
                    c.Assert(RaceFortuneEvent.Instance.CohesionLog[Mine][0].Cause == "mr_coh_c_taoist", "its default cause");
                    c.Info($"TaoistApi {TaoistBridge()}: cohesion provider registered {Helper.TaoistBridge.Registered.Contains("RegisterRaceCohesionProvider")}");
                })
                .Step("a year", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    fe.Cohesion[Mine] = -60f;
                    fe.Count(false);
                    var after = RaceFortuneEvent.CohesionOf(Mine);
                    c.Assert(after > -60f, $"towards the baseline ({after:0.#})");
                    c.Assert(fe.CohesionBefore[Mine] == -60f, "the trend: -60 a year ago");
                    c.AssertEqual((float)(RaceFortuneEvent.FortuneOf(Mine) * Conf.FortuneFactor(after)), RaceFortuneEvent.EffectiveFortuneOf(Mine), "the fortune scaled for its tier");
                    fe.Cohesion[Mine] = -50f;
                    c.AssertEqual(Conf.BirthFactor(-50f), RaceFortuneEvent.BirthFactor(Mine), "fewer of the race born");
                    c.Assert(RaceFortuneEvent.BirthFactor(Mine) < 1d, "below 1");
                    c.AssertEqual(RaceEvent.Conf.Races.Count, fe.Council.Count, "a council for every race");
                    c.Assert(fe.Council.Values.All(x => x.Count <= Conf.Seats), "at most Seats elders");
                })
                .Step("the council", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    var mine = fe.Council[Mine];
                    var grades = mine.Select(id => g.world.unit.GetUnit(id)?.GetGradeLvl() ?? 0).ToList();
                    c.Assert(grades.Zip(grades.Skip(1), (a, b) => a >= b).All(x => x), $"the highest realms first ({string.Join(", ", grades)})");
                    c.Info($"seat of the player: {fe.PlayerSeat ?? "-"}; council: {string.Join(", ", mine.Select(id => g.world.unit.GetUnit(id)?.GetName()))}");
                    // the test seats the player
                    fe.PlayerSeat = Mine;
                    c.Assert(RaceFortuneEvent.IsElder(Player), "the player is an elder of their race");
                })
                .Step("the actions of an elder", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    fe.Cohesion[Mine] = 0f;
                    Player.AddUnitMoney(Conf.MediateCost(Player.GetGradeLvl()));
                    c.AssertEqual(null, RaceFortuneEvent.Mediate(Player), "mediated");
                    c.AssertEqual(Conf.MediateGain, RaceFortuneEvent.CohesionOf(Mine), "+MediateGain");
                    c.AssertEqual("mr_coh_wait", RaceFortuneEvent.Mediate(Player), "not again so soon");
                    c.Assert(RaceFortuneEvent.MediateWait(Mine) > 0, "months to wait");
                    var kin = (List<string>)c.Bag["kin"];
                    if (kin.Count < 5) return;
                    fe.Kinslayers[kin[0]] = new Kinslayer { Race = Mine, Year = GameHelper.GetGameYear(), Kills = 1, LastVictim = "x" };
                    var before = RaceFortuneEvent.CohesionOf(Mine);
                    c.Assert(RaceFortuneEvent.Expel(Player, kin[0]), "a kinslayer expelled");
                    c.AssertEqual(RaceCohesion.Clamp(before + Conf.Expel), RaceFortuneEvent.CohesionOf(Mine), "+Expel");
                    c.Assert(!fe.Kinslayers.ContainsKey(kin[0]), "no longer a kinslayer");
                    fe.Kinslayers[kin[4]] = new Kinslayer { Race = Mine, Year = GameHelper.GetGameYear(), Kills = 2, LastVictim = "y" };
                    c.Assert(RaceFortuneEvent.Hunt(Player, kin[4], false), "a kinslayer hunted (the duel not started)");
                    before = RaceFortuneEvent.CohesionOf(Mine);
                    RaceFortuneEvent.DuelEnded(g.world.unit.GetUnit(kin[4]), true);
                    c.AssertEqual(RaceCohesion.Clamp(before + Conf.Hunt), RaceFortuneEvent.CohesionOf(Mine), "defeated: +Hunt");
                    c.Assert(RaceFortuneEvent.HuntId == null && !fe.Kinslayers.ContainsKey(kin[4]), "the hunt over");
                })
                .Step("the report to the website", c =>
                {
                    var rs = RaceEvent.ReportedRelations();
                    var key = RaceConfigs.PairKey(Mine, Mine);
                    c.Assert(rs.TryGetValue(key, out var v) && v == RaceFortuneEvent.CohesionOf(Mine), $"{key} = the cohesion");
                    c.AssertEqual(RaceEvent.Conf.Races.Count * (RaceEvent.Conf.Races.Count + 1) / 2, rs.Count, "every pair and every race");
                })
                .Step("the Race affairs window", c =>
                {
                    var text = RaceFortuneEvent.AffairsText(Player);
                    c.Assert(!text.Contains("mr_coh_"), "the window text is texts (not keys)");
                    c.Info(text.Replace("\n", " | "));
                    RaceFortuneEvent.OpenAffairs();
                }, 1500)
                .Step("window shown", c =>
                {
                    c.Assert(RaceFortuneEvent.AffairsOpen(), "the Race affairs window");
                    c.Snap("race-affairs");
                }, 1000)
                .Step("window closed", c => UIClickHelper.CloseAll(UIType.TextInfoLong))
                .Step("restore", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    var s = JsonConvert.DeserializeObject<Saved>((string)c.Bag["saved"]);
                    fe.Fortune = s.Fortune ?? new Dictionary<string, float>();
                    fe.Cohesion = s.Cohesion ?? new Dictionary<string, float>();
                    fe.CohesionBefore = s.CohesionBefore ?? new Dictionary<string, float>();
                    fe.Contribution = s.Contribution ?? new Dictionary<string, float>();
                    fe.CohesionLog = s.CohesionLog ?? new Dictionary<string, List<CohesionEntry>>();
                    fe.Kinslayers = s.Kinslayers ?? new Dictionary<string, Kinslayer>();
                    fe.Council = s.Council ?? new Dictionary<string, List<string>>();
                    fe.MediatedAt = s.MediatedAt ?? new Dictionary<string, int>();
                    fe.PlayerSeat = s.PlayerSeat;
                    RaceFortuneEvent.ResetHunt();
                    Player.AddUnitMoney((int)c.Bag["money"] - Player.GetUnitMoney());
                    foreach (var kv in (Dictionary<string, int>)c.Bag["fame"])
                    {
                        var w = g.world.unit.GetUnit(kv.Key);
                        if (w != null) w.AddProperty<int>(UnitPropertyEnum.Reputation, kv.Value - w.GetProperty<int>(UnitPropertyEnum.Reputation));
                    }
                    if (c.Bag.TryGetValue("noRace", out var nr) && (bool)nr)
                    {
                        var race = RaceEvent.GetRace(Player);
                        if (race != null && Player.GetLuck(race.Destiny) != null) Player.DelLuck(race.Destiny);
                        RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    }
                    RaceEvent.Reapply(Player);
                });
        }

        private static int TaoistBridge() => Helper.TaoistBridge.ApiVersion;
    }
}
