using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The cohesion of each race (内聚, docs/MyriadRaces/10-Bloodlines.md, "Cohesion" of ModConf/bloodline_configs.json): the
    /// race against itself, from -100 (civil war) to 100 (united). It drops when a member kills a member of the same race or
    /// a storyline of Taoist pits the race against itself, drifts every year back to its baseline (how much the members of the
    /// race like each other more than the units of the world do), and rises when an elder mediates or punishes a kinslayer
    /// and when its NPCs win clashes. It scales the fortune of the race (its tier: what every member gets) and, when low, the
    /// share of the race among the new cultivators. The strongest members of a race are its council of elders (族老), the
    /// player among them when they rank so (or by their bloodline and what they did for the race); only an elder sees the
    /// Race affairs window. No game types here: the unit tests read this class outside the game (RaceFortuneEvent applies it).
    /// </summary>
    public class RaceCohesion
    {
        public const float MIN = -100f;
        public const float MAX = 100f;

        /// <summary>The baseline of every race (before the intimacies of its members), and how much the members of a race
        /// liking each other more than the units of the world do (points of intimacy) moves it.</summary>
        public float Base { get; set; } = 20f;
        public float KinWeight { get; set; } = 0.5f;
        /// <summary>The share of the distance to the baseline made up every year.</summary>
        public float Drift { get; set; } = 0.15f;

        /// <summary>A member killed by an NPC of the same race; by the player (of that race).</summary>
        public float Kill { get; set; } = -4f;
        public float PlayerKill { get; set; } = -8f;
        /// <summary>A clash with another race won by an NPC of the race.</summary>
        public float ClashWon { get; set; } = 0.5f;
        /// <summary>The years a kinslayer is remembered (alive) for the elders to punish.</summary>
        public int KinslayerYears { get; set; } = 10;

        /// <summary>The fortune of a race counts x (1 + cohesion / 100 x FortuneScale) for its tier.</summary>
        public float FortuneScale { get; set; } = 0.3f;
        /// <summary>A race below 0 is born less: its share of the new cultivators x (1 + cohesion / 100 x BirthScale).</summary>
        public float BirthScale { get; set; } = 0.5f;

        /// <summary>The seats of the council of elders of a race.</summary>
        public int Seats { get; set; } = 5;
        /// <summary>The other way to a seat for the player: this bloodline level and this contribution to the fortune of the
        /// race (FortunePlayer a realm reached, ContributionClash a member of another race defeated in a battle).</summary>
        public int ElderBloodline { get; set; } = 6;
        public float ElderContribution { get; set; } = 60f;
        public float ContributionClash { get; set; } = 3f;

        /// <summary>Mediation by an elder: MediatePrice spirit stones x the realm of the player, +MediateGain, once in
        /// MediateMonths.</summary>
        public int MediatePrice { get; set; } = 1500;
        public float MediateGain { get; set; } = 8f;
        public int MediateMonths { get; set; } = 12;
        /// <summary>A kinslayer expelled by an elder (and the reputation it loses); one hunted down (defeated in a duel).</summary>
        public float Expel { get; set; } = 4f;
        public int ExpelReputation { get; set; } = 50;
        public float Hunt { get; set; } = 10f;

        /// <summary>The entries of the log of each race kept.</summary>
        public int LogSize { get; set; } = 30;
        /// <summary>The labels of a cohesion: below the first civil war, then divided, then stable, from the last united.</summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> Labels { get; set; } = new List<float> { -50f, 0f, 50f };

        /// <summary>A cohesion kept within -100..100 (one decimal).</summary>
        public static float Clamp(double v) => (float)Math.Round(Math.Max(MIN, Math.Min(MAX, v)), 1);

        /// <summary>The baseline of a race (kin: how much more its members like each other than the world does, null: unknown).</summary>
        public float Baseline(double? kin) => Clamp(Base + KinWeight * (kin ?? 0d));

        /// <summary>The cohesion after a year: the drifts back towards the baseline, then the clashes won.</summary>
        public float NextYear(float cohesion, float baseline, int clashesWon) =>
            Clamp(cohesion + (baseline - cohesion) * Math.Max(0f, Math.Min(1f, Drift)) + ClashWon * Math.Max(0, clashesWon));

        /// <summary>The factor of the fortune of a race for its tier.</summary>
        public double FortuneFactor(float cohesion) => Math.Max(0d, 1d + Clamp(cohesion) / 100d * FortuneScale);

        /// <summary>The factor of the share of a race among the new cultivators (only a cohesion below 0 lowers it).</summary>
        public double BirthFactor(float cohesion) => Math.Max(0d, 1d + Math.Min(0f, Clamp(cohesion)) / 100d * BirthScale);

        /// <summary>The label of a cohesion: 0 civil war, 1 divided, 2 stable, 3 united.</summary>
        public int LabelOf(float cohesion)
        {
            var l = 0;
            for (var i = 0; i < Labels.Count; i++)
                if (cohesion >= Labels[i]) l = i + 1;
            return l;
        }

        /// <summary>The cost of a mediation for a player of a realm.</summary>
        public int MediateCost(int grade) => MediatePrice * Math.Max(1, grade);

        /// <summary>A mediation is possible at month m (counted from year 0) after one at month last (-1: never).</summary>
        public bool MayMediate(int last, int now) => last < 0 || now - last >= Math.Max(0, MediateMonths);

        /// <summary>A member of a race as the council sees it.</summary>
        public class Candidate
        {
            public string Id { get; set; }
            public int Grade { get; set; }
            public int Bloodline { get; set; }
            public int Fame { get; set; }
            public bool IsPlayer { get; set; }
        }

        /// <summary>The council of a race: the Seats strongest (realm, then bloodline level, then fame; ties: the id), and the
        /// player in the last seat when they are not among them but reach ElderBloodline with ElderContribution.</summary>
        public List<string> Council(IEnumerable<Candidate> members, float playerContribution)
        {
            var all = (members ?? Enumerable.Empty<Candidate>()).Where(m => m?.Id != null).ToList();
            var seats = Math.Max(0, Seats);
            var rs = all.OrderByDescending(m => m.Grade).ThenByDescending(m => m.Bloodline).ThenByDescending(m => m.Fame)
                .ThenBy(m => m.Id, StringComparer.Ordinal).Take(seats).Select(m => m.Id).ToList();
            var player = all.FirstOrDefault(m => m.IsPlayer);
            if (seats > 0 && player != null && !rs.Contains(player.Id) && player.Bloodline >= ElderBloodline && playerContribution >= ElderContribution)
            {
                if (rs.Count >= seats) rs.RemoveAt(rs.Count - 1);
                rs.Add(player.Id);
            }
            return rs;
        }

        /// <summary>How much more the members of each race like each other than the units of the world do (the mean intimacy of
        /// the samples within a race minus the mean of every sample; weighted as RaceConfigs.CountRelations).</summary>
        public static Dictionary<string, double> KinOf(IEnumerable<(string RaceA, string RaceB, double Intim, double InfluenceA, double InfluenceB)> samples)
        {
            var sum = new Dictionary<string, double>();
            var weight = new Dictionary<string, double>();
            double allSum = 0d, allWeight = 0d;
            foreach (var s in samples ?? Enumerable.Empty<(string, string, double, double, double)>())
            {
                if (s.RaceA == null || s.RaceB == null) continue;
                var w = Math.Sqrt(Math.Max(0d, s.InfluenceA) * Math.Max(0d, s.InfluenceB));
                if (w <= 0d) continue;
                var intim = Math.Max(-100d, Math.Min(100d, s.Intim));
                allSum += w * intim;
                allWeight += w;
                if (s.RaceA != s.RaceB) continue;
                sum[s.RaceA] = (sum.TryGetValue(s.RaceA, out var a) ? a : 0d) + w * intim;
                weight[s.RaceA] = (weight.TryGetValue(s.RaceA, out var b) ? b : 0d) + w;
            }
            var baseline = allWeight > 0d ? allSum / allWeight : 0d;
            return sum.ToDictionary(x => x.Key, x => Math.Round(x.Value / weight[x.Key] - baseline, 1));
        }
    }

    /// <summary>A line of the log of the cohesion of a race: when, what (a localText key, or a key of Taoist), who, how much.</summary>
    public class CohesionEntry
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string Cause { get; set; }
        public string Who { get; set; }
        public float Delta { get; set; }
    }

    /// <summary>An NPC who killed a member of their own race, kept for the elders (alive, KinslayerYears).</summary>
    public class Kinslayer
    {
        public string Race { get; set; }
        public int Year { get; set; }
        public int Kills { get; set; }
        public string LastVictim { get; set; }
    }
}
