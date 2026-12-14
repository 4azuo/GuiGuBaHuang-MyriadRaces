using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// How each race grows (docs/MyriadRaces/10-Bloodlines.md, ModConf/bloodline_configs.json): the bloodline of a unit
    /// (its level 0..9 from points: realms reached, awakenings, essences of its own race, inheritances), the foreign blood
    /// devoured from the essences of other races (a share of their strengths, never their weaknesses, with its impurity and
    /// backlash), the fortune of each race in a world, the drops of the essences. No game types here: the unit tests read
    /// this class and its formulas outside the game (RaceBloodlineEvent, RaceFortuneEvent apply them).
    /// </summary>
    public class RaceBloodline
    {
        public const string FILE = "bloodline_configs.json";

        // ------------------------------------------------------------------ the bloodline

        /// <summary>Points a level needs (index = level; index 0 = 0): the last index is the highest level.</summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<int> LevelPoints { get; set; } = new List<int> { 0, 100, 250, 450, 700, 1000, 1400, 1900, 2500, 3200 };
        /// <summary>The levels of an awakening (a tip, the journal of the website, the achievements).</summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<int> AwakenLevels { get; set; } = new List<int> { 3, 6, 9 };
        /// <summary>A level adds this share of the strengths of the own race (its special stats of Taoist and its resistances to
        /// the statuses of Dao of Creation): 0.05 = +5 % a level, +45 % at level 9.</summary>
        public float StatPerLevel { get; set; } = 0.05f;
        /// <summary>A level adds this % of the lifespan every realm reached gives (for any race).</summary>
        public float LifePerLevel { get; set; } = 0.5f;
        /// <summary>Points of a new realm: RealmPoints x the realm (1..10).</summary>
        public int RealmPoints { get; set; } = 20;
        /// <summary>Every year a unit of realm 2 and up may awaken its bloodline: AwakenChance x realm / 10...</summary>
        public float AwakenChance { get; set; } = 0.06f;
        /// <summary>... for AwakenPoints points...</summary>
        public int AwakenPoints { get; set; } = 80;
        /// <summary>... and an awakening may be an ancestral return (返祖): AncestralTimes times the points.</summary>
        public float AncestralChance { get; set; } = 0.05f;
        public int AncestralTimes { get; set; } = 4;
        /// <summary>An essence of one's own race devoured: points of the bloodline (purity), no impurity.</summary>
        public int SameRacePoints { get; set; } = 60;
        /// <summary>An inheritance (传承) of an elder of the own race accepted: points of the bloodline.</summary>
        public int InheritPoints { get; set; } = 150;

        /// <summary>The level of a number of points (0..the last level).</summary>
        public int LevelOf(int points)
        {
            var lv = 0;
            for (var i = 1; i < LevelPoints.Count; i++)
                if (points >= LevelPoints[i]) lv = i;
            return lv;
        }

        /// <summary>The highest level.</summary>
        public int MaxLevel => Math.Max(0, LevelPoints.Count - 1);

        /// <summary>The points the next level needs (-1: at the highest level).</summary>
        public int NextPoints(int points)
        {
            var lv = LevelOf(points);
            return lv >= MaxLevel ? -1 : LevelPoints[lv + 1];
        }

        /// <summary>The awakening levels crossed from <paramref name="before"/> to <paramref name="after"/> points.</summary>
        public List<int> Awakened(int before, int after)
        {
            int a = LevelOf(before), b = LevelOf(after);
            return AwakenLevels.Where(x => x > a && x <= b).OrderBy(x => x).ToList();
        }

        /// <summary>x the strengths of the own race at a level (1 at level 0).</summary>
        public double OwnScale(int level) => 1d + Math.Max(0, level) * StatPerLevel;

        /// <summary>The lifespan (months) the bloodline gives a unit: LifePerLevel % x level of the lifespan of every realm from
        /// 1 to grade (<paramref name="lifeByGrade"/>[g] = the lifespan realm g gives).</summary>
        public int LifeBonus(int level, int[] lifeByGrade, int grade)
        {
            if (level <= 0 || lifeByGrade == null || LifePerLevel == 0f) return 0;
            var sum = 0d;
            for (var g = 1; g <= grade && g < lifeByGrade.Length; g++) sum += lifeByGrade[g];
            return (int)Math.Round(sum * level * LifePerLevel / 100d);
        }

        /// <summary>The points of a new realm (and of all the realms skipped since <paramref name="lastGrade"/>).</summary>
        public int RealmGain(int lastGrade, int grade)
        {
            var n = 0;
            for (var g = Math.Max(0, lastGrade) + 1; g <= grade; g++) n += RealmPoints * g;
            return n;
        }

        /// <summary>A year of a unit of realm <paramref name="grade"/>: the points of an awakening (0: none) from two draws in [0, 1).</summary>
        public int AwakenGain(int grade, double r1, double r2)
        {
            if (grade < 2 || r1 >= AwakenChance * grade / 10d) return 0;
            return r2 < AncestralChance ? AwakenPoints * Math.Max(1, AncestralTimes) : AwakenPoints;
        }

        // ------------------------------------------------------------------ devouring blood essence (吞噬精血)

        /// <summary>Points of foreign blood of one essence before the diminishing returns.</summary>
        public float DevourPoints { get; set; } = 40f;
        /// <summary>The diminishing returns: a devour gives DevourPoints / (1 + points of that race / DevourHalf).</summary>
        public float DevourHalf { get; set; } = 300f;
        /// <summary>The foreign blood of one race is at most ForeignCapPerGrade x the realm of the devourer.</summary>
        public float ForeignCapPerGrade { get; set; } = 70f;
        /// <summary>The points of the tiers of a foreign blood (1..3) and the share of the strengths of that race each gives.</summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> ForeignTiers { get; set; } = new List<float> { 100f, 300f, 600f };
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> ForeignShares { get; set; } = new List<float> { 0.15f, 0.3f, 0.5f };
        /// <summary>Impurity of one devoured essence, x (1 + |relation| / 100) when the races are hostile, / the tolerance of the
        /// devourer's race.</summary>
        public float ImpurityPer { get; set; } = 12f;
        /// <summary>The tolerance of each race (a missing one: 1). Devil high, Spirit low.</summary>
        public Dictionary<string, float> Tolerance { get; set; } = new Dictionary<string, float>();
        /// <summary>From this impurity the foreign blood strikes back (反噬) every month: BacklashHealth of the max health lost
        /// (never below 1 health), a heart demon told.</summary>
        public float ImpurityMax { get; set; } = 100f;
        public float BacklashHealth { get; set; } = 0.05f;
        /// <summary>Impurity cleansed by itself every month (seclusion of the body).</summary>
        public float ImpurityDecay { get; set; } = 1.5f;
        /// <summary>The cleansing of the player: CleanseAmount impurity for CleansePrice x realm spirit stones.</summary>
        public float CleanseAmount { get; set; } = 25f;
        public int CleansePrice { get; set; } = 300;
        /// <summary>A devour lowers the relation of the two races by this (the race devoured hears of it).</summary>
        public int DevourRelation { get; set; } = -1;
        /// <summary>Every year an NPC of realm 3 and up may devour an essence of a race hostile to its own: this chance (by race;
        /// missing: NpcDevourChance).</summary>
        public float NpcDevourChance { get; set; } = 0.02f;
        public Dictionary<string, float> NpcDevourByRace { get; set; } = new Dictionary<string, float>();

        /// <summary>The foreign points one devour adds (the diminishing returns, the cap by the realm).</summary>
        public float DevourGain(float points, int grade)
        {
            var gain = DevourPoints / (1f + Math.Max(0f, points) / Math.Max(1f, DevourHalf));
            var cap = ForeignCapPerGrade * Math.Max(1, grade);
            return (float)Math.Round(Math.Max(0f, Math.Min(gain, cap - points)), 1);
        }

        /// <summary>The tier (0..3) of foreign points.</summary>
        public int TierOf(float points)
        {
            var t = 0;
            for (var i = 0; i < ForeignTiers.Count; i++)
                if (points >= ForeignTiers[i]) t = i + 1;
            return t;
        }

        /// <summary>The share of the strengths of a race foreign points give (0 below the first tier).</summary>
        public double ShareOf(float points)
        {
            var t = TierOf(points);
            return t <= 0 || t > ForeignShares.Count ? 0d : ForeignShares[t - 1];
        }

        /// <summary>The impurity one devour adds: by the relation of the two races and the tolerance of the devourer's race.</summary>
        public float ImpurityOf(string devourerRace, float relation)
        {
            var tol = devourerRace != null && Tolerance != null && Tolerance.TryGetValue(devourerRace, out var t) && t > 0f ? t : 1f;
            var hostile = relation < 0f ? 1f + Math.Min(100f, -relation) / 100f : 1f;
            return (float)Math.Round(ImpurityPer * hostile / tol, 1);
        }

        /// <summary>The chance an NPC of a race devours an essence in a year.</summary>
        public float NpcDevourOf(string race) =>
            race != null && NpcDevourByRace != null && NpcDevourByRace.TryGetValue(race, out var c) ? c : NpcDevourChance;

        /// <summary>The spirit stones of one cleansing for the player of realm <paramref name="grade"/>.</summary>
        public int CleanseCost(int grade) => CleansePrice * Math.Max(1, grade);

        // ------------------------------------------------------------------ the essences (items)

        /// <summary>The item of the blood essence of each race (blood_itemProps.json).</summary>
        public Dictionary<string, int> EssenceItems { get; set; } = new Dictionary<string, int>();
        /// <summary>A unit of a race killed by the player in a battle that counts leaves essences: DropChance + DropPerGrade x
        /// its realm...</summary>
        public float DropChance { get; set; } = 0.15f;
        public float DropPerGrade { get; set; } = 0.05f;
        /// <summary>... 1 + realm / DropCountGrades of them.</summary>
        public int DropCountGrades { get; set; } = 4;

        /// <summary>The essences a kill leaves (0: none) from a draw in [0, 1).</summary>
        public int DropOf(int grade, double r)
        {
            if (r >= Math.Min(1d, DropChance + DropPerGrade * Math.Max(0, grade))) return 0;
            return 1 + Math.Max(0, grade) / Math.Max(1, DropCountGrades);
        }

        /// <summary>The text key of the name of the essence of a race.</summary>
        public static string EssenceKey(string race) => "mr_blood_item_" + race;

        /// <summary>The race of an essence item (null: not an essence).</summary>
        public string RaceOfItem(int itemId) => EssenceItems?.FirstOrDefault(x => x.Value == itemId).Key;

        // ------------------------------------------------------------------ inheritance (传承)

        /// <summary>Every year the player may meet an elder of their race (realm InheritGrades above theirs or more, not met
        /// before, no hatred to the player) who offers an inheritance: this chance.</summary>
        public float InheritChance { get; set; } = 0.12f;
        public int InheritGrades { get; set; } = 1;

        // ------------------------------------------------------------------ the fortune of the races (族运)

        /// <summary>The fortune of a race moves every year: x (1 - FortuneDecay) + FortuneGain x its strength (its share of the
        /// influence of the world x the number of races: 1 = an average race), + FortuneClash a clash won by one of its NPCs,
        /// + FortunePlayer a new realm of the player for the player's race.</summary>
        public float FortuneDecay { get; set; } = 0.2f;
        public float FortuneGain { get; set; } = 200f;
        public float FortuneClash { get; set; } = 3f;
        public float FortunePlayer { get; set; } = 30f;
        /// <summary>The fortune of the tiers 1..5 (an average race settles at FortuneGain / FortuneDecay = 1000: tier 3).</summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> FortuneTiers { get; set; } = new List<float> { 300f, 600f, 900f, 1300f, 1800f };
        /// <summary>What a tier of fortune gives every member of the race: special stats of Taoist (a value a tier) and % of the
        /// rate of intimacy a tier.</summary>
        public Dictionary<string, double> FortuneStats { get; set; } = new Dictionary<string, double>();
        public float FortuneIntim { get; set; } = 1f;

        /// <summary>The fortune of a race after a year.</summary>
        public float NextFortune(float fortune, double strength, int clashesWon, int playerRealms)
        {
            var v = fortune * (1f - Math.Max(0f, Math.Min(1f, FortuneDecay))) + FortuneGain * Math.Max(0d, strength)
                + FortuneClash * Math.Max(0, clashesWon) + FortunePlayer * Math.Max(0, playerRealms);
            return (float)Math.Round(Math.Max(0d, v), 1);
        }

        /// <summary>The tier (0..5) of a fortune.</summary>
        public int FortuneTierOf(float fortune)
        {
            var t = 0;
            for (var i = 0; i < FortuneTiers.Count; i++)
                if (fortune >= FortuneTiers[i]) t = i + 1;
            return t;
        }

        /// <summary>The strengths of the races from the influence of their living units: share of the world's influence x the
        /// number of races (1 = an average race; races without units: 0).</summary>
        public static Dictionary<string, double> Strengths(IEnumerable<string> races, IDictionary<string, double> influence)
        {
            var list = races.ToList();
            var total = list.Sum(r => influence != null && influence.TryGetValue(r, out var v) ? Math.Max(0d, v) : 0d);
            return list.ToDictionary(r => r, r => total <= 0d ? 0d : (influence.TryGetValue(r, out var v) ? Math.Max(0d, v) : 0d) / total * list.Count);
        }
    }

    /// <summary>The bloodline of one unit (saved by RaceBloodlineEvent).</summary>
    public class BloodState
    {
        /// <summary>Points of the bloodline of its own race (RaceBloodline.LevelOf).</summary>
        public int Points { get; set; }
        /// <summary>The highest realm whose points were given.</summary>
        public int Grade { get; set; }
        /// <summary>Points of foreign blood by race.</summary>
        public Dictionary<string, float> Foreign { get; set; } = new Dictionary<string, float>();
        /// <summary>Impurity of the foreign blood (backlash from RaceBloodline.ImpurityMax).</summary>
        public float Impurity { get; set; }
        /// <summary>Essences devoured (every race).</summary>
        public int Devoured { get; set; }
    }
}
