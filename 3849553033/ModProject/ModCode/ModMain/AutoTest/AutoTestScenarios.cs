using ModLib.AutoTest;
using System.Collections.Generic;

namespace MOD_tzPClH.AutoTest
{
    /// <summary>
    /// The automatic scenarios of Myriad Races: every IScenarioDefinition of this assembly (one class per scenario in
    /// AutoTest/Scenarios/&lt;Group&gt;/&lt;Id&gt;_&lt;Feature&gt;.cs, ids of 3849553033/tests/scenarios.json), found by
    /// ModLib.AutoTest.ScenarioRegistry. The runner also offers the tools of ModLib (effect galleries TE-xx), not listed here.
    /// </summary>
    public static class AutoTestScenarios
    {
        /// <summary>Creates all scenarios ordered by id; fails on duplicated or mismatching ids.</summary>
        public static List<Scenario> Create() => ScenarioRegistry.Create(typeof(AutoTestScenarios).Assembly);
    }
}
