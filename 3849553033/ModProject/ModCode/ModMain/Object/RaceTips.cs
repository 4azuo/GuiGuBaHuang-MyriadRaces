using System;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The text of the stats of a race (mr_race_&lt;id&gt;_tips, in any language) cut in parts for the window of the choice:
    /// "Race: X. strengths; weaknesses. With Taoist: ...". A text written otherwise stays whole in Strengths. Pure code.
    /// </summary>
    public class RaceTips
    {
        public string Strengths { get; private set; } = string.Empty;
        public string Weaknesses { get; private set; } = string.Empty;
        /// <summary>What the race gets with Taoist (the last sentence).</summary>
        public string Taoist { get; private set; } = string.Empty;

        private const string TAOIST = "Taoist";

        /// <summary>The parts of a text of stats; <paramref name="raceName"/>: the name of the race, its introduction left out.</summary>
        public static RaceTips Of(string tips, string raceName)
        {
            var r = new RaceTips();
            var text = (tips ?? string.Empty).Trim();
            // the introduction, up to the name of the race
            var name = string.IsNullOrEmpty(raceName) ? -1 : text.IndexOf(raceName, StringComparison.OrdinalIgnoreCase);
            if (name >= 0 && name < 24) text = text.Substring(name + raceName.Length).TrimStart(' ', '.', '\u3002');
            // the first ; between the strengths and the weaknesses (another one may be in the part of Taoist)
            var cut = text.IndexOfAny(new[] { ';', '\uFF1B' });
            var taoist = text.IndexOf(TAOIST, StringComparison.Ordinal);
            if (cut < 0 || (taoist >= 0 && taoist < cut)) { r.Strengths = text; return r; }
            r.Strengths = text.Substring(0, cut).Trim();
            var rest = text.Substring(cut + 1).Trim();
            taoist = rest.IndexOf(TAOIST, StringComparison.Ordinal);
            if (taoist >= 0)
            {
                // the end of the sentence before ("RES -10%. With Taoist", "-10%\u3002"); none (Thai): after the last number
                var before = rest.Substring(0, taoist);
                var end = Math.Max(before.LastIndexOf(". ", StringComparison.Ordinal), before.LastIndexOf('\u3002'));
                if (end < 0) end = before.LastIndexOf('%');
                if (end >= 0)
                {
                    r.Taoist = rest.Substring(end + 1).Trim();
                    rest = rest.Substring(0, end + 1);
                }
            }
            rest = rest.Trim().TrimEnd('.', '\u3002');
            r.Weaknesses = rest.Length == 0 ? rest : char.ToUpper(rest[0]) + rest.Substring(1);
            return r;
        }
    }
}
