using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System.Linq;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-05 (RaceSocietyEvent): the races in the sects - closed sects drawn at the first load (their master's race), a
    /// unit of another race refused when it joins one, the tension of the sects after some months, a quarrel and a duel
    /// between members of hostile races, the line of the sect window.
    /// </summary>
    public class TG05_RaceSociety : IScenarioDefinition
    {
        public string Id => "TG-05";

        public Scenario Create()
        {
            return new Scenario { Id = "TG-05", Feature = "RaceSocietyEvent", Title = "Races in the sects: closed sects, joining refused, tension, frictions" }
                .Step("closed sects", c =>
                {
                    var ev = RaceSocietyEvent.Instance;
                    c.Assert(ev != null && ev.Initialized, "the closed sects were drawn at the first load");
                    var sects = RaceSocietyEvent.Sects();
                    var withMaster = sects.Count(s => RaceSocietyEvent.MasterOf(s.Value) != null);
                    c.Info($"sects with members: {sects.Count} ({withMaster} with a master), closed: {ev.Closed.Count}: {string.Join(", ", ev.Closed.Select(x => $"{x.Key} {x.Value}"))}");
                    var wrong = ev.Closed.Where(x => sects.TryGetValue(x.Key, out var m) && RaceSocietyEvent.MasterOf(m) != null
                        && RaceEvent.GetRaceId(RaceSocietyEvent.MasterOf(m)) != x.Value && !ev.ClosedByPlayer.Contains(x.Key)).Select(x => x.Key).ToList();
                    c.Assert(wrong.Count == 0, $"a closed sect takes the race of its master ({string.Join(", ", wrong)})");
                    c.Assert(ev.Closed.Count <= withMaster, "at most the sects with a master");
                })
                .Step("joining refused", c =>
                {
                    var ev = RaceSocietyEvent.Instance;
                    var sects = RaceSocietyEvent.Sects();
                    // a sect closed for the test when none was drawn
                    var id = ev.Closed.Keys.FirstOrDefault(sects.ContainsKey);
                    var added = false;
                    if (id == null)
                    {
                        var s = sects.First(x => RaceSocietyEvent.MasterOf(x.Value) != null);
                        id = s.Key;
                        ev.Closed[id] = RaceEvent.GetRaceId(RaceSocietyEvent.MasterOf(s.Value));
                        added = true;
                    }
                    var race = RaceSocietyEvent.ClosedRace(id);
                    var outsider = ModMain.Store.WUnits.FirstOrDefault(x => x != null && !x.isDie && !x.IsPlayer() && x.data.school == null && RaceEvent.GetRaceId(x) != null && RaceEvent.GetRaceId(x) != race);
                    var kin = ModMain.Store.WUnits.FirstOrDefault(x => x != null && !x.isDie && !x.IsPlayer() && x.data.school == null && RaceEvent.GetRaceId(x) == race);
                    c.Assert(outsider != null && !RaceSocietyEvent.MayJoin(outsider, id), $"a {RaceEvent.GetRaceId(outsider)} may not join a sect of the {race}");
                    if (kin != null) c.Assert(RaceSocietyEvent.MayJoin(kin, id), $"a {race} may join it");
                    // the patch is on the game's joining (Init of the action needs the game's own flow: the postfix is run as Harmony runs it)
                    c.Assert(ModMain.Harmony.GetPatchedMethods().Any(m => m.DeclaringType == typeof(UnitActionSchoolJoin) && m.Name == nameof(UnitActionSchoolJoin.IsCreate)), "UnitActionSchoolJoin.IsCreate is patched");
                    var act = new UnitActionSchoolJoin(id, SchoolPostType.Out, SchoolDepartmentType.None) { unit = outsider, school = RaceSocietyEvent.SchoolOf(RaceSocietyEvent.MasterOf(RaceSocietyEvent.Sects()[id])) };
                    var code = 0;
                    SchoolJoinPatch.Postfix(act, false, ref code);
                    c.AssertEqual(SchoolJoinPatch.REFUSED, code, "joining refused for the outsider");
                    if (kin != null)
                    {
                        act.unit = kin;
                        code = 0;
                        SchoolJoinPatch.Postfix(act, false, ref code);
                        c.AssertEqual(0, code, "joining left to the game for a unit of the race");
                    }
                    if (added) ev.Closed.Remove(id);
                })
                .Step("tension", c =>
                {
                    var ev = RaceSocietyEvent.Instance;
                    RaceSocietyEvent.NoDrama = true;
                    for (var i = 0; i < 6; i++) ev.Month();
                    c.Assert(ev.Tension.Count > 0 && ev.Tension.Values.All(t => t >= 0f && t <= 100f), $"a tension for the sects, within 0..100 ({ev.Tension.Count})");
                    c.Info("most tense sects: " + string.Join(", ", ev.Tension.OrderByDescending(x => x.Value).Take(5).Select(x => $"{x.Key} {x.Value:0.#}")));
                    c.Info("events of the last month: " + string.Join(" | ", RaceSocietyEvent.LastEvents.Take(8)));
                })
                .Step("a quarrel and a duel", c =>
                {
                    var ev = RaceSocietyEvent.Instance;
                    var sect = RaceSocietyEvent.Sects().OrderByDescending(s => s.Value.Select(RaceEvent.GetRaceId).Distinct().Count()).First();
                    var (a, b) = RaceSocietyEvent.HostilePair(sect.Value.Where(m => !m.IsPlayer()).ToList());
                    if (a == null) { c.Info($"no members of hostile races in {sect.Key}"); return; }
                    var rel = a.data.unitData.relationData;
                    var before = rel.GetIntim(b);
                    ev.Friction(sect.Key, sect.Value, RaceSociety.Friction.Quarrel);
                    c.Info($"{sect.Key}: {RaceSocietyEvent.LastEvents.LastOrDefault()}");
                    c.Assert(RaceSocietyEvent.LastEvents.Count > 0, "the quarrel is noted");
                    var pa = RaceSocietyEvent.BattlePower(a);
                    var pb = RaceSocietyEvent.BattlePower(b);
                    var ha = a.GetDynProperty(UnitDynPropertyEnum.Health).value;
                    var hb = b.GetDynProperty(UnitDynPropertyEnum.Health).value;
                    var winner = ev.Duel(sect.Key, a, b, false);
                    var loser = winner == a ? b : a;
                    var lostHealth = (loser == a ? ha : hb) - loser.GetDynProperty(UnitDynPropertyEnum.Health).value;
                    c.Info($"duel {a.GetName()} ({pa.Power:0}, gear {pa.Gear:0}) vs {b.GetName()} ({pb.Power:0}, gear {pb.Gear:0}): {winner.GetName()} wins, chance of A {RaceSocietyEvent.Conf.WinChance(RaceSocietyEvent.Conf.DuelPower(pa.Power, pa.Gear), RaceSocietyEvent.Conf.DuelPower(pb.Power, pb.Gear)):P0}; the loser lost {lostHealth} health");
                    c.Assert(lostHealth > 0, "the loser is wounded (health down)");
                    c.Assert(!a.isDie && !b.isDie, "a duel that is not to the death kills nobody");
                })
                .Step("the line of the sect window", c =>
                {
                    var id = RaceSocietyEvent.Sects().Keys.First();
                    var line = RaceSocietyEvent.SectLine(id);
                    c.Info(line);
                    c.Assert(!string.IsNullOrEmpty(line) && !line.Contains("mr_soc"), "the make-up, closed or open, the tension");
                });
        }
    }
}
