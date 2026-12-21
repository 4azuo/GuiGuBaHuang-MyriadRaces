using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The catalogue of the policies (ModConf/policies_configs.json, docs/MyriadRaces/06-Policies.md): the policies of the
    /// website with their default and options, the effects of each option (imported by scripts/game/import-policies.py
    /// from GET tol/v1/policies/catalogue), and the numbers of the offline vote (Council). Names and texts: the localText
    /// keys of NameKey / DescKey (policies_localText.json). No game types: the unit tests read this class outside the game.
    /// </summary>
    public class PolicyCatalogue
    {
        public const string FILE = "policies_configs.json";
        public const string KEY_PREFIX = "mr_polc_";

        public class Option
        {
            public string Id { get; set; }
            public List<WorldPolicies.Effect> Effects { get; set; } = new List<WorldPolicies.Effect>();
        }

        public class Policy
        {
            public string Id { get; set; }
            /// <summary>The option of a new world (no effect: the mod as released).</summary>
            public string Default { get; set; } = "normal";
            public List<Option> Options { get; set; } = new List<Option>();

            public Option Get(string option) => Options?.FirstOrDefault(o => o.Id == option);
        }

        /// <summary>The offline vote: the NPCs of a world vote for its policies every few game years.</summary>
        public class _Council
        {
            /// <summary>Game years between two votes (the first one this many years after the mode is chosen).</summary>
            public int YearsBetween { get; set; } = 10;
            /// <summary>Policies put to the vote each time (drawn at random among those with another option).</summary>
            public int Proposals { get; set; } = 4;
            /// <summary>Policies a vote changes at most (the most voted whose winner is not the active option).</summary>
            public int MaxChanges { get; set; } = 3;
            /// <summary>Votes kept in the history of a world (the oldest dropped).</summary>
            public int History { get; set; } = 20;
            /// <summary>The weight of the vote of an elder of a race (its council of elders, 族老: RaceFortuneEvent.Council);
            /// every other NPC: 1.</summary>
            public int ElderWeight { get; set; } = 3;
        }

        /// <summary>The version of the website's catalogue it was imported from.</summary>
        public string Version { get; set; } = string.Empty;
        public _Council Council { get; set; } = new _Council();
        public List<Policy> Policies { get; set; } = new List<Policy>();

        public Policy Get(string id) => Policies?.FirstOrDefault(p => p.Id == id);

        private static string Part(string id) => (id ?? string.Empty).Replace('-', '_');

        /// <summary>localText key of the name of a policy (+ "_desc": its text).</summary>
        public static string NameKey(string policy) => KEY_PREFIX + Part(policy);
        /// <summary>localText key of the name of an option of a policy (+ "_desc": its text).</summary>
        public static string NameKey(string policy, string option) => KEY_PREFIX + Part(policy) + "__" + Part(option);
        public static string DescKey(string policy) => NameKey(policy) + "_desc";
        public static string DescKey(string policy, string option) => NameKey(policy, option) + "_desc";

        /// <summary>The active option of a policy in <paramref name="active"/> (unknown or none: its default).</summary>
        public string ActiveOf(Policy p, IDictionary<string, string> active) =>
            active != null && active.TryGetValue(p.Id, out var o) && p.Get(o) != null ? o : p.Default;

        /// <summary>
        /// The policies in force of a world played offline: the active option of every policy (by id; missing: its
        /// default) and its effects, as the website would answer them ("id=option;..." for the version).
        /// </summary>
        public WorldPolicies ToWorld(IDictionary<string, string> active)
        {
            var rs = new WorldPolicies();
            foreach (var p in Policies ?? new List<Policy>())
            {
                var o = p.Get(ActiveOf(p, active));
                if (o == null) continue;
                rs.Policies.Add(new WorldPolicies.Policy
                {
                    Id = p.Id,
                    Option = o.Id,
                    Effects = (o.Effects ?? new List<WorldPolicies.Effect>()).Select(e => new WorldPolicies.Effect { Key = e.Key, Op = e.Op, Value = e.Value }).ToList(),
                });
            }
            rs.Version = string.Join(";", rs.Policies.Select(p => $"{p.Id}={p.Option}"));
            return rs;
        }

        /// <summary>The catalogue of a configs text (null: not one).</summary>
        public static PolicyCatalogue Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var c = JsonConvert.DeserializeObject<PolicyCatalogue>(json);
                if (c?.Policies == null) return null;
                if (c.Council == null) c.Council = new _Council();
                return c;
            }
            catch (Exception) { return null; }
        }
    }
}
