using MOD_tzPClH.Object;
using ModLib.Helper;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The relations of the races across the players' worlds (docs/MyriadRaces/07-Race-Relations.md): downloaded at most
    /// once a day (title screen, game months; on a thread) from GET &lt;ApiBase&gt;/tol/v1/relations and kept in
    /// relations.json of the global cache folder; the world's own relations sent once a game year when the player is
    /// signed in (POST tol/v1/relations/report, for the save synced as a character).
    /// </summary>
    public static class RelationHelper
    {
        public const string PATH = "tol/v1/relations";
        public const string REPORT_PATH = "tol/v1/relations/report";
        public const string FILE = "relations.json";
        public const double REFRESH_HOURS = 24;

        private static WorldRelations _current;
        private static bool _loaded;
        private static volatile bool _fetching;

        /// <summary>Tests: no file, no call.</summary>
        public static bool Offline { get; set; }

        private static string FilePath(string modId) => Path.Combine(CacheHelper.GetGlobalCacheFolderName(modId), FILE);

        /// <summary>The relations of the website kept (empty when never downloaded).</summary>
        public static WorldRelations Current(string modId)
        {
            if (_current != null && (_loaded || Offline)) return _current;
            _loaded = true;
            try
            {
                var path = FilePath(modId);
                _current = File.Exists(path) ? WorldRelations.Parse(File.ReadAllText(path, Encoding.UTF8)) : null;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-WebRelations: {FILE} not read: {ex.Message}"); }
            return _current ?? (_current = new WorldRelations());
        }

        /// <summary>Tests: the relations of the website without the website.</summary>
        public static void SetForTests(WorldRelations r)
        {
            Offline = true;
            _current = r ?? new WorldRelations();
        }

        /// <summary>Downloads the relations when the copy is a day old (on a thread; the next game month uses them).</summary>
        public static void RefreshIfOld(string modId)
        {
            if (Offline || _fetching) return;
            if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Current(modId).FetchedAt < (long)(REFRESH_HOURS * 3600 * 1000)) return;
            var apiBase = FouruWebsite.Account.BaseUrl();
            if (apiBase.Length == 0) return;
            var client = FouruWebsite.Account.ClientHeader;
            var path = FilePath(modId);
            _fetching = true;
            Task.Run(() =>
            {
                try
                {
                    var got = WorldRelations.Parse(PolicyHelper.Get(apiBase + "/" + PATH, client));
                    if (got == null) return;
                    got.FetchedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    File.WriteAllText(path, JsonConvert.SerializeObject(got, Formatting.Indented), Encoding.UTF8);
                    _current = got;
                    DebugHelper.WriteLine($"MyriadRaces-WebRelations: downloaded ({got.Worlds} worlds, {got.Relations.Count} pairs)");
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-WebRelations: not downloaded: {ex.Message}"); }
                finally { _fetching = false; }
            });
        }

        /// <summary>Sends the world's own relations (signed in only; the website keeps them for a save synced as a
        /// character, else answers 409 no_character: nothing to do).</summary>
        public static void Report(string saveId, int year, Dictionary<string, float> own)
        {
            if (Offline || string.IsNullOrEmpty(saveId) || own == null || own.Count == 0 || !FouruWebsite.Account.CanSync) return;
            var json = JsonConvert.SerializeObject(new { saveId, year, relations = own });
            Task.Run(() =>
            {
                try
                {
                    var reply = FouruWebsite.Account.PostJson(REPORT_PATH, json, Mod.WebsiteEvent.WEBSITE_CLIENT);
                    DebugHelper.WriteLine($"MyriadRaces-WebRelations: report of year {year}: HTTP {reply.Status}{(reply.Error == null ? "" : " " + reply.Error)}");
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-WebRelations: report not sent: {ex.Message}"); }
            });
        }
    }
}
