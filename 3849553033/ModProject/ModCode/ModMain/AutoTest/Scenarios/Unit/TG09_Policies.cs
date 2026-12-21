using ModLib.AutoTest;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using System;
using System.Collections.Generic;
using System.Linq;
using ModLib.Helper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-09 (PolicyHelper, WorldPolicies): the policies of the world voted on the website (docs/MyriadRaces/06-Policies.md)
    /// applied at a world load, without the website: a set of policies put by PolicyHelper.SetForTests changes the share
    /// of a race among the new NPCs, the starting relations (every pair, one pair), the numbers of the sects (a float, an
    /// int, a share held in 0..1); an unknown key or op changes nothing. The mode off applies none. The offline mode: the
    /// catalogue of the mod at the options of the world, a vote of its NPCs (PolicyEvent.Hold), the configs read again in
    /// the month (PolicyEvent.ApplyIfChanged). The policies kept by the game and the world's own are put back at the end.
    /// </summary>
    public class TG09_Policies : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-09";

        private static string ModId => ModMain.ModObj?.ModId ?? "tzPClH";

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;

        private static WorldPolicies.Effect E(string key, string op, float value) => new WorldPolicies.Effect { Key = key, Op = op, Value = value };

        /// <summary>The policies of the test: two policies, every kind of key, an unknown key and a wrong op.</summary>
        private static WorldPolicies TestPolicies() => new WorldPolicies
        {
            Version = "births=dragons;sects=strict",
            Policies = new List<WorldPolicies.Policy>
            {
                new WorldPolicies.Policy
                {
                    Id = "births", Option = "dragons",
                    Effects = { E("race.dragon.NpcChance", "mul", 2f), E("relation.*", "mul", 0.5f), E("relation.demon|human", "add", 5f) },
                },
                new WorldPolicies.Policy
                {
                    Id = "sects", Option = "strict",
                    Effects =
                    {
                        E("society.TensionGain", "mul", 2f), E("society.ChallengeGrades", "mul", 3f), E("society.ClosedShare", "mul", 100f),
                        // ignored: not a key of the contract, not the op of the key
                        E("race.dragon.LifePerRealm", "mul", 9f), E("society.FrictionRate", "add", 1f),
                    },
                },
            },
        };

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-09", Feature = "PolicyHelper", Title = "Policies of the world applied at a world load (a test copy, no website)" }
                .Step("no policy: the configs as they are", c =>
                {
                    PolicyHelper.ModeForTests = PolicyHelper.MODE_ONLINE;
                    PolicyHelper.SetForTests(new WorldPolicies());
                    var races = RaceEvent.LoadConf(ModId);
                    var society = RaceSocietyEvent.LoadConf(ModId);
                    c.Bag["races"] = races;
                    c.Bag["society"] = society;
                    c.Assert(races.Get("dragon") != null && races.Relations?.Prior != null, "races_configs.json read (the dragons, the starting relations)");
                    c.Info($"dragon NpcChance {races.Get("dragon")?.NpcChance}, demon|human {races.PriorOf("demon", "human")}, TensionGain {society.TensionGain}, ChallengeGrades {society.ChallengeGrades}, ClosedShare {society.ClosedShare}, FrictionRate {society.FrictionRate}");
                })
                .Step("the races and their relations", c =>
                {
                    if (!(c.Bag.TryGetValue("races", out var b) && b is RaceConfigs before) || before.Get("dragon") == null) return;
                    PolicyHelper.SetForTests(TestPolicies());
                    var races = RaceEvent.LoadConf(ModId);
                    c.Assert(Near(before.Get("dragon").NpcChance * 2f, races.Get("dragon").NpcChance), $"race.dragon.NpcChance x2: {before.Get("dragon").NpcChance} -> {races.Get("dragon").NpcChance}");
                    c.Assert(Near(before.Get("human").NpcChance, races.Get("human").NpcChance), "the other races keep their share");
                    c.Assert(Near(before.PriorOf("devil", "human") * 0.5f, races.PriorOf("devil", "human")), $"relation.* x0.5: devil|human {before.PriorOf("devil", "human")} -> {races.PriorOf("devil", "human")}");
                    c.Assert(Near(before.PriorOf("demon", "human") * 0.5f + 5f, races.PriorOf("demon", "human")), $"relation.demon|human +5 (after x0.5): {before.PriorOf("demon", "human")} -> {races.PriorOf("demon", "human")}");
                    c.Assert(Near(before.Get("dragon").LifePerRealm, races.Get("dragon").LifePerRealm), "an unknown key (race.dragon.LifePerRealm) changes nothing");
                })
                .Step("the sects", c =>
                {
                    if (!(c.Bag.TryGetValue("society", out var b) && b is RaceSociety before)) return;
                    PolicyHelper.SetForTests(TestPolicies());
                    var society = RaceSocietyEvent.LoadConf(ModId);
                    c.Assert(Near(before.TensionGain * 2f, society.TensionGain), $"society.TensionGain x2: {before.TensionGain} -> {society.TensionGain}");
                    c.AssertEqual(before.ChallengeGrades * 3, society.ChallengeGrades, "society.ChallengeGrades x3 (an integer)");
                    c.Assert(Near(1f, society.ClosedShare), $"society.ClosedShare x100: held at 1 ({society.ClosedShare})");
                    c.Assert(Near(before.FrictionRate, society.FrictionRate), "a wrong op (add on a society number) changes nothing");
                })
                .Step("a world load uses them", c =>
                {
                    if (!(c.Bag.TryGetValue("races", out var b) && b is RaceConfigs before) || before.Get("dragon") == null) return;
                    PolicyHelper.SetForTests(TestPolicies());
                    RaceEvent.Instance.Prepare();
                    c.Assert(Near(before.Get("dragon").NpcChance * 2f, RaceEvent.Conf.Get("dragon").NpcChance), "RaceEvent.Prepare (the world load): the dragons of the policies");
                    c.Assert(Near(before.PriorOf("demon", "human") * 0.5f + 5f, RaceEvent.Conf.PriorOf("demon", "human")), "RaceEvent.Prepare: the starting relations of the policies");
                })
                .Step("the mode off", c =>
                {
                    if (!(c.Bag.TryGetValue("races", out var b) && b is RaceConfigs before) || before.Get("dragon") == null
                        || !(c.Bag.TryGetValue("society", out var s) && s is RaceSociety societyBefore)) { c.Info("no configs"); return; }
                    PolicyHelper.SetForTests(TestPolicies());
                    PolicyHelper.ModeForTests = PolicyHelper.MODE_OFF;
                    try
                    {
                        c.Assert(Near(before.Get("dragon").NpcChance, RaceEvent.LoadConf(ModId).Get("dragon").NpcChance), "off: the share of the dragons of the configs");
                        c.Assert(Near(societyBefore.TensionGain, RaceSocietyEvent.LoadConf(ModId).TensionGain), "off: the numbers of the sects of the configs");
                    }
                    finally { PolicyHelper.ModeForTests = PolicyHelper.MODE_ONLINE; }
                })
                .Step("offline: the catalogue at the options of the world", c =>
                {
                    var me = PolicyEvent.Instance;
                    if (me == null || !(c.Bag.TryGetValue("races", out var b) && b is RaceConfigs before) || before.Get("dragon") == null) { c.Info("no PolicyEvent"); return; }
                    var cat = PolicyHelper.Catalogue(ModId);
                    c.Assert(cat.Policies.Count > 0 && cat.Get("births-dragon")?.Get("many") != null, $"policies_configs.json read ({cat.Policies.Count} policies, {cat.Version})");
                    c.Bag["active"] = new Dictionary<string, string>(me.Active);
                    c.Bag["votes"] = me.Votes.Count;
                    c.Bag["next"] = me.NextVoteYear;
                    PolicyHelper.ModeForTests = PolicyHelper.MODE_OFFLINE;
                    me.Active.Clear();
                    me.Active["births-dragon"] = "many";
                    c.Assert(me.ApplyIfChanged(), "the policies in force changed: the configs read again");
                    c.Assert(Near(before.Get("dragon").NpcChance * 2f, RaceEvent.Conf.Get("dragon").NpcChance), $"births-dragon=many: the dragons x2 in RaceEvent.Conf ({RaceEvent.Conf.Get("dragon").NpcChance})");
                    c.Assert(!me.ApplyIfChanged(), "nothing changed since: not read again");
                    c.Info(PolicyEvent.WindowText(ModId));
                })
                .Step("offline: a vote of the NPCs", c =>
                {
                    var me = PolicyEvent.Instance;
                    if (me == null || !c.Bag.ContainsKey("active")) return;
                    var year = GameHelper.GetGameYear();
                    var vote = me.Hold(year);
                    c.Assert(vote.Ballots.Count == PolicyHelper.Catalogue(ModId).Council.Proposals, $"{vote.Ballots.Count} policies put to the vote");
                    c.Assert(vote.Voters > 0 && vote.Ballots.Sum(x => x.Total) == vote.Voters, $"{vote.Voters} NPCs voted, one vote each");
                    c.Assert(vote.Ballots.Count(x => x.Changed) <= PolicyHelper.Catalogue(ModId).Council.MaxChanges, "at most MaxChanges policies changed");
                    c.Assert(vote.Ballots.All(x => me.Active.TryGetValue(x.Id, out var o) && o == x.After), "the winners are active in the world");
                    c.AssertEqual(year + PolicyHelper.Catalogue(ModId).Council.YearsBetween, me.NextVoteYear, "the next vote set");
                    me.ApplyIfChanged();
                    c.Info(PolicyEvent.WindowText(ModId));
                })
                .Step("restore", c =>
                {
                    var me = PolicyEvent.Instance;
                    if (me != null && c.Bag.TryGetValue("active", out var a) && a is Dictionary<string, string> active)
                    {
                        me.Active = active;
                        if (c.Bag.TryGetValue("votes", out var v) && v is int votes && me.Votes.Count > votes) me.Votes.RemoveRange(votes, me.Votes.Count - votes);
                        if (c.Bag.TryGetValue("next", out var n) && n is int next) me.NextVoteYear = next;
                    }
                    PolicyHelper.ResetForTests();
                    me?.ApplyIfChanged();
                    RaceEvent.Instance.Prepare();
                    var kept = PolicyHelper.Current(ModId);
                    c.Assert(!PolicyHelper.Offline, $"back to the policies kept by the game ({(kept.Version.Length == 0 ? "none" : kept.Version)})");
                    if (kept.Version.Length == 0 && c.Bag.TryGetValue("races", out var b) && b is RaceConfigs before && before.Get("dragon") != null)
                        c.Assert(Near(before.Get("dragon").NpcChance, RaceEvent.Conf.Get("dragon").NpcChance), "no policy kept: the share of the dragons of the configs again");
                });
        }
    }
}
