using MOD_tzPClH.Const;
using ModLib.Attributes;
using ModLib.AutoTest;
using ModLib.Helper;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// In-game test runner of Myriad Races: the runner of ModLib (ModLib.AutoTest.AutoTestRunner, driven by
    /// GuiGuBaHuang-ModLib/scripts/game/run-autotest.ps1) with what is specific to this mod. Loaded only when
    /// &lt;mod cache&gt;\autotest\request.json exists (never for normal players). The scenarios: AutoTest/Scenarios
    /// (IScenarioDefinition classes of this assembly) and the tools of ModLib (effect galleries TE-xx, run only when asked
    /// by id). A record of the mod's features that a scenario must not leak into the next one: CaptureModState /
    /// RestoreModState (see the Taoist runner of GuiGuBaHuang-Taoist).
    /// </summary>
    [Cache(ModConst.AUTOTEST_EVENT, CacheType = CacheAttribute.CType.Global, WorkOn = CacheAttribute.WType.All)]
    public class AutoTestEvent : AutoTestRunner
    {
        /// <summary>Myriad Races version in results.json.</summary>
        protected override string ModVersion => ModConst.MYRIAD_RACES_VERSION;

        /// <summary>
        /// Local stand-in of BugSplat for the whole run: the errors the scenarios cause on purpose never reach the BugSplat
        /// database of the players' reports.
        /// </summary>
        private static MockBugSplatServer _bugSplat;

        /// <summary>
        /// A run: no description window by itself on the title screen (TT-01 opens it to check it); error reports go to
        /// a local stand-in of BugSplat.
        /// </summary>
        protected override void OnRequestLoaded(AutoTestRequest request)
        {
            UITitleScreenEvent.NoIntro = true;
            RaceEvent.NoChoiceWindow = true;
            RaceSocietyEvent.NoDrama = true;
            RaceBloodlineEvent.NoElder = true;
            WebsiteEvent.NoAsk = true;
            if (_bugSplat == null) _bugSplat = new MockBugSplatServer();
            CrashReportHelper.ServerUrlOverride = _bugSplat.BaseUrl;
        }

        /// <summary>TP-01 creates the test character when the run asks for it.</summary>
        protected override void OnNewCharacterRequested(bool on) => AutoTest.Scenarios.Title.TP01_NewCharacter.Requested = on;

        /// <summary>Called on every frame while set (a scenario that measures something frame by frame, TB-09); an error
        /// clears it.</summary>
        public static System.Action EveryFrame { get; set; }

        /// <summary>The runner's frame work, then <see cref="EveryFrame"/>.</summary>
        public override void OnMonoUpdate()
        {
            base.OnMonoUpdate();
            var f = EveryFrame;
            if (f == null) return;
            try { f(); }
            catch (System.Exception ex) { EveryFrame = null; DebugHelper.WriteLine($"[AUTOTEST] frame hook: {ex.Message}"); }
        }
    }
}
