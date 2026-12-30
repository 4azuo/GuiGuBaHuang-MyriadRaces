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
    /// The visitors in the game (docs/MyriadRaces/11-Visitors.md): the base stats of an NPC read, a visitor made or brought up
    /// to date. Main thread only: every member touches the objects of the game. The ids of the website this game does not
    /// have (an item, an art or a face of a mod) are left out.
    /// </summary>
    public static class VisitorBuilder
    {
        /// <summary>The base stats a visitor takes from the averages (saved properties of the unit: before any bonus). Not the
        /// speeds, the talent and the luck: those of the new NPC are kept.</summary>
        private static readonly (string Key, UnitPropertyEnum Prop)[] STATS =
        {
            ("hp", UnitPropertyEnum.HpMax), ("mp", UnitPropertyEnum.MpMax), ("sp", UnitPropertyEnum.SpMax),
            ("attack", UnitPropertyEnum.Attack), ("defense", UnitPropertyEnum.Defense),
            ("crit", UnitPropertyEnum.Crit), ("crit_res", UnitPropertyEnum.Guard),
            ("crit_dmg", UnitPropertyEnum.CritValue), ("crit_dr", UnitPropertyEnum.GuardValue),
            ("martial_res", UnitPropertyEnum.PhycicalFree), ("spiritual_res", UnitPropertyEnum.MagicFree),
        };

        /// <summary>The roots and masteries, under the keys of the website (CharacterStateReader).</summary>
        private static readonly (string Key, UnitPropertyEnum Prop)[] ROOTS =
        {
            ("blade", UnitPropertyEnum.BasisBlade), ("spear", UnitPropertyEnum.BasisSpear), ("sword", UnitPropertyEnum.BasisSword),
            ("fist", UnitPropertyEnum.BasisFist), ("palm", UnitPropertyEnum.BasisPalm), ("finger", UnitPropertyEnum.BasisFinger),
            ("fire", UnitPropertyEnum.BasisFire), ("water", UnitPropertyEnum.BasisFroze), ("lightning", UnitPropertyEnum.BasisThunder),
            ("wind", UnitPropertyEnum.BasisWind), ("earth", UnitPropertyEnum.BasisEarth), ("wood", UnitPropertyEnum.BasisWood),
        };

        /// <summary>The keys of the roots and masteries.</summary>
        public static IEnumerable<string> RootKeys => ROOTS.Select(x => x.Key);

        /// <summary>The base stats of a unit copied into plain numbers.</summary>
        public static WorldVisitors.Sample SampleOf(WorldUnitBase w)
        {
            var s = new WorldVisitors.Sample { Grade = w.GetGradeLvl(), Phase = w.GetPhaseLvl(), Stats = new Dictionary<string, double>() };
            foreach (var x in STATS) s.Stats[x.Key] = w.GetProperty<int>(x.Prop);
            foreach (var x in ROOTS) s.Stats[WorldVisitors.BASIS + x.Key] = w.GetProperty<int>(x.Prop);
            return s;
        }

        // ------------------------------------------------------------------ looks

        /// <summary>The looks of a unit for its code (null: not read).</summary>
        public static CharacterState.LookInfo LookOf(WorldUnitBase w)
        {
            var p = w.data.unitData.propertyData;
            var m = p.modelData;
            var b = p.battleModelData;
            if (m == null || b == null) return null;
            return new CharacterState.LookInfo
            {
                Portrait = new[]
                {
                    m.sex, m.eyebrowsOffsetY, m.eyesOffsetY, m.noseOffsetY, m.mouthOffsetY,
                    m.hat, m.hair, m.hairFront, m.head, m.eyebrows, m.eyes, m.nose, m.mouth, m.body, m.back, m.forehead, m.faceFull, m.faceLeft, m.faceRight,
                },
                Model = new[] { b.sex, b.body, b.back, b.hat, b.hair, b.head },
            };
        }

        //a part of the looks: the one given when this game has it (0: none), else the one of the new NPC
        private static int Part(int given, int own) => given == 0 || g.conf.roleDress.allConfDic.ContainsKey(given) ? given : own;

        private static void SetLook(WorldUnitBase w, CharacterState.LookInfo look)
        {
            var a = look?.Portrait;
            var c = look?.Model;
            if (a == null || c == null || a.Length != CharacterState.LookInfo.PORTRAIT || c.Length != CharacterState.LookInfo.MODEL) return;
            if (a[0] != (int)UnitSexType.Man && a[0] != (int)UnitSexType.Woman) return;
            var p = w.data.unitData.propertyData;
            var m = p.modelData.Clone();
            var b = p.battleModelData.Clone();
            // the parts of the other sex do not fit: the whole look, or none of it
            var sameSex = m.sex == a[0];
            if (!sameSex && a.Skip(5).Concat(c.Skip(1)).Any(x => x != 0 && !g.conf.roleDress.allConfDic.ContainsKey(x))) return;
            m.sex = b.sex = a[0];
            m.eyebrowsOffsetY = Offset(a[1]); m.eyesOffsetY = Offset(a[2]); m.noseOffsetY = Offset(a[3]); m.mouthOffsetY = Offset(a[4]);
            m.hat = Part(a[5], m.hat); m.hair = Part(a[6], m.hair); m.hairFront = Part(a[7], m.hairFront); m.head = Part(a[8], m.head);
            m.eyebrows = Part(a[9], m.eyebrows); m.eyes = Part(a[10], m.eyes); m.nose = Part(a[11], m.nose); m.mouth = Part(a[12], m.mouth);
            m.body = Part(a[13], m.body); m.back = Part(a[14], m.back); m.forehead = Part(a[15], m.forehead);
            m.faceFull = Part(a[16], m.faceFull); m.faceLeft = Part(a[17], m.faceLeft); m.faceRight = Part(a[18], m.faceRight);
            b.body = Part(c[1], b.body); b.back = Part(c[2], b.back); b.hat = Part(c[3], b.hat); b.hair = Part(c[4], b.hair); b.head = Part(c[5], b.head);
            p.sex = (UnitSexType)a[0];
            w.data.SetModelData(m, b);
        }

        private static int Offset(int v) => Math.Max(-100, Math.Min(100, v));

        // ------------------------------------------------------------------ a visitor

        /// <summary>
        /// A new visitor made from a plan, whole in one call. Null (and nothing left in the world) when the NPC, its realm or
        /// its stats failed; another part that fails is left out and logged.
        /// </summary>
        public static WorldUnitBase Create(WorldVisitors.Plan plan)
        {
            var units = g.world.run.npc.AddUnit(plan.Grade, 1);
            var u = units == null || units.Count == 0 ? null : units[0];
            if (u == null) return null;
            try
            {
                if (!Apply(u, plan)) throw new InvalidOperationException("realm or stats not set");
                // its age (at the arrival only), with a third of its life left at least
                var age = (plan.Item?.State?.Age ?? 0) * 12;
                if (age > 0) u.SetProperty<int>(UnitPropertyEnum.Age, Math.Max(16 * 12, Math.Min(age, u.GetProperty<int>(UnitPropertyEnum.Life) * 2 / 3)));
                return u;
            }
            catch (Exception ex)
            {
                DebugHelper.WriteLine($"MyriadRaces-Visitors: {plan.Visitor.Id} not made: {ex.Message}");
                try { g.world.unit.DelUnitSecret(u); } catch (Exception ex2) { DebugHelper.WriteLine(ex2); }
                return null;
            }
        }

        /// <summary>A visitor given its character (plan.Item) and its stats. False: its realm or its stats could not be set.</summary>
        public static bool Apply(WorldUnitBase u, WorldVisitors.Plan plan)
        {
            var item = plan.Item;
            var v = plan.Visitor;
            if (item != null)
            {
                if (!SetRealm(u, plan.Grade, plan.Phase)) return false;
                Try(v, "name", () => Il2CppWriteHelper.SetField(u.data.unitData.propertyData, "name", Il2CppWriteHelper.NewStringArray(WorldVisitors.NameParts(item.Name))));
                Try(v, "looks", () => SetLook(u, item.State.Look));
                Try(v, "race", () => { if (RaceEvent.Conf.Get(item.Race) != null && RaceEvent.GetRaceId(u) != item.Race) RaceEvent.SetRace(u, item.Race); });
                Try(v, "destinies", () => SetLucks(u, v, item.State));
            }
            if (plan.Stats == null || plan.Stats.Count == 0) return false;
            foreach (var x in STATS) if (plan.Stats.TryGetValue(x.Key, out var n)) u.SetProperty<int>(x.Prop, n);
            foreach (var x in ROOTS) if (plan.Stats.TryGetValue(WorldVisitors.BASIS + x.Key, out var n)) u.SetProperty<int>(x.Prop, n);
            // after the stats: the game asks for roots high enough to use an art
            if (item != null)
            {
                Try(v, "arts", () => SetArts(u, v, item.State));
                Try(v, "equipment", () => SetGear(u, v, item.State));
            }
            u.SetProperty<int>(UnitPropertyEnum.Hp, u.GetProperty<int>(UnitPropertyEnum.HpMax));
            u.SetProperty<int>(UnitPropertyEnum.Mp, u.GetProperty<int>(UnitPropertyEnum.MpMax));
            u.SetProperty<int>(UnitPropertyEnum.Sp, u.GetProperty<int>(UnitPropertyEnum.SpMax));
            TaoistBridge.InvalidateStats(u.GetUnitId());
            return true;
        }

        private static void Try(WorldVisitors.Visitor v, string part, Action act)
        {
            try { act(); }
            catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: the {part} of {v.Id} left out: {ex.Message}"); }
        }

        //the realm set, the lifespan of a higher grade given (never taken)
        private static bool SetRealm(WorldUnitBase u, int grade, int phase)
        {
            if (u.GetGradeLvl() == grade && u.GetPhaseLvl() == phase) return true;
            var conf = g.conf.roleGrade._allConfList.ToArray().Where(x => x.grade == grade && x.phase == phase).OrderBy(x => x.quality).ThenBy(x => x.id).FirstOrDefault();
            if (conf == null) return false;
            var life = RaceEvent.LifeByGrade;
            for (var i = u.GetGradeLvl() + 1; i <= grade && i < life.Length; i++) u.AddProperty<int>(UnitPropertyEnum.Life, life[i]);
            u.SetProperty<int>(UnitPropertyEnum.GradeID, conf.id);
            u.ClearExp();
            return u.GetGradeLvl() == grade;
        }

        /// <summary>Ids of the game itself: the destinies of the mods are states their own mod gives (a race, a constitution).</summary>
        private const int MAX_GAME_LUCK = 100000000;

        private static void SetLucks(WorldUnitBase u, WorldVisitors.Visitor v, CharacterState state)
        {
            var wanted = new List<int>();
            foreach (var l in state.Luck)
            {
                if (!int.TryParse(l.Id, out var id) || id <= 0 || id >= MAX_GAME_LUCK || !g.conf.roleCreateFeature.allConfDic.ContainsKey(id)) continue;
                var conf = g.conf.roleCreateFeature.GetItem(id);
                // for life only (a wound, a bottleneck, a pill pass), not the ones the player does not see
                if (conf == null || conf.duration != "-1" || conf.conceal != 0 || (conf.type != 1 && conf.type != 2)) continue;
                wanted.Add(id);
            }
            foreach (var id in v.Lucks.Where(x => !wanted.Contains(x)).ToList())
            {
                if (u.GetLuck(id) != null) u.DelLuck(id);
                v.Lucks.Remove(id);
            }
            foreach (var id in wanted.Where(x => !v.Lucks.Contains(x)))
            {
                if (u.GetLuck(id) != null) continue;
                u.AddLuck(id);
                v.Lucks.Add(id);
            }
        }

        private static MartialType? TypeOf(string kind)
        {
            switch (kind)
            {
                case "attack": return MartialType.SkillLeft;
                case "spell": return MartialType.SkillRight;
                case "step": return MartialType.Step;
                case "ultimate": return MartialType.Ultimate;
                case "ability": return MartialType.Ability;
                default: return null;
            }
        }

        private static bool ArtExists(MartialType type, int id) =>
            type == MartialType.Ability ? g.conf.battleAbilityBase.allConfDic.ContainsKey(id)
            : type == MartialType.Step ? g.conf.battleStepBase.allConfDic.ContainsKey(id)
            : g.conf.battleSkillAttack.allConfDic.ContainsKey(id);

        //the soleID of the art in a slot (empty: none)
        private static string InSlot(DataUnit.UnitInfoData ud, MartialType type, int slot)
        {
            switch (type)
            {
                case MartialType.SkillLeft: return ud.skillLeft;
                case MartialType.SkillRight: return ud.skillRight;
                case MartialType.Step: return ud.step;
                case MartialType.Ultimate: return ud.ultimate;
                default: return ud.abilitys != null && slot < ud.abilitys.Length ? ud.abilitys[slot] : null;
            }
        }

        //the kind of a piece of equipment: one of each is worn
        private static int KindOf(DataProps.PropsData p)
        {
            var x = p?.propsItem;
            return x == null ? 0 : x.IsRing() != null ? 1 : x.IsMount() != null ? 2 : x.IsOutfit() != null ? 3 : x.IsArtifact() != null ? 4 : 0;
        }

        //the equipped arts of the character learned and equipped, the arts it does not have forgotten. An art forged with Dao of
        //Creation is left out (its base alone would be another art); no art of a kind given: the visitor keeps its own
        private static void SetArts(WorldUnitBase u, WorldVisitors.Visitor v, CharacterState state)
        {
            var ud = u.data.unitData;
            var given = new HashSet<string>();
            var kinds = new HashSet<MartialType>();
            foreach (var s in state.Skills.Where(x => x.Slot != null && string.IsNullOrEmpty(x.Code)))
            {
                var type = TypeOf(s.Kind);
                if (type == null || !int.TryParse(s.Id, out var id) || !ArtExists(type.Value, id))
                {
                    DebugHelper.WriteLine($"MyriadRaces-Visitors: {s.Kind} {s.Id} of {v.Id} is not in this game");
                    continue;
                }
                try
                {
                    DataUnit.ActionMartialData learnt = null;
                    foreach (var kv in u.GetActionMartials())
                    {
                        var md = kv.Value?.data?.To<DataProps.MartialData>();
                        if (md != null && md.martialType == type.Value && md.baseID == id && md.martialInfo?.grade == (s.Grade ?? 1)) { learnt = kv.Value; break; }
                    }
                    if (learnt == null)
                    {
                        var made = u.AddUnitProp(type.Value, id, s.Grade ?? 1);
                        if (made == null) continue;
                        learnt = ud.StudyActionMartialProp(made.data);
                        // the book read is not left in the bag, to be robbed
                        if (u.GetUnitProp(made.data.soleID) != null) u.TryRemoveUnitProp(made.data);
                    }
                    if (learnt == null)
                    {
                        DebugHelper.WriteLine($"MyriadRaces-Visitors: {s.Kind} {id} of {v.Id} not learned");
                        continue;
                    }
                    var slot = type.Value == MartialType.Ability ? Math.Min(s.Slot.Value, Math.Max(0, (ud.abilitys?.Length ?? 1) - 1)) : 0;
                    // the game refuses a slot in use: what is in it is taken off first
                    var held = InSlot(ud, type.Value, slot);
                    var code = 0;
                    if (held != learnt.data.soleID)
                    {
                        if (!string.IsNullOrEmpty(held) && held != "0") u.CreateAction(new UnitActionMartialUnequip(type.Value, slot), false);
                        code = u.CreateAction(new UnitActionMartialEquip(learnt, slot), false);
                    }
                    if (code != 0) DebugHelper.WriteLine($"MyriadRaces-Visitors: {s.Kind} {id} of {v.Id} learned, not equipped ({code})");
                    given.Add(learnt.data.soleID);
                    kinds.Add(type.Value);
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: art {s.Id} of {v.Id}: {ex.Message}"); }
            }
            var old = new List<DataUnit.ActionMartialData>();
            foreach (var kv in u.GetActionMartials())
            {
                var md = kv.Value?.data?.To<DataProps.MartialData>();
                if (md != null && kinds.Contains(md.martialType) && !given.Contains(kv.Value.data.soleID)) old.Add(kv.Value);
            }
            foreach (var x in old)
            {
                try { u.CreateAction(new UnitActionMartialDel(x), false); }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: an old art of {v.Id} kept: {ex.Message}"); }
            }
        }

        //the equipment: a piece never given is given and worn, a piece the character no longer has is taken back; one given and
        //lost here (robbed, sold) is not given again
        private static void SetGear(WorldUnitBase u, WorldVisitors.Visitor v, CharacterState state)
        {
            var wanted = state.Equipment.Where(x => x.Slot == "artifact" || x.Slot == "ring" || x.Slot == "mount" || x.Slot == "outfit").ToList();
            foreach (var kv in v.Gear.Where(x => wanted.All(w => w.Id != x.Key)).ToList())
            {
                var held = string.IsNullOrEmpty(kv.Value) ? null : u.GetUnitProp(kv.Value);
                if (held != null) u.TryRemoveUnitProp(held);
                v.Gear.Remove(kv.Key);
            }
            foreach (var x in wanted.Where(w => !v.Gear.ContainsKey(w.Id)))
            {
                if (!int.TryParse(x.Id, out var id) || !g.conf.itemProps.allConfDic.ContainsKey(id)) continue;
                u.AddUnitProp(id, 1);
                var prop = u.GetUnitProps(id).LastOrDefault();
                if (prop == null) continue;
                v.Gear[x.Id] = prop.soleID;
                try
                {
                    if (prop.propsItem.IsRing() != null) u.CreateAction(new UnitActionEquipRingChange(prop.soleID), false);
                    else
                    {
                        // the piece of the same kind the NPC wears is taken off first
                        var equips = u.data.unitData.equips;
                        for (var i = 0; i < equips.Length; i++)
                        {
                            string worn = equips[i];
                            if (string.IsNullOrEmpty(worn) || v.Gear.Any(k => k.Key != x.Id && k.Value == worn)) continue;
                            if (KindOf(u.GetUnitProp(worn)) == KindOf(prop)) u.CreateAction(new UnitActionEquipUnequip(i), false);
                        }
                        // each kind has its own slots: the first one that takes it
                        var code = -1;
                        for (var i = 0; i < equips.Length && code != 0; i++)
                            if (string.IsNullOrEmpty(equips[i]) || equips[i] == "0") code = u.CreateAction(new UnitActionEquipEquip(prop, i, false), false);
                        if (code != 0) DebugHelper.WriteLine($"MyriadRaces-Visitors: item {id} of {v.Id} given, not worn ({code})");
                    }
                }
                catch (Exception ex) { DebugHelper.WriteLine($"MyriadRaces-Visitors: item {id} of {v.Id} not worn: {ex.Message}"); }
            }
        }
    }
}
