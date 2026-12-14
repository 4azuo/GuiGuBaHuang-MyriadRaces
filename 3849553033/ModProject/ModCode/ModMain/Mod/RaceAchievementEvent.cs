using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The achievements of Myriad Races (phase 4, docs/MyriadRaces/09-Achievements.md): declared to ModLib (ModMain
    /// DeclareAchievements: the shared window of every mod, kept for every game), their conditions read here. Most are
    /// checked every month by ModLib (IsMet); the duels and the ambushes unlock theirs when they end (DuelWon, Spared).
    /// What an achieved one gives applies to the player while it is turned on in the save: a special stat of Taoist (the
    /// stat provider of the races: RaceEvent.TaoistStatOf) or a share of the rate of intimacy (RaceEvent.SocialBonus).
    /// The save keeps only the counts of its conditions (duels won, calm years of the player's sect).
    /// </summary>
    [Cache(ModConst.RACE_ACHIEVEMENT_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class RaceAchievementEvent : ModEvent
    {
        public static RaceAchievementEvent Instance { get; set; }

        /// <summary>Duels (and ambushes) won by the player in this save.</summary>
        public int DuelsWon { get; set; }
        /// <summary>Years in a row the player's sect was calm (RaceAchievements.NextCalmYears).</summary>
        public int CalmYears { get; set; }

        private static bool _hooked;

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            if (!_hooked)
            {
                _hooked = true;
                AchievementHelper.OnUnlocked += Unlocked;
            }
            Refresh();
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            Refresh();
        }

        public override void OnYearly()
        {
            base.OnYearly();
            try { CalmYears = RaceAchievements.NextCalmYears(CalmYears, SectRaces(out var tension), tension); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        // ------------------------------------------------------------------ declared

        /// <summary>The achievements of Myriad Races for ModLib (ModMain.DeclareAchievements).</summary>
        public static IEnumerable<AchievementDef> Declare()
        {
            foreach (var s in RaceAchievements.Specs())
            {
                var (n, c) = RaceAchievements.TextKeys(s.Id);
                var args = Args(s.Id);
                var key = RaceAchievements.StatKey(s.Stat);
                var value = RaceAchievements.ValueOf(s.Stat, s.Level);
                var id = s.Id;
                var d = new AchievementDef
                {
                    Id = RaceAchievements.FullId(s.Id),
                    ModId = RaceAchievements.MOD,
                    Group = GameTool.LS(RaceAchievements.GroupText(s.Group)),
                    Level = s.Level,
                    Name = Format(n, args),
                    Condition = Format(c, args),
                    IsMet = ByEvent(s.Id) ? (Func<bool>)null : () => Met(id),
                    Icon = s.Level >= 5 ? "zm_lingshi" : null,
                };
                d.Stats[key] = value;
                var stat = s.Stat;
                d.Describe = () => Format(RaceAchievements.StatText(stat), value.ToString("0.##"));
                yield return d;
            }
        }

        private static string Format(string key, params object[] args)
        {
            var t = GameTool.LS(key);
            try { return args.Length == 0 ? t : string.Format(t, args); }
            catch (FormatException) { return t; }
        }

        /// <summary>The arguments of the texts: the race of a race achievement and the realms asked.</summary>
        private static object[] Args(string id)
        {
            if (id.StartsWith("race_") && id != "race_all" && id != "race_peak") return new object[] { RaceEvent.RaceName(id.Substring(5)) };
            if (id == "duel_ten") return new object[] { RaceAchievements.DUELS };
            if (id == "sect_calm") return new object[] { RaceAchievements.CALM_RACES, RaceAchievements.CALM_TENSION, RaceAchievements.CALM_YEARS };
            if (id == "bl_awaken") return new object[] { RaceAchievements.BLOOD_AWAKEN };
            if (id == "bl_six") return new object[] { RaceAchievements.BLOOD_SIX };
            if (id == "bl_pure") return new object[] { RaceAchievements.BLOOD_PURE };
            if (id == "bl_foreign") return new object[] { RaceAchievements.FOREIGN_TIER };
            if (id == "fortune_top") return new object[] { RaceAchievements.FORTUNE_TIER };
            return new object[0];
        }

        /// <summary>Unlocked when a duel ends (no monthly condition).</summary>
        public static bool ByEvent(string id) => id == "duel_first" || id == "duel_spare" || id == "duel_death" || id == "ambush_won" || id == "war_duel"
            || id == "bl_devour" || id == "bl_inherit";

        // ------------------------------------------------------------------ conditions

        private static WorldUnitBase Player => g.world?.playerUnit;

        /// <summary>Is the achievement met now in the save played (the monthly ones)?</summary>
        public static bool Met(string id)
        {
            var p = Player;
            if (p == null || p.isDie) return false;
            var race = RaceEvent.GetRaceId(p);
            if (id.StartsWith("race_") && id != "race_all" && id != "race_peak")
                return race == id.Substring(5) && p.GetGradeLvl() >= RaceAchievements.RACE_GRADE;
            switch (id)
            {
                case "race_all": return RaceAchievements.RACES.All(r => AchievementHelper.IsUnlocked(RaceAchievements.FullId("race_" + r)));
                case "race_peak": return race != null && p.GetGradeLvl() >= RaceAchievements.PEAK_GRADE;
                case "duel_ten": return (Instance?.DuelsWon ?? 0) >= RaceAchievements.DUELS;
                case "sect_master":
                    {
                        var school = RaceSocietyEvent.SchoolOf(p);
                        return race != null && school != null && RaceSocietyEvent.PostOf(p) == SchoolPostType.SchoolMain
                            && RaceSocietyEvent.ClosedRace(school.schoolNameID) == race;
                    }
                case "sect_calm": return (Instance?.CalmYears ?? 0) >= RaceAchievements.CALM_YEARS;
                case "town_kin":
                    {
                        var town = p.GetMapBuild<MapBuildTown>();
                        return race != null && town != null && RaceSocietyEvent.MasterRaceOf(town.buildData.id) == race;
                    }
                case "alliance":
                    return race != null && RaceAchievements.RACES.Any(r => RaceConflictEvent.KindOf(race, r) == RaceConflicts.Kind.Alliance);
                case "bl_awaken": return race != null && RaceBloodlineEvent.LevelOf(p.GetUnitId()) >= RaceAchievements.BLOOD_AWAKEN;
                case "bl_six": return race != null && RaceBloodlineEvent.LevelOf(p.GetUnitId()) >= RaceAchievements.BLOOD_SIX;
                case "bl_pure": return race != null && RaceBloodlineEvent.LevelOf(p.GetUnitId()) >= RaceAchievements.BLOOD_PURE;
                case "bl_foreign": return race != null && RaceBloodlineEvent.TopTier(p.GetUnitId()) >= RaceAchievements.FOREIGN_TIER;
                case "fortune_top": return race != null && RaceFortuneEvent.TierOf(race) >= RaceAchievements.FORTUNE_TIER;
                case "faction": return WebsiteEvent.Instance?.Faction != null;
            }
            return false;
        }

        /// <summary>The races in the player's sect (0: no sect) and its tension.</summary>
        public static int SectRaces(out float tension)
        {
            tension = 0f;
            var school = RaceSocietyEvent.SchoolOf(Player);
            if (school == null || !RaceSocietyEvent.Sects().TryGetValue(school.schoolNameID, out var members)) return 0;
            if (RaceSocietyEvent.Instance != null && RaceSocietyEvent.Instance.Tension.TryGetValue(school.schoolNameID, out var t)) tension = t;
            return members.Select(RaceEvent.GetRaceId).Where(x => x != null).Distinct().Count();
        }

        /// <summary>The player won a duel or an ambush (the NPC yielded or died): the duel achievements.</summary>
        public static void DuelWon(WorldUnitBase npc, bool toDeath, bool ambush)
        {
            try
            {
                if (Instance != null) Instance.DuelsWon++;
                Unlock("duel_first");
                if (toDeath) Unlock("duel_death");
                if (ambush) Unlock("ambush_won");
                if (RaceConflictEvent.KindOf(RaceEvent.GetRaceId(Player), RaceEvent.GetRaceId(npc)) == RaceConflicts.Kind.War) Unlock("war_duel");
                AchievementHelper.CheckAll();
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The player spared a rival who yielded.</summary>
        public static void Spared() => Unlock("duel_spare");

        public static bool Unlock(string id) => AchievementHelper.Unlock(RaceAchievements.FullId(id));

        /// <summary>One of Myriad Races achieved: a tip, the stats of the player computed again.</summary>
        private static void Unlocked(AchievementDef d)
        {
            if (d?.ModId != RaceAchievements.MOD) return;
            try
            {
                if (GameHelper.IsInGame()) UITipItem.AddTip(string.Format(GameTool.LS("mr_ach_unlocked"), d.Name));
                Refresh();
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        // ------------------------------------------------------------------ what they give

        /// <summary>The value of a stat key of the achievements of Myriad Races achieved and on in this save.</summary>
        public static double StatTotal(string key)
        {
            try { return AchievementHelper.StatTotal(key, RaceAchievements.MOD); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); return 0d; }
        }

        /// <summary>A special stat of Taoist the achievements give the player (0 for any other unit).</summary>
        public static double TaoistStat(string unitId, string stat)
        {
            var p = Player;
            return p == null || unitId == null || p.GetUnitId() != unitId ? 0d : StatTotal(RaceAchievements.TAOIST + stat);
        }

        /// <summary>% of the player's rate of intimacy the achievements give.</summary>
        public static double IntimPct() => StatTotal(RaceAchievements.INTIM);

        /// <summary>Taoist computes the player's special stats again (an achievement achieved, turned on or off).</summary>
        public static void Refresh()
        {
            try
            {
                var p = Player;
                if (p != null) TaoistBridge.InvalidateStats(p.GetUnitId());
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }
    }
}
