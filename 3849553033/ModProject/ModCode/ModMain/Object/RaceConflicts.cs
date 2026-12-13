using System;
using System.Collections.Generic;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The conflicts between the races (ModConf/conflict_configs.json, RaceConflictEvent): from the relation of a pair of
    /// races, counted every year, a feud, a war or an alliance starts or ends; while it lasts the NPCs of the two races
    /// clash (feud, war) or grow closer (alliance), the towns sell dearer to the enemy race (war) or cheaper to the allied
    /// one, and an NPC of an enemy race may ambush the player. No game types: the unit tests read this class.
    /// </summary>
    public class RaceConflicts
    {
        public const string FILE = "conflict_configs.json";

        /// <summary>The state of a pair of races.</summary>
        public enum Kind { None = 0, Feud = 1, War = 2, Alliance = 3 }

        /// <summary>A conflict of a pair (saved): its kind, the game year it started, the year a war ends at the latest.</summary>
        public class State
        {
            public Kind Kind { get; set; }
            public int Since { get; set; }
            public int Until { get; set; }
        }

        // ------------------------------------------------------------------ when (relation -100..100)

        /// <summary>A feud starts at this relation or below; it ends above FeudEnd (hysteresis: no feud each other year).</summary>
        public float FeudStart { get; set; } = -50f;
        public float FeudEnd { get; set; } = -35f;
        /// <summary>A feud lasts at least this many years.</summary>
        public int FeudMinYears { get; set; } = 2;
        /// <summary>A war starts at this relation or below (from a feud or at once); it lasts WarMinYears..WarMaxYears, ends
        /// earlier when the relation rises above WarEnd, then a truce lifts the relation by WarTruce.</summary>
        public float WarStart { get; set; } = -80f;
        public float WarEnd { get; set; } = -60f;
        public int WarMinYears { get; set; } = 1;
        public int WarMaxYears { get; set; } = 3;
        public int WarTruce { get; set; } = 15;
        /// <summary>An alliance starts at this relation or above; it ends below AllianceEnd.</summary>
        public float AllianceStart { get; set; } = 50f;
        public float AllianceEnd { get; set; } = 35f;

        // ------------------------------------------------------------------ what (every month)

        /// <summary>Clashes between NPCs of the two races a month (feud, war).</summary>
        public int FeudClashes { get; set; } = 1;
        public int WarClashes { get; set; } = 3;
        /// <summary>Chance a clash kills the loser (feud, war); otherwise wounded, never below 1 health.</summary>
        public float FeudDeath { get; set; } = 0.02f;
        public float WarDeath { get; set; } = 0.10f;
        /// <summary>Share of the max health a wounded loser loses.</summary>
        public float ClashWound { get; set; } = 0.3f;
        /// <summary>Intimacy the two fighters (and the friends of the loser towards the winner) lose.</summary>
        public int ClashIntim { get; set; } = 10;
        /// <summary>The two fighters are at most this many realms apart.</summary>
        public int ClashGrades { get; set; } = 1;
        /// <summary>Pairs of NPCs of two allied races that grow closer a month, and how much.</summary>
        public int AlliancePairs { get; set; } = 3;
        public int AllianceIntim { get; set; } = 8;

        /// <summary>Chance a month that an NPC of an enemy race ambushes the player (feud, war), at most AmbushGrades realms away.</summary>
        public float FeudAmbush { get; set; } = 0.01f;
        public float WarAmbush { get; set; } = 0.03f;
        public int AmbushGrades { get; set; } = 1;

        /// <summary>x the prices of a town whose master is of the other race of the pair (war: dearer, alliance: cheaper).</summary>
        public float WarPrice { get; set; } = 1.3f;
        public float AlliancePrice { get; set; } = 0.9f;

        // ------------------------------------------------------------------ formulas

        /// <summary>
        /// The state of a pair this year from its relation and its state before (pure). <paramref name="roll"/> in [0, 1)
        /// draws how long a new war lasts. A feud or a war ends no sooner than its minimum; a war ends at its Until year,
        /// or earlier when the relation rose above WarEnd; it goes back to a feud when the relation is still at FeudStart or
        /// below (then counted from this year).
        /// </summary>
        public State Next(State before, float relation, int year, double roll)
        {
            var kind = before?.Kind ?? Kind.None;
            var since = before?.Since ?? year;
            var age = year - since;
            switch (kind)
            {
                case Kind.War:
                    var warOver = year >= (before?.Until ?? year) || (age >= WarMinYears && relation > WarEnd);
                    if (!warOver) return before;
                    return relation <= FeudStart ? new State { Kind = Kind.Feud, Since = year } : new State { Kind = Kind.None, Since = year };
                case Kind.Feud:
                    if (relation <= WarStart) return NewWar(year, roll);
                    if (age >= FeudMinYears && relation > FeudEnd) return new State { Kind = Kind.None, Since = year };
                    return before;
                case Kind.Alliance:
                    if (relation < AllianceEnd) return new State { Kind = Kind.None, Since = year };
                    return before;
                default:
                    if (relation <= WarStart) return NewWar(year, roll);
                    if (relation <= FeudStart) return new State { Kind = Kind.Feud, Since = year };
                    if (relation >= AllianceStart) return new State { Kind = Kind.Alliance, Since = year };
                    return before ?? new State { Kind = Kind.None, Since = year };
            }
        }

        private State NewWar(int year, double roll)
        {
            var min = Math.Max(1, WarMinYears);
            var max = Math.Max(min, WarMaxYears);
            var years = min + (int)Math.Floor(Math.Max(0d, Math.Min(0.999999d, roll)) * (max - min + 1));
            return new State { Kind = Kind.War, Since = year, Until = year + years };
        }

        /// <summary>A war ended in a truce (its relation lifted by WarTruce), not in a new war.</summary>
        public static bool IsTruce(Kind before, Kind after) => before == Kind.War && after != Kind.War;

        /// <summary>Clashes a month of a pair in this state.</summary>
        public int ClashesOf(Kind kind) => kind == Kind.War ? WarClashes : kind == Kind.Feud ? FeudClashes : 0;

        /// <summary>Chance that a clash of a pair in this state kills the loser.</summary>
        public double DeathOf(Kind kind) => kind == Kind.War ? WarDeath : kind == Kind.Feud ? FeudDeath : 0d;

        /// <summary>Chance a month of an ambush of the player by a race in this state with the player's race.</summary>
        public double AmbushOf(Kind kind) => kind == Kind.War ? WarAmbush : kind == Kind.Feud ? FeudAmbush : 0d;

        /// <summary>x the prices of a town of the other race (1: no change).</summary>
        public double PriceOf(Kind kind) => kind == Kind.War ? WarPrice : kind == Kind.Alliance ? AlliancePrice : 1d;

        /// <summary>The text key of a change of state of a pair, for the news (null: no change worth telling).</summary>
        public static string NewsKey(Kind before, Kind after)
        {
            if (before == after) return null;
            switch (after)
            {
                case Kind.War: return "mr_conf_war_start";
                case Kind.Feud: return before == Kind.War ? "mr_conf_truce_feud" : "mr_conf_feud_start";
                case Kind.Alliance: return "mr_conf_alliance_start";
                default:
                    return before == Kind.War ? "mr_conf_war_end" : before == Kind.Feud ? "mr_conf_feud_end" : before == Kind.Alliance ? "mr_conf_alliance_end" : null;
            }
        }

        /// <summary>The kind of every pair now (pair key "a|b" -> kind; pairs without a state: None).</summary>
        public static Kind KindOf(IDictionary<string, State> states, string pair) =>
            states != null && pair != null && states.TryGetValue(pair, out var s) && s != null ? s.Kind : Kind.None;
    }
}
