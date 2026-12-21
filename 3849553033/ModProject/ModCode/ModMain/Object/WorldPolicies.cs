using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The policies of the world voted by the players on the website (docs/MyriadRaces/06-Policies.md): the active option
    /// of each policy and its effects, as GET tol/v1/policies/active answers. Applied over races_configs.json and
    /// society_configs.json after the options of the player (RaceEvent.LoadConf, RaceSocietyEvent.LoadConf).
    /// No game types: the unit tests read this class outside the game.
    /// </summary>
    public class WorldPolicies
    {
        /// <summary>The numbers of society_configs.json a policy may scale (the same list as the website's SOCIETY_FIELDS).</summary>
        public static readonly string[] SOCIETY_FIELDS =
        {
            "ClosedShare", "LeaveChance", "TensionGain", "TensionCalm", "FrictionRate", "ChallengeChance", "RefuseReputation",
            "TownPriceBest", "TownPriceWorst", "TownIntimBest", "TownIntimWorst",
            // the behaviour of the NPCs in the sects and the duels
            "TensionDecay", "TensionFade", "MinorityShare", "MinorityWeight", "QuarrelIntim", "InsultIntim", "DuelWound",
            "GearWeight", "WinPower", "AfterDeath", "MediateTension", "MediateCostPerMember", "ChallengeGrades", "YieldHp",
            "FightOnBase", "FightOnProud", "SpareIntim", "SpareTension", "YieldReputation", "KillRaceIntim",
        };

        /// <summary>Numbers that are chances or shares: kept in 0..1.</summary>
        private static readonly string[] SHARES =
        {
            "ClosedShare", "LeaveChance", "ChallengeChance", "TensionFade", "MinorityShare", "DuelWound", "AfterDeath", "YieldHp",
            "FightOnBase", "FightOnProud",
        };

        public class Effect
        {
            public string Key { get; set; }
            /// <summary>"mul" or "add".</summary>
            public string Op { get; set; }
            public float Value { get; set; }
        }

        public class Policy
        {
            public string Id { get; set; }
            public string Option { get; set; }
            public List<Effect> Effects { get; set; } = new List<Effect>();
        }

        /// <summary>Changes when an active option does ("births=normal;grudges=peace...").</summary>
        public string Version { get; set; } = string.Empty;
        public List<Policy> Policies { get; set; } = new List<Policy>();
        /// <summary>Unix ms of the count that made the last change (null: no count yet, every policy at its default).</summary>
        public long? Since { get; set; }
        /// <summary>Unix ms: when this copy was downloaded (0: never).</summary>
        public long FetchedAt { get; set; }

        /// <summary>Every effect of the active options.</summary>
        [JsonIgnore] public IEnumerable<Effect> Effects => (Policies ?? new List<Policy>()).Where(p => p?.Effects != null).SelectMany(p => p.Effects).Where(e => e != null);

        /// <summary>The answer of the website (null: not a valid answer).</summary>
        public static WorldPolicies Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                // an answer has its list of policies (an error or an empty object is not one)
                if (!(JObject.Parse(json).GetValue("policies", StringComparison.OrdinalIgnoreCase) is JArray)) return null;
                return JsonConvert.DeserializeObject<WorldPolicies>(json);
            }
            catch { return null; }
        }

        private static float Clamp(float v, float min, float max) => float.IsNaN(v) ? min : Math.Max(min, Math.Min(max, v));

        /// <summary>The effects on the races (race.&lt;id&gt;.NpcChance mul) and their relations (relation.* mul, relation.a|b add).
        /// Unknown keys are left alone. Answers how many effects were applied.</summary>
        public int ApplyTo(RaceConfigs conf)
        {
            if (conf == null) return 0;
            var n = 0;
            foreach (var e in Effects)
            {
                var parts = (e.Key ?? string.Empty).Split('.');
                if (parts.Length == 3 && parts[0] == "race" && parts[2] == "NpcChance" && e.Op == "mul")
                {
                    var race = conf.Get(parts[1]);
                    if (race == null) continue;
                    race.NpcChance = Math.Max(0f, race.NpcChance * Math.Max(0f, e.Value));
                    n++;
                }
                else if (e.Key == "relation.*" && e.Op == "mul" && conf.Relations?.Prior != null)
                {
                    foreach (var k in conf.Relations.Prior.Keys.ToList())
                        conf.Relations.Prior[k] = Clamp(conf.Relations.Prior[k] * e.Value, -100f, 100f);
                    n++;
                }
                else if (parts.Length == 2 && parts[0] == "relation" && parts[1].Contains("|") && e.Op == "add" && conf.Relations?.Prior != null)
                {
                    conf.Relations.Prior.TryGetValue(parts[1], out var was);
                    conf.Relations.Prior[parts[1]] = Clamp(was + e.Value, -100f, 100f);
                    n++;
                }
            }
            return n;
        }

        /// <summary>The effects on the sects, duels and towns (society.&lt;Field&gt; mul, SOCIETY_FIELDS only). Answers how many
        /// effects were applied.</summary>
        public int ApplyTo(RaceSociety conf)
        {
            if (conf == null) return 0;
            var n = 0;
            foreach (var e in Effects)
            {
                var key = e.Key ?? string.Empty;
                if (!key.StartsWith("society.") || e.Op != "mul") continue;
                var field = key.Substring("society.".Length);
                if (!SOCIETY_FIELDS.Contains(field)) continue;
                var prop = typeof(RaceSociety).GetProperty(field);
                if (prop == null) continue;
                var factor = Math.Max(0f, e.Value);
                if (prop.PropertyType == typeof(float))
                {
                    var v = (float)prop.GetValue(conf) * factor;
                    prop.SetValue(conf, SHARES.Contains(field) ? Clamp(v, 0f, 1f) : v);
                }
                else if (prop.PropertyType == typeof(int))
                    prop.SetValue(conf, (int)Math.Round((int)prop.GetValue(conf) * factor));
                else continue;
                n++;
            }
            return n;
        }
    }
}
