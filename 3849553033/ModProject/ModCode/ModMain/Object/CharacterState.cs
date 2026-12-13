using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The state of the character sent with its code (CharacterCode.State, optional, not in the hash chain; the contract:
    /// FPage packages/tol/src/character.ts STATE_MAX, docs/MyriadRaces/04-Website-Sync.md): spirit stones, age and lifespan,
    /// sect, the stats of the character window, its luck, equipment, skills and bag (the bag kept by the website, not
    /// shown). Names in the player's game language. Every field optional; the lists cut to their maximum here, the texts to
    /// their length (the website drops a value out of bounds, not the code). No game types: the unit tests read it.
    /// </summary>
    public class CharacterState
    {
        public const int MAX_NAME = 40, MAX_DESC = 200, MAX_KEY = 24;
        public const int MAX_STATS = 40, MAX_LUCK = 60, MAX_EQUIPMENT = 30, MAX_SKILLS = 80, MAX_BAG = 1000;

        public int? Stones { get; set; }
        public int? Age { get; set; }
        public int? Lifespan { get; set; }
        public SectInfo Sect { get; set; }
        public List<Stat> Stats { get; set; } = new List<Stat>();
        public List<LuckItem> Luck { get; set; } = new List<LuckItem>();
        public List<Item> Equipment { get; set; } = new List<Item>();
        public List<Skill> Skills { get; set; } = new List<Skill>();
        public List<BagItem> Bag { get; set; } = new List<BagItem>();

        public class SectInfo { public string Name { get; set; } public string Position { get; set; } }
        public class Stat { public string Key { get; set; } public string Name { get; set; } public int Value { get; set; } public int? Max { get; set; } }
        public class LuckItem { public string Id { get; set; } public string Name { get; set; } public string Desc { get; set; } public int? Grade { get; set; } }
        public class Item { public string Id { get; set; } public string Name { get; set; } public string Slot { get; set; } public int? Grade { get; set; } public int? Level { get; set; } }
        public class Skill { public string Id { get; set; } public string Name { get; set; } public string Kind { get; set; } public int? Grade { get; set; } public int? Level { get; set; } }
        public class BagItem { public string Id { get; set; } public string Name { get; set; } public int Count { get; set; } public int? Grade { get; set; } }

        /// <summary>A text cut to <paramref name="max"/> characters (null stays null).</summary>
        public static string Cut(string s, int max) => s == null ? null : s.Length <= max ? s : s.Substring(0, max);

        /// <summary>A grade of the game's colours 1..6 (out of it: none).</summary>
        public static int? GradeOf(int grade) => grade >= 1 && grade <= 6 ? grade : (int?)null;

        /// <summary>The lists cut to their maximum, the texts to their length, the negative numbers dropped (in place).</summary>
        public CharacterState Bounded()
        {
            if (Stones < 0) Stones = null;
            if (Age < 0) Age = null;
            if (Lifespan < 0) Lifespan = null;
            if (Sect != null) { Sect.Name = Cut(Sect.Name, MAX_NAME); Sect.Position = Cut(Sect.Position, MAX_NAME); }
            Stats = (Stats ?? new List<Stat>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_STATS).ToList();
            foreach (var x in Stats) { x.Key = Cut(x.Key, MAX_KEY); x.Name = Cut(x.Name, MAX_NAME); }
            Luck = (Luck ?? new List<LuckItem>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_LUCK).ToList();
            foreach (var x in Luck) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Desc = Cut(x.Desc, MAX_DESC); }
            Equipment = (Equipment ?? new List<Item>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_EQUIPMENT).ToList();
            foreach (var x in Equipment) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Slot = Cut(x.Slot, MAX_KEY); }
            Skills = (Skills ?? new List<Skill>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_SKILLS).ToList();
            foreach (var x in Skills) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Kind = Cut(x.Kind, MAX_KEY); }
            Bag = (Bag ?? new List<BagItem>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id) && x.Count > 0).Take(MAX_BAG).ToList();
            foreach (var x in Bag) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); }
            return this;
        }

        /// <summary>The kind of a skill for the website from the game's MartialType name ("attack", "step", "ultimate",
        /// "ability"; another: its name in lower case).</summary>
        public static string KindOf(string martialType)
        {
            switch (martialType)
            {
                case "SkillLeft":
                case "SkillRight": return "attack";
                case "Step": return "step";
                case "Ultimate": return "ultimate";
                case "Ability": return "ability";
                default: return string.IsNullOrEmpty(martialType) ? null : Cut(martialType.ToLowerInvariant(), MAX_KEY);
            }
        }
    }
}
