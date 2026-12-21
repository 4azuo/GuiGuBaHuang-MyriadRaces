using MOD_tzPClH.Const;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The fortune of the races (族运, docs/MyriadRaces/10-Bloodlines.md, ModConf/bloodline_configs.json): points of each race
    /// in a world, moved every year by its strength (its share of the influence of the living units, RaceEvent.InfluenceOf),
    /// the clashes its NPCs won (RaceConflictEvent) and the realms the player of that race reached. Its tier (0..5) gives every
    /// member of the race a little: special stats of Taoist (RaceEvent.RaceStatOf) and intimacy (RaceEvent.SocialBonus). The
    /// player sees the fortune of their own race in the bloodline window; it is sent with the character code.
    /// The cohesion of each race (内聚, RaceFortuneEvent.Cohesion.cs) scales its fortune for the tier; its council of elders
    /// (族老) and the Race affairs window of an elder: RaceFortuneEvent.Affairs.cs.
    /// </summary>
    [Cache(ModConst.RACE_FORTUNE_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public partial class RaceFortuneEvent : ModEvent
    {
        public static RaceFortuneEvent Instance { get; set; }

        /// <summary>The fortune of each race.</summary>
        public Dictionary<string, float> Fortune { get; set; } = new Dictionary<string, float>();
        /// <summary>Clashes won by the NPCs of each race since the last year.</summary>
        public Dictionary<string, int> ClashesWon { get; set; } = new Dictionary<string, int>();
        /// <summary>Realms the player reached since the last year, by their race.</summary>
        public Dictionary<string, int> PlayerRealmsOf { get; set; } = new Dictionary<string, int>();
        /// <summary>Game year of the last count (-1: never).</summary>
        public int Year { get; set; } = -1;

        private static RaceBloodline Conf => RaceBloodlineEvent.Conf;

        /// <summary>A world without fortune yet: counted at once (settled: as after many years).</summary>
        public override void OnLoadGame()
        {
            base.OnLoadGame();
            ResetHunt();
            try
            {
                if (Year < 0) Count(true);
                else
                {
                    // a save of an older version: the cohesion at its baseline, the council counted
                    foreach (var r in RaceEvent.Conf.Races)
                        if (!Cohesion.ContainsKey(r.Id)) CohesionYear(r.Id, true, 0);
                    if (Council.Count == 0) CountCouncil(false);
                }
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        public override void OnYearly()
        {
            base.OnYearly();
            try { Count(false); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The fortune of every race after a year (<paramref name="settle"/>: where it would settle, for a new world).
        /// Public: the tests.</summary>
        public void Count(bool settle)
        {
            if (RaceEvent.Instance == null || RaceEvent.Conf.Races.Count == 0) return;
            var influence = new Dictionary<string, double>();
            foreach (var kv in RaceEvent.Instance.Races)
            {
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w == null || w.isDie) continue;
                try { influence[kv.Value] = (influence.TryGetValue(kv.Value, out var v) ? v : 0d) + RaceEvent.InfluenceOf(w); }
                catch (Exception) { }
            }
            var strengths = RaceBloodline.Strengths(RaceEvent.Conf.Races.Select(r => r.Id), influence);
            foreach (var s in strengths)
            {
                var before = Fortune.TryGetValue(s.Key, out var f) ? f : 0f;
                var clashes = ClashesWon.TryGetValue(s.Key, out var c) ? c : 0;
                var realms = PlayerRealmsOf.TryGetValue(s.Key, out var r) ? r : 0;
                Fortune[s.Key] = settle && Conf.FortuneDecay > 0f
                    ? (float)Math.Round(Conf.FortuneGain * s.Value / Conf.FortuneDecay, 1)
                    : Conf.NextFortune(before, s.Value, clashes, realms);
                CohesionYear(s.Key, settle, clashes);
            }
            ClashesWon.Clear();
            PlayerRealmsOf.Clear();
            Year = GameHelper.GetGameYear();
            ForgetKinslayers();
            CountCouncil(!settle);
            DebugHelper.WriteLine($"MyriadRaces-Fortune: year {Year}: " + string.Join(", ", Fortune.Select(x => $"{x.Key} {x.Value:0} x{Conf.Cohesion.FortuneFactor(CohesionOf(x.Key)):0.00} ({TierOf(x.Key)}, cohesion {CohesionOf(x.Key):0.#})")));
            var p = g.world?.playerUnit;
            if (p != null) RaceEvent.Reapply(p);
            AchievementHelper.CheckAll();
        }

        /// <summary>The fortune of a race (0: none).</summary>
        public static float FortuneOf(string race) => race != null && Instance != null && Instance.Fortune.TryGetValue(race, out var f) ? f : 0f;

        /// <summary>The fortune of a race as its tier counts it: x the factor of its cohesion.</summary>
        public static float EffectiveFortuneOf(string race) => (float)(FortuneOf(race) * Conf.Cohesion.FortuneFactor(CohesionOf(race)));

        /// <summary>The tier of the fortune of a race (0..5), its cohesion counted.</summary>
        public static int TierOf(string race) => Conf.FortuneTierOf(EffectiveFortuneOf(race));

        /// <summary>The special stat of Taoist the fortune of a race gives each of its members.</summary>
        public static double StatOf(string race, string stat)
        {
            var t = TierOf(race);
            return t <= 0 || Conf.FortuneStats == null || !Conf.FortuneStats.TryGetValue(stat, out var v) ? 0d : v * t;
        }

        /// <summary>% of the rate of intimacy the fortune of a race gives each of its members.</summary>
        public static double IntimPct(string race) => TierOf(race) * (double)Conf.FortuneIntim;

        /// <summary>A clash won by an NPC of a race (RaceConflictEvent.Clash).</summary>
        public static void ClashWon(string race)
        {
            if (Instance == null || race == null) return;
            Instance.ClashesWon[race] = (Instance.ClashesWon.TryGetValue(race, out var n) ? n : 0) + 1;
        }

        /// <summary>Realms the player of a race reached (RaceBloodlineEvent.Realms).</summary>
        public static void PlayerRealms(string race, int realms)
        {
            if (Instance == null || race == null || realms <= 0) return;
            Instance.PlayerRealmsOf[race] = (Instance.PlayerRealmsOf.TryGetValue(race, out var n) ? n : 0) + realms;
            Contribute(race, Conf.FortunePlayer * realms);
        }

        /// <summary>The tier of every race (the character code).</summary>
        public static Dictionary<string, int> Tiers() =>
            RaceEvent.Conf.Races.ToDictionary(r => r.Id, r => TierOf(r.Id));
    }
}
