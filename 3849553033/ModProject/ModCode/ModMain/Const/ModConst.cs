namespace MOD_tzPClH.Const
{
    /// <summary>
    /// Myriad Races constants: version, required ModLib / Dao of Creation versions, event cache ids.
    /// </summary>
    public static class ModConst
    {
        /// <summary>Version of the mod (release tag MyriadRaces-&lt;version&gt;, title screen button, autotest reports).</summary>
        public const string MYRIAD_RACES_VERSION = "1.0.0";
        /// <summary>Lowest ModLib version this mod is built for (warning on the title screen when older).</summary>
        public const string MODLIB_REQUIRED_VERSION = "2.4.11";
        /// <summary>Lowest version of the DocApi of Dao of Creation this mod needs (warning on the title screen when
        /// Dao of Creation is missing or older).</summary>
        public const int DOC_API_REQUIRED_VERSION = 3;
        /// <summary>Lowest version of the TaoistApi of Taoist this mod needs (3: the town masters and the price provider;
        /// warning on the title screen when Taoist is missing or older).</summary>
        public const int TAOIST_API_REQUIRED_VERSION = 3;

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
    }
}
