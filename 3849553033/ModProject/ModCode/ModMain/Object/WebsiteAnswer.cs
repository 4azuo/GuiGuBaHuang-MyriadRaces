using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The answer of the website to a sync (docs/MyriadRaces/04-Website-Sync.md), read from the HTTP status and the JSON
    /// body. Pure code: the unit tests read it.
    /// </summary>
    public class WebsiteAnswer
    {
        public const string OK = "ok";
        public const string JOURNAL_GAP = "journal_gap";
        public const string SAVE_TAKEN = "save_taken";
        public const string INVALID_CODE = "invalid_code";
        public const string TOKEN = "token";
        public const string TOO_MANY = "too_many_characters";
        public const string PERMISSION = "client_scope";
        public const string OUTDATED = "client_outdated";
        public const string BUSY = "busy";
        public const string UNREACHABLE = "unreachable";
        public const string ERROR = "error";

        /// <summary>One of the constants above.</summary>
        public string Result { get; set; } = ERROR;
        /// <summary>The last journal entry the website keeps (ok, journal_gap; -1: not given).</summary>
        public int Acked { get; set; } = -1;
        public string Nonce { get; set; }
        public string Url { get; set; }
        /// <summary>The id of the character on the website (a newer website; null: not given).</summary>
        public string Id { get; set; }
        public bool Verified { get; set; }
        /// <summary>The website keeps a portrait of the character now (false: none, or deleted after its year; null: an
        /// older website that does not say).</summary>
        public bool? Portrait { get; set; }
        /// <summary>Why the code was refused (400 invalid_code: prefix, format, chain, nonce...; null: not given).</summary>
        public string Reason { get; set; }
        /// <summary>The faction of the character on the website (phase 3: null when not given).</summary>
        public Faction Faction { get; set; }
        /// <summary>The website told whether the character is in a faction (the key "faction" in the answer: null = none).</summary>
        public bool FactionGiven { get; set; }
        /// <summary>The manifests of signed mods the website asks for (SHA-256 of ModSignature.json): sent, then the code again.</summary>
        public List<string> Manifests { get; set; } = new List<string>();
        /// <summary>The characters the account may have (409 too_many_characters; 200 when an older website does not say).</summary>
        public int Max { get; set; } = 200;
        /// <summary>The HTTP status (0: no answer).</summary>
        public int Status { get; set; }

        /// <summary>The answer of an HTTP status and its body (body may be empty or not JSON).</summary>
        public static WebsiteAnswer Read(int status, string body)
        {
            var a = new WebsiteAnswer { Status = status };
            JObject j = null;
            try { if (!string.IsNullOrWhiteSpace(body)) j = JObject.Parse(body); } catch { j = null; }
            a.Acked = j?.Value<int?>("acked") ?? -1;
            a.Nonce = j?.Value<string>("nonce");
            a.Url = j?.Value<string>("url");
            a.Id = j?["id"]?.ToString();
            a.Verified = j?.Value<bool?>("verified") ?? false;
            a.Max = j?.Value<int?>("max") ?? a.Max;
            a.Portrait = j?.Value<bool?>("portrait");
            var error = j?.Value<string>("error");
            a.Reason = j?.Value<string>("reason");
            if (j != null && j.TryGetValue("faction", out var f))
            {
                a.FactionGiven = true;
                a.Faction = Faction.Read(f as JObject);
            }
            a.Manifests = (j?["manifests"] as JArray)?.Select(x => x?.ToString()).Where(x => x != null && x.Length == 64).Distinct().Take(16).ToList()
                ?? new List<string>();
            if (status == 0) a.Result = UNREACHABLE;
            else if (status == 200 && a.Acked >= 0 && !string.IsNullOrEmpty(a.Nonce)) a.Result = OK;
            else if (status == 403 && j?.Value<string>("reason") == PERMISSION) a.Result = PERMISSION;
            else if (status == 401 || status == 403) a.Result = TOKEN;
            else if (status == 426) a.Result = OUTDATED;
            else if (status == 429) a.Result = BUSY;
            else if (status == 409 && error == TOO_MANY) a.Result = TOO_MANY;
            else if (status == 409 && error == JOURNAL_GAP && a.Acked >= 0) a.Result = JOURNAL_GAP;
            else if (status == 409 && error == SAVE_TAKEN) a.Result = SAVE_TAKEN;
            else if (status == 400 && error == INVALID_CODE) a.Result = INVALID_CODE;
            else a.Result = ERROR;
            return a;
        }
    }

    /// <summary>
    /// A faction of the website (phase 3, docs/MyriadRaces/04-Website-Sync.md): a group of players, of one race or several,
    /// with the title the character holds in it (cosmetic: shown in the game, never power). Pure code.
    /// </summary>
    public class Faction
    {
        public const int MAX_NAME = 40;

        public string Id { get; set; }
        public string Name { get; set; }
        /// <summary>The character's title in the faction (null: none).</summary>
        public string Title { get; set; }
        /// <summary>The races it takes (empty: every race).</summary>
        public List<string> Races { get; set; } = new List<string>();
        /// <summary>Its members.</summary>
        public int Members { get; set; }

        /// <summary>A faction from the JSON of an answer (null: none or broken: no id or no name).</summary>
        public static Faction Read(JObject j)
        {
            if (j == null) return null;
            var id = j.Value<string>("id");
            var name = Cut(j.Value<string>("name"));
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)) return null;
            var races = (j["races"] as JArray)?.Select(x => x?.ToString()).Where(x => !string.IsNullOrEmpty(x)).Take(16).ToList() ?? new List<string>();
            var title = Cut(j.Value<string>("title"));
            return new Faction
            {
                Id = Cut(id),
                Name = name,
                Title = string.IsNullOrWhiteSpace(title) ? null : title,
                Races = races,
                Members = j.Value<int?>("members") ?? 0,
            };
        }

        /// <summary>A text cut to MAX_NAME characters, without line breaks (null for null).</summary>
        public static string Cut(string s)
        {
            if (s == null) return null;
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length <= MAX_NAME ? s : s.Substring(0, MAX_NAME);
        }
    }
}
