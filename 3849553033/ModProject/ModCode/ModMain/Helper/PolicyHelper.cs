using MOD_tzPClH.Object;
using ModLib.Helper;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The policies of the world voted on the website (docs/MyriadRaces/06-Policies.md): downloaded once a day (on the
    /// title screen, on a thread) from GET &lt;ApiBase&gt;/tol/v1/policies/active, kept in policies.json of the global
    /// cache folder, applied at every world load (RaceEvent.LoadConf, RaceSocietyEvent.LoadConf). No account needed: every
    /// player's world follows the votes. No answer: the last copy kept (none: the configs of the mod as they are).
    /// </summary>
    public static class PolicyHelper
    {
        public const string PATH = "tol/v1/policies/active";
        public const string FILE = "policies.json";
        /// <summary>A copy older than this is downloaded again.</summary>
        public const double REFRESH_HOURS = 24;

        private static WorldPolicies _current;
        private static bool _loaded;
        private static volatile bool _fetching;

        /// <summary>Tests: no file, no call (a copy set by hand).</summary>
        public static bool Offline { get; set; }

        private static string FilePath(string modId) => Path.Combine(CacheHelper.GetGlobalCacheFolderName(modId), FILE);

        /// <summary>The policies in force (an empty set when none was ever downloaded).</summary>
        public static WorldPolicies Current(string modId)
        {
            if (_current != null && (_loaded || Offline)) return _current;
            _loaded = true;
            try
            {
                var path = FilePath(modId);
                _current = File.Exists(path) ? WorldPolicies.Parse(File.ReadAllText(path, Encoding.UTF8)) : null;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: {FILE} not read: {ex.Message}"); }
            return _current ?? (_current = new WorldPolicies());
        }

        /// <summary>Tests: the policies in force without the website.</summary>
        public static void SetForTests(WorldPolicies p)
        {
            Offline = true;
            _current = p ?? new WorldPolicies();
        }

        /// <summary>Tests: back to the kept copy (read again from policies.json) and to the website.</summary>
        public static void ResetForTests()
        {
            Offline = false;
            _loaded = false;
            _current = null;
        }

        /// <summary>The player's option (Website.UsePolicies): off, no policy applied (a copy of the tests neither).</summary>
        public static bool Used => ModMain.ModObj?.ModSettings?.Website?.UsePolicies ?? true;

        /// <summary>The policies applied to the races (after the options of the player).</summary>
        public static RaceConfigs Apply(string modId, RaceConfigs conf)
        {
            if (!Used) return conf;
            var n = Current(modId).ApplyTo(conf);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-Policies: {n} effects on the races ({Current(modId).Version})");
            return conf;
        }

        /// <summary>The policies applied to the sects, duels and towns.</summary>
        public static RaceSociety Apply(string modId, RaceSociety conf)
        {
            if (!Used) return conf;
            var n = Current(modId).ApplyTo(conf);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-Policies: {n} effects on the society ({Current(modId).Version})");
            return conf;
        }

        /// <summary>Downloads the policies when the copy is a day old (on a thread; the next world load uses them).</summary>
        public static void RefreshIfOld(string modId)
        {
            if (Offline || _fetching) return;
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now - Current(modId).FetchedAt < (long)(REFRESH_HOURS * 3600 * 1000)) return;
            var apiBase = FouruWebsite.Account.BaseUrl();
            if (apiBase.Length == 0) return;
            var client = FouruWebsite.Account.ClientHeader;
            var path = FilePath(modId);
            _fetching = true;
            Task.Run(() =>
            {
                try
                {
                    var body = Get(apiBase + "/" + PATH, client);
                    var got = WorldPolicies.Parse(body);
                    if (got == null) return;
                    got.FetchedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    File.WriteAllText(path, JsonConvert.SerializeObject(got, Formatting.Indented), Encoding.UTF8);
                    var changed = got.Version != _current?.Version;
                    _current = got;
                    DebugHelper.WriteLine($"MyriadRaces-Policies: downloaded {got.Version}{(changed ? " (changed)" : string.Empty)}");
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Policies: not downloaded: {ex.Message}"); }
                finally { _fetching = false; }
            });
        }

        /// <summary>One GET as the client of ModLib (null: no answer, or not 200).</summary>
        internal static string Get(string url, string clientHeader)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = FouruWebsite.Account.TimeoutMs;
            req.Headers["X-Fouru-Client"] = clientHeader;
            using (var res = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                return res.StatusCode == HttpStatusCode.OK ? reader.ReadToEnd() : null;
        }
    }
}
