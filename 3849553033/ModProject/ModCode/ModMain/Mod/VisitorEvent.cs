using MOD_tzPClH.Const;
using MOD_tzPClH.Helper;
using MOD_tzPClH.Object;
using ModLib.Attributes;
using ModLib.Helper;
using ModLib.Mod;
using ModLib.Object;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using EGameTypeData;
using UnityEngine;

namespace MOD_tzPClH.Mod
{
    /// <summary>
    /// The visitors: Verified characters of other players as NPCs of this world (docs/MyriadRaces/11-Visitors.md), off until
    /// the player turns them on in the Connect window. Once a game year the living visitors are brought up to date from the
    /// website, then new ones come, all with the stats of an NPC of their realm in this world (WorldVisitors).
    /// The end of the turn never waits: OnMonthly only starts a job, whose steps go on while the map is quiet:
    /// the website (background), the stats of the NPCs read a slice a tick (main thread), the averages and the plans
    /// (background), one visitor a tick made or changed (main thread, VisitorBuilder).
    /// </summary>
    [Cache(ModConst.VISITOR_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class VisitorEvent : ModEvent
    {
        public static VisitorEvent Instance { get; set; }

        /// <summary>Where the website gives the visitors.</summary>
        public const string PATH = "tol/v1/visitors";

        /// <summary>The player lets visitors come into this save.</summary>
        public bool Enabled { get; set; }
        /// <summary>The living visitors: unit id -> who it is.</summary>
        public Dictionary<string, WorldVisitors.Visitor> Living { get; set; } = new Dictionary<string, WorldVisitors.Visitor>();
        /// <summary>The characters that came once into this save, the dead ones too: they do not come again.</summary>
        public List<string> Seen { get; set; } = new List<string>();
        /// <summary>The last game year done (-1: none).</summary>
        public int DoneYear { get; set; } = -1;
        /// <summary>The visitors that came in ArrivalYear.</summary>
        public int Arrivals { get; set; }
        public int ArrivalYear { get; set; } = -1;

        [JsonIgnore] public static WorldVisitors.Configs Conf { get; private set; } = new WorldVisitors.Configs();

        /// <summary>The website is not asked by itself (the tests: they run their own job).</summary>
        [JsonIgnore] public static bool NoAuto { get; set; }

        private enum Step { Asking, Read, Reading, Planning, Apply }

        /// <summary>The work of a year. The background threads only touch the job, never the game nor this event.</summary>
        private class Job
        {
            public int Year;
            public volatile Step Step;
            public Dictionary<string, string> Mods;
            public string OwnId, OwnUser;
            public int Room;                                  // new visitors that may come
            public List<string> Seen;
            public bool Asked;                                // the website was asked (false: too soon, nothing changed)
            public List<WorldVisitors.Item> Updates, News;    // null: no answer
            public WorldUnitBase[] Units;
            public int Next;
            public List<WorldVisitors.Sample> Samples = new List<WorldVisitors.Sample>();
            public Dictionary<string, WorldVisitors.Visitor> Visitors = new Dictionary<string, WorldVisitors.Visitor>();   // copies
            public Dictionary<string, WorldVisitors.Sample> Realms = new Dictionary<string, WorldVisitors.Sample>();
            public List<string> Roots;
            public Queue<WorldVisitors.Plan> Plans = new Queue<WorldVisitors.Plan>();
        }

        private Job _job;
        private static DateTime _askedAt = DateTime.MinValue;

        /// <summary>A year is being worked on.</summary>
        [JsonIgnore] public bool Busy => _job != null;

        /// <summary>The longest time a visitor took to be made or changed in this session (ms).</summary>
        [JsonIgnore] public static double SlowestMs { get; private set; }

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            Conf = ConfHelper.ReadConfJson(modId, WorldVisitors.Configs.FILE, new WorldVisitors.Configs()) ?? new WorldVisitors.Configs();
        }

        /// <summary>The visitor a unit is (null: an NPC of this world).</summary>
        public static WorldVisitors.Visitor Of(string unitId) =>
            unitId != null && Instance != null && Instance.Living.TryGetValue(unitId, out var v) ? v : null;

        /// <summary>The versions of the mods loaded in this game.</summary>
        public static Dictionary<string, string> ModVersions() =>
            WebsiteEvent.LoadedMods().GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First().Version);

        /// <summary>Turns the visitors on or off in this save. On: this year is worked on at once.</summary>
        public void Set(bool on)
        {
            Enabled = on;
            if (!on) { _job = null; return; }
            DoneYear = -1;
            if (!NoAuto) Start();
        }

        public override void OnMonthly()
        {
            base.OnMonthly();
            try { if (!NoAuto && Enabled && GameHelper.GetGameYear() > DoneYear) Start(); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>Starts the work of this year (nothing when it runs already, or without the mods needed).</summary>
        public void Start()
        {
            if (!Enabled || _job != null) return;
            foreach (var id in Living.Keys.ToList())
            {
                var w = g.world.unit.GetUnit(id);
                if (w == null || w.isDie) Living.Remove(id);
            }
            var mods = ModVersions();
            var year = GameHelper.GetGameYear();
            if (WorldVisitors.Missing(mods).Count > 0 || !FouruWebsite.Account.IsOpen) { DoneYear = year; return; }
            if (ArrivalYear != year) { ArrivalYear = year; Arrivals = 0; }
            var job = NewJob(year, mods);
            job.Asked = (DateTime.UtcNow - _askedAt).TotalMinutes >= Conf.MinMinutes;
            if (!job.Asked)
            {
                // game years pass faster than the website may be asked: the visitors only follow the averages
                if (Living.Count == 0) { DoneYear = year; return; }
                job.Step = Step.Read;
                _job = job;
                return;
            }
            _askedAt = DateTime.UtcNow;
            var url = FouruWebsite.Account.BaseUrl() + "/" + PATH + "?" + string.Join("&", WorldVisitors.MODS.Select(x => x.Value + "=" + Uri.EscapeDataString(mods[x.Key])));
            var client = FouruWebsite.Account.ClientHeader;
            var ids = job.Visitors.Values.Select(x => x.Id).ToList();
            // the last ones: a long list would not fit in an address, the others are left out by Pick
            var not = Seen.Skip(Math.Max(0, Seen.Count - 50)).ToList();
            if (job.OwnId != null) not.Add(job.OwnId);
            _job = job;
            Task.Run(() =>
            {
                try
                {
                    if (ids.Count > 0) job.Updates = WorldVisitors.Parse(PolicyHelper.Get(url + "&ids=" + string.Join(",", ids), client));
                    if (job.Room > 0) job.News = WorldVisitors.Parse(PolicyHelper.Get(url + (not.Count > 0 ? "&not=" + string.Join(",", not) : string.Empty), client));
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: the website did not answer: {ex.Message}"); }
                job.Step = Step.Read;
            });
        }

        /// <summary>The work of this year with characters already here instead of the website (the tests).</summary>
        public void StartWith(List<WorldVisitors.Item> updates, List<WorldVisitors.Item> news)
        {
            var year = GameHelper.GetGameYear();
            if (ArrivalYear != year) { ArrivalYear = year; Arrivals = 0; }
            var job = NewJob(year, ModVersions());
            job.Asked = true;
            job.Updates = updates;
            job.News = news;
            job.Step = Step.Read;
            _job = job;
        }

        private Job NewJob(int year, Dictionary<string, string> mods) => new Job
        {
            Year = year,
            Mods = mods,
            OwnId = WebsiteEvent.Instance?.WebsiteId,
            OwnUser = WebsiteEvent.LinkedUser,
            Room = Math.Max(0, Math.Min(Conf.PerYear - Arrivals, Conf.MaxLiving - Living.Count)),
            Seen = Seen.ToList(),
            Visitors = Living.ToDictionary(x => x.Key, x => JsonConvert.DeserializeObject<WorldVisitors.Visitor>(JsonConvert.SerializeObject(x.Value))),
            Roots = VisitorBuilder.RootKeys.ToList(),
        };

        /// <summary>The info of a visitor says whose character it is.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.NPCInfo.uiName || Living.Count == 0) return;
            var info = g.ui.GetUI<UINPCInfo>(e.ui.uiType);
            var v = Of(info?.unit?.GetUnitId());
            if (v == null) return;
            var cover = new UICover<UINPCInfo>(info);
            InfoText = cover.AddText(0f, cover.MinHeight - 24f, LocalTextHelper.LSF("mr_vis_info", v.Owner)).Format(new Color(1f, 0.85f, 0.5f), 17).Align(TextAnchor.MiddleCenter);
        }

        /// <summary>The line of the last info window of a visitor (tests).</summary>
        [JsonIgnore] public static UIItemBase InfoText { get; private set; }

        // ------------------------------------------------------------------ the steps, while the map is quiet

        [ErrorIgnore]
        public override void OnTimeUpdate100ms()
        {
            base.OnTimeUpdate100ms();
            var job = _job;
            if (job == null || job.Step == Step.Asking || job.Step == Step.Planning) return;
            if (!GameHelper.IsMapIdle(() => GameHelper.IsWorldRunning() || GameHelper.IsSaveInProgress)) return;
            try
            {
                if (job.Step == Step.Read) Begin(job);
                else if (job.Step == Step.Reading) ReadSlice(job);
                else ApplyOne(job);
            }
            catch (Exception ex)
            {
                DebugHelper.WriteLine(ex);
                End(job);
            }
        }

        private void End(Job job)
        {
            DoneYear = job.Year;
            if (ReferenceEquals(_job, job)) _job = null;
        }

        private void Begin(Job job)
        {
            // no answer (or nobody): nothing to do this year, the visitors go on as any NPC
            if (job.Asked && (job.Updates == null || job.Updates.Count == 0) && (job.News == null || job.News.Count == 0)) { End(job); return; }
            job.Units = g.world.unit.GetUnits().ToArray();
            job.Step = Step.Reading;
        }

        //the base stats of some NPCs, a few milliseconds a tick
        private void ReadSlice(Job job)
        {
            var clock = Stopwatch.StartNew();
            while (job.Next < job.Units.Length && clock.Elapsed.TotalMilliseconds < Conf.SliceMs)
            {
                var u = job.Units[job.Next++];
                if (u == null || u.isDie || u.IsPlayer()) continue;
                var id = u.GetUnitId();
                if (id == null) continue;
                var s = VisitorBuilder.SampleOf(u);
                // the visitors are not in the averages: they would push their own up every year
                if (job.Visitors.ContainsKey(id)) job.Realms[id] = s;
                else if (!Living.ContainsKey(id)) job.Samples.Add(s);
            }
            if (job.Next < job.Units.Length) return;
            job.Units = null;
            job.Step = Step.Planning;
            var conf = Conf;
            Task.Run(() =>
            {
                try { MakePlans(job, conf); }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: no plan: {ex.Message}"); job.Plans.Clear(); }
                job.Step = Step.Apply;
            });
        }

        //background: what each visitor becomes
        private static void MakePlans(Job job, WorldVisitors.Configs conf)
        {
            var rnd = new System.Random();
            var world = WorldVisitors.Averages.Of(job.Samples, conf);
            void Add(string unitId, WorldVisitors.Visitor v, WorldVisitors.Item item, int grade, int phase)
            {
                // a character above the world: held at its highest realm
                if (grade > world.MaxGrade) { grade = world.MaxGrade; phase = 1; }
                if (item != null)
                {
                    v.Owner = item.Owner;
                    v.Name = item.Name;
                    v.SyncedAt = item.SyncedAt;
                    v.Roots = WorldVisitors.RootsOf(item.State, job.Roots);
                }
                var stats = WorldVisitors.Stats(v, world.At(grade, phase), conf, rnd);
                if (stats.Count > 0) job.Plans.Enqueue(new WorldVisitors.Plan { UnitId = unitId, Visitor = v, Item = item, Grade = grade, Phase = phase, Stats = stats });
            }
            foreach (var kv in job.Visitors)
            {
                if (!job.Realms.TryGetValue(kv.Key, out var now)) continue;
                var item = job.Updates?.FirstOrDefault(x => x.Id == kv.Value.Id);
                // not given by the website any more (switched off, deleted), or in newer mods: an NPC as any other
                if (job.Asked && (item == null || !WorldVisitors.Fits(job.Mods, item.Mods))) continue;
                if (item != null && item.SyncedAt == kv.Value.SyncedAt) item = null;
                Add(kv.Key, kv.Value, item, item?.Grade ?? now.Grade, item?.Phase ?? now.Phase);
            }
            foreach (var item in WorldVisitors.Pick(job.News, job.Mods, job.Seen, job.OwnId, job.OwnUser, world.MaxGrade, job.Room))
                Add(null, new WorldVisitors.Visitor { Id = item.Id }, item, item.Grade, item.Phase);
        }

        //one visitor made or changed, whole
        private void ApplyOne(Job job)
        {
            if (job.Plans.Count == 0) { End(job); return; }
            var plan = job.Plans.Dequeue();
            var clock = Stopwatch.StartNew();
            if (plan.UnitId == null)
            {
                var u = VisitorBuilder.Create(plan);
                if (u != null)
                {
                    Living[u.GetUnitId()] = plan.Visitor;
                    Seen.Add(plan.Visitor.Id);
                    Arrivals++;
                    UITipItem.AddTip(LocalTextHelper.LSF("mr_vis_arrived", plan.Visitor.Name, plan.Visitor.Owner));
                }
            }
            else
            {
                var u = g.world.unit.GetUnit(plan.UnitId);
                if (u != null && !u.isDie && Living.ContainsKey(plan.UnitId))
                {
                    VisitorBuilder.Apply(u, plan);
                    Living[plan.UnitId] = plan.Visitor;
                }
            }
            var ms = clock.Elapsed.TotalMilliseconds;
            SlowestMs = Math.Max(SlowestMs, ms);
            DebugHelper.WriteLine($"MyriadRaces-Visitors: {plan.Visitor.Id} {(plan.UnitId == null ? "came" : plan.Item == null ? "follows the averages" : "brought up to date")}, realm {plan.Grade}.{plan.Phase} ({ms:0} ms)");
        }
    }
}
