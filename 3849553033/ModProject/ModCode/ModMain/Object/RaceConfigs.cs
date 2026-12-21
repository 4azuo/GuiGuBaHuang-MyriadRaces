using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The races of Myriad Races, read from ModConf/races_configs.json (RaceEvent). No game types here: the unit tests read
    /// this class and its formulas outside the game.
    /// </summary>
    public class RaceConfigs
    {
        public const string FILE = "races_configs.json";

        /// <summary>One race.</summary>
        public class Race
        {
            /// <summary>Id of the race (human, demon, devil, spirit, dragon, ghost): texts mr_race_&lt;Id&gt;...</summary>
            public string Id { get; set; }
            /// <summary>The destiny (race_roleCreateFeature.json) that shows the race and holds its stats.</summary>
            public int Destiny { get; set; }
            /// <summary>Chance in % that a new NPC is of this race (the chances are weights: they need not add up to 100).</summary>
            public float NpcChance { get; set; }
            /// <summary>% of the lifespan each realm gives (RoleGrade growAddLife) added, or taken when negative, for every realm reached.</summary>
            public float LifePerRealm { get; set; }
            /// <summary>% of the unit's rate of intimacy (UnitDynPropertyEnum.IntimRate) added, or taken when negative.</summary>
            public float IntimRate { get; set; }
            /// <summary>% of the unit's rate of hatred (UnitDynPropertyEnum.HateRate) added, or taken when negative.</summary>
            public float HateRate { get; set; }
            /// <summary>Months a mother of this race carries a child (the births of Taoist, TaoistApi 2; 0: Taoist's own).</summary>
            public int Gestation { get; set; }
            /// <summary>Lasting resistances (%) to the statuses of the forged arts of Dao of Creation (DocApi.StatusNames:
            /// Burn, Poison, Bleed, Chill, Freeze, Paralyze, Stun, ArmorBreak, Weaken, Knockback, Seal, Root, Blind; All).</summary>
            public Dictionary<string, int> StatusResist { get; set; } = new Dictionary<string, int>();
            /// <summary>Special stats of the battle pipeline of Taoist (TaoistApi.StatNames: Nullify, EvadeChance, BlockChanceMax,
            /// SCritChance, StealHp, Manashield, SkillCD...): a share of the base of the stat and / or a flat value.</summary>
            public Dictionary<string, TaoistStat> TaoistStats { get; set; } = new Dictionary<string, TaoistStat>();
        }

        /// <summary>A special stat of Taoist given by a race: Flat + Base x the base of the stat for the unit
        /// (TaoistApi.GetStatBase: what a refine slot scales) + PerRealm x the realm; Floor: rounded down (charges);
        /// Min: at least this (when the value is above 0).</summary>
        public class TaoistStat
        {
            public double Base { get; set; }
            public double Flat { get; set; }
            public double PerRealm { get; set; }
            public bool Floor { get; set; }
            public double Min { get; set; }
        }

        /// <summary>The value of a special stat of Taoist from its rule and the base of the stat for the unit.</summary>
        public static double TaoistValue(TaoistStat s, double statBase, int grade = 0)
        {
            if (s == null) return 0d;
            var v = s.Flat + s.Base * statBase + s.PerRealm * grade;
            if (s.Floor) v = Math.Floor(v);
            if (s.Min > 0d && (s.Base > 0d || s.Flat > 0d || s.PerRealm > 0d)) v = Math.Max(s.Min, v);
            return v;
        }

        /// <summary>
        /// The lifespan (months) a race gives a unit of realm <paramref name="grade"/>: LifePerRealm % of the lifespan of
        /// every realm from 1 to grade; <paramref name="lifeByGrade"/>[g] = the lifespan realm g gives (index 0 unused).
        /// </summary>
        public static int LifeBonus(Race race, int[] lifeByGrade, int grade)
        {
            if (race == null || lifeByGrade == null || race.LifePerRealm == 0f) return 0;
            var sum = 0d;
            for (var g = 1; g <= grade && g < lifeByGrade.Length; g++) sum += lifeByGrade[g];
            return (int)Math.Round(sum * race.LifePerRealm / 100d);
        }

        /// <summary>The birth rules of Taoist (TaoistApi.RegisterBirthProvider) for a mother of a race: { chance multiplier,
        /// gestation months, twin multiplier }, 0 = unchanged; only the gestation is set (cut to 1..120).</summary>
        public static double[] BirthOf(Race mother)
        {
            var months = mother == null || mother.Gestation <= 0 ? 0 : Math.Max(1, Math.Min(120, mother.Gestation));
            return new double[] { 0d, months, 0d };
        }

        /// <summary>The race of a child from the races of its parents (null: unknown) and a draw r in [0, 1): the race of a
        /// parent, half and half when they differ; null when neither is known (the child then gets a race as any NPC).</summary>
        public static string ChildRace(string fatherRace, string motherRace, double r)
        {
            if (fatherRace == null) return motherRace;
            if (motherRace == null) return fatherRace;
            return r < 0.5d ? motherRace : fatherRace;
        }

        /// <summary>How the relations between the races are counted (RaceRelations).</summary>
        public class _Relations
        {
            /// <summary>Starting relation of two races ("a|b", ids in any order; missing pairs: 0), from -100 to 100.</summary>
            public Dictionary<string, float> Prior { get; set; } = new Dictionary<string, float>();
            /// <summary>Weight of the prior against the weight of the relations of the units (a large one: the relation moves slowly).</summary>
            public float PriorWeight { get; set; } = 50f;
            /// <summary>Influence of a unit: (1 + realm) ^ GradePower...</summary>
            public float GradePower { get; set; } = 1.5f;
            /// <summary>... x the factor of its post in its sect (SchoolPostType names: SchoolMain, BigElders, Elders, Inherit, In, Out)...</summary>
            public Dictionary<string, float> PostFactor { get; set; } = new Dictionary<string, float>();
            /// <summary>... x (1 + min(reputation, ReputationCap) / ReputationScale).</summary>
            public float ReputationCap { get; set; } = 5000f;
            public float ReputationScale { get; set; } = 2500f;
            /// <summary>The relations across the players' worlds (docs/MyriadRaces/07-Race-Relations.md): how far a pair moves
            /// towards them every game month (a new save starts at them)...</summary>
            public float WebPullPerMonth { get; set; } = 1f;
            /// <summary>... only for pairs of at least this many worlds (fewer: one player would steer every world).</summary>
            public int WebMinWorlds { get; set; } = 3;
        }

        /// <summary>A race that takes lifespan (LifePerRealm below 0) leaves a unit at least this many months to live (it never
        /// ends a life at once; the unit then dies of old age as usual).</summary>
        public int MinLifeLeft { get; set; } = 60;

        /// <summary>The races, in the order of the choice window.</summary>
        public List<Race> Races { get; set; } = new List<Race>();
        /// <summary>The relations between the races.</summary>
        public _Relations Relations { get; set; } = new _Relations();

        /// <summary>The race of an id (null when unknown).</summary>
        public Race Get(string id) => id == null ? null : Races.FirstOrDefault(x => x.Id == id);

        /// <summary>The race of a destiny id (null when none).</summary>
        public Race ByDestiny(int destiny) => Races.FirstOrDefault(x => x.Destiny == destiny);

        /// <summary>The race of a random draw r in [0, 1): by the weights NpcChance (null without races).</summary>
        public Race Pick(double r) => Pick(r, null);

        /// <summary>A race by the chances of the NPCs, each chance x factor(race id) (null: x 1; the cohesion of the races,
        /// RaceFortuneEvent.BirthFactor).</summary>
        public Race Pick(double r, Func<string, double> factor)
        {
            double Chance(Race x) => Math.Max(0d, x.NpcChance * (factor == null ? 1d : Math.Max(0d, factor(x.Id))));
            var total = Races.Sum(Chance);
            if (total <= 0d) return Races.FirstOrDefault();
            var at = Math.Max(0d, Math.Min(0.999999d, r)) * total;
            foreach (var race in Races)
            {
                at -= Chance(race);
                if (at < 0d) return race;
            }
            return Races.Last();
        }

        /// <summary>Key of a pair of races ("a|b", ids in order).</summary>
        public static string PairKey(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        /// <summary>A relation (or a shift) moved by a shift, within -100..100.</summary>
        public static float Shifted(float relation, float shift) => (float)Math.Round(Math.Max(-100d, Math.Min(100d, (double)relation + shift)), 1);

        /// <summary>The prior of a pair (0 when not set).</summary>
        public float PriorOf(string a, string b)
        {
            if (Relations?.Prior == null) return 0f;
            if (Relations.Prior.TryGetValue(PairKey(a, b), out var v)) return v;
            if (Relations.Prior.TryGetValue(a + "|" + b, out v) || Relations.Prior.TryGetValue(b + "|" + a, out v)) return v;
            return 0f;
        }

        /// <summary>Influence of a unit from its realm (1..10), its post in its sect (SchoolPostType name, null: none) and its reputation.</summary>
        public double Influence(int grade, string post, double reputation)
        {
            var r = Relations ?? new _Relations();
            var f = post != null && r.PostFactor != null && r.PostFactor.TryGetValue(post, out var pf) ? pf : 1f;
            var rep = Math.Max(0d, Math.Min(r.ReputationCap, reputation));
            return Math.Pow(1 + Math.Max(0, grade), r.GradePower) * f * (1d + (r.ReputationScale > 0 ? rep / r.ReputationScale : 0d));
        }

        /// <summary>
        /// The relations of every pair of races from the intimacies of the units: the prior of the pair, plus how much the
        /// units of the two races like each other more (or less) than the units of the world like each other in general
        /// (every sample, one race too, makes that baseline). Means weighted by the influences of the two units of a sample
        /// (their geometric mean); the difference counts in proportion to w / (w + PriorWeight), w the weight of the pair's
        /// samples; from -100 to 100.
        /// </summary>
        public Dictionary<string, float> CountRelations(IEnumerable<(string RaceA, string RaceB, double Intim, double InfluenceA, double InfluenceB)> samples)
        {
            var sum = new Dictionary<string, double>();
            var weight = new Dictionary<string, double>();
            double allSum = 0d, allWeight = 0d;
            foreach (var s in samples)
            {
                if (s.RaceA == null || s.RaceB == null) continue;
                var w = Math.Sqrt(Math.Max(0d, s.InfluenceA) * Math.Max(0d, s.InfluenceB));
                if (w <= 0d) continue;
                var intim = Math.Max(-100d, Math.Min(100d, s.Intim));
                allSum += w * intim;
                allWeight += w;
                if (s.RaceA == s.RaceB) continue;
                var k = PairKey(s.RaceA, s.RaceB);
                sum[k] = (sum.TryGetValue(k, out var a) ? a : 0d) + w * intim;
                weight[k] = (weight.TryGetValue(k, out var b) ? b : 0d) + w;
            }
            var baseline = allWeight > 0d ? allSum / allWeight : 0d;
            var pw = Math.Max(0d, Relations?.PriorWeight ?? 0f);
            var rs = new Dictionary<string, float>();
            for (var i = 0; i < Races.Count; i++)
                for (var j = i + 1; j < Races.Count; j++)
                {
                    var k = PairKey(Races[i].Id, Races[j].Id);
                    var prior = PriorOf(Races[i].Id, Races[j].Id);
                    var w = weight.TryGetValue(k, out var b) ? b : 0d;
                    var v = w <= 0d ? prior : prior + (sum[k] / w - baseline) * (w / (w + pw));
                    rs[k] = (float)Math.Round(Math.Max(-100d, Math.Min(100d, v)), 1);
                }
            return rs;
        }
    }
}
