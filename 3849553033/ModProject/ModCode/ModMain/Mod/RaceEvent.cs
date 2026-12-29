using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Enum;
using ModLib.Helper;
using ModLib.Mod;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The races (ModConf/races_configs.json): every unit has one, shown and applied by a destiny of the game
    /// (race_roleCreateFeature.json, its stats in race_roleEffect.json). NPCs get a random race (NpcChance) when they are
    /// first seen (every unit of an older save at its first load); the player chooses once in a window after entering the
    /// game, and the race is never changed. Every year the relations between the races are counted from the intimacies of
    /// the units of two races, weighted by their influence (realm, post in their sect, reputation).
    /// </summary>
    [Cache(ModConst.RACE_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class RaceEvent : ModEvent
    {
        public static RaceEvent Instance { get; set; }

        /// <summary>Race id of every unit seen (unit id -> race id).</summary>
        public Dictionary<string, string> Races { get; set; } = new Dictionary<string, string>();

        /// <summary>Relations of the races ("a|b" -> -100..100), counted every year (RaceConfigs.CountRelations).</summary>
        public Dictionary<string, float> Relations { get; set; } = new Dictionary<string, float>();

        /// <summary>Shifts of the relations by events of the world ("a|b" -> -100..100: the storylines of Taoist, TaoistApi 4), added
        /// to the counted relation and kept across the yearly counts.</summary>
        public Dictionary<string, float> RelationShifts { get; set; } = new Dictionary<string, float>();

        /// <summary>The web layer of the relations ("a|b" -> -200..200, docs/MyriadRaces/07-Race-Relations.md): what pulls the world
        /// towards the relations across the players' worlds (set at once for a new save, a little every game month after);
        /// added to the counted relation and its shift.</summary>
        public Dictionary<string, float> WebShifts { get; set; } = new Dictionary<string, float>();

        /// <summary>The web layer was set for this save (a new save starts at the website's relations, once).</summary>
        public bool WebStarted { get; set; }

        /// <summary>How much more the members of each race like each other than the units of the world do (race -> points of
        /// intimacy), counted with the relations: the baseline of the cohesion of the race (RaceCohesion.KinOf).</summary>
        public Dictionary<string, double> Kin { get; set; } = new Dictionary<string, double>();

        /// <summary>Game year of the last count of the relations (-1: never).</summary>
        public int RelationsYear { get; set; } = -1;

        /// <summary>Lifespan (months) the race has given every unit so far (unit id -> months; negative: taken).</summary>
        public Dictionary<string, int> LifeGiven { get; set; } = new Dictionary<string, int>();

        /// <summary>Rates of intimacy (DynInt objects of the game) that carry the handlers of the race: once each, whatever loads
        /// the world (OnLoadNewGame and OnLoadGame both come for a new save).</summary>
        [JsonIgnore] private static readonly HashSet<IntPtr> _socialHooked = new HashSet<IntPtr>();

        /// <summary>Units whose resistances to the statuses of Dao of Creation were given in this load (DocApi 2: not saved
        /// there, given again at each load).</summary>
        [JsonIgnore] private static readonly HashSet<string> _resistGiven = new HashSet<string>();

        /// <summary>races_configs.json (read at every world load).</summary>
        [JsonIgnore] public static RaceConfigs Conf { get; private set; } = new RaceConfigs();

        /// <summary>No choice window by itself (an autotest run: the scenarios open it on purpose).</summary>
        public static bool NoChoiceWindow { get; set; }

        /// <summary>The choice window is open or queued (not twice).</summary>
        [JsonIgnore] public static bool Choosing { get; private set; }

        private static readonly Random Rnd = new Random();

        /// <summary>This load is a new save (OnLoadNewGame): it starts at the website's relations.</summary>
        [JsonIgnore] private static bool _newSave;

        /// <summary>The choice window was asked for in this load (OnLoadNewGame and OnLoadGame may both come).</summary>
        private bool _asked;

        /// <summary>Reads races_configs.json of the mod (an empty config when missing or broken: no race at all).</summary>
        public static RaceConfigs LoadConf(string modId)
        {
            var conf = ConfHelper.ReadConfJson(modId, RaceConfigs.FILE, new RaceConfigs()) ?? new RaceConfigs();
            // the options of the player (S&M Configs): the chances of the NPCs, the inertia of the relations
            var opt = Options;
            foreach (var r in conf.Races)
                r.NpcChance = Math.Max(0f, opt.ChanceOf(r.Id) ?? r.NpcChance);
            if (conf.Relations != null) conf.Relations.PriorWeight = Math.Max(0f, opt.RelationWeight);
            // the policies voted on the website (docs/MyriadRaces/06-Policies.md), over the options of the player
            return PolicyHelper.Apply(modId, conf);
        }

        /// <summary>The policies in force changed during a game (PolicyEvent: a new download, an offline vote, the mode): the
        /// races read again (the new NPCs follow them; the races already given stay).</summary>
        public static void ReloadConf(string modId)
        {
            Conf = LoadConf(modId);
            _lifeByGrade = null;
        }

        /// <summary>The options of the races (mod_configs.json + the player's options).</summary>
        public static ModStts._Races Options => ModMain.ModObj?.ModSettings?.Races ?? new ModStts._Races();

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            Conf = LoadConf(modId);
            // a save loaded: the units of the world before are gone, and a DynInt of this world may reuse the address of one of them
            _socialHooked.Clear();
        }

        /// <summary>A new save: the same as a loaded one (NPCs get their races, the player is asked).</summary>
        public override void OnLoadNewGame()
        {
            base.OnLoadNewGame();
            _newSave = true;
            Prepare();
        }

        /// <summary>A save loaded: every unit without a race gets one, the player is asked when it has none.</summary>
        public override void OnLoadGame()
        {
            base.OnLoadGame();
            Prepare();
        }

        /// <summary>A world loaded: options and races read again, every unit without a race gets one, the races applied, the
        /// relations counted once, the player asked (or given a random race). Public: the autotests load it again.</summary>
        public void Prepare()
        {
            Conf = LoadConf(ModId);
            Choosing = false;
            if (Conf.Races.Count == 0) return;
            _lifeByGrade = null;
            _resistGiven.Clear();
            LifeHeld = 0;
            // the special stats of Taoist's battle pipeline: asked by Taoist when it computes them (again: replaced)
            if (TaoistBridge.RegisterStatProvider(TAOIST_SOURCE, "mr_race", TaoistStatOf))
                DebugHelper.WriteLine("MyriadRaces-Races: special stats given to Taoist (TaoistApi " + TaoistBridge.ApiVersion + ")");
            // the births of Taoist (TaoistApi 2): the gestation by the race of the mother, a grown child of a parent's race
            if (TaoistBridge.RegisterBirthProvider(TAOIST_SOURCE, BirthOf) && TaoistBridge.RegisterChildCallback(TAOIST_SOURCE, OnChildGrown))
                DebugHelper.WriteLine("MyriadRaces-Races: births by race given to Taoist");
            // the relations of the races (TaoistApi 4): read by the storylines of Taoist, moved by their endings
            if (TaoistBridge.RegisterRaceRelationProvider(TAOIST_SOURCE, TaoistRelationOf, ChangeRelation))
                DebugHelper.WriteLine("MyriadRaces-Races: race relations given to Taoist");
            // the cohesion of the races (TaoistApi 8): read by the storylines of Taoist, moved by their endings, its kills
            if (TaoistBridge.RegisterRaceCohesionProvider(TAOIST_SOURCE, RaceFortuneEvent.TaoistCohesionOf, RaceFortuneEvent.TaoistChange, RaceFortuneEvent.TaoistKilled))
                DebugHelper.WriteLine("MyriadRaces-Races: race cohesion given to Taoist");
            var n = 0;
            foreach (var w in ModMain.Store?.WUnits ?? new WorldUnitBase[0])
            {
                if (w == null) continue;
                if (!w.IsPlayer() && Ensure(w)) n++;
                ApplyRace(w);
            }
            ApplyRace(g.world?.playerUnit);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-Races: {n} units got a race ({Races.Count} known)");
            if (LifeHeld > 0) DebugHelper.WriteLine($"MyriadRaces-Races: {LifeHeld} units: the lifespan taken by their race held at {Conf.MinLifeLeft} months left");
            if (RelationsYear < 0) CountRelations();
            StartWebRelations();
            var player = g.world?.playerUnit;
            if (player != null && GetRaceId(player) == null && !Options.AskPlayer)
            {
                // no choice window (option): a random race, as an NPC
                var race = Conf.Pick(Rnd.NextDouble());
                if (race != null) { SetRace(player, race.Id); DebugHelper.WriteLine($"MyriadRaces-Races: the player got {race.Id} (no choice window)"); }
            }
            if (player != null && GetRaceId(player) == null && !NoChoiceWindow && !_asked)
            {
                _asked = true;
                // once the map is quiet (not under a loading window nor another drama: a drama opened then is lost)
                ModDelayEvent.Instance.WhenMapIdle(this, () => AskPlayer(), null, 1500);
            }
        }

        /// <summary>An NPC seen for the first time gets its race.</summary>
        public override void OnMonthlyForEachWUnit(WorldUnitBase wunit)
        {
            base.OnMonthlyForEachWUnit(wunit);
            if (wunit == null || wunit.isDie) return;
            if (!wunit.IsPlayer()) Ensure(wunit);
            ApplyRace(wunit);
        }

        /// <summary>The player too (a realm reached during the month).</summary>
        public override void OnMonthly()
        {
            base.OnMonthly();
            ApplyRace(g.world?.playerUnit);
            PullWebRelations();
        }

        /// <summary>The relations of the races, once a year.</summary>
        public override void OnYearly()
        {
            base.OnYearly();
            CountRelations();
            // the world's own relations to the website (the player chose to send this save, its account linked)
            if (WebsiteEvent.Instance?.NextStep == Object.SyncChoice.Next.Sync) RelationHelper.Report(WebsiteEvent.Instance?.SaveId, RelationsYear, ReportedRelations());
        }

        // ------------------------------------------------------------------ races of the units

        /// <summary>Race id of a unit (null: none yet).</summary>
        public static string GetRaceId(WorldUnitBase wunit)
        {
            if (wunit == null || Instance == null) return null;
            return Instance.Races.TryGetValue(wunit.GetUnitId(), out var id) ? id : null;
        }

        /// <summary>Race of a unit (null: none yet).</summary>
        public static RaceConfigs.Race GetRace(WorldUnitBase wunit) => Conf.Get(GetRaceId(wunit));

        /// <summary>Gives a race to a unit that has none (by the chances of the NPCs; a race of low cohesion less often). True
        /// when one was given.</summary>
        public static bool Ensure(WorldUnitBase wunit)
        {
            if (Instance == null || wunit == null || Conf.Races.Count == 0 || Instance.Races.ContainsKey(wunit.GetUnitId())) return false;
            var race = Conf.Pick(Rnd.NextDouble(), RaceFortuneEvent.BirthFactor);
            if (race == null) return false;
            SetRace(wunit, race.Id);
            return true;
        }

        /// <summary>Sets the race of a unit: its destiny added, the destinies of the other races removed.</summary>
        public static void SetRace(WorldUnitBase wunit, string raceId)
        {
            var race = Conf.Get(raceId);
            if (Instance == null || wunit == null || race == null) return;
            var before = GetRace(wunit);
            if (before != null && before.Id != race.Id)
            {
                foreach (var s in before.StatusResist ?? new Dictionary<string, int>())
                    DocBridge.SetStatusResist(wunit.GetUnitId(), s.Key, 0);
                _resistGiven.Remove(wunit.GetUnitId());
            }
            var changed = before?.Id != race.Id;
            foreach (var other in Conf.Races)
                if (other.Id != race.Id && wunit.GetLuck(other.Destiny) != null)
                    wunit.DelLuck(other.Destiny);
            if (wunit.GetLuck(race.Destiny) == null)
                wunit.AddLuck(race.Destiny);
            Instance.Races[wunit.GetUnitId()] = race.Id;
            ApplyRace(wunit);
            if (changed) TaoistBridge.InvalidateStats(wunit.GetUnitId());
        }

        // ------------------------------------------------------------------ special stats of Taoist

        /// <summary>Source of the special stats of the races in Taoist (TaoistApi), shown there as the text mr_race.</summary>
        public const string TAOIST_SOURCE = "MyriadRaces.race";

        /// <summary>The provider of Taoist: the special stat of the race of a unit (RaceConfigs.TaoistStats; 0: none), and for
        /// the player the one of the achievements of Myriad Races achieved and on (RaceAchievementEvent).</summary>
        public static double TaoistStatOf(string unitId, string stat) => RaceStatOf(unitId, stat) + RaceAchievementEvent.TaoistStat(unitId, stat);

        /// <summary>The special stat of Taoist the race of a unit gives: its own race x its bloodline, a share of the races of its
        /// foreign blood (RaceBloodlineEvent), the fortune of its race (RaceFortuneEvent).</summary>
        private static double RaceStatOf(string unitId, string stat)
        {
            if (Instance == null || unitId == null || !Instance.Races.TryGetValue(unitId, out var raceId)) return 0d;
            var grade = -1;
            var v = StatOf(Conf.Get(raceId)?.TaoistStats, unitId, stat, RaceBloodlineEvent.OwnScale(unitId), ref grade);
            foreach (var f in RaceBloodlineEvent.ForeignShares(unitId))
                if (f.Key != raceId) v += StatOf(Conf.Get(f.Key)?.TaoistStats, unitId, stat, f.Value, ref grade);
            // the traits of its bloodline (RaceBloodlineEvent.TraitsOf)
            foreach (var t in RaceBloodlineEvent.TraitsOf(unitId))
                v += StatOf(t.TaoistStats, unitId, stat, 1d, ref grade);
            return v * Math.Max(0f, Options.StatScale) + RaceFortuneEvent.StatOf(raceId, stat);
        }

        /// <summary>A special stat of Taoist from the rules of a race or a trait, x <paramref name="scale"/> (charges rounded
        /// down again); <paramref name="grade"/>: the realm of the unit once read (-1: not yet).</summary>
        private static double StatOf(Dictionary<string, RaceConfigs.TaoistStat> stats, string unitId, string stat, double scale, ref int grade)
        {
            if (scale <= 0d || stats == null || !stats.TryGetValue(stat, out var s) || s == null) return 0d;
            if (s.PerRealm != 0d && grade < 0)
                try { grade = g.world?.unit?.GetUnit(unitId)?.GetGradeLvl() ?? 0; } catch { grade = 0; }
            var v = RaceConfigs.TaoistValue(s, s.Base != 0d ? TaoistBridge.GetStatBase(unitId, stat) : 0d, Math.Max(0, grade)) * scale;
            return s.Floor ? Math.Floor(v) : v;
        }

        /// <summary>The resistances to the statuses of Dao of Creation of a unit: its race x its bloodline and a share of the races
        /// of its foreign blood, x the option (0..100 %).</summary>
        public static Dictionary<string, int> ResistsOf(string unitId, RaceConfigs.Race race)
        {
            var sum = new Dictionary<string, double>();
            void Add(Dictionary<string, int> resists, double scale)
            {
                foreach (var s in resists ?? new Dictionary<string, int>())
                    sum[s.Key] = (sum.TryGetValue(s.Key, out var v) ? v : 0d) + s.Value * scale;
            }
            Add(race?.StatusResist, RaceBloodlineEvent.OwnScale(unitId));
            foreach (var f in RaceBloodlineEvent.ForeignShares(unitId))
                if (f.Key != race?.Id) Add(Conf.Get(f.Key)?.StatusResist, f.Value);
            foreach (var t in RaceBloodlineEvent.TraitsOf(unitId))
                Add(t.StatusResist, 1d);
            return sum.ToDictionary(x => x.Key, x => Math.Max(0, Math.Min(100, (int)Math.Round(x.Value * Math.Max(0f, Options.ResistScale)))));
        }

        /// <summary>The race of a unit applied again at once (its bloodline changed): the resistances given again, its lifespan,
        /// its special stats computed again by Taoist.</summary>
        public static void Reapply(WorldUnitBase wunit)
        {
            if (wunit == null) return;
            _resistGiven.Remove(wunit.GetUnitId());
            ApplyRace(wunit);
            TaoistBridge.InvalidateStats(wunit.GetUnitId());
        }

        // ------------------------------------------------------------------ births of Taoist

        /// <summary>The birth provider of Taoist: the gestation of the race of the mother (RaceConfigs.BirthOf).</summary>
        public static double[] BirthOf(string fatherId, string motherId)
        {
            if (Instance == null || motherId == null || !Instance.Races.TryGetValue(motherId, out var raceId)) return null;
            return RaceConfigs.BirthOf(Conf.Get(raceId));
        }

        /// <summary>A child of Taoist's families grown up into an NPC: the race of a parent (RaceConfigs.ChildRace), else one as
        /// any NPC. The races of dead parents stay in Races; "ancestorN_..." parents have none.</summary>
        public static void OnChildGrown(string childId, string fatherId, string motherId)
        {
            try
            {
                if (Instance == null || childId == null) return;
                var child = g.world?.unit?.GetUnit(childId);
                if (child == null) return;
                string RaceOf(string id) => id != null && Instance.Races.TryGetValue(id, out var r) ? r : null;
                var race = RaceConfigs.ChildRace(RaceOf(fatherId), RaceOf(motherId), Rnd.NextDouble());
                if (race == null) { Ensure(child); return; }
                SetRace(child, race);
                DebugHelper.WriteLine($"MyriadRaces-Races: {childId} grown up, {race} as a parent");
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Races.OnChildGrown: {ex.Message}"); }
        }

        // ------------------------------------------------------------------ lifespan and social traits of the races

        private static int[] _lifeByGrade;

        /// <summary>Units whose lifespan taken by their race was held at MinLifeLeft months left (counted since the load).</summary>
        public static int LifeHeld { get; private set; }

        /// <summary>Lifespan (months) each realm gives (RoleGrade growAddLife of its first phase; index = realm 1..10).</summary>
        public static int[] LifeByGrade
        {
            get
            {
                if (_lifeByGrade != null) return _lifeByGrade;
                var rs = new int[12];
                foreach (var x in g.conf.roleGrade._allConfList.ToArray())
                    if (x != null && x.grade > 0 && x.grade < rs.Length && x.phase == 1)
                        rs[x.grade] = Math.Max(rs[x.grade], x.growAddLife);
                return _lifeByGrade = rs;
            }
        }

        /// <summary>The parts of a race that are not in its destiny: the lifespan of the realms reached (given once, the
        /// difference when the realm or the race changes) and the handlers of the rates of intimacy / hatred.</summary>
        public static void ApplyRace(WorldUnitBase wunit)
        {
            if (Instance == null || wunit == null || wunit.isDie) return;
            var race = GetRace(wunit);
            if (race == null) return;
            try
            {
                var id = wunit.GetUnitId();
                // the race's lifespan and its bloodline's (RaceBloodlineEvent)
                var grade = wunit.GetGradeLvl();
                var target = (int)Math.Round((RaceConfigs.LifeBonus(race, LifeByGrade, grade) + RaceBloodlineEvent.LifeBonus(id, LifeByGrade, grade)) * Math.Max(0f, Options.LifeScale));
                var given = Instance.LifeGiven.TryGetValue(id, out var gv) ? gv : 0;
                if (target != given)
                {
                    var delta = target - given;
                    if (delta < 0)
                    {
                        // a race that takes lifespan never ends a life at once: at most down to MinLifeLeft months left
                        var left = wunit.GetProperty<int>(UnitPropertyEnum.Life) - wunit.GetProperty<int>(UnitPropertyEnum.Age);
                        var canTake = Math.Max(0, left - Conf.MinLifeLeft);
                        if (-delta > canTake) { delta = -canTake; LifeHeld++; }
                    }
                    if (delta != 0)
                    {
                        wunit.AddProperty<int>(UnitPropertyEnum.Life, delta);
                        Instance.LifeGiven[id] = given + delta;
                    }
                }
                if (_resistGiven.Add(id))
                    foreach (var s in ResistsOf(id, race))
                        DocBridge.SetStatusResist(id, s.Key, s.Value);
                var intim = wunit.GetDynProperty(UnitDynPropertyEnum.IntimRate);
                if (_socialHooked.Add(intim.Pointer))
                {
                    intim.AddValue((DynInt.DynObjectAddHandler)(() => SocialBonus(wunit, intim, true)));
                    var hate = wunit.GetDynProperty(UnitDynPropertyEnum.HateRate);
                    hate.AddValue((DynInt.DynObjectAddHandler)(() => SocialBonus(wunit, hate, false)));
                }
            }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Races: race of {wunit.GetUnitId()}: {ex.Message}"); }
        }

        /// <summary>The race's share of the unit's own rate of intimacy / hatred (its base value).</summary>
        private static int SocialBonus(WorldUnitBase wunit, DynInt rate, bool intim)
        {
            try
            {
                var race = GetRace(wunit);
                if (race == null) return 0;
                var pct = (double)(intim ? race.IntimRate + RaceBloodlineEvent.TraitIntim(wunit.GetUnitId()) : race.HateRate) * Math.Max(0f, Options.SocialScale);
                // the player in a town: the relation of their race to the race of the town master (RaceSocietyEvent.Towns)
                if (intim && wunit.IsPlayer()) pct += RaceSocietyEvent.TownIntimPct(wunit);
                // and the achievements of Myriad Races achieved and on (RaceAchievementEvent)
                if (intim && wunit.IsPlayer()) pct += RaceAchievementEvent.IntimPct();
                // and the fortune of its race (RaceFortuneEvent)
                if (intim) pct += RaceFortuneEvent.IntimPct(race.Id);
                return pct == 0d ? 0 : (int)Math.Round(rate.baseValue * pct / 100d);
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); return 0; }
        }

        /// <summary>Name of a race in the language of the game.</summary>
        public static string RaceName(string raceId) => GameTool.LS(RaceText(raceId));

        /// <summary>Key of a text of a race: mr_race_&lt;id&gt; (name), with a suffix: _tips (its stats), _lore.</summary>
        public static string RaceText(string raceId, string suffix = "") => "mr_race_" + raceId + suffix;

        // ------------------------------------------------------------------ choice of the player

        /// <summary>Races on one page of the choice window: with "other races" when there are more, at most 9 options (the
        /// dialogues of ModLib: 1 to 9 options).</summary>
        public const int RACES_A_PAGE = 8;

        /// <summary>Pages of the choice window.</summary>
        public static int Pages => Math.Max(1, (Conf.Races.Count + RACES_A_PAGE - 1) / RACES_A_PAGE);

        /// <summary>The choice window of the player: a page of races (and "other races" to the next page), then the page of
        /// the race picked (choose / back to its page).</summary>
        public static void AskPlayer(int page = 0)
        {
            if (Conf.Races.Count == 0 || GetRaceId(g.world?.playerUnit) != null) { Choosing = false; return; }
            Choosing = true;
            page = ((page % Pages) + Pages) % Pages;
            var first = page * RACES_A_PAGE;
            var races = Conf.Races.Skip(first).Take(RACES_A_PAGE).ToList();
            var options = races.Select(x => RaceName(x.Id)).ToList();
            if (Pages > 1) options.Add(GameTool.LS("mr_race_more"));
            DramaHelper.OpenDrama1(GameTool.LS("mr_race_choose_text"), options, x =>
            {
                var i = x.id % 10;
                if (i < races.Count) ShowRace(first + i);
                else AskPlayer(page + 1);
            });
        }

        /// <summary>The page of a race in the choice window (index in Conf.Races).</summary>
        public static void ShowRace(int index)
        {
            index = Math.Max(0, Math.Min(Conf.Races.Count - 1, index));
            var race = Conf.Races[index];
            var text = LocalTextHelper.LSF("mr_race_detail", RaceName(race.Id), GameTool.LS(RaceText(race.Id, "_lore")), GameTool.LS(RaceText(race.Id, "_tips")));
            DramaHelper.OpenDrama1(text, new List<string> { LocalTextHelper.LSF("mr_race_confirm", RaceName(race.Id)), GameTool.LS("mr_race_back") },
                x =>
                {
                    if (x.id % 10 == 0) Choose(race.Id);
                    else AskPlayer(index / RACES_A_PAGE);
                });
        }

        /// <summary>The player takes a race (once).</summary>
        public static void Choose(string raceId)
        {
            var player = g.world?.playerUnit;
            if (player == null || GetRaceId(player) != null) { Choosing = false; return; }
            SetRace(player, raceId);
            Choosing = false;
            DebugHelper.WriteLine($"MyriadRaces-Races: the player chose {raceId}");
            DramaHelper.OpenDrama1(LocalTextHelper.LSF("mr_race_chosen", RaceName(raceId)), new List<string> { GameTool.LS("mr_race_ok") }, null);
        }

        // ------------------------------------------------------------------ relations of the races

        /// <summary>Post of a unit in its sect (SchoolPostType name; null without a sect).</summary>
        public static string PostOf(WorldUnitBase wunit)
        {
            var school = wunit?.data?.school;
            if (school == null) return null;
            return school.buildData.GetPostType(wunit.GetUnitId()).ToString();
        }

        /// <summary>Influence of a unit: realm, post in its sect, reputation (RaceConfigs.Influence).</summary>
        public static double InfluenceOf(WorldUnitBase wunit) =>
            Conf.Influence(wunit.GetGradeLvl(), PostOf(wunit), wunit.GetDynProperty(UnitDynPropertyEnum.Reputation).value);

        /// <summary>Counts the relations of the races from the intimacies of the living units (stored intimacy of a unit to another;
        /// the intimacies within one race make the baseline of the world, RaceConfigs.CountRelations).</summary>
        public void CountRelations()
        {
            if (Conf.Races.Count == 0) return;
            var units = new Dictionary<string, (WorldUnitBase W, string Race, double Influence)>();
            var all = (ModMain.Store?.WUnits ?? new WorldUnitBase[0]).ToList();
            var player = g.world?.playerUnit;
            if (player != null && !all.Contains(player)) all.Add(player);
            foreach (var w in all)
            {
                if (w == null || w.isDie) continue;
                var race = GetRaceId(w);
                if (race == null) continue;
                try { units[w.GetUnitId()] = (w, race, InfluenceOf(w)); }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Relations: influence of {w.GetUnitId()}: {ex.Message}"); }
            }
            var samples = new List<(string, string, double, double, double)>();
            foreach (var u in units.Values)
            {
                var d = u.W.data?.unitData?.relationData?.intimToUnit;
                if (d == null) continue;
                foreach (var kv in d)
                    if (units.TryGetValue(kv.Key, out var o))
                        samples.Add((u.Race, o.Race, kv.Value, u.Influence, o.Influence));
            }
            Relations = Conf.CountRelations(samples);
            Kin = RaceCohesion.KinOf(samples);
            RelationsYear = GameHelper.GetGameYear();
            DebugHelper.WriteLine($"MyriadRaces-Relations: year {RelationsYear}, {units.Count} units, {samples.Count} intimacies: "
                + string.Join(", ", Relations.Select(x => $"{x.Key} {x.Value}")));
        }

        /// <summary>Relation of two races (-100..100: the counted relation, the prior before the first count, plus the shift of
        /// the pair and its web layer; 100 for one race).</summary>
        public static float RelationOf(string a, string b)
        {
            if (a == b) return 100f;
            var k = RaceConfigs.PairKey(a, b);
            var web = Instance != null && Instance.WebShifts.TryGetValue(k, out var w) ? w : 0f;
            return RaceConfigs.Shifted(OwnRelationOf(k), web);
        }

        /// <summary>The world's own relation of a pair ("a|b"): counted (or prior) plus its shift, without the web layer.</summary>
        public static float OwnRelationOf(string pair)
        {
            var ids = pair.Split('|');
            if (ids.Length != 2) return 0f;
            var v = Instance != null && Instance.Relations.TryGetValue(pair, out var c) ? c : Conf.PriorOf(ids[0], ids[1]);
            return RaceConfigs.Shifted(v, Instance != null && Instance.RelationShifts.TryGetValue(pair, out var s) ? s : 0f);
        }

        /// <summary>The world's own relations, every pair (what is sent to the website).</summary>
        public static Dictionary<string, float> OwnRelations()
        {
            var rs = new Dictionary<string, float>();
            for (var i = 0; i < Conf.Races.Count; i++)
                for (var j = i + 1; j < Conf.Races.Count; j++)
                {
                    var k = RaceConfigs.PairKey(Conf.Races[i].Id, Conf.Races[j].Id);
                    rs[k] = OwnRelationOf(k);
                }
            return rs;
        }

        /// <summary>What the yearly report sends (docs/MyriadRaces/07-Race-Relations.md): the world's own relations of every
        /// pair, and the cohesion of every race under the key of the race with itself ("human|human"), -100..100.</summary>
        public static Dictionary<string, float> ReportedRelations()
        {
            var rs = OwnRelations();
            foreach (var r in Conf.Races)
                rs[RaceConfigs.PairKey(r.Id, r.Id)] = RaceFortuneEvent.CohesionOf(r.Id);
            return rs;
        }

        /// <summary>A new save starts at the relations across the players' worlds (once; none downloaded yet: the monthly pull
        /// brings it there later).</summary>
        private void StartWebRelations()
        {
            var isNew = _newSave;
            _newSave = false;
            if (!isNew || WebStarted) return;
            var targets = RelationHelper.Current(ModId).Targets(Conf.Relations?.WebMinWorlds ?? 3);
            if (targets.Count == 0) return;
            WebShifts = WorldRelations.StartShifts(targets, OwnRelationOf);
            WebStarted = true;
            DebugHelper.WriteLine($"MyriadRaces-WebRelations: new save started at the website's relations ({targets.Count} pairs)");
        }

        /// <summary>Every game month: the relations move a little towards those across the players' worlds.</summary>
        private void PullWebRelations()
        {
            RelationHelper.RefreshIfOld(ModId);
            var targets = RelationHelper.Current(ModId).Targets(Conf.Relations?.WebMinWorlds ?? 3);
            if (targets.Count == 0) return;
            var n = WorldRelations.Pull(targets, k => RaceConfigs.Shifted(OwnRelationOf(k), WebShifts.TryGetValue(k, out var w) ? w : 0f), WebShifts, Conf.Relations?.WebPullPerMonth ?? 1f);
            if (n > 0) DebugHelper.WriteLine($"MyriadRaces-WebRelations: {n} pairs pulled towards the website");
        }

        /// <summary>Moves the relation of two races by an event of the world (kept across the yearly counts; the shift of a pair
        /// stays within -100..100). Nothing for one race or an unknown race.</summary>
        public static void ChangeRelation(string a, string b, int delta)
        {
            if (Instance == null || delta == 0 || a == b || Conf.Races.All(r => r.Id != a) || Conf.Races.All(r => r.Id != b)) return;
            var k = RaceConfigs.PairKey(a, b);
            var s = RaceConfigs.Shifted(Instance.RelationShifts.TryGetValue(k, out var o) ? o : 0f, delta);
            Instance.RelationShifts[k] = s;
            DebugHelper.WriteLine($"MyriadRaces-Relations: {k} moved by {delta} (shift {s}, relation {RelationOf(a, b)})");
        }

        /// <summary>The relation of two races for Taoist (TaoistApi 4; its keys are the race ids): rounded, 0 for an unknown race.</summary>
        public static int TaoistRelationOf(string a, string b)
        {
            if (a == null || b == null || Conf.Races.All(r => r.Id != a) || Conf.Races.All(r => r.Id != b)) return 0;
            return (int)Math.Round(RelationOf(a, b));
        }
    }
}
