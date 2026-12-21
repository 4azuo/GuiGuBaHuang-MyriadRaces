using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The relations of the races across the players' worlds (docs/MyriadRaces/07-Race-Relations.md): per pair the median
    /// of the worlds that sent theirs, as GET tol/v1/relations answers. A new save starts at them, an older one is pulled
    /// towards them a little every game month (the web layer of RaceEvent.WebShifts). No game types: unit tests.
    /// </summary>
    public class WorldRelations
    {
        public class Pair
        {
            /// <summary>-100..100</summary>
            public float Value { get; set; }
            /// <summary>How many worlds have this pair.</summary>
            public int Worlds { get; set; }
        }

        /// <summary>Unix ms of the count on the website (null: never counted).</summary>
        public long? CountedAt { get; set; }
        public int Worlds { get; set; }
        public Dictionary<string, Pair> Relations { get; set; } = new Dictionary<string, Pair>();
        /// <summary>Unix ms: when this copy was downloaded (0: never).</summary>
        public long FetchedAt { get; set; }

        /// <summary>The answer of the website (null: not a valid answer).</summary>
        public static WorldRelations Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                if (!(JObject.Parse(json).GetValue("relations", StringComparison.OrdinalIgnoreCase) is JObject)) return null;
                return JsonConvert.DeserializeObject<WorldRelations>(json);
            }
            catch { return null; }
        }

        /// <summary>A key of a race with itself ("human|human": the median cohesion of the race across the worlds, shown only;
        /// the cohesion of a world is never pulled towards it).</summary>
        public static bool IsSameRace(string key)
        {
            var ids = key?.Split('|');
            return ids != null && ids.Length == 2 && ids[0] == ids[1];
        }

        /// <summary>The pairs to follow: those of at least minWorlds worlds (fewer: one player would steer every world); never a
        /// race with itself.</summary>
        public Dictionary<string, float> Targets(int minWorlds)
        {
            var rs = new Dictionary<string, float>();
            foreach (var kv in Relations ?? new Dictionary<string, Pair>())
                if (kv.Value != null && !IsSameRace(kv.Key) && kv.Value.Worlds >= Math.Max(1, minWorlds) && !float.IsNaN(kv.Value.Value))
                    rs[kv.Key] = Math.Max(-100f, Math.Min(100f, kv.Value.Value));
            return rs;
        }

        /// <summary>The web layer is kept within -200..200 (the distance between a world and the website at most).</summary>
        public static float ClampShift(float v) => (float)Math.Round(Math.Max(-200d, Math.Min(200d, v)), 1);

        /// <summary>A new save: the web layer that makes each followed pair equal to the website (own: the world's relation
        /// without the web layer).</summary>
        public static Dictionary<string, float> StartShifts(IDictionary<string, float> targets, Func<string, float> own)
        {
            var rs = new Dictionary<string, float>();
            foreach (var kv in targets) rs[kv.Key] = ClampShift(kv.Value - own(kv.Key));
            return rs;
        }

        /// <summary>A game month: each followed pair moves at most `step` towards the website (effective: the world's
        /// relation now, the web layer included). Answers how many pairs moved.</summary>
        public static int Pull(IDictionary<string, float> targets, Func<string, float> effective, Dictionary<string, float> shifts, float step)
        {
            if (step <= 0f) return 0;
            var n = 0;
            foreach (var kv in targets)
            {
                var d = kv.Value - effective(kv.Key);
                if (Math.Abs(d) < 0.05f) continue;
                var move = Math.Max(-step, Math.Min(step, d));
                shifts.TryGetValue(kv.Key, out var was);
                shifts[kv.Key] = ClampShift(was + move);
                n++;
            }
            return n;
        }
    }
}
