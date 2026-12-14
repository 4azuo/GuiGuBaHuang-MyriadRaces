using MOD_tzPClH.Const;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The conflicts between the races (docs/MyriadRaces/08-Race-Conflicts.md, ModConf/conflict_configs.json): every game
    /// year, after the relations are counted (RaceEvent, earlier in the event order), each pair of races may start or end a
    /// feud, a war or an alliance (RaceConflicts.Next). Every month the NPCs of two races at feud or war clash (by battle
    /// power, as the duels of the sects: the loser wounded, sometimes killed), allied ones grow closer, and an NPC of an
    /// enemy race may ambush the player (a real battle, the duel of RaceSocietyEvent). A town sells dearer to an enemy race
    /// at war and cheaper to an allied one (RaceSocietyEvent.PriceOf). The player is told only of the conflicts of their
    /// own race (a tip); there is no world-wide panel.
    /// </summary>
    [Cache(ModConst.RACE_CONFLICT_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class RaceConflictEvent : ModEvent
    {
        public static RaceConflictEvent Instance { get; set; }

        /// <summary>The state of each pair of races ("a|b" -> feud / war / alliance and since when).</summary>
        public Dictionary<string, RaceConflicts.State> States { get; set; } = new Dictionary<string, RaceConflicts.State>();

        [JsonIgnore] public static RaceConflicts Conf { get; private set; } = new RaceConflicts();

        /// <summary>No ambush of the player by itself (autotest runs).</summary>
        public static bool NoAmbush { get; set; }

        /// <summary>The unit id of the NPC whose ambush drama was shown last (tests).</summary>
        [JsonIgnore] public static string AmbushShown { get; set; }

        /// <summary>What happened the last month or year (tests, logs).</summary>
        [JsonIgnore] public static List<string> LastEvents { get; } = new List<string>();

        private static readonly Random Rnd = new Random();

        public static RaceConflicts LoadConf(string modId) =>
            ConfHelper.ReadConfJson(modId, RaceConflicts.FILE, new RaceConflicts()) ?? new RaceConflicts();

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            Conf = LoadConf(modId);
        }

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            Conf = LoadConf(ModId);
        }

        public override void OnYearly()
        {
            base.OnYearly();
            try { Year(GameHelper.GetGameYear()); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            try { Month(); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The kind of the pair of two races now.</summary>
        public static RaceConflicts.Kind KindOf(string a, string b) =>
            a == null || b == null || a == b || Instance == null ? RaceConflicts.Kind.None : RaceConflicts.KindOf(Instance.States, RaceConfigs.PairKey(a, b));

        // ------------------------------------------------------------------ the year

        /// <summary>The states of every pair from its relation; a war that ends lifts the relation (truce); the player told
        /// of the changes of their own race. Public: the tests.</summary>
        public void Year(int year)
        {
            LastEvents.Clear();
            var races = RaceEvent.Conf.Races.Select(r => r.Id).ToList();
            var mine = RaceEvent.GetRaceId(g.world?.playerUnit);
            for (var i = 0; i < races.Count; i++)
            {
                for (var j = i + 1; j < races.Count; j++)
                {
                    string a = races[i], b = races[j], pair = RaceConfigs.PairKey(a, b);
                    States.TryGetValue(pair, out var before);
                    var was = before?.Kind ?? RaceConflicts.Kind.None;
                    var next = Conf.Next(before, RaceEvent.RelationOf(a, b), year, Rnd.NextDouble());
                    States[pair] = next;
                    if (next.Kind == was) continue;
                    if (RaceConflicts.IsTruce(was, next.Kind))
                        RaceEvent.ChangeRelation(a, b, Conf.WarTruce);
                    var key = RaceConflicts.NewsKey(was, next.Kind);
                    if (key == null) continue;
                    var text = LocalTextHelper.LSF(key, RaceEvent.RaceName(a), RaceEvent.RaceName(b));
                    LastEvents.Add(text);
                    DebugHelper.WriteLine($"MyriadRaces-Conflicts: {pair} {was} -> {next.Kind} ({RaceEvent.RelationOf(a, b):0.#})");
                    if (mine != null && (mine == a || mine == b)) UITipItem.AddTip(text);
                }
            }
        }

        // ------------------------------------------------------------------ the month

        /// <summary>The clashes of the pairs at feud or war, the alliances, maybe an ambush of the player. Public: the tests.</summary>
        public void Month()
        {
            LastEvents.Clear();
            if (States.Count == 0 || RaceEvent.Instance == null) return;
            var byRace = LivingByRace();
            foreach (var kv in States.ToList())
            {
                var kind = kv.Value?.Kind ?? RaceConflicts.Kind.None;
                if (kind == RaceConflicts.Kind.None) continue;
                var ids = kv.Key.Split('|');
                if (ids.Length != 2 || !byRace.TryGetValue(ids[0], out var sideA) || !byRace.TryGetValue(ids[1], out var sideB)) continue;
                if (kind == RaceConflicts.Kind.Alliance)
                {
                    for (var n = 0; n < Conf.AlliancePairs; n++) Befriend(Pick(sideA), Pick(sideB));
                    continue;
                }
                for (var n = 0; n < Conf.ClashesOf(kind); n++)
                {
                    // a fighter of each side at most ClashGrades realms apart (a few tries: the realms of a small world may not match)
                    for (var tries = 0; tries < 5; tries++)
                    {
                        var a = Pick(sideA);
                        var b = a == null ? null : Pick(sideB.Where(x => !x.isDie && Math.Abs(x.GetGradeLvl() - a.GetGradeLvl()) <= Conf.ClashGrades).ToList());
                        if (a == null || a.isDie || b == null) continue;
                        Clash(a, b, kind);
                        break;
                    }
                }
            }
            if (!NoAmbush) MaybeAmbush(byRace);
        }

        //the living NPCs of each race (the player and the special NPCs of the game left out)
        private static Dictionary<string, List<WorldUnitBase>> LivingByRace()
        {
            var rs = new Dictionary<string, List<WorldUnitBase>>();
            foreach (var kv in RaceEvent.Instance.Races)
            {
                var w = g.world.unit.GetUnit(kv.Key);
                if (w == null || w.isDie || w.IsPlayer() || w.IsSpecialNpc()) continue;
                if (!rs.TryGetValue(kv.Value, out var list)) rs[kv.Value] = list = new List<WorldUnitBase>();
                list.Add(w);
            }
            return rs;
        }

        private static WorldUnitBase Pick(List<WorldUnitBase> units) => units == null || units.Count == 0 ? null : units[Rnd.Next(units.Count)];

        /// <summary>A clash of two NPCs of races at feud or war: the winner by battle power; the loser wounded or killed; they
        /// and the friends of the loser think less of each other. Public: the tests. Returns the winner.</summary>
        public WorldUnitBase Clash(WorldUnitBase a, WorldUnitBase b, RaceConflicts.Kind kind)
        {
            var soc = RaceSocietyEvent.Conf;
            var pa = RaceSocietyEvent.BattlePower(a);
            var pb = RaceSocietyEvent.BattlePower(b);
            var winA = Rnd.NextDouble() < soc.WinChance(soc.DuelPower(pa.Power, pa.Gear), soc.DuelPower(pb.Power, pb.Gear));
            var winner = winA ? a : b;
            var loser = winA ? b : a;
            RaceFortuneEvent.ClashWon(RaceEvent.GetRaceId(winner));
            RaceSocietyEvent.Intim(loser, winner, -Conf.ClashIntim);
            RaceSocietyEvent.Intim(winner, loser, -Conf.ClashIntim);
            RaceSocietyEvent.Friends(loser, winner, -Conf.ClashIntim);
            if (Rnd.NextDouble() < Conf.DeathOf(kind))
            {
                Note(LocalTextHelper.LSF("mr_conf_clash_death", winner.GetName(), loser.GetName()));
                loser.Die();
            }
            else
            {
                var max = loser.GetDynProperty(UnitDynPropertyEnum.HealthMax).value;
                var wound = Math.Min((int)Math.Round(max * Conf.ClashWound), loser.GetProperty<int>(UnitPropertyEnum.Health) - 1);
                if (wound > 0) loser.AddProperty<int>(UnitPropertyEnum.Health, -wound);
                Note(LocalTextHelper.LSF("mr_conf_clash", winner.GetName(), loser.GetName()));
            }
            return winner;
        }

        /// <summary>Two NPCs of allied races grow closer.</summary>
        public static void Befriend(WorldUnitBase a, WorldUnitBase b)
        {
            if (a == null || b == null) return;
            RaceSocietyEvent.Intim(a, b, Conf.AllianceIntim);
            RaceSocietyEvent.Intim(b, a, Conf.AllianceIntim);
        }

        private static void Note(string text)
        {
            LastEvents.Add(text);
            DebugHelper.WriteLine($"MyriadRaces-Conflicts: {text}");
        }

        // ------------------------------------------------------------------ the player

        /// <summary>A month: maybe an NPC of a race at feud or war with the player's ambushes them.</summary>
        private void MaybeAmbush(Dictionary<string, List<WorldUnitBase>> byRace)
        {
            var player = g.world?.playerUnit;
            var mine = RaceEvent.GetRaceId(player);
            if (player == null || mine == null) return;
            foreach (var race in byRace.Keys.ToList())
            {
                var kind = KindOf(mine, race);
                if (Rnd.NextDouble() >= Conf.AmbushOf(kind)) continue;
                var npc = Pick(Ambushers(byRace[race], player));
                if (npc == null) continue;
                Ambush(npc);
                return; // one a month at most
            }
        }

        /// <summary>The NPCs of a race who may ambush the player: at most AmbushGrades realms away, not of the player's sect.</summary>
        public static List<WorldUnitBase> Ambushers(IEnumerable<WorldUnitBase> units, WorldUnitBase player)
        {
            var school = RaceSocietyEvent.SchoolOf(player)?.schoolNameID;
            return units.Where(x => x != null && !x.isDie && Math.Abs(x.GetGradeLvl() - player.GetGradeLvl()) <= Conf.AmbushGrades
                && (school == null || RaceSocietyEvent.SchoolOf(x)?.schoolNameID != school)).ToList();
        }

        /// <summary>
        /// An NPC of an enemy race ambushes the player once the map is idle: a drama, then a real battle (the duel of
        /// RaceSocietyEvent: the one down yields or fights to the death, the player spares or kills a yielding NPC).
        /// Public: the tests.
        /// </summary>
        public void Ambush(WorldUnitBase npc)
        {
            var text = LocalTextHelper.LSF("mr_conf_ambush", npc.GetName(), RaceEvent.RaceName(RaceEvent.GetRaceId(npc)));
            Note(text);
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                if (npc.isDie || RaceSocietyEvent.Phase != RaceSocietyEvent.DuelPhase.None) return;
                DramaHelper.OpenDrama1(text, new List<string> { GameTool.LS("mr_conf_ambush_fight") },
                    x =>
                    {
                        RaceSocietyEvent.Begin(npc, null);
                        RaceSocietyEvent.DuelIsAmbush = true;
                    }, npc, g.world.playerUnit, 1);
                AmbushShown = npc.GetUnitId();
            });
        }
    }
}
