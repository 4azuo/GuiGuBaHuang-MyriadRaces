using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The offline vote of the policies (docs/MyriadRaces/06-Policies.md): every few game years a few policies are put to
    /// the vote and every living NPC of the world votes, at random, for one option of one of them (one NPC, one vote; an
    /// elder of a race, Council.ElderWeight votes).
    /// The rules of the website's count: the option with the most votes wins, a tie keeps the active option, a vote changes
    /// at most Council.MaxChanges policies (the most voted first). No game types: the unit tests run it outside the game.
    /// </summary>
    public static class PolicyCouncil
    {
        /// <summary>One policy put to the vote: the option before, the votes of each option by race, the winner.</summary>
        public class Ballot
        {
            public string Id { get; set; }
            /// <summary>The active option before the vote.</summary>
            public string Before { get; set; }
            /// <summary>The option in force after the vote (Before when it did not change).</summary>
            public string After { get; set; }
            /// <summary>Votes: option -> race -> count.</summary>
            public Dictionary<string, Dictionary<string, int>> Votes { get; set; } = new Dictionary<string, Dictionary<string, int>>();

            public int VotesOf(string option) => Votes != null && Votes.TryGetValue(option, out var by) ? by.Values.Sum() : 0;
            [JsonIgnore] public int Total => Votes?.Values.Sum(by => by.Values.Sum()) ?? 0;
            [JsonIgnore] public bool Changed => After != Before;
        }

        /// <summary>One vote of a world: the game year and its ballots.</summary>
        public class Vote
        {
            public int Year { get; set; }
            public List<Ballot> Ballots { get; set; } = new List<Ballot>();
            public int Voters { get; set; }
            /// <summary>The voters who were elders of their race (their votes weighed Council.ElderWeight).</summary>
            public int Elders { get; set; }
        }

        /// <summary>A voter: its race id and the weight of its vote (an elder: Council.ElderWeight).</summary>
        public class Voter
        {
            public string Race { get; set; }
            public int Weight { get; set; } = 1;
        }

        /// <summary>The policies put to a vote: <paramref name="count"/> drawn at random among those with more than one option.</summary>
        public static List<PolicyCatalogue.Policy> Draw(PolicyCatalogue cat, int count, Random rnd)
        {
            var pool = (cat?.Policies ?? new List<PolicyCatalogue.Policy>()).Where(p => p.Options != null && p.Options.Count > 1).ToList();
            var rs = new List<PolicyCatalogue.Policy>();
            while (rs.Count < count && pool.Count > 0)
            {
                var i = Math.Min(pool.Count - 1, (int)(rnd.NextDouble() * pool.Count));
                rs.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return rs;
        }

        /// <summary>
        /// A vote of a world in <paramref name="year"/>: proposals drawn, each voter (its race id) votes for one option of one
        /// of them at random, the winners counted; <paramref name="active"/> (policy -> option) is changed in place.
        /// </summary>
        public static Vote Hold(PolicyCatalogue cat, IDictionary<string, string> active, IEnumerable<string> voterRaces, int year, Random rnd) =>
            Hold(cat, active, (voterRaces ?? Enumerable.Empty<string>()).Select(r => new Voter { Race = r }), year, rnd);

        /// <summary>A vote of a world in <paramref name="year"/> with weighted voters (an elder: its weight; the votes of an
        /// option by race count the weights).</summary>
        public static Vote Hold(PolicyCatalogue cat, IDictionary<string, string> active, IEnumerable<Voter> voters, int year, Random rnd)
        {
            var council = cat?.Council ?? new PolicyCatalogue._Council();
            var vote = new Vote { Year = year };
            var proposals = Draw(cat, Math.Max(1, council.Proposals), rnd);
            if (proposals.Count == 0) return vote;
            foreach (var p in proposals)
                vote.Ballots.Add(new Ballot { Id = p.Id, Before = cat.ActiveOf(p, active) });
            foreach (var voter in voters ?? Enumerable.Empty<Voter>())
            {
                if (voter == null) continue;
                var weight = Math.Max(1, voter.Weight);
                var i = Math.Min(proposals.Count - 1, (int)(rnd.NextDouble() * proposals.Count));
                var p = proposals[i];
                var o = p.Options[Math.Min(p.Options.Count - 1, (int)(rnd.NextDouble() * p.Options.Count))].Id;
                var b = vote.Ballots[i];
                if (!b.Votes.TryGetValue(o, out var by)) b.Votes[o] = by = new Dictionary<string, int>();
                var r = voter.Race ?? "-";
                by[r] = (by.TryGetValue(r, out var n) ? n : 0) + weight;
                vote.Voters++;
                if (weight > 1) vote.Elders++;
            }
            // the winner of each ballot, then at most MaxChanges changes (the most voted first, then the order of the draw)
            var winners = new Dictionary<Ballot, string>();
            for (var i = 0; i < proposals.Count; i++)
                winners[vote.Ballots[i]] = Winner(proposals[i], vote.Ballots[i], vote.Ballots[i].Before);
            var changes = vote.Ballots.Where(b => winners[b] != b.Before)
                .OrderByDescending(b => b.Total).ThenBy(b => vote.Ballots.IndexOf(b))
                .Take(Math.Max(0, council.MaxChanges)).ToList();
            foreach (var b in vote.Ballots)
            {
                b.After = changes.Contains(b) ? winners[b] : b.Before;
                if (active != null) active[b.Id] = b.After;
            }
            return vote;
        }

        /// <summary>The option with the most votes; a tie keeps the active option if it is among the first, else the first of
        /// the tied in the order of the policy; no vote: the active option.</summary>
        public static string Winner(PolicyCatalogue.Policy p, Ballot b, string active)
        {
            var best = p.Options.Select(o => b.VotesOf(o.Id)).DefaultIfEmpty(0).Max();
            if (best <= 0) return active;
            var top = p.Options.Where(o => b.VotesOf(o.Id) == best).Select(o => o.Id).ToList();
            return top.Contains(active) ? active : top[0];
        }
    }
}
