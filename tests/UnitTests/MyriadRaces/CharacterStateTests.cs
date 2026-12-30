using Microsoft.VisualStudio.TestTools.UnitTesting;
using MOD_tzPClH.Object;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace UnitTests.MyriadRaces
{
    /// <summary>
    /// The state of the character sent with its code (CharacterState: the bounds of the website), the PNG of the portrait
    /// (PngWriter), the id of the character in the sync answer.
    /// </summary>
    [TestClass]
    public class CharacterStateTests
    {
        [TestMethod, Description("Bounded: the lists cut to their maximum, the texts to their length, negative numbers and empty ids dropped")]
        public void Bounded_Limits()
        {
            var s = new CharacterState { Stones = -1, Age = 20, Lifespan = 80 };
            s.Sect = new CharacterState.SectInfo { Name = new string('a', 60), Position = "Elder" };
            for (var i = 0; i < 50; i++) s.Stats.Add(new CharacterState.Stat { Key = "k" + i, Name = "n", Value = i });
            s.Luck.Add(new CharacterState.LuckItem { Id = "", Name = "no id" });
            s.Luck.Add(new CharacterState.LuckItem { Id = "1", Name = "ok", Desc = new string('d', 300) });
            for (var i = 0; i < 1100; i++) s.Bag.Add(new CharacterState.BagItem { Id = i.ToString(), Name = "x", Count = i % 3 });
            s.Bounded();
            Check.Eq(null, s.Stones, "negative stones dropped");
            Check.Eq(20, s.Age.Value, "age kept");
            Check.Eq(CharacterState.MAX_NAME, s.Sect.Name.Length, "sect name cut");
            Check.Eq(CharacterState.MAX_STATS, s.Stats.Count, "40 stats at most");
            Check.Eq(1, s.Luck.Count, "a luck without id dropped");
            Check.Eq(CharacterState.MAX_DESC, s.Luck[0].Desc.Length, "desc cut");
            Check.True(s.Bag.All(x => x.Count > 0) && s.Bag.Count <= CharacterState.MAX_BAG, "empty stacks dropped, 1000 at most");
        }

        [TestMethod, Description("The S&M options of TaoistApi 9 read from its JSON and cut to their bounds, the base of a stat kept in the code; an older Taoist: no options")]
        public void SMOptions_AndBase()
        {
            var json = "{\"SM\":{\"Preset\":3,\"Score\":10,\"Options\":[{\"Key\":\"smcfgs001\",\"Group\":\"Monster\",\"Name\":\"" + new string('n', 100)
                + "\",\"Kind\":\"percent\",\"Value\":12.5,\"Changed\":true},{\"Name\":\"no key\"}]}}";
            var s = new CharacterState { Taoist = CharacterState.TaoistProfile.Parse(json) };
            s.Stats.Add(new CharacterState.Stat { Key = "attack", Name = "ATK", Value = 43, Base = 30 });
            s.Bounded();
            var back = CharacterCode.Decode(new CharacterCode { SaveId = "abc", Race = "human", Grade = 1, Phase = 1, State = s }.Encode()).State;
            var o = back.Taoist.SM.Options.Single();
            Check.Eq(CharacterState.MAX_OPTION_NAME, o.Name.Length, "name cut, the option without a key dropped");
            Check.Eq(12.5, o.Value, "value");
            Check.Eq(true, o.Changed.Value, "changed");
            Check.Eq(30, back.Stats.Single().Base.Value, "base");
            Check.Eq(null, CharacterState.TaoistProfile.Parse("{\"SM\":{\"Preset\":-1}}").Bounded().SM.Options, "an older Taoist: none");
        }

        [TestMethod, Description("The refine and expertise levels of TaoistApi 10 read from its JSON, cut to their bounds and kept in the code; an older Taoist: none")]
        public void Gear_OfTaoist()
        {
            var json = "{\"s1\":{\"Refine\":{\"Level\":120,\"Exp\":5000,\"Next\":5100},\"Expert\":{\"Level\":3,\"Exp\":9},\"Adds\":["
                + "{\"From\":\"slot\",\"Name\":\"" + new string('n', 60) + "\",\"Value\":1.25,\"Tier\":7},{\"From\":\"refine\",\"Value\":1}]}}";
            var gear = CharacterState.GearInfo.Parse(json);
            var s = new CharacterState();
            s.Equipment.Add(new CharacterState.Item { Id = "1", Name = "Sword", Taoist = gear["s1"] });
            s.Skills.Add(new CharacterState.Skill { Id = "2", Name = "Palm" });
            s.Bounded();
            var back = CharacterCode.Decode(new CharacterCode { SaveId = "abc", Race = "human", Grade = 1, Phase = 1, State = s }.Encode()).State;
            var x = back.Equipment.Single().Taoist;
            Check.Eq(120, x.Refine.Level, "refine level");
            Check.Eq(3, x.Expert.Level, "expertise level");
            Check.Eq(null, x.Expert.Next, "the last level: no next");
            Check.Eq(CharacterState.MAX_NAME, x.Adds.Single().Name.Length, "name cut, the stat without a name dropped");
            Check.Eq(1.25, x.Adds.Single().Value, "value");
            Check.Eq(null, back.Skills.Single().Taoist, "nothing added: absent");
            Check.Eq(0, CharacterState.GearInfo.Parse(null).Count, "an older Taoist: none");
            Check.Eq(0, CharacterState.GearInfo.Parse("[1").Count, "not readable: none");
        }

        [TestMethod, Description("KindOf: the martial types of the game as the kinds of the website; GradeOf: 1..6 only")]
        public void Kinds_AndGrades()
        {
            Check.Eq("attack", CharacterState.KindOf("SkillLeft"), "left");
            Check.Eq("spell", CharacterState.KindOf("SkillRight"), "right (a spell, right click)");
            Check.Eq("step", CharacterState.KindOf("Step"), "step");
            Check.Eq("ultimate", CharacterState.KindOf("Ultimate"), "ultimate");
            Check.Eq("ability", CharacterState.KindOf("Ability"), "ability");
            Check.Eq("other", CharacterState.KindOf("Other"), "another kind as sent, lower case");
            Check.Eq(null, CharacterState.GradeOf(0), "0: none");
            Check.Eq(6, CharacterState.GradeOf(6).Value, "6");
            Check.Eq(null, CharacterState.GradeOf(7), "7: none");
        }

        [TestMethod, Description("The code carries the state (not in the chain) and is read back; its JSON may be 256 KiB")]
        public void Code_WithState()
        {
            var c = new CharacterCode { SaveId = "abc", Race = "human", Grade = 1, Phase = 1, State = new CharacterState { Stones = 500 } };
            c.State.Skills.Add(new CharacterState.Skill { Id = "1", Name = "Palm", Kind = "attack", Grade = 2, Level = 3, Code = "DOC1:x" });
            c.State.Skills.Add(new CharacterState.Skill { Id = "2", Name = "Long", Code = new string('c', 5000) });
            c.State.Bounded();
            var back = CharacterCode.Decode(c.Encode());
            Check.True(back?.State != null, "state read back");
            Check.Eq(500, back.State.Stones.Value, "stones");
            Check.Eq("Palm", back.State.Skills[0].Name, "skill");
            Check.Eq("DOC1:x", back.State.Skills[0].Code, "the code of its design");
            Check.Eq(null, back.State.Skills[1].Code, "a code too long left out, never cut");
            Check.Eq(256 * 1024, CharacterCode.MAX_JSON_BYTES, "the website's limit");
        }

        [TestMethod, Description("The sync answer of a newer website gives the id of the character")]
        public void Answer_Id()
        {
            var a = WebsiteAnswer.Read(200, "{\"id\":42,\"acked\":3,\"nonce\":\"n\",\"url\":\"https://fpage.site/tol/characters/view?id=42\",\"verified\":true}");
            Check.Eq("42", a.Id, "id");
            Check.Eq(null, WebsiteAnswer.Read(200, "{\"acked\":3,\"nonce\":\"n\",\"url\":\"u\",\"verified\":false}").Id, "an older website: none");
        }

        [TestMethod, Description("PngWriter: a PNG whose zlib data inflates back to the rows; FlipRows; the hash")]
        public void Png_RoundTrip()
        {
            int w = 3, h = 2;
            var px = Enumerable.Range(0, w * h * 4).Select(i => (byte)(i * 7)).ToArray();
            var png = PngWriter.Encode(px, w, h);
            Check.True(png.Take(8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }), "PNG signature");
            // the IDAT chunk: after the signature (8) and IHDR (4 + 4 + 13 + 4)
            var at = 8 + 25;
            var len = (png[at] << 24) | (png[at + 1] << 16) | (png[at + 2] << 8) | png[at + 3];
            Check.Eq("IDAT", System.Text.Encoding.ASCII.GetString(png, at + 4, 4), "IDAT next");
            using (var z = new MemoryStream(png, at + 8 + 2, len - 2 - 4))
            using (var inf = new DeflateStream(z, CompressionMode.Decompress))
            using (var outMs = new MemoryStream())
            {
                inf.CopyTo(outMs);
                var raw = outMs.ToArray();
                Check.Eq((w * 4 + 1) * h, raw.Length, "rows with their filter byte");
                Check.True(raw.Skip(1).Take(w * 4).SequenceEqual(px.Take(w * 4)), "the first row");
            }
            var flipped = PngWriter.FlipRows(px, w, h);
            Check.True(flipped.Take(w * 4).SequenceEqual(px.Skip(w * 4).Take(w * 4)), "rows upside down");
            Check.Eq(16, PngWriter.HashOf(png).Length, "a 16-character hash");
            Check.True(PngWriter.HashOf(png) != PngWriter.HashOf(PngWriter.Encode(flipped, w, h)), "another image, another hash");
        }

        [TestMethod, Description("IconUpload.IdsOf: the ids to ask about: items (equipment and bag) and skills once each, valid ids only, no luck")]
        public void Icons_IdsOf()
        {
            var s = new CharacterState();
            s.Equipment.Add(new CharacterState.Item { Id = "10", Name = "a" });
            s.Bag.Add(new CharacterState.BagItem { Id = "10", Name = "a", Count = 2 });
            s.Bag.Add(new CharacterState.BagItem { Id = "bad id!", Name = "b", Count = 1 });
            s.Skills.Add(new CharacterState.Skill { Id = "301", Name = "c" });
            s.Luck.Add(new CharacterState.LuckItem { Id = "5", Name = "d" });
            var ids = MOD_tzPClH.Helper.IconUpload.IdsOf(s);
            Check.Eq("10", string.Join(",", ids["item"]), "an item once, the bad id dropped");
            Check.Eq("301", string.Join(",", ids["skill"]), "the skill");
            Check.Eq(0, ids["luck"].Count, "no luck icon (a coloured label in the game)");
        }
    }
}
