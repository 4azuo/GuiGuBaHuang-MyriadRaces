using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The character code sent to the website (docs/MyriadRaces/04-Website-Sync.md): "MR1:" + base64 of the gzip of this
    /// object as JSON (nulls left out), never the save file. Pure code (no game type): the unit tests read it.
    /// </summary>
    public class CharacterCode
    {
        public const string PREFIX = "MR1:";
        public const int FORMAT = 1;
        /// <summary>Upper bound of the JSON of a code (against gzip bombs when decoding; the website's MR1_MAX_JSON_BYTES: 256 KiB
        /// since the state of the character, 64 KiB before).</summary>
        public const int MAX_JSON_BYTES = 256 * 1024;
        /// <summary>Longest name / journal value kept (cut beyond).</summary>
        public const int MAX_TEXT = 64;
        /// <summary>Most journal entries in one code (the rest goes with the next sync).</summary>
        public const int MAX_ENTRIES = 500;

        public const string LINKED_BIRTH = "birth";
        public const string LINKED_LATE = "late";

        public int Format { get; set; } = FORMAT;
        public string Mod { get; set; }
        public string SaveId { get; set; }
        public string Linked { get; set; }
        public string Name { get; set; }
        public string Race { get; set; }
        public int Grade { get; set; }
        public int Phase { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public List<ModRef> Mods { get; set; } = new List<ModRef>();
        public List<JournalEntry> Journal { get; set; } = new List<JournalEntry>();
        public string Nonce { get; set; } = string.Empty;
        /// <summary>The state of the character (stones, age, sect, stats, luck, equipment, skills, bag): optional, not in the
        /// hash chain (null: not sent; the website keeps the last one).</summary>
        public CharacterState State { get; set; }
        /// <summary>The names of the martial arts the character forged or was given with Dao of Creation (at most MAX_ARTS).</summary>
        public List<string> Arts { get; set; } = new List<string>();
        /// <summary>The achievements of Myriad Races the character unlocked (short ids, RaceAchievements).</summary>
        public List<string> Achievements { get; set; } = new List<string>();
        /// <summary>The bloodline of the character (null: none yet; not in the hash chain, its awakenings are).</summary>
        public BloodCode Bloodline { get; set; }
        /// <summary>The tier of the fortune of every race in the character's world (0..5; null: not counted yet).</summary>
        public Dictionary<string, int> Fortune { get; set; }
        /// <summary>The checks of the signed mods loaded (ModLib ModSignatureHelper): the website marks the character Verified
        /// only when every signed mod of the author it knows is confirmed, its manifest one it checked itself.</summary>
        public List<SignatureRef> Signatures { get; set; }
        /// <summary>The cheat trainer of Taoist is on in this save: the website never marks the character Verified (null: a
        /// version before it).</summary>
        public bool? Trainer { get; set; }

        /// <summary>Most art names in one code.</summary>
        public const int MAX_ARTS = 50;

        /// <summary>The bloodline in a code: level, points, the tier of the foreign blood by race, impurity, essences devoured.</summary>
        public class BloodCode
        {
            public int Level { get; set; }
            public int Points { get; set; }
            public Dictionary<string, int> Foreign { get; set; } = new Dictionary<string, int>();
            public int Impurity { get; set; }
            public int Devoured { get; set; }
            public int Inherited { get; set; }
        }

        /// <summary>Verdicts of a signed mod (ModSignatureHelper.Verdict, lower case).</summary>
        public const string VERDICT_CONFIRMED = "confirmed", VERDICT_WARNING = "warning", VERDICT_DANGER = "danger";

        /// <summary>A mod checked by ModLib: its soleID, the verdict of its checks, the SHA-256 (lowercase hex) of the exact
        /// bytes of its ModSignature.json ("" when it has none). The website asks the manifests it does not know yet.</summary>
        public class SignatureRef
        {
            public string Id { get; set; }
            public string Verdict { get; set; }
            public string Manifest { get; set; } = string.Empty;
        }

        /// <summary>A loaded mod: its soleID and its Workshop id ("" when not from the Workshop).</summary>
        public class ModRef
        {
            public string Id { get; set; }
            public string Workshop { get; set; } = string.Empty;
            /// <summary>Its name (the mod editor's project, at most 40 characters; null: not known).</summary>
            public string Name { get; set; }
            /// <summary>Its version (the mod editor's project, at most 24 characters; null: not known).</summary>
            public string Version { get; set; }
        }

        /// <summary>The code of this character: "MR1:" + base64(gzip(JSON)).</summary>
        public string Encode()
        {
            var json = JsonConvert.SerializeObject(this, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
            var bytes = Encoding.UTF8.GetBytes(json);
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionMode.Compress, true)) gz.Write(bytes, 0, bytes.Length);
                return PREFIX + Convert.ToBase64String(ms.ToArray());
            }
        }

        /// <summary>A code read back (null: not a code of this format, or broken, or too big).</summary>
        public static CharacterCode Decode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            code = code.Trim();
            if (!code.StartsWith(PREFIX, StringComparison.Ordinal)) return null;
            try
            {
                var raw = Convert.FromBase64String(code.Substring(PREFIX.Length));
                using (var gz = new GZipStream(new MemoryStream(raw), CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    var buf = new byte[8192];
                    int n;
                    while ((n = gz.Read(buf, 0, buf.Length)) > 0)
                    {
                        outMs.Write(buf, 0, n);
                        if (outMs.Length > MAX_JSON_BYTES) return null;
                    }
                    var c = JsonConvert.DeserializeObject<CharacterCode>(Encoding.UTF8.GetString(outMs.ToArray()));
                    return c != null && c.Format == FORMAT ? c : null;
                }
            }
            catch { return null; }
        }

        /// <summary>A text cut to MAX_TEXT characters ("" for null).</summary>
        public static string Cut(string s) => s == null ? string.Empty : s.Length <= MAX_TEXT ? s : s.Substring(0, MAX_TEXT);

        /// <summary>A realm as written in the journal: "grade.phase".</summary>
        public static string Realm(int grade, int phase) => grade + "." + phase;
    }

    /// <summary>
    /// An entry of the progress journal, a hash chain (anti-cheat of the website): Hash = SHA-256 (lowercase hex) of
    /// "Prev|Seq|Year|Month|Kind|Value|Nonce", Prev = the hash of the entry before ("" for the first), Nonce = the nonce
    /// the website gave at the last sync when the entry was written ("" before the first sync).
    /// </summary>
    public class JournalEntry
    {
        public const string BORN = "born";
        public const string LINKED = "linked";
        public const string RACE = "race";
        public const string REALM = "realm";
        /// <summary>The first kill of a boss of the game by the player: "&lt;BattleUnitAttr id&gt;|&lt;its name&gt;".</summary>
        public const string BOSS = "boss";
        /// <summary>The player defeated by a visitor, the character of another player (VisitorEvent): the id of that character on
        /// the website, which makes its name and its link from it.</summary>
        public const string DEFEATED_BY = "defeated_by";
        /// <summary>An awakening of the player's bloodline (levels 3, 6, 9): "&lt;race&gt;|&lt;level&gt;".</summary>
        public const string BLOODLINE = "bloodline";
        /// <summary>A rebirth of the player (Taoist): "&lt;rebirth count&gt;|&lt;the grade before it&gt;"; the realm entry after it
        /// goes back to grade 1.</summary>
        public const string REBIRTH = "rebirth";

        public int Seq { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public string Kind { get; set; }
        public string Value { get; set; }
        public string Nonce { get; set; }
        public string Prev { get; set; }
        public string Hash { get; set; }

        /// <summary>The hash of an entry from its fields.</summary>
        public static string HashOf(string prev, int seq, int year, int month, string kind, string value, string nonce)
        {
            var text = $"{prev ?? string.Empty}|{seq}|{year}|{month}|{kind ?? string.Empty}|{value ?? string.Empty}|{nonce ?? string.Empty}";
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        /// <summary>The hash this entry should have.</summary>
        public string Expected() => HashOf(Prev, Seq, Year, Month, Kind, Value, Nonce);

        /// <summary>A new entry after <paramref name="last"/> (null: the first), its hash made.</summary>
        public static JournalEntry Next(JournalEntry last, int year, int month, string kind, string value, string nonce)
        {
            var e = new JournalEntry
            {
                Seq = (last?.Seq ?? 0) + 1,
                Year = year,
                Month = month,
                Kind = kind,
                Value = CharacterCode.Cut(value),
                Nonce = nonce ?? string.Empty,
                Prev = last?.Hash ?? string.Empty,
            };
            e.Hash = e.Expected();
            return e;
        }

        /// <summary>
        /// A part of a chain is unbroken: every hash right, every Prev the hash of the entry before (the first one's Prev:
        /// <paramref name="prevHash"/>), the numbers one after another, game time never going back.
        /// </summary>
        public static bool IsChain(IList<JournalEntry> entries, string prevHash)
        {
            var prev = prevHash ?? string.Empty;
            JournalEntry before = null;
            foreach (var e in entries)
            {
                if (e == null || e.Prev != prev || e.Hash != e.Expected()) return false;
                if (before != null && (e.Seq != before.Seq + 1 || e.Year * 12 + e.Month < before.Year * 12 + before.Month)) return false;
                prev = e.Hash;
                before = e;
            }
            return true;
        }
    }
}
