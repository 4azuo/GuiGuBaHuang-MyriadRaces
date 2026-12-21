using HarmonyLib;
using ModLib.Helper;
using System;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The deaths in the world, outside a battle of the player (ModLib has no event for them): the kinslayings of the cohesion
    /// of the races (RaceFortuneEvent.Kinslaying; a death is counted once, whichever patch or event sees it first).
    /// - UnitActionRoleDie: every death of a unit in the world (its unit dies; blamUnit, else toUnit: who is blamed for it).
    /// - UnitActionRoleKill.NPCToNPCAction: an NPC kills another in the world (its unit kills toUnit), when the victim is dead
    ///   after it (the death may also come through UnitActionRoleDie).
    /// </summary>
    public static class RaceCohesionPatches
    {
        /// <summary>A world death seen: the killer, the victim, how (tests, logs).</summary>
        public static void WorldDeath(WorldUnitBase killer, WorldUnitBase victim, string how)
        {
            if (killer == null || victim == null || killer == victim || !victim.isDie) return;
            var d = RaceFortuneEvent.Kinslaying(killer.GetUnitId(), victim.GetUnitId(), killer.IsPlayer(), "mr_coh_c_world");
            if (d != 0f) DebugHelper.WriteLine($"MyriadRaces-Cohesion: {how}: {killer.GetName()} killed {victim.GetName()} in the world ({d:0.#})");
        }

        [HarmonyPatch(typeof(UnitActionRoleDie), nameof(UnitActionRoleDie.OnCreate))]
        public static class RoleDiePatch
        {
            public static void Postfix(UnitActionRoleDie __instance)
            {
                try { WorldDeath(__instance?.blamUnit ?? __instance?.toUnit, __instance?.unit, "die"); }
                catch (Exception ex) { DebugHelper.WriteLine(ex); }
            }
        }

        [HarmonyPatch(typeof(UnitActionRoleKill), nameof(UnitActionRoleKill.NPCToNPCAction))]
        public static class RoleKillPatch
        {
            public static void Postfix(UnitActionRoleKill __instance)
            {
                try { WorldDeath(__instance?.unit, __instance?.toUnit, "kill"); }
                catch (Exception ex) { DebugHelper.WriteLine(ex); }
            }
        }
    }
}
