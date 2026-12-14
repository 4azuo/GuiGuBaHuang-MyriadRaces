using EBattleTypeData;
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
    /// How each race grows (docs/MyriadRaces/10-Bloodlines.md, ModConf/bloodline_configs.json):
    /// - the bloodline (血脉) of every unit: a level 0..9 from points (the realms reached, a yearly awakening by chance, rarely
    ///   an ancestral return, the essences of its own race, an inheritance); each level adds a share of the strengths of its
    ///   race (RaceEvent.RaceStatOf, ResistsOf) and a little lifespan; the levels 3, 6, 9 are awakenings (a tip, the journal of
    ///   the website, achievements);
    /// - devouring blood essence (吞噬精血): a unit of a race killed by the player leaves essences of its race (items,
    ///   blood_itemProps.json, sold as any item); devoured in the bloodline window, an essence of another race adds foreign
    ///   blood (a share of the strengths of that race by tier, never its weaknesses) and impurity; too much impurity strikes
    ///   back every month (反噬) until it fades or is cleansed; the devoured race likes the devourer's less. NPCs devour too;
    /// - inheritance (传承): an elder of the player's race may offer a copy of one of their forged arts (Dao of Creation) and
    ///   points of the bloodline.
    /// The player opens the bloodline window from their character window (a button left of the Website button).
    /// </summary>
    [Cache(ModConst.RACE_BLOODLINE_EVENT, CacheType = CacheAttribute.CType.Local, WorkOn = CacheAttribute.WType.Local)]
    public class RaceBloodlineEvent : ModEvent
    {
        public static RaceBloodlineEvent Instance { get; set; }

        /// <summary>The bloodline of every unit that has one (unit id -> its state).</summary>
        public Dictionary<string, BloodState> Blood { get; set; } = new Dictionary<string, BloodState>();

        /// <summary>The elders who offered the player an inheritance (once each).</summary>
        public List<string> ElderMet { get; set; } = new List<string>();

        /// <summary>Inheritances the player accepted.</summary>
        public int Inherited { get; set; }

        [JsonIgnore] public static RaceBloodline Conf { get; private set; } = new RaceBloodline();

        /// <summary>No inheritance offered by itself (autotest runs).</summary>
        public static bool NoElder { get; set; }

        /// <summary>What happened last (tests, logs).</summary>
        [JsonIgnore] public static List<string> LastEvents { get; } = new List<string>();

        private static readonly Random Rnd = new Random();

        public static RaceBloodline LoadConf(string modId) =>
            ConfHelper.ReadConfJson(modId, RaceBloodline.FILE, new RaceBloodline()) ?? new RaceBloodline();

        public override void OnLoadClass(bool isNew, string modId, CacheAttribute attr)
        {
            base.OnLoadClass(isNew, modId, attr);
            Conf = LoadConf(modId);
        }

        public override void OnLoadGame()
        {
            base.OnLoadGame();
            Conf = LoadConf(ModId);
        }

        /// <summary>The player: the realms reached, the impurity (fading, its backlash).</summary>
        public override void OnMonthly()
        {
            base.OnMonthly();
            try
            {
                var p = g.world?.playerUnit;
                if (p == null || p.isDie || RaceEvent.GetRaceId(p) == null) return;
                Realms(p);
                Impurity(p);
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>Every unit of a race: the realms reached, an awakening by chance; NPCs may devour an essence; the player
        /// may meet an elder of their race.</summary>
        public override void OnYearly()
        {
            base.OnYearly();
            try { Year(); }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        // ------------------------------------------------------------------ the state of a unit

        /// <summary>The bloodline of a unit (null: none yet).</summary>
        public static BloodState Of(string unitId) =>
            unitId == null || Instance == null || !Instance.Blood.TryGetValue(unitId, out var s) ? null : s;

        private static BloodState Ensure(string unitId)
        {
            if (!Instance.Blood.TryGetValue(unitId, out var s)) Instance.Blood[unitId] = s = new BloodState();
            return s;
        }

        /// <summary>The level of the bloodline of a unit (0: none).</summary>
        public static int LevelOf(string unitId) => Conf.LevelOf(Of(unitId)?.Points ?? 0);

        /// <summary>x the strengths of its own race (RaceEvent.RaceStatOf, ResistsOf).</summary>
        public static double OwnScale(string unitId) => Conf.OwnScale(LevelOf(unitId));

        /// <summary>The races of the foreign blood of a unit and the share of their strengths it has (tier 1 and up).</summary>
        public static IEnumerable<KeyValuePair<string, double>> ForeignShares(string unitId)
        {
            var s = Of(unitId);
            if (s?.Foreign == null || s.Foreign.Count == 0) yield break;
            foreach (var f in s.Foreign)
            {
                var share = Conf.ShareOf(f.Value);
                if (share > 0d) yield return new KeyValuePair<string, double>(f.Key, share);
            }
        }

        /// <summary>The lifespan (months) the bloodline of a unit gives at a realm.</summary>
        public static int LifeBonus(string unitId, int[] lifeByGrade, int grade) => Conf.LifeBonus(LevelOf(unitId), lifeByGrade, grade);

        /// <summary>The highest tier of the foreign blood of a unit (0: none).</summary>
        public static int TopTier(string unitId) => Of(unitId)?.Foreign?.Values.Select(Conf.TierOf).DefaultIfEmpty(0).Max() ?? 0;

        // ------------------------------------------------------------------ points of the bloodline

        /// <summary>Points added to the bloodline of a unit; the awakenings crossed told (the player: a tip, the journal of the
        /// website, the achievements). Public: the tests. Returns the new level.</summary>
        public static int AddPoints(WorldUnitBase w, int points, string why)
        {
            if (Instance == null || w == null || points <= 0) return LevelOf(w?.GetUnitId());
            var s = Ensure(w.GetUnitId());
            var before = s.Points;
            s.Points += points;
            var awakened = Conf.Awakened(before, s.Points);
            if (Conf.LevelOf(before) != Conf.LevelOf(s.Points))
            {
                RaceEvent.Reapply(w);
                if (w.IsPlayer())
                {
                    foreach (var lv in awakened)
                    {
                        var text = LocalTextHelper.LSF("mr_blood_awakened", RaceEvent.RaceName(RaceEvent.GetRaceId(w)), lv);
                        Note(text);
                        UITipItem.AddTip(text);
                        WebsiteEvent.Instance?.WriteBloodline(RaceEvent.GetRaceId(w), lv);
                    }
                    if (awakened.Count == 0) UITipItem.AddTip(LocalTextHelper.LSF("mr_blood_level_up", Conf.LevelOf(s.Points)));
                    AchievementHelper.CheckAll();
                }
            }
            if (VerboseLog) DebugHelper.WriteLine($"MyriadRaces-Bloodline: {w.GetUnitId()} +{points} ({why}): {s.Points} points, level {Conf.LevelOf(s.Points)}");
            return Conf.LevelOf(s.Points);
        }

        private static bool VerboseLog => ModMain.ModObj?.ModSettings?.BaseConfigs?.VerboseLog ?? false;

        /// <summary>The points of the realms a unit reached since the last ones given (the player: also the fortune of their race).</summary>
        public static void Realms(WorldUnitBase w)
        {
            if (Instance == null || w == null) return;
            var s = Ensure(w.GetUnitId());
            var grade = w.GetGradeLvl();
            if (grade <= s.Grade) return;
            // a unit first seen: the realms it already had count (without the fortune of the player)
            var first = s.Grade == 0;
            var gain = Conf.RealmGain(s.Grade, grade);
            var realms = grade - s.Grade;
            s.Grade = grade;
            AddPoints(w, gain, "realm");
            if (w.IsPlayer() && !first) RaceFortuneEvent.PlayerRealms(RaceEvent.GetRaceId(w), realms);
        }

        /// <summary>The year: the realms and the awakenings of every unit of a race, the NPCs' devours, an elder for the player.
        /// Public: the tests.</summary>
        public void Year()
        {
            LastEvents.Clear();
            if (RaceEvent.Instance == null) return;
            var awakened = 0;
            foreach (var kv in RaceEvent.Instance.Races.ToList())
            {
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w == null || w.isDie) continue;
                Realms(w);
                var gain = Conf.AwakenGain(w.GetGradeLvl(), Rnd.NextDouble(), Rnd.NextDouble());
                if (gain > 0)
                {
                    AddPoints(w, gain, gain > Conf.AwakenPoints ? "ancestral return" : "awakening");
                    awakened++;
                    if (w.IsPlayer())
                        UITipItem.AddTip(GameTool.LS(gain > Conf.AwakenPoints ? "mr_blood_ancestral" : "mr_blood_stirs"));
                }
                if (!w.IsPlayer() && w.GetGradeLvl() >= 3 && Rnd.NextDouble() < Conf.NpcDevourOf(kv.Value)) NpcDevour(w, kv.Value);
            }
            // the dead keep no bloodline (the save stays small)
            foreach (var id in Blood.Keys.ToList())
            {
                var w = g.world?.unit?.GetUnit(id);
                if (w == null || w.isDie) Blood.Remove(id);
            }
            if (awakened > 0) DebugHelper.WriteLine($"MyriadRaces-Bloodline: {awakened} awakenings this year");
            if (!NoElder) MaybeElder();
        }

        // ------------------------------------------------------------------ essences

        /// <summary>A unit of a race killed by the player in a battle that counts: maybe essences of its race in the player's bag.</summary>
        public override void OnBattleUnitDie(UnitDie e)
        {
            base.OnBattleUnitDie(e);
            try
            {
                var dead = e?.unit;
                var killer = e?.hitData?.attackUnit?.GetWorldUnit();
                if (dead == null || killer == null || !killer.IsPlayer() || !dead.IsWorldUnit() || !DungeonHelper.KillCounts(dead)) return;
                var w = dead.GetWorldUnit();
                if (w == null || w.IsPlayer()) return;
                Drop(killer, RaceEvent.GetRaceId(w), w.GetGradeLvl(), Rnd.NextDouble());
            }
            catch (Exception ex) { DebugHelper.WriteLine(ex); }
        }

        /// <summary>The essences a kill leaves in the player's bag (0: none). Public: the tests.</summary>
        public static int Drop(WorldUnitBase player, string race, int grade, double r)
        {
            if (player == null || race == null || !Conf.EssenceItems.TryGetValue(race, out var item)) return 0;
            var n = Conf.DropOf(grade, r);
            if (n <= 0) return 0;
            player.AddUnitProp(item, n);
            UITipItem.AddTip(LocalTextHelper.LSF("mr_blood_dropped", n, GameTool.LS(RaceBloodline.EssenceKey(race))));
            DebugHelper.WriteLine($"MyriadRaces-Bloodline: {n} essences of {race} dropped");
            return n;
        }

        /// <summary>The essences of each race in the player's bag.</summary>
        public static Dictionary<string, int> EssencesOf(WorldUnitBase w)
        {
            var rs = new Dictionary<string, int>();
            if (w == null) return rs;
            foreach (var kv in Conf.EssenceItems)
            {
                var n = w.GetUnitPropCount(kv.Value);
                if (n > 0) rs[kv.Key] = n;
            }
            return rs;
        }

        /// <summary>
        /// A unit devours an essence of a race (the player: one taken from the bag; false when none). Its own race: points of
        /// the bloodline (purity). Another race: foreign blood (diminishing, capped by the realm), impurity, the relation of
        /// the two races a little lower. Public: the tests.
        /// </summary>
        public static bool Devour(WorldUnitBase w, string race, bool fromBag = true)
        {
            var mine = RaceEvent.GetRaceId(w);
            if (Instance == null || w == null || mine == null || race == null || RaceEvent.Conf.Get(race) == null) return false;
            if (fromBag)
            {
                if (!Conf.EssenceItems.TryGetValue(race, out var item) || w.GetUnitPropCount(item) <= 0) return false;
                w.RemoveUnitProp(item, 1);
            }
            var s = Ensure(w.GetUnitId());
            s.Devoured++;
            if (race == mine)
            {
                AddPoints(w, Conf.SameRacePoints, "essence of its race");
                if (w.IsPlayer()) Tell(LocalTextHelper.LSF("mr_blood_devour_own", Conf.SameRacePoints));
            }
            else
            {
                var had = s.Foreign.TryGetValue(race, out var f) ? f : 0f;
                var gain = Conf.DevourGain(had, w.GetGradeLvl());
                s.Foreign[race] = had + gain;
                var impurity = Conf.ImpurityOf(mine, RaceEvent.RelationOf(mine, race));
                s.Impurity += impurity;
                RaceEvent.ChangeRelation(mine, race, Conf.DevourRelation);
                if (Conf.TierOf(had) != Conf.TierOf(had + gain)) RaceEvent.Reapply(w);
                if (w.IsPlayer())
                    Tell(LocalTextHelper.LSF("mr_blood_devour_foreign", RaceEvent.RaceName(race), gain.ToString("0.#"), Conf.TierOf(had + gain), impurity.ToString("0.#")));
            }
            if (w.IsPlayer())
            {
                RaceAchievementEvent.Unlock("bl_devour");
                AchievementHelper.CheckAll();
            }
            return true;
        }

        /// <summary>An NPC devours an essence of a race hostile to its own (the most hostile one by chance; none: nothing).</summary>
        private static void NpcDevour(WorldUnitBase w, string mine)
        {
            var hostile = RaceEvent.Conf.Races.Select(r => r.Id).Where(r => r != mine && RaceEvent.RelationOf(mine, r) < 0f).ToList();
            if (hostile.Count == 0) return;
            var race = hostile[Rnd.Next(hostile.Count)];
            if (Devour(w, race, false)) Note($"{w.GetUnitId()} ({mine}) devoured an essence of {race}");
        }

        // ------------------------------------------------------------------ impurity

        /// <summary>A month of the player: the impurity fades a little; above ImpurityMax the foreign blood strikes back.
        /// Public: the tests. Returns the health lost.</summary>
        public static int Impurity(WorldUnitBase w)
        {
            var s = Of(w?.GetUnitId());
            if (s == null || s.Impurity <= 0f) return 0;
            var lost = 0;
            if (s.Impurity >= Conf.ImpurityMax)
            {
                var max = w.GetDynProperty(UnitDynPropertyEnum.HealthMax).value;
                lost = Math.Min((int)Math.Round(max * Conf.BacklashHealth), w.GetProperty<int>(UnitPropertyEnum.Health) - 1);
                if (lost > 0) w.AddProperty<int>(UnitPropertyEnum.Health, -lost);
                if (w.IsPlayer()) UITipItem.AddTip(GameTool.LS("mr_blood_backlash"));
            }
            s.Impurity = Math.Max(0f, s.Impurity - Conf.ImpurityDecay);
            return Math.Max(0, lost);
        }

        /// <summary>The player cleanses impurity for spirit stones (false: none to cleanse or not enough stones). Public: the tests.</summary>
        public static bool Cleanse(WorldUnitBase w)
        {
            var s = Of(w?.GetUnitId());
            var cost = Conf.CleanseCost(w?.GetGradeLvl() ?? 1);
            if (s == null || s.Impurity <= 0f || w.GetUnitMoney() < cost) return false;
            w.AddUnitMoney(-cost);
            s.Impurity = Math.Max(0f, s.Impurity - Conf.CleanseAmount);
            return true;
        }

        // ------------------------------------------------------------------ inheritance

        /// <summary>The elders of a race who may offer the player an inheritance: alive, of the player's race, InheritGrades realms
        /// above or more, never met, no hatred to the player.</summary>
        public static List<WorldUnitBase> Elders(WorldUnitBase player)
        {
            var mine = RaceEvent.GetRaceId(player);
            var rs = new List<WorldUnitBase>();
            if (player == null || mine == null || Instance == null) return rs;
            foreach (var kv in RaceEvent.Instance.Races)
            {
                if (kv.Value != mine || Instance.ElderMet.Contains(kv.Key)) continue;
                var w = g.world?.unit?.GetUnit(kv.Key);
                if (w == null || w.isDie || w.IsPlayer() || w.IsSpecialNpc()) continue;
                if (w.GetGradeLvl() < player.GetGradeLvl() + Conf.InheritGrades) continue;
                if (w.data.unitData.relationData.GetIntim(player) < 0f) continue;
                rs.Add(w);
            }
            return rs;
        }

        private void MaybeElder()
        {
            var p = g.world?.playerUnit;
            if (p == null || p.isDie || Rnd.NextDouble() >= Conf.InheritChance) return;
            var elders = Elders(p);
            if (elders.Count == 0) return;
            OfferInheritance(elders[Rnd.Next(elders.Count)]);
        }

        /// <summary>The forged arts of an elder the player could be given (Dao of Creation; empty: none).</summary>
        public static string[] ArtsOf(WorldUnitBase elder) => elder == null ? new string[0] : DocBridge.ArtsOf(elder.GetUnitId());

        /// <summary>An elder of the player's race offers an inheritance once the map is idle (a drama: accept or decline).
        /// Public: the tests.</summary>
        public void OfferInheritance(WorldUnitBase elder)
        {
            if (elder == null) return;
            ElderMet.Add(elder.GetUnitId());
            var text = LocalTextHelper.LSF("mr_blood_elder", elder.GetName(), RaceEvent.RaceName(RaceEvent.GetRaceId(elder)));
            Note(text);
            ModDelayEvent.Instance.WhenMapIdle(this, () =>
            {
                if (elder.isDie) return;
                DramaHelper.OpenDrama1(text, new List<string> { GameTool.LS("mr_blood_elder_accept"), GameTool.LS("mr_blood_elder_decline") },
                    x => { if (x.id % 10 == 0) Inherit(elder); }, elder, g.world.playerUnit, 1);
            });
        }

        /// <summary>The player accepts the inheritance of an elder: points of the bloodline and a copy of one of the elder's
        /// forged arts in the bag (Dao of Creation; none: only the points). Public: the tests. Returns the soleID of the copy.</summary>
        public static string Inherit(WorldUnitBase elder)
        {
            var p = g.world?.playerUnit;
            if (Instance == null || p == null || elder == null) return null;
            Instance.Inherited++;
            AddPoints(p, Conf.InheritPoints, "inheritance");
            RaceSocietyEvent.Intim(elder, p, 10);
            string copy = null;
            var arts = ArtsOf(elder);
            if (arts.Length > 0) copy = DocBridge.GiveCopy(arts[Rnd.Next(arts.Length)], p.GetUnitId(), false);
            var name = copy == null ? null : DocBridge.BookName(copy);
            Tell(name == null
                ? LocalTextHelper.LSF("mr_blood_inherited", elder.GetName(), Conf.InheritPoints)
                : LocalTextHelper.LSF("mr_blood_inherited_art", elder.GetName(), Conf.InheritPoints, name));
            RaceAchievementEvent.Unlock("bl_inherit");
            AchievementHelper.CheckAll();
            return copy;
        }

        // ------------------------------------------------------------------ the bloodline window

        /// <summary>Place of the Bloodline button: left of the Website button of the character window (UI units).</summary>
        public const float BLOOD_BUTTON_DX = WebsiteEvent.WEBSITE_BUTTON_DX - 150f;

        /// <summary>The "Bloodline" button of the player's character window.</summary>
        public override void OnOpenUIEnd(OpenUIEnd e)
        {
            base.OnOpenUIEnd(e);
            if (e.uiType.uiName != UIType.PlayerInfo.uiName) return;
            var cover = new UICover<UIPlayerInfo>(e.ui);
            if (cover.UI?.unit == null || !cover.UI.unit.IsPlayer() || RaceEvent.GetRaceId(cover.UI.unit) == null) return;
            var close = cover.UI.btnClose;
            cover.AddButton(0, 0, () => { g.ui.CloseUI(UIType.PlayerInfo); OpenWindow(); }, GameTool.LS("mr_blood_btn")).Size(140, 32)
                .SetParentTransform(close.transform.parent).Pos(close, BLOOD_BUTTON_DX, 0);
        }

        /// <summary>The text of the bloodline window: the race, the level and its points, the foreign blood, the impurity, the
        /// fortune of the race.</summary>
        public static string WindowText(WorldUnitBase p)
        {
            var id = p.GetUnitId();
            var race = RaceEvent.GetRaceId(p);
            var s = Of(id) ?? new BloodState();
            var level = Conf.LevelOf(s.Points);
            var next = Conf.NextPoints(s.Points);
            var lines = new List<string>
            {
                LocalTextHelper.LSF("mr_blood_w_level", RaceEvent.RaceName(race), level, s.Points, next < 0 ? "-" : next.ToString(),
                    ((Conf.OwnScale(level) - 1d) * 100d).ToString("0")),
            };
            var foreign = s.Foreign.Where(x => x.Value > 0f).ToList();
            lines.Add(foreign.Count == 0 ? GameTool.LS("mr_blood_w_no_foreign")
                : LocalTextHelper.LSF("mr_blood_w_foreign", string.Join(", ", foreign.Select(f =>
                    $"{RaceEvent.RaceName(f.Key)} {f.Value:0} ({Conf.TierOf(f.Value)}, {Conf.ShareOf(f.Value) * 100d:0}%)"))));
            lines.Add(LocalTextHelper.LSF(s.Impurity >= Conf.ImpurityMax ? "mr_blood_w_impurity_high" : "mr_blood_w_impurity", s.Impurity.ToString("0"), Conf.ImpurityMax.ToString("0")));
            lines.Add(LocalTextHelper.LSF("mr_blood_w_fortune", RaceEvent.RaceName(race), RaceFortuneEvent.TierOf(race), RaceFortuneEvent.FortuneOf(race).ToString("0")));
            var faction = WebsiteEvent.Instance?.Faction;
            if (faction != null) lines.Add(LocalTextHelper.LSF("mr_blood_w_faction", faction.Name, faction.Title ?? "-"));
            return string.Join("\n", lines);
        }

        /// <summary>The bloodline window (a drama): devour an essence, cleanse the impurity, close. Public: the tests.</summary>
        public static void OpenWindow()
        {
            var p = g.world?.playerUnit;
            if (p == null || RaceEvent.GetRaceId(p) == null) return;
            var options = new List<string>();
            var actions = new List<Action>();
            if (EssencesOf(p).Count > 0) { options.Add(GameTool.LS("mr_blood_w_devour")); actions.Add(ChooseEssence); }
            var s = Of(p.GetUnitId());
            if (s != null && s.Impurity > 0f)
            {
                options.Add(LocalTextHelper.LSF("mr_blood_w_cleanse", Conf.CleanseCost(p.GetGradeLvl()), Conf.CleanseAmount.ToString("0")));
                actions.Add(() =>
                {
                    if (!Cleanse(p)) UITipItem.AddTip(GameTool.LS("mr_blood_no_stones"));
                    OpenWindow();
                });
            }
            options.Add(GameTool.LS("mr_blood_w_close"));
            actions.Add(null);
            DramaHelper.OpenDrama1(WindowText(p), options, x =>
            {
                var i = x.id % 10;
                if (i >= 0 && i < actions.Count) actions[i]?.Invoke();
            });
        }

        /// <summary>The essences in the bag to devour (one a choice), then back to the window.</summary>
        private static void ChooseEssence()
        {
            var p = g.world?.playerUnit;
            var mine = RaceEvent.GetRaceId(p);
            var list = EssencesOf(p).ToList();
            if (p == null || list.Count == 0) { OpenWindow(); return; }
            var options = list.Select(x => LocalTextHelper.LSF(x.Key == mine ? "mr_blood_w_essence_own" : "mr_blood_w_essence", GameTool.LS(RaceBloodline.EssenceKey(x.Key)), x.Value)).ToList();
            options.Add(GameTool.LS("mr_race_back"));
            DramaHelper.OpenDrama1(GameTool.LS("mr_blood_w_devour_text"), options, x =>
            {
                var i = x.id % 10;
                if (i < list.Count) Devour(p, list[i].Key);
                OpenWindow();
            });
        }

        /// <summary>The result of an action of the player: a tip (the window opens again after it).</summary>
        private static void Tell(string text)
        {
            Note(text);
            UITipItem.AddTip(text);
        }

        private static void Note(string text)
        {
            LastEvents.Add(text);
            DebugHelper.WriteLine($"MyriadRaces-Bloodline: {text}");
        }
    }
}
