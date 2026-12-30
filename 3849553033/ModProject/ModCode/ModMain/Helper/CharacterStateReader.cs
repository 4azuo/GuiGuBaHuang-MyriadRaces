using MOD_tzPClH.Mod;
using MOD_tzPClH.Object;
using ModLib.Enum;
using ModLib.Helper;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MOD_tzPClH.Helper
{
    /// <summary>
    /// The state of the player's character read from the game for the website (CharacterState): spirit stones, age and
    /// lifespan, sect and post, the stats of the character window (their names: the game's own texts), the luck shown to the
    /// player (the hidden destinies left out), the equipment, the skills and the bag. Each part read on its own: one that
    /// fails is left out (logged), the others are sent.
    /// </summary>
    public static class CharacterStateReader
    {
        /// <summary>The stats of the character window: key for the website, text of the game, value, max (null: none).</summary>
        private static readonly (string Key, string Text, UnitDynPropertyEnum Value, UnitDynPropertyEnum Max)[] STATS =
        {
            ("hp", "player_tili", UnitDynPropertyEnum.Hp, UnitDynPropertyEnum.HpMax),
            ("mp", "player_lingli", UnitDynPropertyEnum.Mp, UnitDynPropertyEnum.MpMax),
            ("sp", "player_nianli", UnitDynPropertyEnum.Sp, UnitDynPropertyEnum.SpMax),
            ("health", "player_jiankang", UnitDynPropertyEnum.Health, UnitDynPropertyEnum.HealthMax),
            ("stamina", "player_jingli", UnitDynPropertyEnum.Energy, UnitDynPropertyEnum.EnergyMax),
            ("mood", "player_xinqing", UnitDynPropertyEnum.Mood, UnitDynPropertyEnum.MoodMax),
            ("attack", "player_gongji", UnitDynPropertyEnum.Attack, null),
            ("defense", "player_fangyu", UnitDynPropertyEnum.Defense, null),
            ("crit", "player_huixin", UnitDynPropertyEnum.Crit, null),
            ("crit_res", "player_huxin", UnitDynPropertyEnum.Guard, null),
            ("crit_dmg", "player_huixinbeilv", UnitDynPropertyEnum.CritValue, null),
            ("crit_dr", "player_huxinbeilv", UnitDynPropertyEnum.GuardValue, null),
            ("martial_res", "player_wumian", UnitDynPropertyEnum.PhycicalFree, null),
            ("spiritual_res", "player_momian", UnitDynPropertyEnum.MagicFree, null),
            ("agility", "player_yidongsudu", UnitDynPropertyEnum.MoveSpeed, null),
            ("travel_speed", "player_jiaoli", UnitDynPropertyEnum.FootSpeed, null),
            ("luck", "player_xingyun", UnitDynPropertyEnum.Luck, null),
            ("insight", "player_wuxing", UnitDynPropertyEnum.Talent, null),
            ("blade", "player_daofa", UnitDynPropertyEnum.BasisBlade, null),
            ("spear", "player_qiangfa", UnitDynPropertyEnum.BasisSpear, null),
            ("sword", "player_jianfa", UnitDynPropertyEnum.BasisSword, null),
            ("fist", "player_quanfa", UnitDynPropertyEnum.BasisFist, null),
            ("palm", "player_zhangfa", UnitDynPropertyEnum.BasisPalm, null),
            ("finger", "player_zhifa", UnitDynPropertyEnum.BasisFinger, null),
            ("fire", "player_huolinggen", UnitDynPropertyEnum.BasisFire, null),
            ("water", "player_shuilinggen", UnitDynPropertyEnum.BasisFroze, null),
            ("lightning", "player_leilinggen", UnitDynPropertyEnum.BasisThunder, null),
            ("wind", "player_fenglinggen", UnitDynPropertyEnum.BasisWind, null),
            ("earth", "player_tulinggen", UnitDynPropertyEnum.BasisEarth, null),
            ("wood", "player_mulinggen", UnitDynPropertyEnum.BasisWood, null),
        };

        /// <summary>The game's texts of the posts of a sect, by SchoolPostType (1 sect leader .. 6 outer disciple).</summary>
        private static readonly string[] POSTS = { null, "schoolPostName1", "schoolPostName2", "schoolPostName3", "schoolPostName4", "schoolPostName5", "schoolPostName6", "schoolPostName7" };

        /// <summary>The skills of the last state read: their id -> what draws their icon (base id, martial type, grade).</summary>
        public static Dictionary<string, (int BaseId, int Type, int Level)> LastSkillIcons { get; } = new Dictionary<string, (int, int, int)>();

        /// <summary>The state of a unit now (null: no unit).</summary>
        public static CharacterState Read(WorldUnitBase w)
        {
            if (w == null) return null;
            var s = new CharacterState();
            Part("stones", () => s.Stones = w.GetUnitMoney());
            Part("age", () =>
            {
                s.Age = w.GetProperty<int>(UnitPropertyEnum.Age) / 12;
                s.Lifespan = w.GetProperty<int>(UnitPropertyEnum.Life) / 12;
            });
            Part("looks", () => s.Look = VisitorBuilder.LookOf(w));
            Part("sect", () =>
            {
                var school = RaceSocietyEvent.SchoolOf(w);
                if (school == null) return;
                var post = (int)RaceSocietyEvent.PostOf(w);
                s.Sect = new CharacterState.SectInfo { Name = school.GetName(true), Position = post > 0 && post < POSTS.Length ? GameTool.LS(POSTS[post]) : null };
            });
            Part("stats", () =>
            {
                foreach (var st in STATS)
                {
                    var dyn = w.GetDynProperty(st.Value);
                    var dynMax = st.Max == null ? null : w.GetDynProperty(st.Max);
                    s.Stats.Add(new CharacterState.Stat { Key = st.Key, Name = GameTool.LS(st.Text), Value = dyn?.value ?? 0, Max = dynMax?.value, Base = (dynMax ?? dyn)?.baseValue });
                }
            });
            Part("luck", () =>
            {
                var pd = w.data.unitData.propertyData;
                var ids = new List<int>();
                foreach (var l in pd.bornLuck) if (l != null) ids.Add(l.id);
                foreach (var l in pd.addLuck) if (l != null) ids.Add(l.id);
                foreach (var id in ids.Distinct())
                {
                    var conf = g.conf.roleCreateFeature.GetItem(id);
                    if (conf == null || conf.conceal != 0) continue; // a hidden destiny stays hidden
                    s.Luck.Add(new CharacterState.LuckItem { Id = id.ToString(), Name = GameTool.LS(conf.name), Desc = Text(conf.tips), Grade = CharacterState.GradeOf(conf.level) });
                }
            });
            var gear = new Dictionary<string, CharacterState.GearInfo>();
            Part("gear", () => gear = CharacterState.GearInfo.Parse(TaoistBridge.GearJson(w.GetUnitId())));
            Part("equipment", () =>
            {
                // GetEquippedItems of ModLib tells the artifacts, the ring, the mount and the outfit twice: the slots read, a piece once
                foreach (var p in w.GetEquippedProps().Where(x => x?.propsItem != null).GroupBy(x => x.soleID).Select(x => x.First()).OrderBy(x => Array.IndexOf(SLOTS, SlotOf(x))))
                    s.Equipment.Add(new CharacterState.Item { Id = p.propsID.ToString(), Name = GameTool.LS(p.propsItem.name), Slot = SlotOf(p), Grade = CharacterState.GradeOf(p.propsInfoBase?.grade ?? 0), Level = p.propsInfoBase?.level, Taoist = GearOf(gear, p.soleID) });
            });
            Part("skills", () =>
            {
                LastSkillIcons.Clear();
                var ud = w.data.unitData;
                var hearts = ud.abilitys == null ? new string[0] : Enumerable.Range(0, ud.abilitys.Length).Select(i => (string)ud.abilitys[i]).ToArray();
                var single = new[] { (string)ud.skillLeft, ud.skillRight, ud.step, ud.ultimate };
                s.HeartSlots = hearts.Length;
                foreach (var kv in w.GetActionMartials())
                {
                    var data = kv.Value?.data;
                    var martial = data?.To<DataProps.MartialData>();
                    var info = martial?.martialInfo;
                    if (martial == null || info == null) continue;
                    LastSkillIcons[martial.baseID.ToString()] = (martial.baseID, (int)martial.martialType, info.grade);
                    s.Skills.Add(new CharacterState.Skill
                    {
                        Id = martial.baseID.ToString(),
                        Name = info.name,
                        Kind = CharacterState.KindOf(martial.martialType.ToString()),
                        Grade = CharacterState.GradeOf(info.grade),
                        Level = info.level,
                        Slot = SlotOf(single, hearts, kv.Key),
                        Code = DocBridge.BookCode(kv.Key),
                        Taoist = GearOf(gear, martial.data?.soleID),
                    });
                }
            });
            Part("taoist", () => s.Taoist = CharacterState.TaoistProfile.Parse(TaoistBridge.ProfileJson(w.GetUnitId())));
            // the battles are counted for the player only
            if (w.IsPlayer()) Part("battles", () => { s.Battle = BattleStatsEvent.Info(); s.Monsters = BattleStatsEvent.Instance?.Stats.MonsterList(); });
            Part("bag", () =>
            {
                foreach (var grp in w.GetUnitProps().Where(x => x?.propsItem != null).GroupBy(x => x.propsID))
                {
                    var first = grp.First();
                    s.Bag.Add(new CharacterState.BagItem { Id = grp.Key.ToString(), Name = GameTool.LS(first.propsItem.name), Count = grp.Sum(x => Math.Max(1, x.propsCount)), Grade = CharacterState.GradeOf(grp.Max(x => x.propsInfoBase?.grade ?? 0)) });
                }
            });
            return s.Bounded();
        }

        //what Taoist adds to an item or an art (null: nothing, or a Taoist without TaoistApi 10)
        private static CharacterState.GearInfo GearOf(Dictionary<string, CharacterState.GearInfo> gear, string soleId) =>
            soleId != null && gear.TryGetValue(soleId, out var x) ? x : null;

        //a part of the state read on its own: a failure leaves it out
        private static void Part(string name, Action read)
        {
            try { read(); }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Website: the {name} of the state not read: {ex.Message}"); }
        }

        //a text of the game ("" key or no text: null)
        private static string Text(string key) => string.IsNullOrEmpty(key) || key == "0" ? null : GameTool.LS(key);

        //the slot a learned martial art is equipped in: 0 for the kinds of one slot, the index of a heart-method slot; null:
        //not equipped
        internal static int? SlotOf(string[] single, string[] hearts, string soleId)
        {
            if (string.IsNullOrEmpty(soleId)) return null;
            if (single.Contains(soleId)) return 0;
            var i = Array.IndexOf(hearts, soleId);
            return i < 0 ? (int?)null : i;
        }

        //the order of the equipment on the website
        private static readonly string[] SLOTS = { "artifact", "ring", "mount", "outfit", "prop" };

        //the slot of an equipped item for the website
        private static string SlotOf(DataProps.PropsData p)
        {
            var item = p.propsItem;
            if (item.IsArtifact() != null) return "artifact";
            if (item.IsRing() != null) return "ring";
            if (item.IsMount() != null) return "mount";
            if (item.IsOutfit() != null) return "outfit";
            return "prop";
        }
    }
}
