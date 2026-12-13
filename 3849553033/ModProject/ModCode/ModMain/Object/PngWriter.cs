using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MOD_tzPClH.Object
{
    /// <summary>
    /// A small PNG writer with compression (zlib through DeflateStream), RGBA 8 bits, no filter: the portrait of the
    /// character for the website (at most 128 KiB; ModLib's PngEncodeHelper stores the pixels uncompressed). No game types:
    /// the unit tests read it.
    /// </summary>
    public static class PngWriter
    {
        /// <summary>A PNG of RGBA pixels given row by row from the top (<paramref name="width"/> x <paramref name="height"/> x 4 bytes).</summary>
        public static byte[] Encode(byte[] rgbaTopDown, int width, int height)
        {
            if (rgbaTopDown == null || width <= 0 || height <= 0 || rgbaTopDown.Length < width * height * 4)
                throw new ArgumentException("not width x height RGBA pixels");
            using (var ms = new MemoryStream())
            {
                ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
                var ihdr = new byte[13];
                WriteInt(ihdr, 0, (uint)width);
                WriteInt(ihdr, 4, (uint)height);
                ihdr[8] = 8; // bit depth
                ihdr[9] = 6; // RGBA
                Chunk(ms, "IHDR", ihdr);
                Chunk(ms, "IDAT", Zlib(rgbaTopDown, width, height));
                Chunk(ms, "IEND", new byte[0]);
                return ms.ToArray();
            }
        }

        /// <summary>The rows of RGBA pixels upside down (Unity reads them from the bottom).</summary>
        public static byte[] FlipRows(byte[] rgba, int width, int height)
        {
            var row = width * 4;
            var rs = new byte[row * height];
            for (var y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * row, rs, (height - 1 - y) * row, row);
            return rs;
        }

        //the zlib stream of the rows, each with its filter byte 0
        private static byte[] Zlib(byte[] rgba, int width, int height)
        {
            var row = width * 4;
            var raw = new byte[(row + 1) * height];
            for (var y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * row, raw, y * (row + 1) + 1, row);
            using (var ms = new MemoryStream())
            {
                ms.WriteByte(0x78);
                ms.WriteByte(0x9C);
                using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
                    ds.Write(raw, 0, raw.Length);
                uint a = 1, b = 0;
                foreach (var x in raw) { a = (a + x) % 65521; b = (b + a) % 65521; }
                var adler = new byte[4];
                WriteInt(adler, 0, (b << 16) | a);
                ms.Write(adler, 0, 4);
                return ms.ToArray();
            }
        }

        private static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4];
            WriteInt(len, 0, (uint)data.Length);
            s.Write(len, 0, 4);
            var t = Encoding.ASCII.GetBytes(type);
            s.Write(t, 0, 4);
            s.Write(data, 0, data.Length);
            var crc = new byte[4];
            WriteInt(crc, 0, Crc(t, data));
            s.Write(crc, 0, 4);
        }

        private static readonly uint[] CrcTable = MakeTable();

        private static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        private static uint Crc(byte[] type, byte[] data)
        {
            var c = 0xFFFFFFFFu;
            foreach (var x in type) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
            foreach (var x in data) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        private static void WriteInt(byte[] b, int at, uint v)
        {
            b[at] = (byte)(v >> 24);
            b[at + 1] = (byte)(v >> 16);
            b[at + 2] = (byte)(v >> 8);
            b[at + 3] = (byte)v;
        }

        /// <summary>A short hash of an image (hex SHA-256, its first 16 characters): sent again only when it changed.</summary>
        public static string HashOf(byte[] image)
        {
            if (image == null) return null;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var h = sha.ComputeHash(image);
                var sb = new StringBuilder();
                for (var i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
