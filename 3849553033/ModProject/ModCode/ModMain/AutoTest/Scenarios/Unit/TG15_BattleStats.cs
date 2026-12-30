using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using ModLib.AutoTest;
using ModLib.Helper;
using ModLib.Mod;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;
using static ModLib.AutoTest.TownTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-15 (BattleStatsEvent, MonsterCapture): the pictures of monsters filmed on the map, then a battle against monsters:
    /// a hit given, a hit taken, spirit power spent and a kill are counted and go in the state of the character.
    /// The pictures and the state are written in the folder of the run (monsters\).
    /// </summary>
    public class TG15_BattleStats : IScenarioDefinition
    {
        public string Id => "TG-15";

        // a plain battle: won when its monsters are dead (7007 is a story: the game ends it as lost)
        private const int DUNGEON = 1011, SAMPLE = 48;

        private static Dictionary<string, long> Now() => new Dictionary<string, long>(BattleStatsEvent.Instance.Stats.Totals);
        private static long Grown(Dictionary<string, long> before, string key) => BattleStatsEvent.Instance.Stats.Get(key) - (before.TryGetValue(key, out var v) ? v : 0);

        public Scenario Create()
        {
            Dictionary<string, long> before = null;
            var killed = 0;
            var killedBefore = 0;
            return new Scenario { Id = "TG-15", Feature = "BattleStatsEvent", Title = "The battles counted, the pictures of the monsters", Overlay = false }
                .Step("pictures of monsters", c =>
                {
                    var dir = Path.Combine(AutoTestRunner.OutDir, "monsters");
                    Directory.CreateDirectory(dir);
                    // one id a model, spread over the table
                    var all = g.conf.battleUnitBase._allConfList.ToArray().Where(x => x != null && x.type >= 1 && x.type <= 3 && x.model != "0" && !x.model.StartsWith("kong"))
                        .GroupBy(x => x.model).Select(x => x.First()).ToList();
                    // the ones in the shape of a cultivator apart, put together by the game
                    var humans = all.Where(x => x.model.Contains("|")).ToList();
                    all = all.Except(humans).ToList();
                    var step = Math.Max(1, all.Count / SAMPLE);
                    int made = 0, asked = 0;
                    double worst = 0, sum = 0;
                    foreach (var x in all.Where((_, i) => i % step == 0).Take(SAMPLE).Concat(humans.Take(12)))
                    {
                        var clock = Stopwatch.StartNew();
                        var png = MonsterCapture.Png(x.id, IconUpload.MAX_BYTES);
                        var ms = clock.Elapsed.TotalMilliseconds;
                        asked++;
                        sum += ms;
                        worst = Math.Max(worst, ms);
                        if (png == null) { c.Info($"{x.id} {x.model}: {MonsterCapture.LastError}"); continue; }
                        made++;
                        File.WriteAllBytes(Path.Combine(dir, $"{x.id}_{x.model.Replace('|', '-')}.png"), png);
                    }
                    c.Info($"{all.Count} models; {made} of {asked} filmed, {sum / Math.Max(1, asked):0} ms each, {worst:0} ms at most");
                    c.Assert(made >= asked * 0.8, "a picture for at least 8 models of 10");
                    c.Assert(MonsterCapture.Png(-1, IconUpload.MAX_BYTES) == null, "none for an unknown monster");
                })
                .Step("into a battle", c =>
                {
                    before = Now();
                    g.world.battle.IntoBattle(new DataMap.MonstData { id = DUNGEON, level = Math.Max(1, Player.GetGradeLvl()) });
                })
                .Wait("battle loaded", c => { StartBattle(); return InBattle; }, 90000, 1000)
                .Wait("battle started", c => { ProtectPlayer(); return StartBattle() && ModBattleEvent.BattleMonsters.Any(x => !x.isDie && !x.IsSummoned()); }, 60000, 1000)
                .Step("a hit given, spirit power spent", c =>
                {
                    ProtectPlayer();
                    var foe = ModBattleEvent.BattleMonsters.First(x => !x.isDie && !x.IsSummoned());
                    BattleHelper.Hit(foe, 7);
                    ModBattleEvent.PlayerUnit.data.AddMP(-3, false);
                }, 500)
                .Step("a hit taken", c =>
                {
                    // Taoist turns a hit into spirit power while there is some, and it may be evaded
                    var me = ModBattleEvent.PlayerUnit;
                    var foe = ModBattleEvent.BattleMonsters.First(x => !x.isDie && !x.IsSummoned());
                    var hp = me.data.hp;
                    var hits = 0;
                    for (; hits < 20 && Grown(before, BattleStats.HITS_TAKEN) == 0; hits++)
                    {
                        ProtectPlayer();
                        if (me.data.mp > 0) me.data.AddMP(-me.data.mp, false);
                        BattleHelper.Hit(me, 100, foe);
                    }
                    c.Info($"{hits} hit(s) on the player: HP {hp} -> {me.data.hp}, MP {me.data.mp}");
                }, 1000)
                .Step("a kill", c =>
                {
                    c.Info(string.Join(", ", BattleStatsEvent.Instance.Stats.Totals.Select(x => x.Key + " " + x.Value)));
                    c.Assert(Grown(before, BattleStats.HITS) >= 1 && Grown(before, BattleStats.HITS_TAKEN) >= 1, "the hits given and taken");
                    c.Assert(BattleStatsEvent.Instance.Stats.Get(BattleStats.MAX_HIT) > 0, "the hardest hit");
                    c.Assert(Grown(before, BattleStats.HP_LOST) >= 1, "HP lost");
                    c.Assert(Grown(before, BattleStats.MP_LOST) >= 3, "MP lost");
                    var foe = ModBattleEvent.BattleMonsters.First(x => !x.isDie && !x.IsSummoned());
                    killed = foe.data.TryCast<UnitDataMonst>().unitBaseItem.id;
                    killedBefore = BattleStatsEvent.Instance.Stats.Monsters.TryGetValue(killed, out var m) ? m.Count : 0;
                    c.Info($"kill: {PlayerKill(foe)}");
                }, 1000)
                .Step("the monster counted", c =>
                {
                    var m = BattleStatsEvent.Instance.Stats.Monsters.TryGetValue(killed, out var x) ? x : null;
                    c.Assert(m != null && m.Count > killedBefore, $"monster {killed}: {m?.Name} ({m?.Kind}) x {m?.Count}");
                    if (InBattle) EndBattle(true);
                }, 1500)
                .Wait("back to the map", c => LeaveBattle(), 90000, 2000)
                .Step("in the state", c =>
                {
                    c.AssertEqual(1L, Grown(before, BattleStats.BATTLES), "one battle");
                    c.AssertEqual(1L, Grown(before, BattleStats.WINS), "won");
                    var s = CharacterStateReader.Read(Player);
                    c.Assert(s.Battle != null && s.Battle.SinceYear > 0 && s.Battle.Totals.Count > 0, "the totals in the state");
                    c.Assert(s.Battle != null && s.Battle.Dealt.ContainsKey("damage"), "the damage of ModLib in the state");
                    c.Assert(s.Monsters.Any(x => x.Id == killed.ToString()), "the monster in the state");
                    c.Assert(IconUpload.IdsOf(s)["monster"].Contains(killed.ToString()), "its picture asked");
                    File.WriteAllText(Path.Combine(AutoTestRunner.OutDir, "monsters", "state.json"), JsonConvert.SerializeObject(new { s.Battle, s.Monsters }, Formatting.Indented));
                });
        }
    }
}
