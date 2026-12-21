using ModLib.AutoTest;
using ModLib.Enum;
using ModLib.Helper;
using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using static ModLib.AutoTest.AutoTestHelper;

namespace MOD_tzPClH.AutoTest.Scenarios.Unit
{
    /// <summary>
    /// TG-12 (RaceBloodlineEvent, RaceFortuneEvent): how each race grows. The bloodline of the player rises to an awakening
    /// (its share of the race's strengths) and a trait of its race, essences of monsters and bosses, an essence of another race dropped by a kill and devoured (foreign blood,
    /// impurity, its tiers), an essence of the own race, the backlash of the impurity and its cleansing, the fortune of the
    /// races and what its tier gives, an inheritance of an elder, the character code (bloodline, fortune, achievements, arts),
    /// the faction of the website, the Bloodline button and window. The state of the player is put back at the end.
    /// </summary>
    public class TG12_Bloodlines : IScenarioDefinition
    {
        /// <summary>Scenario id (see 3849553033/tests/scenarios.json).</summary>
        public string Id => "TG-12";

        private static RaceBloodline Conf => RaceBloodlineEvent.Conf;
        private static string Mine => RaceEvent.GetRaceId(Player);
        /// <summary>Another race than the player's (the first one).</summary>
        private static string Other => RaceEvent.Conf.Races.Select(r => r.Id).FirstOrDefault(r => r != Mine);
        private static string Me => Player.GetUnitId();

