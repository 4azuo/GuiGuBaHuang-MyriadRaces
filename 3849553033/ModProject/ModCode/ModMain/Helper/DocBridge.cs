using ModLib.Helper;
using System;
using System.Linq;
using System.Reflection;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// Access to Dao of Creation (Workshop 3844723387, a required mod) through its public API by reflection: type
    /// "MOD_rLvJjS.Helper.DocApi", public static members, plain types (see Helper/DocApi.cs of the
    /// GuiGuBaHuang-DaoOfCreation submodule). No reference to its assembly: Myriad Races builds without it, and every call
    /// is safe (false / null when Dao of Creation is not loaded or older).
    /// </summary>
    public static class DocBridge
    {
        /// <summary>Full name of the API type of Dao of Creation.</summary>
        public const string API_TYPE = "MOD_rLvJjS.Helper.DocApi";

        private static Type _api;
        private static bool _searched;

        /// <summary>The DocApi type of the loaded Dao of Creation (null: not loaded).</summary>
        public static Type Api
        {
            get
            {
                if (_api == null && !_searched)
                {
                    _searched = true;
                    try
                    {
                        _api = AppDomain.CurrentDomain.GetAssemblies()
                            .Select(a => { try { return a.GetType(API_TYPE, false); } catch { return null; } })
                            .FirstOrDefault(t => t != null);
                    }
                    catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-DocBridge: {ex.Message}"); }
                }
                return _api;
            }
        }

        /// <summary>Dao of Creation is loaded (its assembly is in the game).</summary>
        public static bool IsLoaded => Api != null;

        /// <summary>Version of the DocApi of the loaded Dao of Creation (0: not loaded).</summary>
        public static int ApiVersion
        {
            get
            {
                try { return Api?.GetField("VERSION", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is int v ? v : 0; }
                catch { return 0; }
            }
        }

        /// <summary>Dao of Creation is ready in this save (its save data and effect catalog loaded).</summary>
        public static bool IsReady => Get<bool>("IsReady");

        /// <summary>The forged martial arts (soleIDs) a unit has learnt (empty: none or not ready).</summary>
        public static string[] ArtsOf(string unitId) => Call<string[]>("ArtsOf", unitId) ?? new string[0];

        /// <summary>A copy of a forged martial art given to a unit (in its bag; learnt when <paramref name="learn"/>): the soleID
        /// of the copy (null: unknown art or unit, not ready).</summary>
        public static string GiveCopy(string soleId, string toUnitId, bool learn) => Call<string>("GiveCopy", soleId, toUnitId, learn);

        /// <summary>The name of a forged martial art (null: not forged).</summary>
        public static string BookName(string soleId) => Call<string>("BookName", soleId);

        /// <summary>The DOC1 code of the design of a forged martial art (DocApi 5; null: not forged, fused, or an older one).</summary>
        public static string BookCode(string soleId) => ApiVersion >= 5 ? Call<string>("BookCode", soleId) : null;

        /// <summary>Dao Essence of a unit (0: not ready).</summary>
        public static float GetEssence(string unitId) => Call<float>("GetEssence", unitId);

        /// <summary>Source of the resistances of Myriad Races in Dao of Creation (DocApi 3: the sources do not overwrite each
        /// other, e.g. a race and a constitution of Taoist).</summary>
        public const string RESIST_SOURCE = "MyriadRaces.race";

        private static MethodInfo _setResist;

        /// <summary>A lasting resistance (0..100 %, 0 takes it off) of a unit to a status of the forged arts ("All": every
        /// status): DocApi 3 with the source of Myriad Races, DocApi 2 without one. Called for every unit at each load: the
        /// method is looked up once (by its parameters: SetStatusResist has 2 overloads in DocApi 3). False: not set.</summary>
        public static bool SetStatusResist(string unitId, string status, int percent)
        {
            try
            {
                if (_setResist == null && ApiVersion >= 2)
                    _setResist = Api.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .Where(x => x.Name == "SetStatusResist").OrderByDescending(x => x.GetParameters().Length).FirstOrDefault();
                if (_setResist == null) return false;
                var args = _setResist.GetParameters().Length == 4 ? new object[] { RESIST_SOURCE, unitId, status, percent } : new object[] { unitId, status, percent };
                return _setResist.Invoke(null, args) is bool b && b;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-DocBridge.SetStatusResist: {ex.Message}"); return false; }
        }

        /// <summary>The value of a public static property of DocApi (default: not found or failed).</summary>
        public static T Get<T>(string name)
        {
            try { return Api?.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is T v ? v : default; }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-DocBridge.{name}: {ex.Message}"); return default; }
        }

        /// <summary>Calls a public static method of DocApi by name and argument count (default: not found or failed).</summary>
        public static T Call<T>(string name, params object[] args)
        {
            try
            {
                var m = Api?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args.Length);
                return m?.Invoke(null, args) is T v ? v : default;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-DocBridge.{name}: {ex.Message}"); return default; }
        }
    }
}
