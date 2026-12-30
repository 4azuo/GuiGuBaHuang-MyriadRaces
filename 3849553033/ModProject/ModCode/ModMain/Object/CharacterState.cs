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
        public const int MAX_STATS = 40, MAX_LUCK = 60, MAX_EQUIPMENT = 30, MAX_SKILLS = 80, MAX_BAG = 1000, MAX_SLOTS = 20, MAX_TAOIST = 40, MAX_OPTIONS = 150, MAX_OPTION_NAME = 80, MAX_CODE = 4096, MAX_ADDS = 20, MAX_MONSTERS = 600;

        public int? Stones { get; set; }
        public int? Age { get; set; }
        public int? Lifespan { get; set; }
        public SectInfo Sect { get; set; }
        /// <summary>The heart-method slots of the character (unitData.abilitys), the website draws the empty ones.</summary>
        public int? HeartSlots { get; set; }
        public List<Stat> Stats { get; set; } = new List<Stat>();
        public List<LuckItem> Luck { get; set; } = new List<LuckItem>();
        public List<Item> Equipment { get; set; } = new List<Item>();
        public List<Skill> Skills { get; set; } = new List<Skill>();
        public List<BagItem> Bag { get; set; } = new List<BagItem>();
        /// <summary>What Taoist adds to the character (TaoistApi 6, TaoistBridge.ProfileJson); null: a Taoist without TaoistApi 6.</summary>
        public TaoistProfile Taoist { get; set; }

        /// <summary>The battles counted (BattleStatsEvent, 1.0.8).</summary>
        public BattleInfo Battle { get; set; }
        /// <summary>The kinds of monsters killed (Id: BattleUnitBase): the website asks for their pictures (IconUpload).</summary>
        public List<MonsterItem> Monsters { get; set; } = new List<MonsterItem>();

        /// <summary>The totals of the battles (BattleStats, since SinceYear / SinceMonth) and the damage of the save by type
        /// (ModLib: "damage" all of it, "physic", "magic", each weapon and element).</summary>
        public class BattleInfo
        {
            public int SinceYear { get; set; }
            public int SinceMonth { get; set; }
            public Dictionary<string, long> Totals { get; set; }
            public Dictionary<string, long> Dealt { get; set; }
            public Dictionary<string, long> Taken { get; set; }
        }
        public class MonsterItem { public string Id { get; set; } public string Name { get; set; } public string Kind { get; set; } public int Count { get; set; } }

        /// <summary>The looks of the character (null: not read), for its visits to other worlds (11-Visitors.md).</summary>
        public LookInfo Look { get; set; }

        /// <summary>The ids of the game: Portrait = sex, 4 offsets, 14 parts of the portrait; Model = sex and 5 parts of the
        /// battle model (the order: VisitorBuilder.LookOf).</summary>
        public class LookInfo
        {
            public const int PORTRAIT = 19, MODEL = 6;
            public int[] Portrait { get; set; }
            public int[] Model { get; set; }
        }

        public class SectInfo { public string Name { get; set; } public string Position { get; set; } }
        /// <summary>A stat of the character window. Value: with every bonus in. Base: before the bonuses (of the maximum when
        /// there is one: hp, mp...).</summary>
        public class Stat { public string Key { get; set; } public string Name { get; set; } public int Value { get; set; } public int? Max { get; set; } public int? Base { get; set; } }
        public class LuckItem { public string Id { get; set; } public string Name { get; set; } public string Desc { get; set; } public int? Grade { get; set; } }
        public class Item { public string Id { get; set; } public string Name { get; set; } public string Slot { get; set; } public int? Grade { get; set; } public int? Level { get; set; } public GearInfo Taoist { get; set; } }
        /// <summary>A martial art learned. Slot: the slot it is equipped in (0 for the kinds of one slot, the index of a
        /// heart-method slot); null: learned, not equipped. Code: the DOC1 code of an art forged with Dao of
        /// Creation (null: another art), for the website to link it to the art library.</summary>
        public class Skill { public string Code { get; set; } public string Id { get; set; } public string Name { get; set; } public string Kind { get; set; } public int? Grade { get; set; } public int? Level { get; set; } public int? Slot { get; set; } public GearInfo Taoist { get; set; } }
        public class BagItem { public string Id { get; set; } public string Name { get; set; } public int Count { get; set; } public int? Grade { get; set; } }

        /// <summary>What Taoist adds to an equipped item or an art (TaoistApi 10, TaoistBridge.GearJson): its refine and expertise
        /// levels (null: no exp yet) and the stats it gives.</summary>
        public class GearInfo
        {
            public LevelInfo Refine { get; set; }
            public LevelInfo Expert { get; set; }
            public List<Add> Adds { get; set; }

            public class LevelInfo { public int Level { get; set; } public long? Exp { get; set; } public long? Next { get; set; } }
            /// <summary>A stat given: From "basic", "expert", "refine" or "slot" (a refine slot: Tier its quality 1..7, Need the
            /// refine level that unlocks it, null once unlocked).</summary>
            public class Add { public string From { get; set; } public string Name { get; set; } public double Value { get; set; } public int? Tier { get; set; } public int? Need { get; set; } }

            /// <summary>The items and arts of a JSON of TaoistApi 10, by soleID (empty: none, or not readable).</summary>
            public static Dictionary<string, GearInfo> Parse(string json)
            {
                try { return (string.IsNullOrEmpty(json) ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, GearInfo>>(json)) ?? new Dictionary<string, GearInfo>(); }
                catch (Newtonsoft.Json.JsonException) { return new Dictionary<string, GearInfo>(); }
            }

            /// <summary>The stats cut to MAX_ADDS, the texts to their length (in place).</summary>
            public GearInfo Bounded()
            {
                Adds = Adds?.Where(x => x != null && !string.IsNullOrEmpty(x.Name)).Take(MAX_ADDS).ToList();
                foreach (var x in Adds ?? new List<Add>()) { x.From = Cut(x.From, MAX_KEY); x.Name = Cut(x.Name, MAX_NAME); }
                return this;
            }
        }

        /// <summary>
        /// What Taoist adds to the character, as TaoistApi 6 gives it: the paths (merit, Dao heart, spirit sense, body
        /// refining, qi) and crafts with their level, the special battle stats, the rebirths, the family, the assets.
        /// Names in the player's game language.
        /// </summary>
        public class TaoistProfile
        {
            public List<Path> Paths { get; set; } = new List<Path>();
            public List<Path> Crafts { get; set; } = new List<Path>();
            public List<TaoistStat> Stats { get; set; } = new List<TaoistStat>();
            public RebirthInfo Rebirth { get; set; }
            public FamilyInfo Family { get; set; }
            public AssetsInfo Assets { get; set; }
            /// <summary>The S&amp;M configs of the save (the player, TaoistApi 7; null before it).</summary>
            public SMInfo SM { get; set; }

            /// <summary>A path or a craft: its key, name, the name of its level, the level (merit: -3..6), its max, the exp
            /// and the exp of the next level (null: none, or the last).</summary>
            public class Path { public string Key { get; set; } public string Name { get; set; } public string Value { get; set; } public int Level { get; set; } public int Max { get; set; } public long? Exp { get; set; } public long? Next { get; set; } }
            /// <summary>A special battle stat of Taoist: its unit "count", "percent", "multiplier" or "flat".</summary>
            public class TaoistStat { public string Key { get; set; } public string Name { get; set; } public double Value { get; set; } public string Unit { get; set; } }
            public class RebirthInfo { public int Count { get; set; } public int Level { get; set; } }
            public class FamilyInfo { public string Spouse { get; set; } public int Children { get; set; } public int Grown { get; set; } public string Clan { get; set; } public int ClanMembers { get; set; } }
            public class AssetsInfo { public int Houses { get; set; } public long Debt { get; set; } public int Team { get; set; } public bool TownMaster { get; set; } }
            /// <summary>The S&amp;M configs: the preset (-1 Default, 0..10 Level n, -2 Custom), its name in the player's language,
            /// the score P of the save, its tier 0..5 and title, every option (TaoistApi 9; null before it).</summary>
            public class SMInfo { public int Preset { get; set; } public string Name { get; set; } public int Score { get; set; } public int Tier { get; set; } public string Title { get; set; } public List<SMOption> Options { get; set; } }
            /// <summary>An option of the S&amp;M configs: its section, name, kind ("toggle" 0 / 1, "percent" 50 = +50 %, "number",
            /// "choice": Text the item chosen), Changed: true when it is not the default (else null).</summary>
            public class SMOption { public string Key { get; set; } public string Group { get; set; } public string Name { get; set; } public string Kind { get; set; } public double Value { get; set; } public string Text { get; set; } public bool? Changed { get; set; } }

            /// <summary>The profile of a JSON of TaoistApi 6 (null: none, or not readable).</summary>
            public static TaoistProfile Parse(string json)
            {
                if (string.IsNullOrEmpty(json)) return null;
                try { return Newtonsoft.Json.JsonConvert.DeserializeObject<TaoistProfile>(json); }
                catch (System.Exception) { return null; }
            }

            /// <summary>The lists cut to MAX_TAOIST, the texts to their length (in place).</summary>
            public TaoistProfile Bounded()
            {
                Paths = (Paths ?? new List<Path>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_TAOIST).ToList();
                Crafts = (Crafts ?? new List<Path>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_TAOIST).ToList();
                foreach (var x in Paths.Concat(Crafts)) { x.Key = Cut(x.Key, MAX_KEY); x.Name = Cut(x.Name, MAX_NAME); x.Value = Cut(x.Value, MAX_NAME); }
                Stats = (Stats ?? new List<TaoistStat>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_TAOIST).ToList();
                foreach (var x in Stats) { x.Key = Cut(x.Key, MAX_KEY); x.Name = Cut(x.Name, MAX_NAME); x.Unit = Cut(x.Unit, MAX_KEY); }
                if (Family != null) { Family.Spouse = Cut(Family.Spouse, MAX_NAME); Family.Clan = Cut(Family.Clan, MAX_NAME); }
                if (SM != null)
                {
                    SM.Name = Cut(SM.Name, MAX_NAME);
                    SM.Title = Cut(SM.Title, MAX_NAME);
                    SM.Options = SM.Options?.Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_OPTIONS).ToList();
                    foreach (var x in SM.Options ?? new List<SMOption>())
                    {
                        x.Key = Cut(x.Key, MAX_KEY); x.Group = Cut(x.Group, MAX_NAME); x.Name = Cut(x.Name, MAX_OPTION_NAME);
                        x.Kind = Cut(x.Kind, MAX_KEY); x.Text = Cut(x.Text, MAX_NAME);
                    }
                }
                return this;
            }
        }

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
            if (HeartSlots < 0 || HeartSlots > MAX_SLOTS) HeartSlots = null;
            if (Look?.Portrait?.Length != LookInfo.PORTRAIT || Look.Model?.Length != LookInfo.MODEL) Look = null;
            if (Sect != null) { Sect.Name = Cut(Sect.Name, MAX_NAME); Sect.Position = Cut(Sect.Position, MAX_NAME); }
            Stats = (Stats ?? new List<Stat>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key)).Take(MAX_STATS).ToList();
            foreach (var x in Stats) { x.Key = Cut(x.Key, MAX_KEY); x.Name = Cut(x.Name, MAX_NAME); }
            Luck = (Luck ?? new List<LuckItem>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_LUCK).ToList();
            foreach (var x in Luck) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Desc = Cut(x.Desc, MAX_DESC); }
            Equipment = (Equipment ?? new List<Item>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_EQUIPMENT).ToList();
            foreach (var x in Equipment) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Slot = Cut(x.Slot, MAX_KEY); x.Taoist = x.Taoist?.Bounded(); }
            Skills = (Skills ?? new List<Skill>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).Take(MAX_SKILLS).ToList();
            foreach (var x in Skills) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); x.Kind = Cut(x.Kind, MAX_KEY); if (x.Slot < 0 || x.Slot > MAX_SLOTS) x.Slot = null; if (x.Code?.Length > MAX_CODE) x.Code = null; x.Taoist = x.Taoist?.Bounded(); }
            Taoist = Taoist?.Bounded();
            Monsters = (Monsters ?? new List<MonsterItem>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id) && x.Count > 0).Take(MAX_MONSTERS).ToList();
            foreach (var x in Monsters) x.Name = Cut(x.Name, MAX_NAME);
            Bag = (Bag ?? new List<BagItem>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id) && x.Count > 0).Take(MAX_BAG).ToList();
            foreach (var x in Bag) { x.Id = Cut(x.Id, MAX_NAME); x.Name = Cut(x.Name, MAX_NAME); }
            return this;
        }

        /// <summary>The kind of a skill for the website from the game's MartialType name ("attack": left click, "spell":
        /// right click, "step", "ultimate", "ability": a heart method; another: its name in lower case).</summary>
        public static string KindOf(string martialType)
        {
            switch (martialType)
            {
                case "SkillLeft": return "attack";
                case "SkillRight": return "spell";
                case "Step": return "step";
                case "Ultimate": return "ultimate";
                case "Ability": return "ability";
                default: return string.IsNullOrEmpty(martialType) ? null : Cut(martialType.ToLowerInvariant(), MAX_KEY);
            }
        }
    }
}
