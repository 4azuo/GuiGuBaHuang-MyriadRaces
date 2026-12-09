using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-06 (RaceSocietyEvent.Duel, .Towns): the duel of the player with a member of a hostile race - a real battle, the
    /// NPC down yields and the player spares it; a second duel where the player is down and yields; the prices and the
    /// intimacy of the player in a town by the race of its master (Taoist, TaoistApi 3).
    /// </summary>
    public class TG06_PlayerDuelTowns : IScenarioDefinition
    {
        public string Id => "TG-06";

        private static WorldUnitBase Rival(AutoTestContext c) => g.world.unit.GetUnit((string)c.Bag["rival"]);

        /// <summary>Hits a fighter of the duel down to 5 % of its HP (kept alive by the duel: NotDie).</summary>
        private static void HitDown(UnitCtrlBase target, UnitCtrlBase attacker)
        {
            var dmg = target.data.hp - (int)(target.data.maxHP.value * 0.05f);
            if (dmg > 0) BattleHelper.Hit(target, dmg, attacker);
            // shields and resistances of the mods may absorb the hit: the HP set as a last resort
            if (target.data.hp > target.data.maxHP.value * 0.1f) target.data.hp = (int)(target.data.maxHP.value * 0.05f);
        }

        public Scenario Create()
        {
            return new Scenario { Id = "TG-06", Feature = "RaceSocietyEvent", Title = "The duel of the player (yield, spare), the towns by the race of their master" }
                .Step("a rival of a hostile race", c =>
                {
                    RaceSocietyEvent.ResetDuel();
                    if (RaceEvent.GetRaceId(Player) == null) RaceEvent.SetRace(Player, "human");
                    var mine = RaceEvent.GetRaceId(Player);
                    // a hostile race, not stronger than the player (a new character: realm 1), the closest realm first
                    var rival = Npcs.Where(x => RaceEvent.GetRaceId(x) != null && RaceEvent.GetRaceId(x) != mine && x.GetGradeLvl() <= Player.GetGradeLvl())
                        .OrderBy(x => RaceEvent.RelationOf(mine, RaceEvent.GetRaceId(x)) < 0f ? 0 : 1).ThenBy(x => Player.GetGradeLvl() - x.GetGradeLvl())
                        .ThenBy(x => RaceEvent.RelationOf(mine, RaceEvent.GetRaceId(x))).FirstOrDefault();
                    if (!c.Assert(rival != null, "an NPC of another race")) return;
                    c.Bag["rival"] = rival.GetUnitId();
                    c.Bag["intim0"] = rival.data.unitData.relationData.GetIntim(Player);
                    c.Info($"{rival.GetName()} ({RaceEvent.GetRaceId(rival)}, relation {RaceEvent.RelationOf(mine, RaceEvent.GetRaceId(rival))}) against the player ({mine})");
                    var p = RaceSocietyEvent.Conf;
                    c.Assert(p.FightOnChance(0, 0d) < 0.5d, "most NPCs yield");
                    // the NPC yields (a roll above any chance)
                    RaceSocietyEvent.TestRoll = 0.999d;
                    RaceSocietyEvent.Begin(rival, null);
                    c.AssertEqual(RaceSocietyEvent.DuelPhase.Fighting, RaceSocietyEvent.Phase, "the duel starts");
                })
                .Wait("duel loaded", c => { StartBattle(); ProtectPlayer(); return InBattle; }, 90000, 1000)
                .Wait("duel started", c => { ProtectPlayer(); return StartBattle(); }, 60000, 1000)
                .Wait("both kept alive", c =>
                {
                    ProtectPlayer();
                    var foe = BattleUnitOf(Rival(c));
                    return foe != null && foe.IsState(UnitStateType.NotDie) && ModBattleEvent.PlayerUnit.IsState(UnitStateType.NotDie);
                }, 10000, 300)
                .Step("the NPC down yields", c =>
                {
                    ProtectPlayer();
                    c.AssertEqual(RaceSocietyEvent.DuelPhase.Fighting, RaceSocietyEvent.Phase, "still fighting (the player not down)");
                    HitDown(BattleUnitOf(Rival(c)), ModBattleEvent.PlayerUnit);
                }, 1500)
                .Wait("back to the map", c => LeaveBattle(), 90000, 2000)
                .Wait("spare or kill", c =>
                {
                    if (!DramaOptions().Any(o => o.Item2 == GameTool.LS("mr_duel_spare"))) return false;
                    c.Info(DramaText());
                    return ChooseOption(GameTool.LS("mr_duel_spare"));
                }, 30000, 300)
                .Step("spared", c =>
                {
                    c.AssertEqual(RaceSocietyEvent.DuelPhase.None, RaceSocietyEvent.Phase, "the duel is over");
                    c.Assert(!Rival(c).isDie, "the NPC that yielded is alive");
                    var gain = Rival(c).data.unitData.relationData.GetIntim(Player) - System.Convert.ToSingle(c.Bag["intim0"]);
                    c.Assert(gain > 0f, $"it likes the player more ({gain:+0;-0})");
                }, 1000)
                .Step("a second duel", c =>
                {
                    if (!c.Assert(OnMap, "on the map after the first duel")) return;
                    DismissDramas();
                    RaceSocietyEvent.TestRoll = null;
                    // a new character has no reputation to lose (it never goes below 0)
                    Player.AddProperty<int>(UnitPropertyEnum.Reputation, 200);
                    c.Bag["rep0"] = Player.GetDynProperty(UnitDynPropertyEnum.Reputation).value;
                    RaceSocietyEvent.Begin(Rival(c), null);
                })
                .Wait("duel loaded", c => { StartBattle(); return InBattle; }, 90000, 1000)
                .Wait("duel started", c => StartBattle(), 60000, 1000)
                .Wait("both kept alive", c =>
                {
                    var foe = BattleUnitOf(Rival(c));
                    return foe != null && foe.IsState(UnitStateType.NotDie) && ModBattleEvent.PlayerUnit.IsState(UnitStateType.NotDie);
                }, 10000, 300)
                .Step("the player down", c =>
                {
                    // the window pauses the battle (no step runs while it is open): the runner answers it as a player would
                    var yield = LocalTextHelper.LSF("mr_duel_yield", RaceSocietyEvent.Conf.YieldReputation);
                    c.Bag["yield"] = yield;
                    AutoTestRunner.AnswerDramas(yield);
                    HitDown(ModBattleEvent.PlayerUnit, BattleUnitOf(Rival(c)));
                }, 1500)
                .Wait("back to the map", c => LeaveBattle(), 90000, 2000)
                .Step("the duel lost", c =>
                {
                    DismissDramas();
                    var answered = AutoTestRunner.AnsweredDramas.LastOrDefault(x => x.Item2 == (string)c.Bag["yield"]);
                    c.Assert(answered != null, $"the player was asked and yielded ({answered?.Item1})");
                    c.AssertEqual(RaceSocietyEvent.DuelPhase.None, RaceSocietyEvent.Phase, "the duel is over");
                    c.Assert(!Player.isDie && !Rival(c).isDie, "both alive");
                    var lost = System.Convert.ToInt32(c.Bag["rep0"]) - Player.GetDynProperty(UnitDynPropertyEnum.Reputation).value;
                    c.Assert(lost > 0, $"reputation lost ({lost})");
                })
                .Step("the towns", c =>
                {
                    if (TaoistBridge.ApiVersion < 3) { c.Info($"Taoist without TaoistApi 3 ({TaoistBridge.ApiVersion}): the towns are as in the game"); return; }
                    var town = ModMain.Store.Towns.FirstOrDefault(t => t != null && RaceSocietyEvent.MasterRaceOf(t.buildData.id) != null);
                    if (!c.Assert(town != null, "a town whose master has a race (Taoist town masters)")) return;
                    var id = town.buildData.id;
                    var master = RaceSocietyEvent.MasterRaceOf(id);
                    var rel = RaceEvent.RelationOf(RaceEvent.GetRaceId(Player), master);
                    var expected = RaceSocietyEvent.Conf.TownPrice(rel);
                    var mine = RaceSocietyEvent.PriceOf(id, Player.GetUnitId());
                    var all = TaoistBridge.PriceMultiplier(id, Player.GetUnitId());
                    c.Info($"{town.name}: master {master}, relation {rel}, prices x{mine:0.###} (all sources x{all:0.###})");
                    c.Assert(System.Math.Abs(mine - expected) < 1e-6, "the price of the race of the master");
                    c.Assert(System.Math.Abs(all - mine) < 1e-4, "Taoist's combined multiplier is the one of the races (no other source)");
                    var sameRace = RaceSocietyEvent.Conf.TownPrice(100f);
                    c.Assert(sameRace < 1d, $"a master of one's own race sells cheaper (x{sameRace})");
                });
        }
    }
}
