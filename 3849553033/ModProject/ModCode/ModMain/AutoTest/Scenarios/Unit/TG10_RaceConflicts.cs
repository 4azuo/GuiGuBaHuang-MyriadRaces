using ModLib.AutoTest;
using ModLib.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System.Collections.Generic;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using K = MOD_tzPClH.Object.RaceConflicts.Kind;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-10 (RaceConflictEvent): the conflicts between the races, driven by a relation set for the test. A war of the
    /// player's race (the news told), the clashes of a month, the town prices, the truce at its end (the relation lifted),
    /// an alliance, an ambush of the player (its drama, closed without the fight). The relations and the states of the
    /// world are put back at the end.
    /// </summary>
    public class TG10_RaceConflicts : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-10";

        private static string Mine => RaceEvent.GetRaceId(Player);

        /// <summary>The other race of the test: the first one that is not the player's.</summary>
        private static string Foe => RaceEvent.Conf.Races.Select(r => r.Id).FirstOrDefault(r => r != Mine);

        //the relation of the pair set to a value (through the shift of the events)
        private static void SetRelation(string a, string b, float value) =>
            RaceEvent.ChangeRelation(a, b, (int)System.Math.Round(value - RaceEvent.RelationOf(a, b)));

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-10", Feature = "RaceConflictEvent", Title = "Conflicts between races: war, clashes, prices, truce, alliance, ambush" }
                .Step("a war of the player's race", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    // a new character of the test save may not have chosen yet: a race given for the test, taken back at the end
                    if (Mine == null && RaceEvent.Conf.Races.Count > 0)
                    {
                        c.Bag["givenRace"] = true;
                        RaceEvent.SetRace(Player, RaceEvent.Conf.Races[0].Id);
                        c.Info($"no race chosen yet: {Mine} given for the test");
                    }
                    if (!c.Assert(ev != null && Mine != null && Foe != null, "the conflicts are loaded, the player has a race")) return;
                    c.Bag["states"] = ev.States.ToDictionary(x => x.Key, x => x.Value);
                    c.Bag["shifts"] = RaceEvent.Instance.RelationShifts.ToDictionary(x => x.Key, x => x.Value);
                    c.Bag["noAmbush"] = RaceConflictEvent.NoAmbush;
                    RaceConflictEvent.NoAmbush = true;
                    ev.States.Clear();
                    SetRelation(Mine, Foe, -90f);
                    var year = GameHelper.GetGameYear();
                    c.Bag["year"] = year;
                    ev.Year(year);
                    c.AssertEqual(K.War, RaceConflictEvent.KindOf(Mine, Foe), $"{Mine} and {Foe} at -90: a war");
                    c.Assert(RaceConflictEvent.LastEvents.Any(x => x.Contains(RaceEvent.RaceName(Foe))), $"the news of the war ({string.Join(" | ", RaceConflictEvent.LastEvents)})");
                })
                .Step("the clashes of a month", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    if (ev == null || Foe == null) return;
                    ev.Month();
                    c.Info(string.Join(" | ", RaceConflictEvent.LastEvents));
                    var clashes = RaceConflictEvent.LastEvents.Count;
                    c.Assert(clashes > 0 && clashes <= RaceConflictEvent.Conf.WarClashes, $"clashes between NPCs of the two races ({clashes}, at most {RaceConflictEvent.Conf.WarClashes})");
                    c.Assert(RaceConflictEvent.Conf.PriceOf(RaceConflictEvent.KindOf(Mine, Foe)) > 1d, "a town of the enemy race sells dearer to the player");
                })
                .Step("the truce", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    if (ev == null || Foe == null) return;
                    SetRelation(Mine, Foe, -30f);
                    var before = RaceEvent.RelationOf(Mine, Foe);
                    ev.Year((int)c.Bag["year"] + RaceConflictEvent.Conf.WarMaxYears + 1);
                    c.AssertEqual(K.None, RaceConflictEvent.KindOf(Mine, Foe), "the war over at -30: peace");
                    var after = RaceEvent.RelationOf(Mine, Foe);
                    c.Assert(System.Math.Abs(after - before - RaceConflictEvent.Conf.WarTruce) < 1f, $"the truce lifts the relation by {RaceConflictEvent.Conf.WarTruce} ({before:0.#} -> {after:0.#})");
                })
                .Step("an alliance", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    if (ev == null || Foe == null) return;
                    SetRelation(Mine, Foe, 70f);
                    ev.Year((int)c.Bag["year"] + 10);
                    c.AssertEqual(K.Alliance, RaceConflictEvent.KindOf(Mine, Foe), "+70: an alliance");
                    c.Assert(RaceConflictEvent.Conf.PriceOf(RaceConflictEvent.KindOf(Mine, Foe)) < 1d, "a town of the allied race sells cheaper to the player");
                    ev.Month();
                    c.AssertEqual(0, RaceConflictEvent.LastEvents.Count, "no clash between allies");
                })
                .Step("an ambush", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    if (ev == null || Foe == null) return;
                    var foes = ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) == Foe).ToList();
                    var npc = RaceConflictEvent.Ambushers(foes, Player).FirstOrDefault();
                    if (npc == null) { c.Info($"no {Foe} NPC near the player's realm"); return; }
                    // the game's own dramas closed first (the story of a new character): the ambush waits for an idle map
                    UIClickHelper.CloseAll(UIType.DramaDialogue);
                    RaceConflictEvent.AmbushShown = null;
                    c.Bag["ambusher"] = npc.GetUnitId();
                    ev.Ambush(npc);
                    c.Assert(RaceConflictEvent.LastEvents.Any(x => x.Contains(npc.GetName())), $"{npc.GetName()} ({Foe}) ambushes the player");
                })
                .Wait("the drama of the ambush shown", c => !c.Bag.ContainsKey("ambusher") || RaceConflictEvent.AmbushShown == (string)c.Bag["ambusher"], 15000)
                .Step("the drama of the ambush", c =>
                {
                    if (!c.Bag.ContainsKey("ambusher")) return;
                    c.AssertEqual((string)c.Bag["ambusher"], RaceConflictEvent.AmbushShown, "the drama of the ambush opened on the map");
                    c.Snap("ambush");
                    UIClickHelper.CloseAll(UIType.DramaDialogue);
                })
                .Step("restore", c =>
                {
                    var ev = RaceConflictEvent.Instance;
                    if (ev != null && c.Bag.TryGetValue("states", out var s))
                    {
                        ev.States.Clear();
                        foreach (var kv in (Dictionary<string, RaceConflicts.State>)s) ev.States[kv.Key] = kv.Value;
                    }
                    if (RaceEvent.Instance != null && c.Bag.TryGetValue("shifts", out var sh))
                    {
                        RaceEvent.Instance.RelationShifts.Clear();
                        foreach (var kv in (Dictionary<string, float>)sh) RaceEvent.Instance.RelationShifts[kv.Key] = kv.Value;
                    }
                    if (c.Bag.TryGetValue("noAmbush", out var na)) RaceConflictEvent.NoAmbush = (bool)na;
                    if (c.Bag.ContainsKey("givenRace"))
                    {
                        // back to no race (as TG-04 does): its destiny and its entry taken away
                        var race = RaceEvent.GetRace(Player);
                        if (race != null) Player.DelLuck(race.Destiny);
                        RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    }
                    c.Info($"{Mine} and {Foe} back to {RaceEvent.RelationOf(Mine, Foe):0.#}, {RaceConflictEvent.KindOf(Mine, Foe)}");
                });
        }
    }
}
