using MOD_tzPClH.Object;
using ModLib.Helper;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The policies of the world (docs/MyriadRaces/06-Policies.md), by the player's option Website.PolicyMode:
    /// - online: voted by the players on the website, counted there every day; downloaded at most once a day (on the title
    ///   screen and every game month, on a thread) from GET &lt;ApiBase&gt;/tol/v1/policies/active with the past counts
    ///   (tol/v1/policies/history), kept in policies.json / policies_history.json of the global cache folder. No account
    ///   needed. No answer: the last copy kept (none: the configs of the mod as they are);
    /// - offline: voted by the NPCs of each world every few game years (PolicyEvent, PolicyCouncil), from the catalogue of
    ///   the mod (ModConf/policies_configs.json);
    /// - off: the configs of the mod as they are.
    /// Applied at every world load (RaceEvent.LoadConf, RaceSocietyEvent.LoadConf) and again when they change during a game
    /// (PolicyEvent, every game month).
    /// </summary>
    public static class PolicyHelper
    {
        public const string PATH = "tol/v1/policies/active";
        public const string HISTORY_PATH = "tol/v1/policies/history?limit=20";
        public const string FILE = "policies.json";
        public const string HISTORY_FILE = "policies_history.json";
        /// <summary>A copy older than this is downloaded again.</summary>
        public const double REFRESH_HOURS = 24;

        /// <summary>Website.PolicyMode: voted on the website / by the NPCs of the world / none.</summary>
        public const int MODE_ONLINE = 0, MODE_OFFLINE = 1, MODE_OFF = 2;
        /// <summary>The option of ModLib values files before Website.PolicyMode (a bool: false = off).</summary>
        public const string OLD_OPTION = "Website.UsePolicies", OPTION = "Website.PolicyMode";

        private static WorldPolicies _current;
        private static PolicyHistory _history;
        private static PolicyCatalogue _catalogue;
        private static bool _loaded;
        private static volatile bool _fetching;

        /// <summary>Tests: no file, no call (a copy set by hand).</summary>
        public static bool Offline { get; set; }
        /// <summary>Tests: the mode instead of the player's option (null: the option).</summary>
        public static int? ModeForTests { get; set; }

        private static string FilePath(string modId, string file) => Path.Combine(CacheHelper.GetGlobalCacheFolderName(modId), file);

        /// <summary>The player's option (Website.PolicyMode; out of range: online).</summary>
        public static int Mode
        {
            get
            {
                var m = ModeForTests ?? ModMain.ModObj?.ModSettings?.Website?.PolicyMode ?? MODE_ONLINE;
                return m == MODE_OFFLINE || m == MODE_OFF ? m : MODE_ONLINE;
            }
        }

        /// <summary>
        /// A values file of the options written before Website.PolicyMode: its Website.UsePolicies (false) becomes the mode
        /// off, then the old key is dropped (before ModLib reads the file: ModMain.LoadSettings). True when the file changed.
        /// </summary>
        public static bool MigrateOption(string modId)
        {
            try
            {
                var values = ModOptionsHelper.ReadValues(modId);
                if (values == null || !values.TryGetValue(OLD_OPTION, out var old)) return false;
                values.Remove(OLD_OPTION);
                if (!values.ContainsKey(OPTION) && string.Equals(Convert.ToString(old), "false", StringComparison.OrdinalIgnoreCase))
                    values[OPTION] = MODE_OFF;
                File.WriteAllText(ModOptionsHelper.ValuesFilePath(modId), JsonConvert.SerializeObject(values, Formatting.Indented));
                DebugHelper.WriteLine($"MyriadRaces-Policies: option {OLD_OPTION}={old} moved to {OPTION}");
                return true;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: option not moved: {ex.Message}"); return false; }
        }

        /// <summary>The catalogue of the mod (ModConf/policies_configs.json; missing: empty).</summary>
        public static PolicyCatalogue Catalogue(string modId)
        {
            if (_catalogue != null) return _catalogue;
            try { _catalogue = PolicyCatalogue.Parse(ConfHelper.ReadConfData(modId, PolicyCatalogue.FILE)); }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: {PolicyCatalogue.FILE} not read: {ex.Message}"); }
            return _catalogue ?? (_catalogue = new PolicyCatalogue());
        }

        /// <summary>Tests: a catalogue instead of the file (null: the file again).</summary>
        public static void SetCatalogueForTests(PolicyCatalogue c) => _catalogue = c;

        /// <summary>The policies of the website kept (an empty set when none was ever downloaded).</summary>
        public static WorldPolicies Current(string modId)
        {
            if (_current != null && (_loaded || Offline)) return _current;
            _loaded = true;
            try
            {
                var path = FilePath(modId, FILE);
                _current = File.Exists(path) ? WorldPolicies.Parse(File.ReadAllText(path, Encoding.UTF8)) : null;
                var hp = FilePath(modId, HISTORY_FILE);
                _history = File.Exists(hp) ? PolicyHistory.Parse(File.ReadAllText(hp, Encoding.UTF8)) : null;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: {FILE} not read: {ex.Message}"); }
            return _current ?? (_current = new WorldPolicies());
        }

        /// <summary>The past counts of the website kept (empty when never downloaded).</summary>
        public static PolicyHistory History(string modId)
        {
            Current(modId);
            return _history ?? (_history = new PolicyHistory());
        }

        /// <summary>
        /// The policies in force now: those of the website (online), of the world (offline: PolicyEvent; no world loaded:
        /// none) or none (off).
        /// </summary>
        public static WorldPolicies InForce(string modId)
        {
            switch (Mode)
            {
                case MODE_OFF: return new WorldPolicies();
                case MODE_OFFLINE: return Mod.PolicyEvent.Instance?.OfflinePolicies(modId) ?? new WorldPolicies();
                default: return Current(modId);
            }
        }

        /// <summary>Tests: the policies of the website without the website.</summary>
        public static void SetForTests(WorldPolicies p, PolicyHistory h = null)
        {
            Offline = true;
            _current = p ?? new WorldPolicies();
            _history = h ?? new PolicyHistory();
        }

        /// <summary>Tests: back to the kept copy (read again from policies.json), the player's mode and the website.</summary>
        public static void ResetForTests()
        {
            Offline = false;
            ModeForTests = null;
            _loaded = false;
            _current = null;
            _history = null;
            _catalogue = null;
        }

        /// <summary>The policies applied to the races (after the options of the player).</summary>
        public static RaceConfigs Apply(string modId, RaceConfigs conf)
        {
            var p = InForce(modId);
            var n = p.ApplyTo(conf);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-Policies: {n} effects on the races ({ModeName(Mode)}: {p.Version})");
            return conf;
        }

        /// <summary>The policies applied to the sects, duels and towns.</summary>
        public static RaceSociety Apply(string modId, RaceSociety conf)
        {
            var p = InForce(modId);
            var n = p.ApplyTo(conf);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-Policies: {n} effects on the society ({ModeName(Mode)}: {p.Version})");
            return conf;
        }

        public static string ModeName(int mode) => mode == MODE_OFFLINE ? "offline" : mode == MODE_OFF ? "off" : "online";

        /// <summary>
        /// Online only: downloads the policies and the past counts when the copy is a day old (on a thread; PolicyEvent applies
        /// them at the next game month, else the next world load).
        /// </summary>
        public static void RefreshIfOld(string modId)
        {
            if (Offline || _fetching || Mode != MODE_ONLINE) return;
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now - Current(modId).FetchedAt < (long)(REFRESH_HOURS * 3600 * 1000)) return;
            var apiBase = FouruWebsite.Account.BaseUrl();
            if (apiBase.Length == 0) return;
            var client = FouruWebsite.Account.ClientHeader;
            var path = FilePath(modId, FILE);
            var historyPath = FilePath(modId, HISTORY_FILE);
            _fetching = true;
            Task.Run(() =>
            {
                try
                {
                    var got = WorldPolicies.Parse(Get(apiBase + "/" + PATH, client));
                    if (got == null) return;
                    got.FetchedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    File.WriteAllText(path, JsonConvert.SerializeObject(got, Formatting.Indented), Encoding.UTF8);
                    var changed = got.Version != _current?.Version;
                    _current = got;
                    DebugHelper.WriteLine($"MyriadRaces-Policies: downloaded {got.Version}{(changed ? " (changed)" : string.Empty)}");
                    // the past counts (an older website has none: the last copy kept)
                    string body = null;
                    try { body = Get(apiBase + "/" + HISTORY_PATH, client); }
                    catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: history not downloaded: {ex.Message}"); }
                    var h = PolicyHistory.Parse(body);
                    if (h == null) return;
                    h.FetchedAt = got.FetchedAt;
                    File.WriteAllText(historyPath, JsonConvert.SerializeObject(h, Formatting.Indented), Encoding.UTF8);
                    _history = h;
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: not downloaded: {ex.Message}"); }
                finally { _fetching = false; }
            });
        }

        /// <summary>One GET as the client of ModLib (null: no answer, or not 200).</summary>
        internal static string Get(string url, string clientHeader)
        {
            // kept for the Data page of the Connect window, an error too
            var path = url.StartsWith(FouruWebsite.Account.BaseUrl(), StringComparison.OrdinalIgnoreCase) ? url.Substring(FouruWebsite.Account.BaseUrl().Length).TrimStart('/') : url;
            try
            {
                var body = Read(url, clientHeader, out var status);
                WebTraffic.Add("GET", path, null, status, body);
                return status == 200 ? body : null;
            }
            catch (WebException ex)
            {
                WebTraffic.Add("GET", path, null, (int)((ex.Response as HttpWebResponse)?.StatusCode ?? 0), null);
                throw;
            }
        }

        private static string Read(string url, string clientHeader, out int status)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = FouruWebsite.Account.TimeoutMs;
            req.Headers["X-Fouru-Client"] = clientHeader;
            using (var res = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
            {
                status = (int)res.StatusCode;
                return reader.ReadToEnd();
            }
        }
    }
}
