using ModLib.Helper;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// Access to Taoist (Workshop 3161035078) through its public API by reflection: type "MOD_nE7UL2.Helper.TaoistApi",
    /// public static members, plain types (VERSION 1: StatNames, StatUnit, StatCap, RegisterStatProvider, SetStatBonus,
    /// GetStatBonus, GetStatBase, GetStat, InvalidateStats; VERSION 2: RegisterBirthProvider, RegisterChildCallback,
    /// PregnantUntil; VERSION 3: TownMastersOf, RegisterPriceProvider, PriceMultiplier; VERSION 4:
    /// RegisterRaceRelationProvider; VERSION 5: RebirthCount, RebirthLevel, RegisterRebirthCallback; VERSION 8:
    /// RegisterRaceCohesionProvider; VERSION 9: the S&amp;M options in ProfileJson; VERSION 10: GearJson). The races give the special stats of Taoist's battle pipeline
    /// (nullify, evasion, block, super crit, life steal, mana shield, cooldowns...) through a provider. No reference to its
    /// assembly; every call is safe (false / 0 when Taoist is not loaded or older).
    /// </summary>
    public static class TaoistBridge
    {
        /// <summary>Full name of the API type of Taoist.</summary>
        public const string API_TYPE = "MOD_nE7UL2.Helper.TaoistApi";

        /// <summary>The providers / callbacks given to Taoist in this load (method name, e.g. "RegisterBirthProvider").</summary>
        public static readonly HashSet<string> Registered = new HashSet<string>();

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
            Reg("RegisterStatProvider", Call<bool>("RegisterStatProvider", source, displayKey, provider));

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
            ApiVersion >= 2 && Reg("RegisterBirthProvider", Call<bool>("RegisterBirthProvider", source, provider));

        /// <summary>A callback of a source (TaoistApi 2): a child of Taoist's families grown up into an NPC (child id, father id,
        /// mother id; a parent may be dead or "ancestorN_..."). False: no TaoistApi 2.</summary>
        public static bool RegisterChildCallback(string source, Action<string, string, string> callback) =>
            ApiVersion >= 2 && Reg("RegisterChildCallback", Call<bool>("RegisterChildCallback", source, callback));

        /// <summary>The month a mother gives birth (TaoistApi 2), -1 when she is not pregnant or without the API.</summary>
        public static int PregnantUntil(string motherId) => ApiVersion >= 2 ? Call<int?>("PregnantUntil", motherId) ?? -1 : -1;

        /// <summary>The masters / guardians of a town (TaoistApi 3; MapBuildTown.buildData.id), the master first; empty without
        /// them or without the API. They change (elections, deaths): read again rather than kept long.</summary>
        public static string[] TownMastersOf(string townId) =>
            ApiVersion >= 3 ? Call<string[]>("TownMastersOf", townId) ?? new string[0] : new string[0];

        /// <summary>A price provider of a source (TaoistApi 3): (town id, buyer unit id) -> multiplier of what the buyer pays in
        /// the shops of the town (1 unchanged; the sell price divided by it); null removes it. False: no TaoistApi 3.</summary>
        public static bool RegisterPriceProvider(string source, Func<string, string, double> provider) =>
            ApiVersion >= 3 && Reg("RegisterPriceProvider", Call<bool>("RegisterPriceProvider", source, provider));

        /// <summary>The combined price multiplier of every source (TaoistApi 3; 1 without the API).</summary>
        public static double PriceMultiplier(string townId, string buyerUnitId) =>
            ApiVersion >= 3 ? Call<double?>("PriceMultiplier", townId, buyerUnitId) ?? 1d : 1d;

        /// <summary>The race relations of a source (TaoistApi 4): relation (race a, race b) -> -100..100, the order of a / b
        /// not mattering; change (race a, race b, delta) moves it (storyline endings). Race keys: human, demon, devil, spirit,
        /// dragon, ghost. False: no TaoistApi 4.</summary>
        public static bool RegisterRaceRelationProvider(string source, Func<string, string, int> relation, Action<string, string, int> change) =>
            ApiVersion >= 4 && Reg("RegisterRaceRelationProvider", Call<bool>("RegisterRaceRelationProvider", source, relation, change));

        /// <summary>The cohesion of the races for Taoist (VERSION 8): cohesion (race) -> -100..100; change (race, delta, cause: a
        /// localText key of Taoist) from the endings of its storylines; killed (killer unit id, victim unit id, cause): an NPC
        /// killed by another in one of its systems.</summary>
        public static bool RegisterRaceCohesionProvider(string source, Func<string, int> cohesion, Action<string, int, string> change, Action<string, string, string> killed) =>
            ApiVersion >= 8 && Reg("RegisterRaceCohesionProvider", Call<bool>("RegisterRaceCohesionProvider", source, cohesion, change, killed));

        /// <summary>The rebirths of the player in this save (TaoistApi 5; 0: none, or Taoist older or not loaded).</summary>
        public static int RebirthCount => ApiVersion >= 5 ? Prop<int>("RebirthCount") : 0;

        /// <summary>The grade the player had at the last rebirth (TaoistApi 5; 0: none or older Taoist).</summary>
        public static int RebirthLevel => ApiVersion >= 5 ? Prop<int>("RebirthLevel") : 0;

        /// <summary>A callback of a source for a rebirth of the player (TaoistApi 5): (rebirth count, the grade before it),
        /// called once the grade is reset. False: no TaoistApi 5.</summary>
        public static bool RegisterRebirthCallback(string source, Action<int, int> callback) =>
            ApiVersion >= 5 && Reg("RegisterRebirthCallback", Call<bool>("RegisterRebirthCallback", source, callback));

        /// <summary>What Taoist adds to a unit, as JSON (TaoistApi 6: its paths, crafts, special stats, rebirths, family and
        /// assets; CharacterState.TaoistProfile reads it). Null: no TaoistApi 6, or not ready.</summary>
        public static string ProfileJson(string unitId) => ApiVersion >= 6 ? Call<string>("ProfileJson", unitId) : null;

        /// <summary>The refine and expertise levels of the equipment and the arts of a unit and the stats they give, as JSON by
        /// soleID (TaoistApi 10; CharacterState.GearInfo reads it). Null: no TaoistApi 10, or not ready.</summary>
        public static string GearJson(string unitId) => ApiVersion >= 10 ? Call<string>("GearJson", unitId) : null;

        /// <summary>The cheat trainer of Taoist is on in this save (S&amp;M configs, copied when the save is made): its event
        /// (ModLib cache id "TrainerEvent") is loaded only then, in every version of Taoist. Not in TaoistApi.</summary>
        public static bool TrainerOn => EventHelper.GetEvents().Any(x => x.CacheId == TRAINER_EVENT
            && (x.GetType().Namespace ?? string.Empty).StartsWith(TAOIST_NAMESPACE, StringComparison.Ordinal));

        private const string TRAINER_EVENT = "TrainerEvent", TAOIST_NAMESPACE = "MOD_nE7UL2";

        /// <summary>A public static property of TaoistApi (default: none or failed).</summary>
        private static T Prop<T>(string name)
        {
            try { return Api?.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is T v ? v : default; }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-TaoistBridge.{name}: {ex.Message}"); return default; }
        }

        /// <summary>Notes a registration that Taoist accepted.</summary>
        private static bool Reg(string name, bool ok)
        {
            if (ok) Registered.Add(name);
            return ok;
        }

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