        /// <summary>Builds the scenario and its steps.</summary>
        public Scenario Create()
        {
            return new Scenario { Id = "TG-12", Feature = "RaceBloodlineEvent", Title = "Bloodlines: awakening, traits, devouring essences, monster essences, impurity, race fortune, inheritance, code, window" }
                .Step("state before", c =>
                {
                    var ev = RaceBloodlineEvent.Instance;
                    if (!c.Assert(ev != null && RaceFortuneEvent.Instance != null && RaceEvent.Instance != null, "the events are loaded")) return;
                    // the test save may have no race yet (no choice window in an autotest): one for the test, taken back at the end
                    c.Bag["noRace"] = Mine == null;
                    if (Mine == null) RaceEvent.SetRace(Player, RaceEvent.Conf.Races[0].Id);
                    if (!c.Assert(Mine != null, "the player has a race")) return;
                    c.Bag["blood"] = JsonConvert.SerializeObject(RaceBloodlineEvent.Of(Me));
                    c.Bag["inherited"] = ev.Inherited;
                    c.Bag["elders"] = ev.ElderMet.ToList();
                    c.Bag["fortune"] = JsonConvert.SerializeObject(RaceFortuneEvent.Instance.Fortune);
                    c.Bag["cohesion"] = JsonConvert.SerializeObject(RaceFortuneEvent.Instance.Cohesion);
                    c.Bag["money"] = Player.GetUnitMoney();
                    c.Bag["health"] = Player.GetProperty<int>(UnitPropertyEnum.Health);
                    c.Bag["bag"] = Conf.EssenceItems.ToDictionary(x => x.Key, x => Player.GetUnitPropCount(x.Value));
                    c.Bag["faction"] = JsonConvert.SerializeObject(WebsiteEvent.Instance?.Faction);
                    var ach = AchievementHelper.All().Where(x => x.ModId == RaceAchievements.MOD).ToList();
                    c.Bag["unlocked"] = ach.Where(x => AchievementHelper.IsUnlocked(x.Id)).Select(x => x.Id).ToList();
                    c.Info($"{Mine}, bloodline level {RaceBloodlineEvent.LevelOf(Me)} ({RaceBloodlineEvent.Of(Me)?.Points ?? 0} points), fortune tier {RaceFortuneEvent.TierOf(Mine)}");
                    // a clean bloodline for the test
                    ev.Blood[Me] = new BloodState { Grade = Player.GetGradeLvl() };
                    RaceEvent.Reapply(Player);
                })
                .Step("an awakening", c =>
                {
                    var race = RaceEvent.Conf.Get(Mine);
                    var stat = race?.TaoistStats?.Keys.FirstOrDefault();
                    var before = stat == null ? 0d : RaceEvent.TaoistStatOf(Me, stat);
                    var lv = RaceBloodlineEvent.AddPoints(Player, Conf.LevelPoints[3], "test");
                    c.AssertEqual(3, lv, "the points of level 3: level 3");
                    c.Assert(RaceBloodlineEvent.LastEvents.Any(x => x.Contains("3")), "the awakening told");
                    c.AssertEqual(1d + 3 * Conf.StatPerLevel, RaceBloodlineEvent.OwnScale(Me), "x the strengths of the race");
                    if (stat != null)
                    {
                        var after = RaceEvent.TaoistStatOf(Me, stat);
                        c.Assert(after >= before, $"{stat} of the race grows with the bloodline ({before:0.##} -> {after:0.##})");
                    }
                    c.Assert(RaceAchievementEvent.Met("bl_awaken"), "bl_awaken met");
                    c.Assert(!RaceAchievementEvent.Met("bl_six"), "bl_six not yet");
                })
                .Step("a trait of the bloodline", c =>
                {
                    var traits = Conf.TraitsOf(Mine);
                    var open = RaceBloodlineEvent.TraitsOf(Me);
                    c.AssertEqual(traits.Count(t => t.Level <= 3), open.Count, "the traits up to level 3 open");
                    if (open.Count > 0)
                        c.Assert(RaceBloodlineEvent.LastEvents.Any(x => x.Contains(GameTool.LS(RaceBloodline.TraitKey(open[0].Id)))), "the trait opened told");
                    // the special stat of a trait: on top of the race's
                    var trait = traits.FirstOrDefault(t => t.TaoistStats != null && t.TaoistStats.Count > 0);
                    if (trait == null) { c.Info($"no trait of {Mine} with a special stat"); return; }
                    var stat = trait.TaoistStats.Keys.First();
                    var s = RaceBloodlineEvent.Of(Me);
                    var points = s.Points;
                    s.Points = trait.Level <= 1 ? 0 : Conf.LevelPoints[trait.Level - 1];
                    RaceEvent.Reapply(Player);
                    var without = RaceEvent.TaoistStatOf(Me, stat);
                    s.Points = Conf.LevelPoints[trait.Level];
                    RaceEvent.Reapply(Player);
                    var with = RaceEvent.TaoistStatOf(Me, stat);
                    // a stat from the base of the unit may stay 0 (no base yet): only a flat one must grow
                    if (trait.TaoistStats[stat].Flat > 0d) c.Assert(with > without, $"{trait.Id}: {stat} {without:0.##} -> {with:0.##}");
                    else c.Assert(with >= without, $"{trait.Id}: {stat} {without:0.##} -> {with:0.##}");
                    c.Info(RaceBloodlineEvent.WindowText(Player).Split('\n')[1]);
                    s.Points = points;
                    RaceEvent.Reapply(Player);
                })
                .Step("essences of monsters and bosses", c =>
                {
                    var race = Conf.MonsterRaceOf(0, 0);
                    if (!c.Assert(race != null && Conf.EssenceItems.ContainsKey(race), $"the race of the monsters: {race}")) return;
                    var item = Conf.EssenceItems[race];
                    var had = Player.GetUnitPropCount(item);
                    c.AssertEqual(0, RaceBloodlineEvent.MonsterDrop(Player, "Common", 3, 0, 0, 0.999), "a draw above the chance: nothing");
                    c.AssertEqual(0, RaceBloodlineEvent.MonsterDrop(Player, "NPC", 3, 0, 0, 0d), "a human-like monster: nothing");
                    c.AssertEqual(1, RaceBloodlineEvent.MonsterDrop(Player, "Elite", 3, 0, 0, 0d), "an elite monster: one");
                    var n = RaceBloodlineEvent.MonsterDrop(Player, RaceBloodline.BOSS, 8, 0, 0, 0d);
                    c.AssertEqual(Conf.BossCount + 8 / Conf.DropCountGrades, n, "a boss of realm 8: more");
                    c.AssertEqual(had + 1 + n, Player.GetUnitPropCount(item), "in the bag");
                })
                .Step("an essence dropped and devoured", c =>
                {
                    if (!c.Assert(Other != null, "another race")) return;
                    var item = Conf.EssenceItems[Other];
                    var had = Player.GetUnitPropCount(item);
                    c.AssertEqual(0, RaceBloodlineEvent.Drop(Player, Other, 4, 0.999), "a draw above the chance: nothing");
                    var n = RaceBloodlineEvent.Drop(Player, Other, 8, 0d);
                    c.AssertEqual(1 + 8 / Conf.DropCountGrades, n, "a kill of realm 8: essences by the realm");
                    c.AssertEqual(had + n, Player.GetUnitPropCount(item), "in the bag");
                    var rel = RaceEvent.RelationOf(Mine, Other);
                    c.Assert(RaceBloodlineEvent.Devour(Player, Other), "devoured from the bag");
                    c.AssertEqual(had + n - 1, Player.GetUnitPropCount(item), "one essence used");
                    var s = RaceBloodlineEvent.Of(Me);
                    c.Assert(s.Foreign.TryGetValue(Other, out var f) && f > 0f, $"foreign blood of {Other}: {f:0.#}");
                    c.Assert(s.Impurity > 0f, $"impurity {s.Impurity:0.#}");
                    c.Assert(RaceEvent.RelationOf(Mine, Other) <= rel, "the relation of the two races not higher");
                    c.Assert(AchievementHelper.IsUnlocked(RaceAchievements.FullId("bl_devour")), "bl_devour achieved");
                    // the highest tier: half the strengths of that race
                    s.Foreign[Other] = Conf.ForeignTiers.Last();
                    RaceEvent.Reapply(Player);
                    c.AssertEqual((double)Conf.ForeignShares.Last(), RaceBloodlineEvent.ForeignShares(Me).FirstOrDefault(x => x.Key == Other).Value, "tier 3: its share");
                    c.Assert(RaceAchievementEvent.Met("bl_foreign"), "bl_foreign met");
                    c.Bag["impurity"] = s.Impurity;
                })
                .Step("an essence of the own race", c =>
                {
                    var before = RaceBloodlineEvent.Of(Me).Points;
                    var imp = RaceBloodlineEvent.Of(Me).Impurity;
                    Player.AddUnitProp(Conf.EssenceItems[Mine], 1);
                    c.Assert(RaceBloodlineEvent.Devour(Player, Mine), "devoured");
                    c.AssertEqual(before + Conf.SameRacePoints, RaceBloodlineEvent.Of(Me).Points, "points of the bloodline (purity)");
                    c.AssertEqual(imp, RaceBloodlineEvent.Of(Me).Impurity, "no impurity");
                })
                .Step("backlash and cleansing", c =>
                {
                    var s = RaceBloodlineEvent.Of(Me);
                    s.Impurity = Conf.ImpurityMax;
                    var health = Player.GetProperty<int>(UnitPropertyEnum.Health);
                    var lost = RaceBloodlineEvent.Impurity(Player);
                    c.Assert(lost > 0 || health <= 1, $"the backlash: {lost} health lost");
                    c.AssertEqual(Conf.ImpurityMax - Conf.ImpurityDecay, s.Impurity, "the impurity fades a little");
                    Player.AddUnitMoney(Conf.CleanseCost(Player.GetGradeLvl()));
                    var imp = s.Impurity;
                    c.Assert(RaceBloodlineEvent.Cleanse(Player), "cleansed for spirit stones");
                    c.AssertEqual(System.Math.Max(0f, imp - Conf.CleanseAmount), s.Impurity, "less impurity");
                })
                .Step("the fortune of the races", c =>
                {
                    var fe = RaceFortuneEvent.Instance;
                    fe.Count(false);
                    c.AssertEqual(RaceEvent.Conf.Races.Count, fe.Fortune.Count, "every race has a fortune");
                    c.Info(string.Join(", ", fe.Fortune.Select(x => $"{x.Key} {x.Value:0} (tier {RaceFortuneEvent.TierOf(x.Key)})")));
                    // the cohesion scales the fortune for the tier (TG-13): none here
                    fe.Cohesion[Mine] = 0f;
                    fe.Fortune[Mine] = Conf.FortuneTiers.Last() + 1f;
                    c.AssertEqual(5, RaceFortuneEvent.TierOf(Mine), "the top tier");
                    var stat = Conf.FortuneStats.Keys.FirstOrDefault();
                    if (stat != null) c.AssertEqual(Conf.FortuneStats[stat] * 5, RaceFortuneEvent.StatOf(Mine, stat), $"{stat} of the fortune for every member");
                    c.AssertEqual(5d * Conf.FortuneIntim, RaceFortuneEvent.IntimPct(Mine), "intimacy of the fortune");
                    c.Assert(RaceAchievementEvent.Met("fortune_top"), "fortune_top met");
                })
                .Step("an inheritance", c =>
                {
                    var elder = ModMain.Store.WUnits.Where(x => x != null && !x.isDie && !x.IsPlayer() && RaceEvent.GetRaceId(x) == Mine)
                        .OrderByDescending(x => x.GetGradeLvl()).FirstOrDefault();
                    if (elder == null) { c.Info($"no NPC of {Mine}"); return; }
                    var points = RaceBloodlineEvent.Of(Me).Points;
                    var count = RaceBloodlineEvent.Instance.Inherited;
                    var arts = RaceBloodlineEvent.ArtsOf(elder).Length;
                    var copy = RaceBloodlineEvent.Inherit(elder);
                    c.AssertEqual(points + Conf.InheritPoints, RaceBloodlineEvent.Of(Me).Points, "points of the inheritance");
                    c.AssertEqual(count + 1, RaceBloodlineEvent.Instance.Inherited, "counted");
                    c.Assert(AchievementHelper.IsUnlocked(RaceAchievements.FullId("bl_inherit")), "bl_inherit achieved");
                    if (arts > 0) c.Assert(copy != null, $"a copy of one of the {arts} forged arts of {elder.GetName()}");
                    else c.Info($"{elder.GetName()} has no forged art: the points only");
                    if (copy != null) { Player.RemoveUnitProp(copy); c.Info($"copy {copy} taken back"); }
                    c.Info($"{RaceBloodlineEvent.Elders(Player).Count} elders could offer one");
                })
                .Step("the character code", c =>
                {
                    var we = WebsiteEvent.Instance;
                    if (!c.Assert(we != null, "the website event")) return;
                    var code = CharacterCode.Decode(we.MakeCode(false).Encode());
                    if (!c.Assert(code?.Bloodline != null, "the bloodline in the code")) return;
                    c.AssertEqual(RaceBloodlineEvent.LevelOf(Me), code.Bloodline.Level, "its level");
                    c.AssertEqual(3, code.Bloodline.Foreign.TryGetValue(Other, out var t) ? t : 0, "its foreign blood by tier");
                    c.Assert(code.Fortune != null && code.Fortune.Count == RaceEvent.Conf.Races.Count, "the fortune of every race");
                    c.Assert(code.Achievements.Contains("bl_devour"), "the achievements unlocked");
                    c.Info($"arts: {code.Arts.Count}; achievements: {string.Join(", ", code.Achievements)}");
                    c.Assert(we.Journal.Entries.Any(e => e.Kind == JournalEntry.BLOODLINE) || we.Journal.IsEmpty, "the awakening written in the journal");
                })
                .Step("a faction of the website", c =>
                {
                    var we = WebsiteEvent.Instance;
                    if (we == null) return;
                    var a = WebsiteAnswer.Read(200, "{\"acked\":0,\"nonce\":\"n\",\"faction\":{\"id\":\"f1\",\"name\":\"Azure Scales\",\"title\":\"Elder\",\"races\":[\"dragon\"],\"members\":12}}");
                    c.Assert(a.FactionGiven && a.Faction?.Name == "Azure Scales" && a.Faction.Title == "Elder", "the faction read from an answer");
                    we.SetFaction(a.Faction);
                    c.Assert(RaceAchievementEvent.Met("faction"), "faction met");
                    var none = WebsiteAnswer.Read(200, "{\"acked\":0,\"nonce\":\"n\",\"faction\":null}");
                    c.Assert(none.FactionGiven && none.Faction == null, "no faction told");
                })
                .Step("the character window", c => { g.ui.OpenUISafe<UIPlayerInfo>(UIType.PlayerInfo); }, 1500)
                .Step("its Bloodline button", c =>
                {
                    var btn = UIHelper.GetUICustomBase(UIType.PlayerInfo).SelectMany(x => x.Items).OfType<ModLib.Object.UIItemButton>()
                        .FirstOrDefault(x => x.Item != null && x.ButtonLabel?.text == GameTool.LS("mr_blood_btn"));
                    c.Assert(btn != null, "a Bloodline button in the character window of the player");
                    c.Snap("player-info");
                }, 1000)
                .Step("the bloodline window", c =>
                {
                    UIClickHelper.CloseAll(UIType.PlayerInfo);
                    UIClickHelper.CloseAll(UIType.DramaDialogue);
                    var text = RaceBloodlineEvent.WindowText(Player);
                    c.Assert(!text.Contains("mr_blood_"), "the window text is texts (not keys)");
                    c.Info(text.Replace("\n", " | "));
                    RaceBloodlineEvent.OpenWindow();
                }, 1500)
                .Step("window shown", c =>
                {
                    c.Assert(RaceBloodlineEvent.WindowOpen(), "the bloodline window");
                    c.Snap("bloodline");
                }, 1000)
                .Step("window closed", c => UIClickHelper.CloseAll(UIType.TextInfoLong))
                .Step("restore", c =>
                {
                    var ev = RaceBloodlineEvent.Instance;
                    var blood = JsonConvert.DeserializeObject<BloodState>((string)c.Bag["blood"] ?? "null");
                    if (blood == null) ev.Blood.Remove(Me); else ev.Blood[Me] = blood;
                    ev.Inherited = (int)c.Bag["inherited"];
                    ev.ElderMet = (List<string>)c.Bag["elders"];
                    RaceFortuneEvent.Instance.Fortune = JsonConvert.DeserializeObject<Dictionary<string, float>>((string)c.Bag["fortune"]) ?? new Dictionary<string, float>();
                    RaceFortuneEvent.Instance.Cohesion = JsonConvert.DeserializeObject<Dictionary<string, float>>((string)c.Bag["cohesion"]) ?? new Dictionary<string, float>();
                    Player.AddUnitMoney((int)c.Bag["money"] - Player.GetUnitMoney());
                    Player.SetProperty<int>(UnitPropertyEnum.Health, (int)c.Bag["health"]);
                    foreach (var kv in (Dictionary<string, int>)c.Bag["bag"])
                    {
                        var item = Conf.EssenceItems[kv.Key];
                        var now = Player.GetUnitPropCount(item);
                        if (now > kv.Value) Player.RemoveUnitProp(item, now - kv.Value);
                        else if (now < kv.Value) Player.AddUnitProp(item, kv.Value - now);
                    }
                    WebsiteEvent.Instance.Faction = JsonConvert.DeserializeObject<Faction>((string)c.Bag["faction"] ?? "null");
                    var unlocked = (List<string>)c.Bag["unlocked"];
                    foreach (var d in AchievementHelper.All().Where(x => x.ModId == RaceAchievements.MOD))
                        if (!unlocked.Contains(d.Id)) AchievementHelper.Lock(d.Id);
                    RaceEvent.Reapply(Player);
                    if (c.Bag.TryGetValue("noRace", out var nr) && (bool)nr)
                    {
                        var race = RaceEvent.GetRace(Player);
                        if (race != null && Player.GetLuck(race.Destiny) != null) Player.DelLuck(race.Destiny);
                        RaceEvent.Instance.Races.Remove(Me);
                        c.Info("the race given for the test taken back");
                    }
                    c.Info($"bloodline level {RaceBloodlineEvent.LevelOf(Me)} as before the test");
                });
        }
    }
}
