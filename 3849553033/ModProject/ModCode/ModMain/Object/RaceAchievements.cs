using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The achievements of Myriad Races (phase 4, docs/MyriadRaces/09-Achievements.md) in the shared window of ModLib
    /// (AchievementHelper): their ids, groups, levels and what each gives. No game types here: the unit tests read this
    /// class. The conditions are checked in the game (RaceAchievementEvent.Met); what they give is applied to the player only
    /// while achieved and turned on in the save (AchievementHelper.Active): a special stat of Taoist's battle pipeline
    /// (through the stat provider of the races, RaceEvent.TaoistStatOf) or a share of the player's rate of intimacy.
    /// The values stay small: no achievement changes the balance of the races.
    /// </summary>
    public static class RaceAchievements
    {
        /// <summary>The mod id of the achievements (AchievementDef.ModId) and the prefix of their ids.</summary>
        public const string MOD = "MOD_tzPClH";
        public const string PREFIX = MOD + ".";

        public const string RACE = "race", SOCIETY = "society", CONFLICT = "conflict", BLOOD = "bloodline";

        /// <summary>The prefix of a stat of Taoist in AchievementDef.Stats (not the bare name: Taoist sums the bare names of
        /// the achievements it applies itself).</summary>
        public const string TAOIST = "mr.t.";
        /// <summary>% of the player's own rate of intimacy (RaceEvent.SocialBonus).</summary>
        public const string INTIM = "mr.intim";

        /// <summary>The races of version 1 (races_configs.json), an achievement each.</summary>
        public static readonly string[] RACES = { "human", "demon", "devil", "spirit", "dragon", "ghost" };

        /// <summary>The realm a race achievement asks (Golden Core) and the one of race_peak (Soul Formation).</summary>
        public const int RACE_GRADE = 4, PEAK_GRADE = 7;
        /// <summary>Duels won in one save for duel_ten.</summary>
        public const int DUELS = 10;
        /// <summary>sect_calm: a sect of at least CALM_RACES races, its tension below CALM_TENSION for CALM_YEARS years in a row.</summary>
        public const int CALM_RACES = 3, CALM_YEARS = 5;
        public const float CALM_TENSION = 10f;
        /// <summary>The bloodline levels of bl_awaken, bl_six, bl_pure; the foreign tier of bl_foreign; the fortune tier of fortune_top.</summary>
        public const int BLOOD_AWAKEN = 3, BLOOD_SIX = 6, BLOOD_PURE = 9, FOREIGN_TIER = 3, FORTUNE_TIER = 5;

        /// <summary>The value a level of each stat (as the achievements of Taoist); Nullify: whole charges, at least 1.</summary>
        public static readonly Dictionary<string, double> PER_LEVEL = new Dictionary<string, double>
        {
            { "SkillCD", 1 }, { "ItemCD", 1 }, { "BlockChanceMax", 1 }, { "EvadeChance", 0.5 }, { "EvadeChanceMax", 1 },
            { "SCritChance", 0.5 }, { "SCritChanceMax", 0.5 }, { "SCritDamage", 0.05 }, { "StealHp", 0.3 }, { "Nullify", 0.34 },
            { "intim", 2 },
        };

        /// <summary>One achievement: id (without the prefix), group, level, stat (a key of PER_LEVEL).</summary>
        public class Spec
        {
            public string Id;
            public string Group;
            public int Level;
            public string Stat;
            public Spec(string id, string group, int level, string stat) { Id = id; Group = group; Level = level; Stat = stat; }
        }

        /// <summary>The stat of the race achievement of each race (a stat its race already favours).</summary>
        private static readonly Dictionary<string, string> RACE_STATS = new Dictionary<string, string>
        {
            { "human", "SkillCD" }, { "demon", "BlockChanceMax" }, { "devil", "StealHp" },
            { "spirit", "ItemCD" }, { "dragon", "Nullify" }, { "ghost", "EvadeChance" },
        };

        /// <summary>Every achievement of Myriad Races.</summary>
        public static IEnumerable<Spec> Specs()
        {
            foreach (var r in RACES) yield return new Spec("race_" + r, RACE, r == "dragon" ? 4 : 3, RACE_STATS[r]);
            yield return new Spec("race_all", RACE, 6, "SCritDamage");
            yield return new Spec("race_peak", RACE, 5, "SCritChanceMax");
            yield return new Spec("duel_first", SOCIETY, 2, "SCritChance");
            yield return new Spec("duel_spare", SOCIETY, 2, "intim");
            yield return new Spec("duel_death", SOCIETY, 4, "StealHp");
            yield return new Spec("duel_ten", SOCIETY, 5, "SCritChance");
            yield return new Spec("sect_master", SOCIETY, 5, "intim");
            yield return new Spec("sect_calm", SOCIETY, 4, "BlockChanceMax");
            yield return new Spec("town_kin", SOCIETY, 1, "intim");
            yield return new Spec("ambush_won", CONFLICT, 3, "EvadeChance");
            yield return new Spec("war_duel", CONFLICT, 4, "SkillCD");
            yield return new Spec("alliance", CONFLICT, 2, "intim");
            yield return new Spec("bl_awaken", BLOOD, 2, "ItemCD");
            yield return new Spec("bl_six", BLOOD, 4, "SCritDamage");
            yield return new Spec("bl_pure", BLOOD, 6, "EvadeChanceMax");
            yield return new Spec("bl_devour", BLOOD, 1, "StealHp");
            yield return new Spec("bl_foreign", BLOOD, 4, "BlockChanceMax");
            yield return new Spec("bl_inherit", BLOOD, 2, "SkillCD");
            yield return new Spec("fortune_top", BLOOD, 3, "intim");
            yield return new Spec("faction", BLOOD, 1, "intim");
        }

        public static Spec Get(string id) => Specs().FirstOrDefault(x => x.Id == id);

        /// <summary>The full id of an achievement ("MOD_tzPClH.race_human").</summary>
        public static string FullId(string id) => PREFIX + id;

        /// <summary>The id without the prefix (null: not one of Myriad Races).</summary>
        public static string ShortId(string fullId) =>
            fullId != null && fullId.StartsWith(PREFIX) ? fullId.Substring(PREFIX.Length) : null;

        /// <summary>The key of a stat in AchievementDef.Stats: "mr.intim" or "mr.t.&lt;stat of Taoist&gt;".</summary>
        public static string StatKey(string stat) => stat == "intim" ? INTIM : TAOIST + stat;

        /// <summary>The value of a stat at a level (1..6).</summary>
        public static double ValueOf(string stat, int level)
        {
            level = Math.Max(1, Math.Min(6, level));
            if (stat == null || !PER_LEVEL.TryGetValue(stat, out var v)) return 0d;
            return stat == "Nullify" ? Math.Max(1d, Math.Floor(v * level)) : v * level;
        }

        /// <summary>The text keys of an achievement (name, condition); the race achievements share theirs (the race is {0}).</summary>
        public static (string name, string cond) TextKeys(string id) =>
            id.StartsWith("race_") && id != "race_all" && id != "race_peak" ? ("mr_ach_race_n", "mr_ach_race_c") : ($"mr_ach_{id}_n", $"mr_ach_{id}_c");

        /// <summary>The text key of what a stat gives ({0}: the value).</summary>
        public static string StatText(string stat) => "mr_ach_stat_" + stat;

        public static string GroupText(string group) => "mr_ach_group_" + group;

        /// <summary>sect_calm: the years in a row the player's sect is calm, after one more year (calm: enough races and a
        /// low tension; else back to 0).</summary>
        public static int NextCalmYears(int years, int races, float tension) =>
            races >= CALM_RACES && tension < CALM_TENSION ? years + 1 : 0;
    }
}
