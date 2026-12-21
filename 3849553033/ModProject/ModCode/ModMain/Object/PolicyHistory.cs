using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The past counts of the website (GET tol/v1/policies/history, docs/MyriadRaces/06-Policies.md), newest first: when,
    /// the active options after it, what changed, the weights of every option (the website's own vote included). Shown by
    /// the Policies window in the online mode. No game types: the unit tests read this class outside the game.
    /// </summary>
    public class PolicyHistory
    {
        public class Change
        {
            public string Id { get; set; }
            public string From { get; set; }
            public string To { get; set; }
        }

        public class OptionTotal
        {
            public string Id { get; set; }
            public float Weight { get; set; }
            /// <summary>The website's part of Weight (0 or 1).</summary>
            public float SiteVotes { get; set; }
        }

        public class Total
        {
            public string Id { get; set; }
            public List<OptionTotal> Options { get; set; } = new List<OptionTotal>();
        }

        public class Count
        {
            /// <summary>Unix ms of the count.</summary>
            public long At { get; set; }
            /// <summary>The active options after the count ("id=option;...").</summary>
            public string Version { get; set; }
            public List<Change> Changes { get; set; } = new List<Change>();
            public List<Total> Totals { get; set; } = new List<Total>();

            public Total TotalOf(string policy) => Totals?.FirstOrDefault(t => t.Id == policy);
        }

        public List<Count> Counts { get; set; } = new List<Count>();
        /// <summary>Unix ms: when this copy was downloaded (0: never).</summary>
        public long FetchedAt { get; set; }

        /// <summary>The answer of the website (an array of counts) or a copy kept by the mod (null: neither).</summary>
        public static PolicyHistory Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var t = JToken.Parse(json);
                if (t is JArray a) return new PolicyHistory { Counts = a.ToObject<List<Count>>() ?? new List<Count>() };
                if (t is JObject o && o.GetValue("counts", StringComparison.OrdinalIgnoreCase) is JArray) return JsonConvert.DeserializeObject<PolicyHistory>(json);
                return null;
            }
            catch (Exception) { return null; }
        }
    }
}
