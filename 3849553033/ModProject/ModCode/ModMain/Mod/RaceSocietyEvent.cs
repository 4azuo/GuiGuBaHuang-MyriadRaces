using EGameTypeData;
using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The races in the sects (docs/MyriadRaces/00-Ideas.md 5.2, ModConf/society_configs.json): closed sects (a share of
    /// the sects, and the sect of the player when they close it, take only one race), the tension of each sect from the
    /// relations of the races of its members, the frictions it brings (quarrel, insult, duel by battle power,
    /// infighting, rarely a death), the choice of the player when they are elder or master (mediate, side with a race).
    /// The player sees only their own sect (a line and a button in the sect window).
    /// </summary>
    [Cache(ModConst.RACE_SOCIETY_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public partial class RaceSocietyEvent : ModEvent
    {
        public static RaceSocietyEvent Instance { get; set; }

        /// <summary>Closed sects (schoolNameID -> the only race they take).</summary>
        public Dictionary<string, string> Closed { get; set; } = new Dictionary<string, string>();
        /// <summary>Sects the player closed (they stay closed whatever the race of the master).</summary>
        public HashSet<string> ClosedByPlayer { get; set; } = new HashSet<string>();
        /// <summary>Tension of each sect (schoolNameID -> 0..100).</summary>
        public Dictionary<string, float> Tension { get; set; } = new Dictionary<string, float>();
        /// <summary>The closed sects were drawn in this world.</summary>
        public bool Initialized { get; set; }

        [JsonIgnore] public static RaceSociety Conf { get; private set; } = new RaceSociety();
        /// <summary>No drama for the player by itself (autotest runs).</summary>
        public static bool NoDrama { get; set; }
        /// <summary>Frictions of the last month (tests, logs).</summary>
        [JsonIgnore] public static List<string> LastEvents { get; } = new List<string>();

        private static readonly Random Rnd = new Random();

        public static RaceSociety LoadConf(string modId) =>
            // the policies voted on the website (docs/MyriadRaces/06-Policies.md)
            PolicyHelper.Apply(modId, ConfHelper.ReadConfJson(modId, RaceSociety.FILE, new RaceSociety()) ?? new RaceSociety());

        /// <summary>The policies in force changed during a game (PolicyEvent): the numbers of the sects read again.</summary>
        public static void ReloadConf(string modId) => Conf = LoadConf(modId);

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            Conf = LoadConf(modId);
        }

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            Conf = LoadConf(ModId);
            ResetDuel();
            RegisterTowns();
            if (!Initialized) DrawClosedSects();
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            try { Month(); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        // ------------------------------------------------------------------ sects

        /// <summary>The living members of every sect (schoolNameID -> units), with a race.</summary>
        public static Dictionary<string, List<WorldUnitBase>> Sects()
        {
            var all = (ModMain.Store?.WUnits ?? new WorldUnitBase[0]).ToList();
            var player = g.world?.playerUnit;
            if (player != null && !all.Contains(player)) all.Add(player);
            return all.Where(w => w != null && !w.isDie && w.data?.school != null && RaceEvent.GetRaceId(w) != null)
                .GroupBy(w => w.data.school.schoolNameID).ToDictionary(x => x.Key, x => x.ToList());
        }

        public static MapBuildSchool SchoolOf(WorldUnitBase w) => w?.data?.school;

        public static SchoolPostType PostOf(WorldUnitBase w)
        {
            var s = SchoolOf(w);
            return s == null ? SchoolPostType.None : s.buildData.GetPostType(w.GetUnitId());
        }

        public static WorldUnitBase MasterOf(List<WorldUnitBase> members) => members.FirstOrDefault(m => PostOf(m) == SchoolPostType.SchoolMain);

        /// <summary>The race a sect takes only (null: open).</summary>
        public static string ClosedRace(string schoolId) =>
            Instance != null && schoolId != null && Instance.Closed.TryGetValue(schoolId, out var r) ? r : null;

        /// <summary>A unit may join a sect: open, or of its race.</summary>
        public static bool MayJoin(WorldUnitBase w, string schoolId)
        {
            var race = ClosedRace(schoolId);
            return race == null || RaceEvent.GetRaceId(w) == race;
        }

        /// <summary>At the first load of a world: ClosedShare of the sects with a master take only the race of their master.</summary>
        public void DrawClosedSects()
        {
            var n = 0;
            foreach (var s in Sects())
            {
                var master = MasterOf(s.Value);
                if (master == null || master.IsPlayer() || Rnd.NextDouble() >= Conf.ClosedShare) continue;
                Closed[s.Key] = RaceEvent.GetRaceId(master);
                n++;
            }
            Initialized = true;
            DebugHelper.WriteLine($"MyriadRaces-Society: {n} closed sects: {string.Join(", ", Closed.Select(x => $"{x.Key} {x.Value}"))}");
        }

        /// <summary>The player (sect master) closes their sect to their race, or opens it.</summary>
        public static void SetPlayerSectClosed(bool closed)
        {
            var p = g.world?.playerUnit;
            var s = SchoolOf(p);
            if (Instance == null || s == null || PostOf(p) != SchoolPostType.SchoolMain) return;
            if (closed)
            {
                Instance.Closed[s.schoolNameID] = RaceEvent.GetRaceId(p);
                Instance.ClosedByPlayer.Add(s.schoolNameID);
            }
            else
            {
                Instance.Closed.Remove(s.schoolNameID);
                Instance.ClosedByPlayer.Remove(s.schoolNameID);
            }
        }

        // ------------------------------------------------------------------ a month

        public void Month()
        {
            if (RaceEvent.Instance == null) return;
            if (!Initialized) DrawClosedSects();
            LastEvents.Clear();
            foreach (var s in Sects())
            {
                var id = s.Key;
                var members = s.Value;
                var master = MasterOf(members);
                // a closed sect: a master of another race opens it (unless the player closed it); members of another race leave
                var race = ClosedRace(id);
                if (race != null && master != null && !ClosedByPlayer.Contains(id) && RaceEvent.GetRaceId(master) != race)
                {
                    Closed.Remove(id);
                    race = null;
                    Note(id, "mr_soc_opened", SchoolOf(master).name);
                }
                if (race != null)
                    foreach (var m in members.Where(m => !m.IsPlayer() && m != master && RaceEvent.GetRaceId(m) != race).ToList())
                        if (Rnd.NextDouble() < Conf.LeaveChance) Leave(m, id);
                // tension and frictions
                var t = Tension.TryGetValue(id, out var v) ? v : 0f;
                t = Conf.MonthTension(t, Conf.TensionDelta(members.Select(m => (RaceEvent.GetRaceId(m), RaceEvent.InfluenceOf(m))), RaceEvent.RelationOf));
                Tension[id] = t;
                if (Rnd.NextDouble() < Conf.FrictionChance(t))
                    Friction(id, members, Conf.FrictionOf(t, Rnd.NextDouble()));
            }
        }

        private void Leave(WorldUnitBase m, string schoolId)
        {
            try
            {
                m.CreateAction(new UnitActionSchoolExit());
                Note(schoolId, "mr_soc_left", m.GetName(), RaceEvent.RaceName(RaceEvent.GetRaceId(m)));
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Society: {m.GetUnitId()} leaving: {ex.Message}"); }
        }

        /// <summary>Two members of hostile races, the pairs of the most hostile races first (null: none).</summary>
        public static (WorldUnitBase A, WorldUnitBase B) HostilePair(List<WorldUnitBase> members)
        {
            var pairs = new List<(WorldUnitBase, WorldUnitBase, float)>();
            var sample = members.OrderBy(_ => Rnd.Next()).Take(30).ToList();
            for (var i = 0; i < sample.Count; i++)
                for (var j = i + 1; j < sample.Count; j++)
                {
                    var r = RaceEvent.RelationOf(RaceEvent.GetRaceId(sample[i]), RaceEvent.GetRaceId(sample[j]));
                    if (r < 0f) pairs.Add((sample[i], sample[j], -r));
                }
            if (pairs.Count == 0) return (null, null);
            var at = Rnd.NextDouble() * pairs.Sum(p => p.Item3);
            foreach (var p in pairs) { at -= p.Item3; if (at < 0d) return (p.Item1, p.Item2); }
            return (pairs[0].Item1, pairs[0].Item2);
        }

        public void Friction(string schoolId, List<WorldUnitBase> members, RaceSociety.Friction kind)
        {
            if (kind == RaceSociety.Friction.None) return;
            // a duel in the player's sect may be a challenge to the player (RaceSocietyEvent.Duel)
            if (kind == RaceSociety.Friction.Duel && TryChallenge(schoolId, members)) return;
            // the master of the sect never dies in a duel of its members
            var (a, b) = HostilePair(members.Where(m => !m.IsPlayer() && (kind != RaceSociety.Friction.Death || PostOf(m) != SchoolPostType.SchoolMain)).ToList());
            if (a == null) return;
            switch (kind)
            {
                case RaceSociety.Friction.Quarrel:
                    Intim(a, b, -Conf.QuarrelIntim);
                    Intim(b, a, -Conf.QuarrelIntim);
                    Note(schoolId, "mr_soc_quarrel", a.GetName(), b.GetName());
                    break;
                case RaceSociety.Friction.Insult:
                    Intim(b, a, -Conf.InsultIntim);
                    Friends(b, a, -Conf.InsultIntim / 2);
                    Note(schoolId, "mr_soc_insult", a.GetName(), b.GetName());
                    break;
                case RaceSociety.Friction.Duel:
                    Duel(schoolId, a, b, false);
                    break;
                case RaceSociety.Friction.Infighting:
                    Note(schoolId, "mr_soc_infighting", RaceEvent.RaceName(RaceEvent.GetRaceId(a)), RaceEvent.RaceName(RaceEvent.GetRaceId(b)));
                    for (var i = 0; i < 3; i++)
                    {
                        var (x, y) = HostilePair(members.Where(m => !m.IsPlayer() && !m.isDie).ToList());
                        if (x != null) Duel(schoolId, x, y, false);
                    }
                    // a member of the weaker of the two sides in the fight (not of a race outside it) leaves
                    var sides = new[] { RaceEvent.GetRaceId(a), RaceEvent.GetRaceId(b) };
                    var weaker = members.Where(m => !m.IsPlayer() && !m.isDie && PostOf(m) != SchoolPostType.SchoolMain && sides.Contains(RaceEvent.GetRaceId(m)))
                        .GroupBy(RaceEvent.GetRaceId).OrderBy(gr => gr.Sum(m => RaceEvent.InfluenceOf(m))).FirstOrDefault();
                    var leaver = weaker?.OrderBy(_ => Rnd.Next()).FirstOrDefault();
                    if (leaver != null) Leave(leaver, schoolId);
                    break;
                case RaceSociety.Friction.Death:
                    Duel(schoolId, a, b, true);
                    break;
            }
            AskPlayer(schoolId, members, kind, a, b);
        }

        /// <summary>The battle power of a unit (ModLib BattlePowerHelper: the game's stats, its artifacts, what Taoist and Dao
        /// of Creation add) and its gear part (the equipped artifacts).</summary>
        public static (double Power, double Gear) BattlePower(WorldUnitBase w)
        {
            if (w == null) return (0d, 0d);
            var gear = w.GetEquippedArtifacts().Sum(x => BattlePowerHelper.Artifact(x.propsInfoBase.grade, x.propsInfoBase.level));
            return (BattlePowerHelper.Of(w), gear);
        }
        /// <summary>A duel of two NPCs: the winner by battle power (the fighters more than their gear); the loser wounded (or
        /// killed); the friends of the loser dislike the winner.</summary>
        public WorldUnitBase Duel(string schoolId, WorldUnitBase a, WorldUnitBase b, bool toDeath)
        {
            var pa = BattlePower(a);
            var pb = BattlePower(b);
            var winA = Rnd.NextDouble() < Conf.WinChance(Conf.DuelPower(pa.Power, pa.Gear), Conf.DuelPower(pb.Power, pb.Gear));
            var winner = winA ? a : b;
            var loser = winA ? b : a;
            Intim(loser, winner, -Conf.DuelFriendsIntim);
            Friends(loser, winner, -Conf.DuelFriendsIntim);
            if (toDeath)
            {
                Note(schoolId, "mr_soc_death", winner.GetName(), loser.GetName());
                loser.Die();
                if (Tension.ContainsKey(schoolId)) Tension[schoolId] *= Conf.AfterDeath;
            }
            else
            {
                // wounded, never killed: at least 1 health left
                var max = loser.GetDynProperty(UnitDynPropertyEnum.HealthMax).value;
                var wound = Math.Min((int)Math.Round(max * Conf.DuelWound), loser.GetProperty<int>(UnitPropertyEnum.Health) - 1);
                if (wound > 0) loser.AddProperty<int>(UnitPropertyEnum.Health, -wound);
                Note(schoolId, "mr_soc_duel", winner.GetName(), loser.GetName());
            }
            return winner;
        }

        internal static void Intim(WorldUnitBase from, WorldUnitBase to, int value) =>
            from.data.unitData.relationData.AddIntim(to.GetUnitId(), value);

        /// <summary>The units close to <paramref name="of"/> (intimacy 50+) change their intimacy to <paramref name="other"/> (at most 10).</summary>
        internal static void Friends(WorldUnitBase of, WorldUnitBase other, int value)
        {
            var n = 0;
            foreach (var kv in of.data.unitData.relationData.intimToUnit)
            {
                if (kv.Value < 50f || kv.Key == other.GetUnitId()) continue;
                var f = g.world.unit.GetUnit(kv.Key);
                if (f == null || f.isDie) continue;
                f.data.unitData.relationData.AddIntim(other.GetUnitId(), value);
                if (++n >= 10) break;
            }
        }

        /// <summary>An event of a sect: in the log; shown to the player when it is their sect.</summary>
        internal static void Note(string schoolId, string key, params object[] args)
        {
            var text = LocalTextHelper.LSF(key, args);
            LastEvents.Add(text);
            DebugHelper.WriteLine($"MyriadRaces-Society: {schoolId}: {text}");
            if (SchoolOf(g.world?.playerUnit)?.schoolNameID == schoolId) UITipItem.AddTip(text);
        }

        // ------------------------------------------------------------------ the player

        /// <summary>The player elder or master of the sect: a drama after a duel, infighting or death - mediate, side with a race, let it be.</summary>
        private void AskPlayer(string schoolId, List<WorldUnitBase> members, RaceSociety.Friction kind, WorldUnitBase a, WorldUnitBase b)
        {
            var p = g.world?.playerUnit;
            if (NoDrama || kind < RaceSociety.Friction.Duel || SchoolOf(p)?.schoolNameID != schoolId) return;
            var post = PostOf(p);
            if (post != SchoolPostType.SchoolMain && post != SchoolPostType.BigElders && post != SchoolPostType.Elders) return;
            var raceA = RaceEvent.GetRaceId(a);
            var raceB = RaceEvent.GetRaceId(b);
            var cost = Conf.MediateCost(members.Count);
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                var options = new List<string>
                {
                    LocalTextHelper.LSF("mr_soc_mediate", cost),
                    LocalTextHelper.LSF("mr_soc_side", RaceEvent.RaceName(raceA)),
                    LocalTextHelper.LSF("mr_soc_side", RaceEvent.RaceName(raceB)),
                    GameTool.LS("mr_soc_let"),
                };
                DramaHelper.OpenDrama1(LocalTextHelper.LSF("mr_soc_ask", RaceEvent.RaceName(raceA), RaceEvent.RaceName(raceB), (int)Tension[schoolId]), options, x =>
                {
                    switch (x.id % 10)
                    {
                        case 0: Mediate(schoolId, cost); break;
                        case 1: Side(schoolId, raceA); break;
                        case 2: Side(schoolId, raceB); break;
                    }
                });
            });
        }

        /// <summary>The player pays to calm the sect (false: not enough spirit stones).</summary>
        public bool Mediate(string schoolId, int cost)
        {
            var p = g.world.playerUnit;
            if (p.GetUnitMoney() < cost) { UITipItem.AddTip(GameTool.LS("mr_soc_poor")); return false; }
            p.AddUnitMoney(-cost);
            Tension[schoolId] = RaceSociety.NextTension(Tension.TryGetValue(schoolId, out var t) ? t : 0f, -Conf.MediateTension);
            UITipItem.AddTip(GameTool.LS("mr_soc_mediated"));
            return true;
        }

        /// <summary>The player sides with a race: the tension down, its members like the player more, the members of the races
        /// hostile to it dislike the player, some leave.</summary>
        public void Side(string schoolId, string race)
        {
            var p = g.world.playerUnit;
            Tension[schoolId] = RaceSociety.NextTension(Tension.TryGetValue(schoolId, out var t) ? t : 0f, -Conf.MediateTension / 2f);
            if (!Sects().TryGetValue(schoolId, out var members)) return;
            foreach (var m in members.Where(m => !m.IsPlayer() && RaceEvent.GetRaceId(m) == race))
                Intim(m, p, Conf.QuarrelIntim);
            foreach (var m in members.Where(m => !m.IsPlayer() && RaceEvent.GetRaceId(m) != race && RaceEvent.RelationOf(RaceEvent.GetRaceId(m), race) < 0f).ToList())
            {
                Intim(m, p, -Conf.QuarrelIntim);
                if (Rnd.NextDouble() < Conf.LeaveChance * 3f && PostOf(m) != SchoolPostType.SchoolMain) Leave(m, schoolId);
            }
            UITipItem.AddTip(LocalTextHelper.LSF("mr_soc_sided", RaceEvent.RaceName(race)));
        }

        // ------------------------------------------------------------------ the sect window

        /// <summary>The column of the sect buttons of Taoist (its UIEvent.SectButton: the grid column 5, the first button on the
        /// row 2, a button of 220 x 30 every 34): Myriad Races goes on under its 3 buttons, the same size.</summary>
        public const int SECT_COL = 5, SECT_ROW = 2, TAOIST_SECT_BUTTONS = 3;
        public const float SECT_W = 220f, SECT_H = 30f, SECT_GAP = 4f;

        /// <summary>The centre of the n-th item of Myriad Races in the column of the sect buttons (0: the line of the races).</summary>
        public static UnityEngine.Vector2 SectSlot(UICustomBase ui, int n) =>
            new UnityEngine.Vector2(ui.Columns[ui.FirstCol + SECT_COL], ui.Rows[ui.FirstRow + SECT_ROW] - (TAOIST_SECT_BUTTONS + n) * (SECT_H + SECT_GAP));

        /// <summary>The sect window of the player's own sect: its make-up and tension, and (master) the button to close / open it.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.School.uiName) return;
            var uiSchool = g.ui.GetUI<UISchool>(UIType.School);
            var p = g.world?.playerUnit;
            var mine = SchoolOf(p);
            if (uiSchool == null || mine == null || uiSchool.school?.schoolNameID != mine.schoolNameID) return;
            var ui = new UICover<UISchool>(uiSchool);
            {
                // under the column of Taoist's sect buttons at the top left (its 3: exchange or tax, policies, vassals)
                var line = ui.AddText(SectSlot(ui, 0).x, SectSlot(ui, 0).y, SectLine(mine.schoolNameID)).Format(UnityEngine.Color.black, 15, UnityEngine.FontStyle.Bold)
                    .Align(UnityEngine.TextAnchor.MiddleLeft);
                // the left edge of the line on the one of the buttons, the line running on to the right
                line.Item.rectTransform.sizeDelta = new UnityEngine.Vector2(SECT_W, SECT_H);
                var n = 1;
                // a duel with a member of a race hostile to the player's (RaceSocietyEvent.Duel)
                if (Phase == DuelPhase.None && Rivals(Sects().TryGetValue(mine.schoolNameID, out var ms) ? ms : new List<WorldUnitBase>()).Count > 0)
                {
                    ui.AddButton(SectSlot(ui, n).x, SectSlot(ui, n).y, () =>
                    {
                        g.ui.CloseUI(UIType.School);
                        ChooseRival();
                    }, GameTool.LS("mr_duel_challenge_btn")).Size(SECT_W, SECT_H);
                    n++;
                }
                if (PostOf(p) == SchoolPostType.SchoolMain)
                {
                    var closed = ClosedRace(mine.schoolNameID) != null;
                    ui.AddButton(SectSlot(ui, n).x, SectSlot(ui, n).y, () =>
                    {
                        SetPlayerSectClosed(!closed);
                        g.ui.CloseUI(UIType.School);
                    }, closed ? GameTool.LS("mr_soc_open_btn") : LocalTextHelper.LSF("mr_soc_close_btn", RaceEvent.RaceName(RaceEvent.GetRaceId(p)))).Size(SECT_W, SECT_H);
                }
            }
            ui.UpdateUI();
        }

        /// <summary>The line of the sect window: the races of the members, closed or not, the tension.</summary>
        public static string SectLine(string schoolId)
        {
            Sects().TryGetValue(schoolId, out var members);
            members = members ?? new List<WorldUnitBase>();
            var makeUp = string.Join(", ", members.GroupBy(RaceEvent.GetRaceId).OrderByDescending(x => x.Count()).Select(x => $"{RaceEvent.RaceName(x.Key)} {x.Count()}"));
            var race = ClosedRace(schoolId);
            var tension = Instance != null && Instance.Tension.TryGetValue(schoolId, out var t) ? (int)t : 0;
            return LocalTextHelper.LSF("mr_soc_line", makeUp, race == null ? GameTool.LS("mr_soc_open") : LocalTextHelper.LSF("mr_soc_closed_to", RaceEvent.RaceName(race)), tension);
        }
    }
}
