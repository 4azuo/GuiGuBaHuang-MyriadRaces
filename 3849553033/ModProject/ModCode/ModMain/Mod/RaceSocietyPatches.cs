using HarmonyLib;
using ModLib.Helper;
using System;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// A closed sect (RaceSocietyEvent) takes only its race: joining it is refused for a unit of another race, as for the
    /// other conditions of a sect (UnitActionSchoolJoin.IsCreate: not 0 = refused); the player is told why.
    /// </summary>
    [HarmonyPatch(typeof(UnitActionSchoolJoin), nameof(UnitActionSchoolJoin.IsCreate))]
    public static class SchoolJoinPatch
    {
        /// <summary>The value of IsCreate for a unit refused by the race of the sect.</summary>
        public const int REFUSED = 1;

        public static void Postfix(UnitActionSchoolJoin __instance, bool isTip, ref int __result)
        {
            try
            {
                if (__result != 0 || __instance?.unit == null || __instance.school == null) return;
                var schoolId = __instance.school.schoolNameID;
                if (RaceSocietyEvent.MayJoin(__instance.unit, schoolId)) return;
                __result = REFUSED;
                if (isTip && __instance.unit.IsPlayer())
                    UITipItem.AddTip(LocalTextHelper.LSF("mr_soc_refused", RaceEvent.RaceName(RaceSocietyEvent.ClosedRace(schoolId))));
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }
    }
}
