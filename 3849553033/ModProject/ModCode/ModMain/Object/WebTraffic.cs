using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// Every request Myriad Races made to the website since the game was started, with what was sent and what came back, for
    /// the Data page of the Connect window (WebsiteEvent.Data): the player sees the real content, not a description of it.
    /// In memory only. No game type: filled from any thread (WebCalls), read by the window, unit-tested.
    /// </summary>
    public static class WebTraffic
    {
        /// <summary>The last requests kept.</summary>
        public const int MAX = 40;

        /// <summary>A longer text of a request (an icon in base64) is replaced by its length.</summary>
        public const int LONG_TEXT = 4100;

        /// <summary>The kinds of requests (text key mr_data_k_...), found by the path.</summary>
        public const string CHARACTER = "character", PORTRAIT = "portrait", ICONS = "icons", SIGNATURES = "signatures", RELATIONS = "relations",
            POLICIES = "policies", VISITORS = "visitors", LIST = "list", DELETE = "delete", OTHER = "other";

        public static readonly string[] KINDS = { CHARACTER, PORTRAIT, ICONS, SIGNATURES, RELATIONS, POLICIES, VISITORS, LIST, DELETE, OTHER };

        /// <summary>The text key of a kind.</summary>
        public static string TextOf(string kind) => "mr_data_k_" + kind;

        public class Call
        {
            public DateTime At { get; set; }
            public string Kind { get; set; }
            public string Method { get; set; }
            /// <summary>The path and the query: a GET sends nothing else.</summary>
            public string Path { get; set; }
            /// <summary>The HTTP status (0: no answer, or not sent).</summary>
            public int Status { get; set; }
            public int SentBytes { get; set; }
            public int GotBytes { get; set; }
            public string Sent { get; set; }
            public string Got { get; set; }
        }

        private static readonly List<Call> _calls = new List<Call>();

        /// <summary>The requests, the last one first.</summary>
        public static List<Call> All()
        {
            lock (_calls) return Enumerable.Reverse(_calls).ToList();
        }

        public static void Clear()
        {
            lock (_calls) _calls.Clear();
        }

        /// <summary>A request kept (never throws: the request itself must not fail for it).</summary>
        public static void Add(string method, string path, string sent, int status, string got)
        {
            try { Add(method, path, sent, Size(sent), status, got); }
            catch (Exception) { /* not kept */ }
        }

        /// <summary>The same for a body that is not a text (an image): told, not shown.</summary>
        public static void AddBytes(string method, string path, string type, int bytes, int status, string got)
        {
            try { Add(method, path, $"({type}, {bytes} bytes)", bytes, status, got); }
            catch (Exception) { /* not kept */ }
        }

        private static void Add(string method, string path, string sent, int sentBytes, int status, string got)
        {
            var call = new Call
            {
                At = DateTime.Now, Method = method, Path = path, Kind = KindOf(method, path), Status = status,
                SentBytes = sentBytes, GotBytes = Size(got), Sent = Readable(sent), Got = Readable(got),
            };
            lock (_calls)
            {
                _calls.Add(call);
                if (_calls.Count > MAX) _calls.RemoveAt(0);
            }
        }

        private static int Size(string s) => string.IsNullOrEmpty(s) ? 0 : Encoding.UTF8.GetByteCount(s);

        public static string KindOf(string method, string path)
        {
            var p = (path ?? string.Empty).Split('?')[0];
            if (p.EndsWith("/portrait")) return PORTRAIT;
            if (p.EndsWith("/characters/sync")) return CHARACTER;
            if (p.EndsWith("/me/characters")) return LIST;
            if (p.Contains("/icons")) return ICONS;
            if (p.EndsWith("/signatures")) return SIGNATURES;
            if (p.Contains("/relations")) return RELATIONS;
            if (p.Contains("/policies")) return POLICIES;
            if (p.EndsWith("/visitors")) return VISITORS;
            return method == "DELETE" ? DELETE : OTHER;
        }

        /// <summary>A body as a person can read it: JSON on several lines, a character code unpacked, the long texts by their
        /// length. A body that is not JSON: as it is, cut.</summary>
        public static string Readable(string body)
        {
            if (string.IsNullOrEmpty(body)) return string.Empty;
            JToken json;
            try
            {
                using (var r = new JsonTextReader(new StringReader(body)) { DateParseHandling = DateParseHandling.None }) json = JToken.ReadFrom(r);
            }
            catch (Exception) { return body.Length > LONG_TEXT ? body.Substring(0, LONG_TEXT) + "..." : body; }
            var sb = new StringBuilder();
            Write(sb, Open(json), 0);
            return sb.ToString();
        }

        /// <summary>A small object or list without another one inside (an item, a stat, a mod) is on one line up to this length.</summary>
        public const int ONE_LINE = 170;

        //JSON indented, the small objects on one line: a bag of 200 items is 200 lines, not 1000
        private static void Write(StringBuilder sb, JToken t, int depth)
        {
            var c = t as JContainer;
            if (c == null || !c.HasValues) { sb.Append(t.ToString(Formatting.None)); return; }
            var isObject = c is JObject;
            var values = isObject ? ((JObject)c).Properties().Select(p => p.Value).ToList() : c.Children().ToList();
            string Name(int i) => isObject ? JsonConvert.ToString(((JObject)c).Properties().ElementAt(i).Name) + ": " : string.Empty;
            if (depth > 0 && values.All(v => !(v is JContainer)))
            {
                var line = string.Join(", ", values.Select((v, i) => Name(i) + v.ToString(Formatting.None)));
                if (line.Length <= ONE_LINE)
                {
                    sb.Append(isObject ? "{ " : "[ ").Append(line).Append(isObject ? " }" : " ]");
                    return;
                }
            }
            sb.Append(isObject ? '{' : '[').Append('\n');
            for (var i = 0; i < values.Count; i++)
            {
                sb.Append(' ', (depth + 1) * 2).Append(Name(i));
                Write(sb, values[i], depth + 1);
                sb.Append(i < values.Count - 1 ? ",\n" : "\n");
            }
            sb.Append(' ', depth * 2).Append(isObject ? '}' : ']');
        }

        //the id of a save: with it, another account can take the place of the character of a guest on the website
        private static bool IsSaveId(string name) => name.Replace("_", string.Empty).Equals("saveId", StringComparison.OrdinalIgnoreCase);

        /// <summary>The id of a save as the Data page shows and copies it: its first characters (those the window shows).</summary>
        public static string ShortId(string id) => string.IsNullOrEmpty(id) || id.Length <= 8 ? id : id.Substring(0, 8) + "...";

        private static JToken Open(JToken t)
        {
            if (t is JObject o)
            {
                foreach (var p in o.Properties().ToList()) p.Value = IsSaveId(p.Name) && p.Value.Type == JTokenType.String ? new JValue(ShortId((string)p.Value)) : Open(p.Value);
                return o;
            }
            if (t is JArray a)
            {
                for (var i = 0; i < a.Count; i++) a[i] = Open(a[i]);
                return a;
            }
            if (t.Type != JTokenType.String) return t;
            var s = (string)t;
            if (s.StartsWith(CharacterCode.PREFIX, StringComparison.Ordinal)) return Unpack(s) is JToken code ? Open(code) : t;
            return s.Length > LONG_TEXT ? new JValue($"({s.Length} characters)") : t;
        }

        //the JSON inside a character code exactly as sent (null: not one)
        private static JToken Unpack(string code)
        {
            try
            {
                using (var gz = new GZipStream(new MemoryStream(Convert.FromBase64String(code.Substring(CharacterCode.PREFIX.Length))), CompressionMode.Decompress))
                using (var r = new JsonTextReader(new StreamReader(gz, Encoding.UTF8)) { DateParseHandling = DateParseHandling.None })
                    return JToken.ReadFrom(r);
            }
            catch (Exception) { return null; }
        }

        /// <summary>A text in lines of at most <paramref name="width"/> characters (a Chinese, Japanese or Korean one counts for
        /// two), a longer one going on under itself.</summary>
        public static List<string> Lines(string text, int width)
        {
            var rs = new List<string>();
            foreach (var line in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                var rest = line;
                for (var cut = CutAt(rest, width); cut < rest.Length; cut = CutAt(rest, width))
                {
                    rs.Add(rest.Substring(0, cut));
                    rest = "    " + rest.Substring(cut);
                }
                rs.Add(rest);
            }
            return rs;
        }

        //the characters of a text that fit in the width
        private static int CutAt(string s, int width)
        {
            var w = 0;
            for (var i = 0; i < s.Length; i++)
                if ((w += s[i] >= 0x1100 ? 2 : 1) > width) return i > 0 && char.IsLowSurrogate(s[i]) ? i - 1 : i;
            return s.Length;
        }

        /// <summary>A size as people read it.</summary>
        public static string SizeText(int bytes) => bytes < 1024 ? bytes + " B" : (bytes / 1024d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB";
    }
}
