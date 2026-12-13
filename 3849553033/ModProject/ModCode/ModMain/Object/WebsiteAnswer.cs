using Newtonsoft.Json.Linq;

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
        /// <summary>Why the code was refused (400 invalid_code: prefix, format, chain, nonce...; null: not given).</summary>
        public string Reason { get; set; }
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
            var error = j?.Value<string>("error");
            a.Reason = j?.Value<string>("reason");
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
}
