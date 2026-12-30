namespace MOD_tzPClH.Const
{
    /// <summary>
    /// Myriad Races constants: version, required ModLib / Dao of Creation / Taoist versions, event cache ids.
    /// </summary>
    public static class ModConst
    {
        /// <summary>Version of the mod (release tag MyriadRaces-&lt;version&gt;, title screen button, autotest reports).</summary>
        public const string MYRIAD_RACES_VERSION = "1.0.8";
        /// <summary>Lowest ModLib version this mod is built for (warning on the title screen when older).</summary>
        public const string MODLIB_REQUIRED_VERSION = "2.4.21";
        /// <summary>Lowest version of Dao of Creation this mod needs: the one shown in the warning of the title screen
        /// (the check itself is by its API, DOC_API_REQUIRED_VERSION).</summary>
        public const string DOC_REQUIRED_VERSION = "1.2.10";
        /// <summary>Lowest version of the DocApi of Dao of Creation this mod needs (5, Dao of Creation 1.2.10: BookCode, the
        /// design code of a forged art, sent to the website; 4: IsSummoning;
        /// warning on the title screen when Dao of Creation is missing or older).</summary>
        public const int DOC_API_REQUIRED_VERSION = 5;
        /// <summary>Lowest version of Taoist this mod needs: the one shown in the warning of the title screen (the check
        /// itself is by its API, TAOIST_API_REQUIRED_VERSION).</summary>
        public const string TAOIST_REQUIRED_VERSION = "6.6.13";
        /// <summary>Lowest version of the TaoistApi of Taoist this mod needs (10, Taoist 6.6.13: the refine and
        /// expertise levels of the equipment and the arts; 9: the S&amp;M options; 8: the cohesion of the races, the
        /// storylines and kills of Taoist; 7: the S&amp;M configs of the save; 6: the profile of a unit; 5: the rebirths,
        /// written in the journal of the website; 4: the relations of the races; 3: the town masters and the price provider;
        /// warning on the title screen when Taoist is missing or older).</summary>
        public const int TAOIST_API_REQUIRED_VERSION = 10;

        //Events
        public const string UI_TITLE_SCREEN_EVENT = "MR_UITitleScreenEvent";
        public const string AUTOTEST_EVENT = "MR_AutoTestEvent";
        public const string RACE_EVENT = "MR_RaceEvent";
        public const string RACE_SOCIETY_EVENT = "MR_RaceSocietyEvent";
        public const string RACE_CONFLICT_EVENT = "MR_RaceConflictEvent";
        public const string RACE_ACHIEVEMENT_EVENT = "MR_RaceAchievementEvent";
        public const string RACE_FORTUNE_EVENT = "MR_RaceFortuneEvent";
        public const string RACE_BLOODLINE_EVENT = "MR_RaceBloodlineEvent";
        public const string WEBSITE_EVENT = "MR_WebsiteEvent";
        public const string VISITOR_EVENT = "MR_VisitorEvent";
        public const string BATTLE_STATS_EVENT = "MR_BattleStatsEvent";
        public const string POLICY_EVENT = "MR_PolicyEvent";
    }
}
