using System;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// The RGBA pixels of a filmed model (MonsterCapture): its transparency from two films, the part drawn, a smaller copy.
    /// No game types: the unit tests read it.
    /// </summary>
    public struct PixelBox
    {
        public int X0, Y0, X1, Y1; // the last ones included
        public bool IsEmpty => X1 < X0 || Y1 < Y0;
        public int Width => X1 - X0 + 1;
        public int Height => Y1 - Y0 + 1;
        public float CenterX => (X0 + X1 + 1) / 2f;
        public float CenterY => (Y0 + Y1 + 1) / 2f;

        /// <summary>The part of a square picture with something drawn (alpha above 24).</summary>
        public static PixelBox Of(byte[] rgba, int size)
        {
            var b = new PixelBox { X0 = size, Y0 = size, X1 = -1, Y1 = -1 };
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    if (rgba[(y * size + x) * 4 + 3] <= 24) continue;
                    b.X0 = Math.Min(b.X0, x); b.X1 = Math.Max(b.X1, x);
                    b.Y0 = Math.Min(b.Y0, y); b.Y1 = Math.Max(b.Y1, y);
                }
            return b;
        }

        /// <summary>The same picture filmed on black and on white: the colours without the background and their opacity.</summary>
        public static byte[] Unblend(byte[] onBlack, byte[] onWhite)
        {
            var rs = new byte[onBlack.Length];
            for (var i = 0; i + 3 < rs.Length; i += 4)
            {
                var through = (onWhite[i] - onBlack[i] + onWhite[i + 1] - onBlack[i + 1] + onWhite[i + 2] - onBlack[i + 2]) / 3;
                var a = Math.Max(0, Math.Min(255, 255 - through));
                if (a == 0) continue;
                for (var c = 0; c < 3; c++) rs[i + c] = (byte)Math.Min(255, onBlack[i + c] * 255 / a);
                rs[i + 3] = (byte)a;
            }
            return rs;
        }

        /// <summary>A square picture made smaller: each pixel the mean of those it covers, weighed by their opacity.</summary>
        public static byte[] Shrink(byte[] rgba, int from, int to)
        {
            var rs = new byte[to * to * 4];
            for (var y = 0; y < to; y++)
                for (var x = 0; x < to; x++)
                {
                    int y0 = y * from / to, y1 = Math.Max(y0 + 1, (y + 1) * from / to), x0 = x * from / to, x1 = Math.Max(x0 + 1, (x + 1) * from / to);
                    long r = 0, gr = 0, b = 0, a = 0;
                    for (var v = y0; v < y1; v++)
                        for (var u = x0; u < x1; u++)
                        {
                            var i = (v * from + u) * 4;
                            var w = rgba[i + 3];
                            r += rgba[i] * w; gr += rgba[i + 1] * w; b += rgba[i + 2] * w; a += w;
                        }
                    if (a == 0) continue;
                    var o = (y * to + x) * 4;
                    rs[o] = (byte)(r / a); rs[o + 1] = (byte)(gr / a); rs[o + 2] = (byte)(b / a);
                    rs[o + 3] = (byte)(a / ((y1 - y0) * (x1 - x0)));
                }
            return rs;
        }
    }
}
