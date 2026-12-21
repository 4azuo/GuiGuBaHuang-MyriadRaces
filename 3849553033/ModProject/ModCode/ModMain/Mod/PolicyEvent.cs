using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The policies of a world (docs/MyriadRaces/06-Policies.md):
    /// - offline mode: the options in force of this world (Active) and its past votes (Votes): every Council.YearsBetween game
    ///   years a few policies are put to the vote of the living NPCs (PolicyCouncil), the winners applied at once;
    /// - online mode: every game month the policies of the website downloaded when the copy is a day old (PolicyHelper);
    /// - every game month, in any mode: when the policies in force changed (a download, a vote, the option of the player),
    ///   the configs of the races and the sects are read again (the new NPCs and the next events follow them) and the
    ///   date is kept for the Policies window (PolicyEvent.Window.cs).
    /// </summary>
    [Cache(ModConst.POLICY_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public partial class PolicyEvent : ModEvent
    {
        public static PolicyEvent Instance { get; set; }

        /// <summary>Offline: the active option of each policy of this world (missing: its default).</summary>
        public Dictionary<string, string> Active { get; set; } = new Dictionary<string, string>();
        /// <summary>Offline: the votes of this world, oldest first (at most Council.History).</summary>
        public List<PolicyCouncil.Vote> Votes { get; set; } = new List<PolicyCouncil.Vote>();
        /// <summary>Offline: the game year of the next vote (-1: not set yet, Council.YearsBetween after the first month).</summary>
        public int NextVoteYear { get; set; } = -1;
        /// <summary>The mode and the version of the policies applied last ("online|births=normal;...").</summary>
        public string Applied { get; set; } = string.Empty;
        /// <summary>The game year and month the policies applied last came into force (-1: before this mod version).</summary>
        public int AppliedYear { get; set; } = -1;
        public int AppliedMonth { get; set; } = -1;

        private static readonly Random Rnd = new Random();

        /// <summary>The offline policies of this world: the catalogue at the options of Active.</summary>
        public WorldPolicies OfflinePolicies(string modId) => PolicyHelper.Catalogue(modId).ToWorld(Active);

        /// <summary>The key of the policies in force now (mode and version).</summary>
        public static string KeyNow(string modId) => PolicyHelper.ModeName(PolicyHelper.Mode) + "|" + PolicyHelper.InForce(modId).Version;

        /// <summary>A world loaded: the configs were read with the policies in force (RaceEvent, RaceSocietyEvent); their key kept.</summary>
        public override void OnLoadGame()
        {
            base.OnLoadGame();
            try { Mark(KeyNow(ModId)); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            try { Month(); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>
        /// Every game month: online, the copy of the website refreshed when a day old; offline, the vote when its year came;
        /// then the configs read again when the policies in force changed. Public: the tests.
        /// </summary>
        public void Month()
        {
            var mode = PolicyHelper.Mode;
            if (mode == PolicyHelper.MODE_ONLINE) PolicyHelper.RefreshIfOld(ModId);
            if (mode == PolicyHelper.MODE_OFFLINE)
            {
                var year = GameHelper.GetGameYear();
                var council = PolicyHelper.Catalogue(ModId).Council;
                if (NextVoteYear < 0) NextVoteYear = year + Math.Max(1, council.YearsBetween);
                else if (year >= NextVoteYear) Hold(year);
            }
            ApplyIfChanged();
        }

        /// <summary>The configs read again when the policies in force are not those applied last. True when they changed.</summary>
        public bool ApplyIfChanged()
        {
            var key = KeyNow(ModId);
            if (key == Applied) return false;
            RaceEvent.ReloadConf(ModId);
            RaceSocietyEvent.ReloadConf(ModId);
            DebugHelper.WriteLine($"MyriadRaces-Policies: in force from now: {key}");
            Mark(key);
            return true;
        }

        //the key applied and its game date (kept when the same)
        private void Mark(string key)
        {
            if (key == Applied && AppliedYear >= 0) return;
            Applied = key;
            AppliedYear = GameHelper.GetGameYear();
            AppliedMonth = GameHelper.GetGameMonth();
        }

        /// <summary>
        /// The offline vote of this world in <paramref name="year"/>: every living NPC with a race votes, an elder of its race
        /// (RaceFortuneEvent.Council) with Council.ElderWeight votes (PolicyCouncil.Hold),
        /// the winners become active, the next vote set, the player told what changed. Public: the tests.
        /// </summary>
        public PolicyCouncil.Vote Hold(int year)
        {
            var cat = PolicyHelper.Catalogue(ModId);
            var voters = new List<PolicyCouncil.Voter>();
            var elders = new HashSet<string>((RaceFortuneEvent.Instance?.Council?.Values ?? Enumerable.Empty<List<string>>()).SelectMany(x => x));
            foreach (var kv in RaceEvent.Instance?.Races ?? new Dictionary<string, string>())
            {
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w == null || w.isDie || w.IsPlayer()) continue;
                voters.Add(new PolicyCouncil.Voter { Race = kv.Value, Weight = elders.Contains(kv.Key) ? Math.Max(1, cat.Council.ElderWeight) : 1 });
            }
            var vote = PolicyCouncil.Hold(cat, Active, voters, year, Rnd);
            Votes.Add(vote);
            var keep = Math.Max(1, cat.Council.History);
            if (Votes.Count > keep) Votes.RemoveRange(0, Votes.Count - keep);
            NextVoteYear = year + Math.Max(1, cat.Council.YearsBetween);
            var changed = vote.Ballots.Where(b => b.Changed).ToList();
            DebugHelper.WriteLine($"MyriadRaces-Policies: vote of year {year}: {vote.Voters} NPCs ({vote.Elders} elders), " +
                string.Join(", ", vote.Ballots.Select(b => $"{b.Id} {b.Before}->{b.After} ({b.Total})")));
            if (GameHelper.IsInGame())
            {
                var text = changed.Count == 0
                    ? LocalTextHelper.LSF("mr_pol_voted_none", year)
                    : LocalTextHelper.LSF("mr_pol_voted", year, string.Join(", ", changed.Select(b => $"{PolicyName(b.Id)}: {OptionName(b.Id, b.After)}")));
                UITipItem.AddTip(text);
            }
            return vote;
        }

        /// <summary>The name of a policy (an id the catalogue of the mod does not know: the id).</summary>
        public static string PolicyName(string id) => Text(PolicyCatalogue.NameKey(id), id);
        /// <summary>The name of an option of a policy.</summary>
        public static string OptionName(string id, string option) => Text(PolicyCatalogue.NameKey(id, option), option);

        //a text of the catalogue, or the id when the key is not known (a policy added on the website after this build)
        internal static string Text(string key, string fallback)
        {
            try
            {
                var t = GameTool.LS(key);
                return string.IsNullOrEmpty(t) || t == key ? fallback : t;
            }
            catch (Exception) { return fallback; }
        }
    }
}
