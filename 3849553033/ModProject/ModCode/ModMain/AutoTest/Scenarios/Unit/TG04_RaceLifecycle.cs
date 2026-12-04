using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System.Linq;
using static MOD_tzPClH.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-04 (RaceEvent): what happens to a race over time. A load again gives nothing twice (lifespan, rates of intimacy);
    /// a unit given another race gets the difference of lifespan, the resistances and special stats of the new race and
    /// loses those of the old one; a new NPC gets a race; a race that takes lifespan stops at MinLifeLeft months left; the
    /// options (no choice window, scales, inertia of the relations). Every unit and option is put back at the end.
    /// </summary>
    public class TG04_RaceLifecycle : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-04";

        private static int Life(WorldUnitBase w) => w.GetProperty<int>(UnitPropertyEnum.Life);

        private static int Age(WorldUnitBase w) => w.GetProperty<int>(UnitPropertyEnum.Age);

        private static int Given(WorldUnitBase w) => RaceEvent.Instance.LifeGiven.TryGetValue(w.GetUnitId(), out var v) ? v : 0;

        /// <summary>A living NPC of a race and of at least a realm (the highest realm first).</summary>
        private static WorldUnitBase Npc(string race, int minGrade = 1) =>
            ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) == race && x.GetGradeLvl() >= minGrade)
                .OrderByDescending(x => x.GetGradeLvl()).FirstOrDefault();

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-04", Feature = "RaceEvent", Title = "Races over time: loads, a race changed, new NPCs, the lifespan floor, the options" }
                .Step("a load again gives nothing twice", c =>
                {
                    var human = Npc("human");
                    var dragon = Npc("dragon", 2);
                    if (human == null || dragon == null) { c.Info("no human or dragon NPC"); return; }
                    var lifeBefore = Life(dragon);
                    var intim = human.GetDynProperty(UnitDynPropertyEnum.IntimRate);
                    var intimBefore = intim.value;
                    RaceEvent.Instance.Prepare();
                    RaceEvent.Instance.Prepare();
                    c.AssertEqual(lifeBefore, Life(dragon), $"dragon {dragon.GetName()} (realm {dragon.GetGradeLvl()}): the same lifespan after two loads");
                    c.AssertEqual(intimBefore, intim.value, $"human {human.GetName()}: the same rate of intimacy after two loads (one handler)");
                })
                .Step("a race changed", c =>
                {
                    var w = Npc("human", 3);
                    if (w == null) { c.Info("no human NPC of realm 3+"); return; }
                    c.Bag["changed"] = w;
                    var life0 = Life(w);
                    var given0 = Given(w);
                    RaceEvent.SetRace(w, "dragon");
                    var dragon = RaceEvent.Conf.Get("dragon");
                    var want = RaceConfigs.LifeBonus(dragon, RaceEvent.LifeByGrade, w.GetGradeLvl());
                    c.Info($"{w.GetName()} (realm {w.GetGradeLvl()}): human -> dragon, lifespan {life0 / 12} -> {Life(w) / 12} years");
                    c.AssertEqual(life0 + want - given0, Life(w), "the lifespan of the dragons for the realms reached, once");
                    c.Assert(w.GetLuck(dragon.Destiny) != null && w.GetLuck(RaceEvent.Conf.Get("human").Destiny) == null, "the destiny of the dragons only");
                    c.AssertEqual(30, DocBridge.Call<int>("GetStatusResist", DocBridge.RESIST_SOURCE, w.GetUnitId(), "Stun"), "the resistance of the dragons to the stun (Dao of Creation)");
                    c.Assert(RaceEvent.TaoistStatOf(w.GetUnitId(), "Nullify") >= 1d && RaceEvent.TaoistStatOf(w.GetUnitId(), "SkillCD") == 0d, "the special stats of the dragons, none of the humans");
                    RaceEvent.SetRace(w, "human");
                    c.AssertEqual(life0, Life(w), "back to a human: the lifespan of before");
                    c.AssertEqual(0, DocBridge.Call<int>("GetStatusResist", DocBridge.RESIST_SOURCE, w.GetUnitId(), "Stun"), "back to a human: no resistance of the dragons left");
                    c.AssertEqual(5d, RaceEvent.TaoistStatOf(w.GetUnitId(), "SkillCD"), "back to a human: its cooldowns");
                })
                .Step("a new NPC", c =>
                {
                    var w = ModMain.Store.WUnits.FirstOrDefault(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRace(x) != null);
                    if (w == null) return;
                    var race = RaceEvent.GetRace(w);
                    w.DelLuck(race.Destiny);
                    RaceEvent.Instance.Races.Remove(w.GetUnitId());
                    c.Assert(RaceEvent.GetRaceId(w) == null, "an NPC never seen (test)");
                    RaceEvent.Instance.OnMonthlyForEachWUnit(w);
                    var got = RaceEvent.GetRace(w);
                    c.Assert(got != null && w.GetLuck(got.Destiny) != null, $"seen at the month: it gets a race and its destiny ({got?.Id})");
                    RaceEvent.SetRace(w, race.Id);
                })
                .Step("the lifespan floor", c =>
                {
                    var w = Npc("ghost", 3);
                    if (w == null) { c.Info("no ghost NPC of realm 3+"); return; }
                    var life0 = Life(w);
                    var given0 = Given(w);
                    // as a unit of an old save near its end: 30 months left, nothing taken yet
                    w.SetProperty<int>(UnitPropertyEnum.Life, Age(w) + 30);
                    RaceEvent.Instance.LifeGiven.Remove(w.GetUnitId());
                    var held0 = RaceEvent.LifeHeld;
                    RaceEvent.ApplyRace(w);
                    c.AssertEqual(Age(w) + 30, Life(w), $"ghost {w.GetName()} (realm {w.GetGradeLvl()}): 30 months left, under MinLifeLeft: nothing taken");
                    c.AssertEqual(held0 + 1, RaceEvent.LifeHeld, "counted as held");
                    w.SetProperty<int>(UnitPropertyEnum.Life, Age(w) + 30 + RaceEvent.Conf.MinLifeLeft);
                    RaceEvent.ApplyRace(w);
                    c.AssertEqual(Age(w) + RaceEvent.Conf.MinLifeLeft, Life(w), "with more left, taken down to MinLifeLeft months");
                    w.SetProperty<int>(UnitPropertyEnum.Life, life0);
                    RaceEvent.Instance.LifeGiven[w.GetUnitId()] = given0;
                })
                .Step("options", c =>
                {
                    var opt = RaceEvent.Options;
                    var human = Npc("human");
                    // the scales: x0 takes the special stats of Taoist away
                    var cd = RaceEvent.TaoistStatOf(human.GetUnitId(), "SkillCD");
                    opt.StatScale = 0f;
                    c.AssertEqual(0d, RaceEvent.TaoistStatOf(human.GetUnitId(), "SkillCD"), "StatScale 0: no special stat");
                    opt.StatScale = 2f;
                    c.AssertEqual(cd * 2d, RaceEvent.TaoistStatOf(human.GetUnitId(), "SkillCD"), "StatScale 2: twice");
                    opt.StatScale = 1f;
                    // no choice window: the player gets a random race at the load
                    c.Bag["race"] = RaceEvent.GetRaceId(Player);
                    var race = RaceEvent.GetRace(Player);
                    if (race != null) Player.DelLuck(race.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    opt.AskPlayer = false;
                    RaceEvent.Instance.Prepare();
                    c.Assert(RaceEvent.GetRaceId(Player) != null && !RaceEvent.Choosing, $"AskPlayer off: a random race at the load, no window ({RaceEvent.GetRaceId(Player)})");
                    opt.AskPlayer = true;
                    // the inertia of the relations: a huge weight keeps the relations at their starting values
                    opt.RelationWeight = 1e9f;
                    RaceEvent.Conf.Relations.PriorWeight = opt.RelationWeight;
                    RaceEvent.Instance.CountRelations();
                    var far = RaceEvent.Conf.Races.SelectMany(a => RaceEvent.Conf.Races.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0)
                        .Select(b => System.Math.Abs(RaceEvent.RelationOf(a.Id, b.Id) - RaceEvent.Conf.PriorOf(a.Id, b.Id)))).Max();
                    c.Assert(far < 0.5f, $"RelationWeight huge: the relations stay at their starting values (furthest {far:0.##})");
                    opt.RelationWeight = 50f;
                    RaceEvent.Conf.Relations.PriorWeight = 50f;
                    RaceEvent.Instance.CountRelations();
                })
                .Step("restore", c =>
                {
                    foreach (var r in RaceEvent.Conf.Races) if (Player.GetLuck(r.Destiny) != null) Player.DelLuck(r.Destiny);
                    RaceEvent.Instance.Races.Remove(Player.GetUnitId());
                    var before = c.Bag.TryGetValue("race", out var b) ? b as string : null;
                    if (before != null) RaceEvent.SetRace(Player, before);
                    c.AssertEqual(before, RaceEvent.GetRaceId(Player), "the race of the player before the test");
                });
        }
    }
}
