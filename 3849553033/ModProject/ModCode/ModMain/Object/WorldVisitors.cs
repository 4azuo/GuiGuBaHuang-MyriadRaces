using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The visitors: Verified characters of other players as NPCs (docs/MyriadRaces/11-Visitors.md, VisitorEvent). Here the
    /// rules without any game type, run on a background thread and by the unit tests: the versions of the mods, the answer
    /// of the website read and bounded, the averages of the NPCs of the world by realm, the stats of a visitor from them.
    /// </summary>
    public static class WorldVisitors
    {
        /// <summary>The mods both sides need: soleID -> its name in the request to the website.</summary>
        public static readonly Dictionary<string, string> MODS = new Dictionary<string, string>
        {
            ["flQrxq"] = "ml", ["nE7UL2"] = "ta", ["rLvJjS"] = "doc", ["tzPClH"] = "mr",
        };

        /// <summary>The key of the stats that are the roots and masteries (BASIS + key: ranked, see Stats).</summary>
        public const string BASIS = "basis:";

        /// <summary>The numbers of ModConf/visitors_configs.json.</summary>
        public class Configs
        {
            public const string FILE = "visitors_configs.json";
            /// <summary>A stat of a visitor = the average of its realm x a factor between these two.</summary>
            public double BandMin { get; set; } = 0.8;
            public double BandMax { get; set; } = 1.5;
            /// <summary>New visitors a game year, and living at once.</summary>
            public int PerYear { get; set; } = 2;
            public int MaxLiving { get; set; } = 10;
            /// <summary>NPCs a phase (then a grade) needs for an average of its own.</summary>
            public int MinPeers { get; set; } = 5;
            /// <summary>The share cut at the top and at the bottom of a realm of TrimFrom NPCs or more.</summary>
            public double TrimShare { get; set; } = 0.05;
            public int TrimFrom { get; set; } = 20;
            /// <summary>Milliseconds a tick spent reading the NPCs.</summary>
            public double SliceMs { get; set; } = 2;
            /// <summary>Real minutes between two requests to the website.</summary>
            public double MinMinutes { get; set; } = 10;
        }

        /// <summary>A visitor of a save (saved): who it is, what it was given.</summary>
        public class Visitor
        {
            public string Id { get; set; }
            public string Owner { get; set; }
            public string Name { get; set; }
            /// <summary>The last sync of the character this visitor has (ms since 1970, as the website gives it).</summary>
            public long SyncedAt { get; set; }
            /// <summary>The factor of each stat, rolled at the arrival and kept.</summary>
            public Dictionary<string, double> Factors { get; set; } = new Dictionary<string, double>();
            /// <summary>The order of its roots and masteries, the best first.</summary>
            public List<string> Roots { get; set; } = new List<string>();
            /// <summary>The equipment given: item id -> soleID in this world (kept when lost: not given twice).</summary>
            public Dictionary<string, string> Gear { get; set; } = new Dictionary<string, string>();
            /// <summary>The destinies given.</summary>
            public List<int> Lucks { get; set; } = new List<int>();
        }

        // ------------------------------------------------------------------ versions

        /// <summary>A version as numbers ("v1.0.7" -> 1, 0, 7; null: not readable).</summary>
        public static int[] VersionOf(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            var parts = v.Trim().TrimStart('v', 'V').Split('.');
            if (parts.Length > 6) return null;
            var rs = new int[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0 || !parts[i].All(c => c >= '0' && c <= '9') || !int.TryParse(parts[i], out rs[i])) return null;
            return rs;
        }

        /// <summary>The version of the save is the character's or a newer one (false when one is not readable).</summary>
        public static bool AtLeast(string ofSave, string ofCharacter)
        {
            var a = VersionOf(ofSave);
            var b = VersionOf(ofCharacter);
            if (a == null || b == null) return false;
            for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                var x = i < a.Length ? a[i] : 0;
                var y = i < b.Length ? b[i] : 0;
                if (x != y) return x > y;
            }
            return true;
        }

        /// <summary>The mods needed that are missing, or whose version cannot be read (empty: visitors can come).</summary>
        public static List<string> Missing(IDictionary<string, string> save) =>
            MODS.Keys.Where(id => save == null || !save.TryGetValue(id, out var v) || VersionOf(v) == null).ToList();

        /// <summary>The four mods of a character are in the save, in the same version or a newer one.</summary>
        public static bool Fits(IDictionary<string, string> save, IDictionary<string, string> character) =>
            save != null && character != null && MODS.Keys.All(id => save.TryGetValue(id, out var a) && character.TryGetValue(id, out var b) && AtLeast(a, b));

        // ------------------------------------------------------------------ the answer of the website

        /// <summary>A character of the answer, bounded.</summary>
        public class Item
        {
            public string Id { get; set; }
            public string Owner { get; set; }
            public string Name { get; set; }
            public string Race { get; set; }
            public int Grade { get; set; }
            public int Phase { get; set; }
            public long SyncedAt { get; set; }
            public Dictionary<string, string> Mods { get; set; } = new Dictionary<string, string>();
            public CharacterState State { get; set; }
        }

        /// <summary>A text of another player for the game: no rich text, no line break, cut.</summary>
        public static string Clean(string s, int max)
        {
            if (s == null) return string.Empty;
            var t = new string(s.Select(c => char.IsControl(c) ? ' ' : c).Where(c => c != '<' && c != '>' && c != '{' && c != '}' && c != '[' && c != ']').ToArray()).Trim();
            return CharacterState.Cut(t, max);
        }

        /// <summary>The characters of an answer (null: not an answer). Those out of the bounds are left out.</summary>
        public static List<Item> Parse(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            JArray list;
            try { list = JObject.Parse(body)["visitors"] as JArray; }
            catch (Exception) { return null; }
            if (list == null) return null;
            var rs = new List<Item>();
            foreach (var x in list.OfType<JObject>().Take(50))
            {
                try
                {
                    var it = new Item
                    {
                        Id = x["id"]?.ToString(),
                        Owner = Clean(x.Value<string>("owner"), CharacterState.MAX_NAME),
                        Name = Clean(x.Value<string>("name"), CharacterState.MAX_NAME),
                        Race = x.Value<string>("race") ?? string.Empty,
                        Grade = x.Value<int?>("grade") ?? 0,
                        Phase = x.Value<int?>("phase") ?? 0,
                        SyncedAt = x.Value<long?>("syncedAt") ?? 0,
                        State = (x["state"] as JObject)?.ToObject<CharacterState>()?.Bounded(),
                    };
                    foreach (var m in (x["mods"] as JArray ?? new JArray()).OfType<JObject>())
                        if (m.Value<string>("Id") is string id && MODS.ContainsKey(id)) it.Mods[id] = m.Value<string>("Version");
                    if (string.IsNullOrEmpty(it.Id) || !it.Id.All(char.IsDigit) || it.Name.Length == 0 || it.State == null) continue;
                    if (it.Grade < 1 || it.Grade > 10 || it.Phase < 0 || it.Phase > 9) continue;
                    rs.Add(it);
                }
                catch (Exception) { /* not a character: left out */ }
            }
            return rs;
        }

        // ------------------------------------------------------------------ the averages

        /// <summary>The base stats of an NPC, copied from the game.</summary>
        public class Sample
        {
            public int Grade;
            public int Phase;
            public Dictionary<string, double> Stats;
        }

        /// <summary>
        /// The averages of the base stats of the NPCs of a world, by realm. The roots and masteries are averaged by rank (the
        /// best of each NPC together, the second ones...): averaged by name, every visitor would be mediocre at all twelve.
        /// </summary>
        public class Averages
        {
            private readonly Dictionary<int, Dictionary<string, double>> _phases = new Dictionary<int, Dictionary<string, double>>();
            private readonly SortedDictionary<int, Dictionary<string, double>> _grades = new SortedDictionary<int, Dictionary<string, double>>();

            /// <summary>The highest grade of the NPCs (0: no NPC).</summary>
            public int MaxGrade { get; private set; }

            private static int Key(int grade, int phase) => grade * 10 + phase;

            public static Averages Of(IEnumerable<Sample> samples, Configs conf)
            {
                var rs = new Averages();
                var all = samples.Where(s => s?.Stats != null && s.Grade > 0).Select(Ranked).ToList();
                rs.MaxGrade = all.Select(s => s.Grade).DefaultIfEmpty(0).Max();
                foreach (var grp in all.GroupBy(s => Key(s.Grade, s.Phase)).Where(x => x.Count() >= conf.MinPeers)) rs._phases[grp.Key] = Mean(grp.ToList(), conf);
                foreach (var grp in all.GroupBy(s => s.Grade).Where(x => x.Count() >= conf.MinPeers)) rs._grades[grp.Key] = Mean(grp.ToList(), conf);
                return rs;
            }

            //the roots under the name of their rank
            private static Sample Ranked(Sample s)
            {
                var stats = s.Stats.Where(x => !x.Key.StartsWith(BASIS, StringComparison.Ordinal)).ToDictionary(x => x.Key, x => x.Value);
                var i = 0;
                foreach (var v in s.Stats.Where(x => x.Key.StartsWith(BASIS, StringComparison.Ordinal)).Select(x => x.Value).OrderByDescending(x => x)) stats[BASIS + i++] = v;
                return new Sample { Grade = s.Grade, Phase = s.Phase, Stats = stats };
            }

            private static Dictionary<string, double> Mean(List<Sample> peers, Configs conf)
            {
                var rs = new Dictionary<string, double>();
                foreach (var key in peers.SelectMany(p => p.Stats.Keys).Distinct())
                {
                    var values = peers.Where(p => p.Stats.ContainsKey(key)).Select(p => p.Stats[key]).OrderBy(x => x).ToList();
                    var cut = values.Count >= conf.TrimFrom ? (int)(values.Count * Math.Max(0, Math.Min(0.4, conf.TrimShare))) : 0;
                    rs[key] = values.Skip(cut).Take(values.Count - 2 * cut).Average();
                }
                return rs;
            }

            /// <summary>
            /// The averages of a realm: of its phase, else of its grade, else between the grades around it (a grade below or
            /// above them all: the nearest one). Null above the highest grade of the world, or without NPC.
            /// </summary>
            public Dictionary<string, double> At(int grade, int phase)
            {
                if (grade > MaxGrade || grade < 1) return null;
                if (_phases.TryGetValue(Key(grade, phase), out var p)) return p;
                if (_grades.TryGetValue(grade, out var g)) return g;
                if (_grades.Count == 0) return null;
                var low = _grades.Keys.Where(x => x < grade).DefaultIfEmpty(0).Max();
                var high = _grades.Keys.Where(x => x > grade).DefaultIfEmpty(0).Min();
                if (low == 0) return _grades[high];
                if (high == 0) return _grades[low];
                var t = (grade - low) / (double)(high - low);
                return _grades[low].Where(x => _grades[high].ContainsKey(x.Key)).ToDictionary(x => x.Key, x => x.Value + (_grades[high][x.Key] - x.Value) * t);
            }
        }

        // ------------------------------------------------------------------ a visitor

        /// <summary>What to do with a visitor, worked out before the game is touched.</summary>
        public class Plan
        {
            /// <summary>The visitor (a new one: UnitId null).</summary>
            public Visitor Visitor { get; set; }
            public string UnitId { get; set; }
            /// <summary>Its character now (null: not given again: only its stats follow the average).</summary>
            public Item Item { get; set; }
            public int Grade { get; set; }
            public int Phase { get; set; }
            /// <summary>Its stats by key (null: worked out for its realm in the world at that moment).</summary>
            public Dictionary<string, int> Stats { get; set; }
        }

        /// <summary>
        /// The stats of a visitor in a realm: each average x its own factor. A factor missing (a new visitor, a stat added
        /// by a version) is rolled between BandMin and BandMax and kept. The best root of its character gets the average of
        /// the best roots, and so on.
        /// </summary>
        public static Dictionary<string, int> Stats(Visitor v, Dictionary<string, double> averages, Configs conf, Random rnd)
        {
            var rs = new Dictionary<string, int>();
            if (v == null || averages == null) return rs;
            foreach (var a in averages)
            {
                var key = a.Key;
                if (key.StartsWith(BASIS, StringComparison.Ordinal))
                {
                    if (!int.TryParse(key.Substring(BASIS.Length), out var rank) || rank >= v.Roots.Count) continue;
                    key = BASIS + v.Roots[rank];
                }
                if (!v.Factors.TryGetValue(key, out var f))
                    v.Factors[key] = f = Math.Round(conf.BandMin + rnd.NextDouble() * (conf.BandMax - conf.BandMin), 3);
                rs[key] = (int)Math.Max(0, Math.Min(int.MaxValue, Math.Round(a.Value * f)));
            }
            return rs;
        }

        /// <summary>The roots and masteries of a character, the best first; those it does not give after them.</summary>
        public static List<string> RootsOf(CharacterState state, IEnumerable<string> all)
        {
            var known = (state?.Stats ?? new List<CharacterState.Stat>()).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Base ?? x.First().Value);
            return all.OrderByDescending(k => known.TryGetValue(k, out var v) ? v : int.MinValue).ToList();
        }

        /// <summary>The new visitors of an answer: their mods fit, their realm exists here, not seen in this save, not the
        /// player's own; at most <paramref name="count"/>.</summary>
        public static List<Item> Pick(IEnumerable<Item> items, IDictionary<string, string> saveMods, ICollection<string> seen, string ownId, string ownUser, int maxGrade, int count) =>
            (items ?? new Item[0]).Where(x => x.Id != ownId && !seen.Contains(x.Id) && x.Grade <= maxGrade && Fits(saveMods, x.Mods)
                    && (string.IsNullOrEmpty(ownUser) || !string.Equals(x.Owner, ownUser, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(x => x.Id).Select(x => x.First()).Take(Math.Max(0, count)).ToList();

        /// <summary>The name of a character as the game keeps one: the family name, then the given name.</summary>
        public static string[] NameParts(string name)
        {
            var parts = (name ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return new[] { "?" };
            if (parts.Length > 1) return new[] { parts[0], string.Join(" ", parts.Skip(1)) };
            var one = parts[0];
            return one.Length > 1 && one[0] >= 0x2E80 && !char.IsSurrogate(one[0]) ? new[] { one.Substring(0, 1), one.Substring(1) } : new[] { one };
        }
    }
}
