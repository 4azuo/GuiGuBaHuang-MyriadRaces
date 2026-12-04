using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The races in the sects (ModConf/society_configs.json, RaceSocietyEvent): closed sects, tension, frictions, duels.
    /// No game types: the unit tests read this class and its formulas outside the game.
    /// </summary>
    public class RaceSociety
    {
        public const string FILE = "society_configs.json";

        /// <summary>Kinds of friction between two members of hostile races, by the tension they need (Thresholds).</summary>
        public enum Friction { None = -1, Quarrel = 0, Insult = 1, Duel = 2, Infighting = 3, Death = 4 }

        /// <summary>Share of the sects that take only the race of their master (drawn once, at the first load of a world).</summary>
        public float ClosedShare { get; set; } = 0.2f;
        /// <summary>Chance a month that a member of another race leaves a closed sect.</summary>
        public float LeaveChance { get; set; } = 0.03f;
        /// <summary>Tension a month from a pair of hostile races of a sect: x (-relation / 100) x 4 x share A x share B.</summary>
        public float TensionGain { get; set; } = 12f;
        /// <summary>Tension taken a month by a pair of friendly races: x (relation / 100) x 4 x share A x share B.</summary>
        public float TensionCalm { get; set; } = 6f;
        /// <summary>Tension that fades every month.</summary>
        public float TensionDecay { get; set; } = 1.5f;
        /// <summary>A minority below this share (of the influence) among a hostile majority: its pairs count x MinorityWeight.</summary>
        public float MinorityShare { get; set; } = 0.2f;
        public float MinorityWeight { get; set; } = 1.5f;
        /// <summary>Tension each friction needs: quarrel, insult / theft, duel, infighting, death.</summary>
        [Newtonsoft.Json.JsonProperty(ObjectCreationHandling = Newtonsoft.Json.ObjectCreationHandling.Replace)]
        public List<float> Thresholds { get; set; } = new List<float> { 10f, 30f, 50f, 70f, 90f };
        /// <summary>Chance a month of a friction in a sect: tension / 100 x FrictionRate.</summary>
        public float FrictionRate { get; set; } = 0.6f;
        /// <summary>Intimacy lost by a quarrel (both ways), an insult (the victim to the other; its friends dislike the other a part).</summary>
        public int QuarrelIntim { get; set; } = 10;
        public int InsultIntim { get; set; } = 20;
        /// <summary>Intimacy the friends of a beaten / killed unit lose to the winner.</summary>
        public int DuelFriendsIntim { get; set; } = 15;
        /// <summary>Health the loser of a duel loses (share of its max health).</summary>
        public float DuelWound { get; set; } = 0.3f;
        /// <summary>The power of a duel: x the share of its battle power that is gear (artifacts): the fighters count most.</summary>
        public float GearWeight { get; set; } = 0.2f;
        /// <summary>The power of the stronger counts ^WinPower in the chance to win (2: twice as strong wins 80 %).</summary>
        public float WinPower { get; set; } = 2f;
        /// <summary>Tension left after a death (shaken: x this).</summary>
        public float AfterDeath { get; set; } = 0.4f;
        /// <summary>Tension taken by a mediation of the player (elder or master), its price a member in spirit stones.</summary>
        public float MediateTension { get; set; } = 30f;
        public int MediateCostPerMember { get; set; } = 200;

        /// <summary>
        /// Tension a month of a sect from its members (race, influence) and the relations of the races: the hostile pairs
        /// raise it (more for a small minority), the friendly ones lower it, minus the decay.
        /// </summary>
        public double TensionDelta(IEnumerable<(string Race, double Influence)> members, Func<string, string, float> relationOf)
        {
            var byRace = members.Where(m => m.Race != null).GroupBy(m => m.Race).ToDictionary(x => x.Key, x => x.Sum(m => Math.Max(0d, m.Influence)));
            var total = byRace.Values.Sum();
            var delta = -(double)TensionDecay;
            if (total <= 0d || byRace.Count < 2) return delta;
            var races = byRace.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            for (var i = 0; i < races.Count; i++)
                for (var j = i + 1; j < races.Count; j++)
                {
                    var sa = byRace[races[i]] / total;
                    var sb = byRace[races[j]] / total;
                    var mix = 4d * sa * sb;
                    var r = relationOf(races[i], races[j]);
                    if (r < 0f)
                    {
                        var minority = Math.Min(sa, sb) < MinorityShare ? MinorityWeight : 1d;
                        delta += TensionGain * (-r / 100d) * mix * minority;
                    }
                    else if (r > 0f) delta -= TensionCalm * (r / 100d) * mix;
                }
            return delta;
        }

        /// <summary>The tension after a month (0..100).</summary>
        public static float NextTension(float tension, double delta) => (float)Math.Max(0d, Math.Min(100d, tension + delta));

        /// <summary>Chance of a friction this month at a tension.</summary>
        public double FrictionChance(float tension) => Math.Max(0d, Math.Min(1d, tension / 100d * FrictionRate));

        /// <summary>
        /// The friction of a roll r in [0, 1) at a tension: one of the kinds the tension allows, the milder ones more often
        /// (weights 1, 1/2, 1/3...); None below the first threshold.
        /// </summary>
        public Friction FrictionOf(float tension, double r)
        {
            var allowed = Thresholds.Select((t, i) => (t, i)).Where(x => tension >= x.t).Select(x => x.i).ToList();
            if (allowed.Count == 0) return Friction.None;
            var weights = allowed.Select(i => 1d / (1 + i)).ToList();
            var at = Math.Max(0d, Math.Min(0.999999d, r)) * weights.Sum();
            for (var k = 0; k < allowed.Count; k++)
            {
                at -= weights[k];
                if (at < 0d) return (Friction)allowed[k];
            }
            return (Friction)allowed.Last();
        }

        /// <summary>The power of a fighter in a duel: its battle power with its gear counted GearWeight.</summary>
        public double DuelPower(double battlePower, double gearPower) => Math.Max(1d, battlePower - gearPower * (1d - GearWeight));

        /// <summary>Chance that A beats B: pa^k / (pa^k + pb^k).</summary>
        public double WinChance(double pa, double pb)
        {
            pa = Math.Max(1e-9, pa);
            pb = Math.Max(1e-9, pb);
            var k = Math.Max(0.1d, WinPower);
            var a = Math.Pow(pa / Math.Max(pa, pb), k);
            var b = Math.Pow(pb / Math.Max(pa, pb), k);
            return a / (a + b);
        }

        /// <summary>The price of a mediation for a sect of this many members.</summary>
        public int MediateCost(int members) => Math.Max(1, members) * MediateCostPerMember;
    }
}
