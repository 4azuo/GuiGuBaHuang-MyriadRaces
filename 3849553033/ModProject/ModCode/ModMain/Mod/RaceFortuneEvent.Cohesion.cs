using EBattleTypeData;
using MOD_tzPClH.Object;
using ModLib.Enum;
using ModLib.Helper;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The cohesion of the races (内聚, docs/MyriadRaces/10-Bloodlines.md, RaceCohesion): the race against itself, -100..100.
    /// - It drops when a unit kills a member of its own race: in a battle (OnBattleUnitDie), in a duel of the player
    ///   (RaceSocietyEvent.Killed), in a system of Taoist (TaoistApi 8: TaoistKilled); an NPC who did is a kinslayer.
    /// - The storylines of Taoist move it at their endings (TaoistChange).
    /// - Every year it drifts towards its baseline (RaceEvent.Kin) and rises with the clashes won by the race.
    /// - Its council of elders (族老) is counted every year; the player is told when they gain or lose a seat.
    /// - An elder mediates, expels or hunts a kinslayer (RaceFortuneEvent.Affairs.cs).
    /// What moved it is logged for each race (the Race affairs window).
    /// </summary>
    public partial class RaceFortuneEvent
    {
        /// <summary>The cohesion of each race (-100..100; none yet: 0).</summary>
        public Dictionary<string, float> Cohesion { get; set; } = new Dictionary<string, float>();
        /// <summary>The cohesion of each race a year ago (its trend).</summary>
        public Dictionary<string, float> CohesionBefore { get; set; } = new Dictionary<string, float>();
        /// <summary>What moved the cohesion of each race, the latest first.</summary>
        public Dictionary<string, List<CohesionEntry>> CohesionLog { get; set; } = new Dictionary<string, List<CohesionEntry>>();
        /// <summary>The NPCs who killed a member of their own race (unit id -> kinslayer).</summary>
        public Dictionary<string, Kinslayer> Kinslayers { get; set; } = new Dictionary<string, Kinslayer>();
        /// <summary>The council of elders of each race (unit ids, the first seat first).</summary>
        public Dictionary<string, List<string>> Council { get; set; } = new Dictionary<string, List<string>>();
        /// <summary>The race whose council the player sits on (null: none).</summary>
        public string PlayerSeat { get; set; }
        /// <summary>What the player did for each race (realms reached, members of other races defeated): the other way to a seat.</summary>
        public Dictionary<string, float> Contribution { get; set; } = new Dictionary<string, float>();
        /// <summary>The month (GameHelper.GetGameTotalMonth) of the last mediation for each race.</summary>
        public Dictionary<string, int> MediatedAt { get; set; } = new Dictionary<string, int>();

        /// <summary>Units whose death was counted already (a duel death is seen by the battle and by the duel).</summary>
        [JsonIgnore] private static readonly HashSet<string> _deaths = new HashSet<string>();
        /// <summary>The kinslayer the player is hunting (a duel; null: none).</summary>
        [JsonIgnore] public static string HuntId { get; private set; }
        /// <summary>What moved the cohesion lately (tests, logs).</summary>
        [JsonIgnore] public static List<string> LastCohesion { get; } = new List<string>();

        private static RaceCohesion CConf => Conf.Cohesion ?? (Conf.Cohesion = new RaceCohesion());

        /// <summary>The cohesion of a race (0: none yet).</summary>
        public static float CohesionOf(string race) => race != null && Instance != null && Instance.Cohesion.TryGetValue(race, out var c) ? c : 0f;

        /// <summary>The factor of the share of a race among the new cultivators (RaceEvent.Ensure).</summary>
        public static double BirthFactor(string race) => CConf.BirthFactor(CohesionOf(race));

        /// <summary>The cohesion of a race after a year (settle or none yet: its baseline).</summary>
        private void CohesionYear(string race, bool settle, int clashesWon)
        {
            var kin = RaceEvent.Instance != null && RaceEvent.Instance.Kin.TryGetValue(race, out var k) ? k : (double?)null;
            var baseline = CConf.Baseline(kin);
            var had = Cohesion.TryGetValue(race, out var before);
            if (!had || settle)
            {
                Cohesion[race] = baseline;
                CohesionBefore[race] = baseline;
                return;
            }
            CohesionBefore[race] = before;
            var after = CConf.NextYear(before, baseline, clashesWon);
            Cohesion[race] = after;
            if (Math.Abs(after - before) >= 0.1f) Log(race, "mr_coh_c_year", null, after - before);
        }

        /// <summary>Moves the cohesion of a race (cause: a localText key with {0} the unit, who: its name). Answers the change made.</summary>
        public static float ChangeCohesion(string race, float delta, string cause, string who)
        {
            if (Instance == null || race == null || delta == 0f || RaceEvent.Conf.Get(race) == null) return 0f;
            var before = CohesionOf(race);
            var after = RaceCohesion.Clamp(before + delta);
            Instance.Cohesion[race] = after;
            Instance.Log(race, cause, who, after - before);
            return after - before;
        }

        private void Log(string race, string cause, string who, float delta)
        {
            if (!CohesionLog.TryGetValue(race, out var log)) CohesionLog[race] = log = new List<CohesionEntry>();
            log.Insert(0, new CohesionEntry { Year = GameHelper.GetGameYear(), Month = GameHelper.GetGameMonth(), Cause = cause, Who = who, Delta = (float)Math.Round(delta, 1) });
            if (log.Count > Math.Max(1, CConf.LogSize)) log.RemoveRange(CConf.LogSize, log.Count - CConf.LogSize);
            var text = $"{race} {delta:+0.#;-0.#} ({cause}{(who == null ? string.Empty : " " + who)}) -> {CohesionOf(race):0.#}";
            LastCohesion.Add(text);
            if (LastCohesion.Count > 50) LastCohesion.RemoveAt(0);
            DebugHelper.WriteLine($"MyriadRaces-Cohesion: {text}");
        }

        /// <summary>The text of a cause of the log.</summary>
        public static string CauseText(CohesionEntry e)
        {
            if (e?.Cause == null) return string.Empty;
            var text = GameTool.LS(e.Cause);
            if (string.IsNullOrEmpty(text) || text == e.Cause) return e.Cause;
            try { return string.Format(text, e.Who ?? "?"); }
            catch (FormatException) { return text; }
        }

        // ------------------------------------------------------------------ kinslaying

        /// <summary>A unit killed another (byPlayer: the killer is the player). Of one race: the cohesion falls and an NPC killer
        /// is a kinslayer; a kinslayer killed is no kinslaying. Answers the change made. Public: the tests.</summary>
        public static float Kinslaying(string killerId, string victimId, bool byPlayer, string cause)
        {
            if (Instance == null || RaceEvent.Instance == null || killerId == null || victimId == null || killerId == victimId) return 0f;
            var race = RaceEvent.Instance.Races.TryGetValue(victimId, out var r) ? r : null;
            var killerRace = byPlayer ? RaceEvent.GetRaceId(g.world?.playerUnit) : (RaceEvent.Instance.Races.TryGetValue(killerId, out var kr) ? kr : null);
            if (race == null || killerRace != race || !_deaths.Add(victimId)) return 0f;
            if (Instance.Kinslayers.ContainsKey(victimId)) return 0f;
            var killer = g.world?.unit?.GetUnit(killerId);
            var name = killer?.GetName() ?? killerId;
            var d = ChangeCohesion(race, byPlayer ? CConf.PlayerKill : CConf.Kill, cause, name);
            if (byPlayer) UITipItem.AddTip(LocalTextHelper.LSF("mr_coh_tip_kin", RaceEvent.RaceName(race), d.ToString("0.#")));
            else
            {
                if (!Instance.Kinslayers.TryGetValue(killerId, out var k)) Instance.Kinslayers[killerId] = k = new Kinslayer { Race = race };
                k.Kills++;
                k.Year = GameHelper.GetGameYear();
                k.LastVictim = g.world?.unit?.GetUnit(victimId)?.GetName() ?? victimId;
            }
            return d;
        }

        /// <summary>A unit of a race killed in a battle: by a unit of its race, kinslaying; by the player, of another race: the
        /// player did something for their race (a seat).</summary>
        public override void OnBattleUnitDie(UnitDie e)
        {
            base.OnBattleUnitDie(e);
            try
            {
                var dead = e?.unit;
                if (dead == null || !dead.IsWorldUnit()) return;
                var victim = dead.GetWorldUnit();
                var killer = e?.hitData?.attackUnit?.GetWorldUnit();
                if (victim == null || killer == null || victim == killer) return;
                var vr = RaceEvent.GetRaceId(victim);
                var kr = RaceEvent.GetRaceId(killer);
                if (vr == null || kr == null) return;
                if (vr == kr) Kinslaying(killer.GetUnitId(), victim.GetUnitId(), killer.IsPlayer(), "mr_coh_c_battle");
                else if (killer.IsPlayer()) Contribute(kr, CConf.ContributionClash);
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The kinslayers forgotten: dead, unknown, or remembered KinslayerYears already.</summary>
        private void ForgetKinslayers()
        {
            var year = GameHelper.GetGameYear();
            foreach (var id in Kinslayers.Keys.ToList())
            {
                var w = g.world?.unit?.GetUnit(id);
                if (w == null || w.isDie || year - Kinslayers[id].Year > Math.Max(0, CConf.KinslayerYears)) Kinslayers.Remove(id);
            }
        }

        /// <summary>The living kinslayers of a race, the most kills first.</summary>
        public static List<(WorldUnitBase Unit, Kinslayer Info)> KinslayersOf(string race)
        {
            var rs = new List<(WorldUnitBase, Kinslayer)>();
            if (Instance == null || race == null) return rs;
            foreach (var kv in Instance.Kinslayers)
            {
                if (kv.Value.Race != race) continue;
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w != null && !w.isDie) rs.Add((w, kv.Value));
            }
            return rs.OrderByDescending(x => x.Item2.Kills).ThenByDescending(x => x.Item2.Year).ToList();
        }

        // ------------------------------------------------------------------ the council of elders

        /// <summary>What the player did for a race (the other way to a seat).</summary>
        public static void Contribute(string race, float amount)
        {
            if (Instance == null || race == null || amount <= 0f) return;
            Instance.Contribution[race] = (Instance.Contribution.TryGetValue(race, out var v) ? v : 0f) + amount;
        }

        /// <summary>The council of every race (notify: the player told of a seat gained or lost). Public: the tests.</summary>
        public void CountCouncil(bool notify)
        {
            if (RaceEvent.Instance == null) return;
            var player = g.world?.playerUnit;
            var pid = player?.GetUnitId();
            var byRace = new Dictionary<string, List<RaceCohesion.Candidate>>();
            foreach (var kv in RaceEvent.Instance.Races)
            {
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w == null || w.isDie) continue;
                if (!byRace.TryGetValue(kv.Value, out var list)) byRace[kv.Value] = list = new List<RaceCohesion.Candidate>();
                try
                {
                    list.Add(new RaceCohesion.Candidate
                    {
                        Id = kv.Key,
                        Grade = w.GetGradeLvl(),
                        Bloodline = RaceBloodlineEvent.LevelOf(kv.Key),
                        Fame = w.GetDynProperty(UnitDynPropertyEnum.Reputation).value,
                        IsPlayer = kv.Key == pid,
                    });
                }
                catch (Exception) { }
            }
            Council.Clear();
            foreach (var r in RaceEvent.Conf.Races)
                Council[r.Id] = CConf.Council(byRace.TryGetValue(r.Id, out var l) ? l : null, Contribution.TryGetValue(r.Id, out var c) ? c : 0f);
            var seat = pid == null ? null : Council.Where(x => x.Value.Contains(pid)).Select(x => x.Key).FirstOrDefault();
            if (seat == PlayerSeat) return;
            var was = PlayerSeat;
            PlayerSeat = seat;
            DebugHelper.WriteLine($"MyriadRaces-Cohesion: the player's seat {was ?? "-"} -> {seat ?? "-"}");
            if (!notify) return;
            if (was != null) UITipItem.AddTip(LocalTextHelper.LSF("mr_coh_tip_unseat", RaceEvent.RaceName(was)));
            if (seat != null) UITipItem.AddTip(LocalTextHelper.LSF("mr_coh_tip_seat", RaceEvent.RaceName(seat)));
        }

        /// <summary>The player sits on the council of their race.</summary>
        public static bool IsElder(WorldUnitBase p) => Instance?.PlayerSeat != null && p != null && Instance.PlayerSeat == RaceEvent.GetRaceId(p);

        // ------------------------------------------------------------------ Taoist (TaoistApi 8)

        /// <summary>The cohesion of a race for Taoist (rounded; 0 for an unknown race).</summary>
        public static int TaoistCohesionOf(string race) => (int)Math.Round(CohesionOf(race));

        /// <summary>A storyline of Taoist moves the cohesion of a race (cause: a localText key of Taoist).</summary>
        public static void TaoistChange(string race, int delta, string cause) =>
            ChangeCohesion(race, delta, string.IsNullOrEmpty(cause) ? "mr_coh_c_taoist" : cause, null);

        /// <summary>An NPC killed by another in a system of Taoist.</summary>
        public static void TaoistKilled(string killerId, string victimId, string cause) =>
            Kinslaying(killerId, victimId, false, string.IsNullOrEmpty(cause) ? "mr_coh_c_taoist_kill" : cause);

        // ------------------------------------------------------------------ the actions of an elder

        /// <summary>The months before the race of the player may be mediated again (0: now).</summary>
        public static int MediateWait(string race)
        {
            if (Instance == null || race == null || !Instance.MediatedAt.TryGetValue(race, out var at)) return 0;
            return Math.Max(0, at + Math.Max(0, CConf.MediateMonths) - GameHelper.GetGameTotalMonth());
        }

        /// <summary>An elder mediates the quarrels of their race: spirit stones for cohesion, once in MediateMonths (the key of
        /// what prevents it, null: done). Public: the tests.</summary>
        public static string Mediate(WorldUnitBase p)
        {
            var race = RaceEvent.GetRaceId(p);
            if (Instance == null || !IsElder(p)) return "mr_coh_not_elder";
            if (MediateWait(race) > 0) return "mr_coh_wait";
            var cost = CConf.MediateCost(p.GetGradeLvl());
            if (p.GetUnitMoney() < cost) return "mr_coh_no_stones";
            p.AddUnitMoney(-cost);
            Instance.MediatedAt[race] = GameHelper.GetGameTotalMonth();
            ChangeCohesion(race, CConf.MediateGain, "mr_coh_c_mediate", p.GetName());
            return null;
        }

        /// <summary>An elder expels a kinslayer of their race: it loses reputation, the race calms down. Public: the tests.</summary>
        public static bool Expel(WorldUnitBase p, string kinslayerId)
        {
            var race = RaceEvent.GetRaceId(p);
            if (Instance == null || !IsElder(p) || kinslayerId == null || !Instance.Kinslayers.TryGetValue(kinslayerId, out var k) || k.Race != race) return false;
            var npc = g.world?.unit?.GetUnit(kinslayerId);
            Instance.Kinslayers.Remove(kinslayerId);
            if (npc == null || npc.isDie) return false;
            npc.AddProperty<int>(UnitPropertyEnum.Reputation, -CConf.ExpelReputation);
            ChangeCohesion(race, CConf.Expel, "mr_coh_c_expel", npc.GetName());
            return true;
        }

        /// <summary>An elder hunts a kinslayer of their race down: a real duel (RaceSocietyEvent); won, the race calms down
        /// more (DuelEnded). Public: the tests (start: false, only marked).</summary>
        public static bool Hunt(WorldUnitBase p, string kinslayerId, bool start = true)
        {
            var race = RaceEvent.GetRaceId(p);
            if (Instance == null || !IsElder(p) || kinslayerId == null || !Instance.Kinslayers.TryGetValue(kinslayerId, out var k) || k.Race != race) return false;
            var npc = g.world?.unit?.GetUnit(kinslayerId);
            if (npc == null || npc.isDie || RaceSocietyEvent.Phase != RaceSocietyEvent.DuelPhase.None) return false;
            HuntId = kinslayerId;
            if (start) RaceSocietyEvent.Begin(npc, null);
            return true;
        }

        /// <summary>A duel of the player ended (RaceSocietyEvent): a hunted kinslayer defeated (dead or yielded) is punished.</summary>
        public static void DuelEnded(WorldUnitBase npc, bool won)
        {
            var id = npc?.GetUnitId();
            if (id == null || id != HuntId) return;
            HuntId = null;
            if (!won || Instance == null || !Instance.Kinslayers.TryGetValue(id, out var k)) return;
            Instance.Kinslayers.Remove(id);
            ChangeCohesion(k.Race, CConf.Hunt, "mr_coh_c_hunt", npc.GetName());
        }

        /// <summary>No hunt any more (a save loaded).</summary>
        public static void ResetHunt()
        {
            HuntId = null;
            _deaths.Clear();
        }
    }
}
