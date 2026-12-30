using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;

namespace UnitTests.MyriadRaces
{
    /// <summary>The battles counted for the website (BattleStats) and the pixels of the monsters filmed (PixelBox).</summary>
    [TestClass]
    public class BattleStatsTests
    {
        [TestMethod, Description("Hits: only those with damage, the hardest one, the critical ones; dealt and taken apart")]
        public void Hits()
        {
            var s = new BattleStats();
            s.Hit(true, 10, false); s.Hit(true, -30, true); s.Hit(true, 0, true); s.Hit(false, 4, false);
            Assert.AreEqual(2, s.Get(BattleStats.HITS));
            Assert.AreEqual(1, s.Get(BattleStats.CRITS));
            Assert.AreEqual(30, s.Get(BattleStats.MAX_HIT));
            Assert.AreEqual(1, s.Get(BattleStats.HITS_TAKEN));
            Assert.AreEqual(0, s.Get(BattleStats.CRITS_TAKEN));
            s.Hit(true, -(long)int.MinValue, false);
            Assert.AreEqual(2147483648L, s.Get(BattleStats.MAX_HIT));
        }

        [TestMethod, Description("Vitals: what goes down is lost, HP that goes up is gained, the others' regeneration is not counted")]
        public void Vitals()
        {
            var s = new BattleStats();
            s.Between(new BattleStats.Vitals { Hp = 100, Mp = 50, Sp = 10, Dp = 5 }, new BattleStats.Vitals { Hp = 70, Mp = 60, Sp = 4, Dp = 5 });
            s.Between(new BattleStats.Vitals { Hp = 70, Mp = 60 }, new BattleStats.Vitals { Hp = 90, Mp = 55 });
            Assert.AreEqual(30, s.Get(BattleStats.HP_LOST));
            Assert.AreEqual(20, s.Get(BattleStats.HP_GAINED));
            Assert.AreEqual(5, s.Get(BattleStats.MP_LOST));
            Assert.AreEqual(6, s.Get(BattleStats.SP_LOST));
            Assert.IsFalse(s.Totals.ContainsKey(BattleStats.DP_LOST));
        }

        [TestMethod, Description("Kills: by kind and by monster, a name kept when the next one has none; bosses first in the list, the list cut")]
        public void Kills()
        {
            var s = new BattleStats();
            for (var i = 0; i < 5; i++) s.Kill(101, "Wolf", "Common");
            s.Kill(202, "Tiger", "Elite");
            s.Kill(303, "Nine-tailed Fox", "BOSS"); s.Kill(303, "", "BOSS");
            Assert.AreEqual(5, s.Get(BattleStats.KILLS_COMMON));
            Assert.AreEqual(1, s.Get(BattleStats.KILLS_ELITE));
            Assert.AreEqual(2, s.Get(BattleStats.KILLS_BOSS));
            var list = s.MonsterList();
            CollectionAssert.AreEqual(new[] { "303", "202", "101" }, list.Select(x => x.Id).ToArray());
            Assert.AreEqual("Nine-tailed Fox", list[0].Name);
            for (var i = 1; i <= CharacterState.MAX_MONSTERS + 5; i++) s.Kill(1000 + i, "m", "Common");
            Assert.AreEqual(CharacterState.MAX_MONSTERS, s.MonsterList().Count);
        }

        [TestMethod, Description("A pixel filmed on black and on white: its colour and opacity; the part drawn; the smaller copy")]
        public void Pixels()
        {
            // 2 x 2: half red, opaque green, empty, empty
            var black = new byte[] { 128, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255 };
            var white = new byte[] { 255, 127, 127, 255, 0, 255, 0, 255, 255, 255, 255, 255, 255, 255, 255, 255 };
            var px = PixelBox.Unblend(black, white);
            CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 128, 0, 255, 0, 255, 0, 0, 0, 0, 0, 0, 0, 0 }, px);
            var box = PixelBox.Of(px, 2);
            Assert.IsTrue(!box.IsEmpty && box.Width == 2 && box.Height == 1);
            Assert.IsTrue(PixelBox.Of(new byte[16], 2).IsEmpty);
            var one = PixelBox.Shrink(px, 2, 1);
            Assert.AreEqual((128 + 255) / 4, one[3]);
            Assert.IsTrue(one[1] > one[0], "weighed by the opacity");
        }
    }
}
