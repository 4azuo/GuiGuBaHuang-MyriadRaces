using ModLib.Helper;
using System;
using System.Linq;
using System.Reflection;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// Access to Taoist (Workshop 3161035078) through its public API by reflection: type "MOD_nE7UL2.Helper.TaoistApi",
    /// public static members, plain types (VERSION 1: StatNames, StatUnit, StatCap, RegisterStatProvider, SetStatBonus,
    /// GetStatBonus, GetStatBase, GetStat, InvalidateStats; VERSION 2: RegisterBirthProvider, RegisterChildCallback,
    /// PregnantUntil). The races give the special stats of Taoist's battle pipeline
    /// (nullify, evasion, block, super crit, life steal, mana shield, cooldowns...) through a provider. No reference to its
    /// assembly; every call is safe (false / 0 when Taoist is not loaded or older).
    /// </summary>
    public static class TaoistBridge
    {
        /// <summary>Full name of the API type of Taoist.</summary>
        public const string API_TYPE = "MOD_nE7UL2.Helper.TaoistApi";

        private static Type _api;
        private static bool _searched;
        private static MethodInfo _getBase;

        /// <summary>The TaoistApi type of the loaded Taoist (null: not loaded or without the API).</summary>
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
                    catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-TaoistBridge: {ex.Message}"); }
                }
                return _api;
            }
        }

        /// <summary>Version of the TaoistApi of the loaded Taoist (0: not loaded or without the API).</summary>
        public static int ApiVersion
        {
            get
            {
                try { return Api?.GetField("VERSION", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is int v ? v : 0; }
                catch { return 0; }
            }
        }

        /// <summary>A provider of special stats for a source ((unit id, stat) -> value; null removes it), shown in Taoist by
        /// the text <paramref name="displayKey"/>. False: no TaoistApi.</summary>
        public static bool RegisterStatProvider(string source, string displayKey, Func<string, string, double> provider) =>
            Call<bool>("RegisterStatProvider", source, displayKey, provider);

        /// <summary>The base of a special stat for a unit (what a refine slot of Taoist scales; 0: unknown).</summary>
        public static double GetStatBase(string unitId, string stat)
        {
            try
            {
                if (_getBase == null && ApiVersion >= 1)
                    _getBase = Find("GetStatBase", 2);
                return _getBase?.Invoke(null, new object[] { unitId, stat }) is double d ? d : 0d;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-TaoistBridge.GetStatBase: {ex.Message}"); return 0d; }
        }

        /// <summary>The sum of every source of a special stat of a unit (uncapped).</summary>
        public static double GetStatBonus(string unitId, string stat) => Call<double>("GetStatBonus", unitId, stat);

        /// <summary>The part of one source of a special stat of a unit (its set values and its provider, uncapped); null: a
        /// Taoist without this overload.</summary>
        public static double? GetStatBonus(string source, string unitId, string stat)
        {
            if (Find("GetStatBonus", 3) == null) return null;
            return Call<double>("GetStatBonus", source, unitId, stat);
        }

        /// <summary>Drops the cached values of a unit in Taoist (after its race is set).</summary>
        public static void InvalidateStats(string unitId) => Call<object>("InvalidateStats", unitId);

        /// <summary>A birth provider of a source (TaoistApi 2): (father id, mother id) -> { chance multiplier, gestation months,
        /// twin multiplier }, 0 = unchanged; null removes it. False: no TaoistApi 2.</summary>
        public static bool RegisterBirthProvider(string source, Func<string, string, double[]> provider) =>
            ApiVersion >= 2 && Call<bool>("RegisterBirthProvider", source, provider);

        /// <summary>A callback of a source (TaoistApi 2): a child of Taoist's families grown up into an NPC (child id, father id,
        /// mother id; a parent may be dead or "ancestorN_..."). False: no TaoistApi 2.</summary>
        public static bool RegisterChildCallback(string source, Action<string, string, string> callback) =>
            ApiVersion >= 2 && Call<bool>("RegisterChildCallback", source, callback);

        /// <summary>The month a mother gives birth (TaoistApi 2), -1 when she is not pregnant or without the API.</summary>
        public static int PregnantUntil(string motherId) => ApiVersion >= 2 ? Call<int?>("PregnantUntil", motherId) ?? -1 : -1;

        private static MethodInfo Find(string name, int args) =>
            ApiVersion < 1 ? null : Api?.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args);

        /// <summary>Calls a public static method of TaoistApi by name and argument count (default: not found or failed).</summary>
        public static T Call<T>(string name, params object[] args)
        {
            try
            {
                if (ApiVersion < 1) return default;
                return Find(name, args.Length)?.Invoke(null, args) is T v ? v : default;
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-TaoistBridge.{name}: {ex.Message}"); return default; }
        }
    }
}
