using System.IO;
using UnityEngine;

namespace CrowdPunch.Editor.Marketing
{
    internal static class SteamIcon
    {
        // All icon sizes divide their source exactly. Weight colour by coverage so
        // transparent texels do not turn the edges of a shortcut black.
        public static Texture2D Reduce(Texture2D source, int size, bool preview)
        {
            int width = source.width;
            int step = width / size;
            var input = source.GetPixelData<Color32>(0);
            var result = new Texture2D(size, size, TextureFormat.RGBA32, preview)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear };
            var output = result.GetPixelData<Color32>(0);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < step; j++)
                for (int i = 0; i < step; i++)
                {
                    var c = input[(y * step + j) * width + x * step + i];
                    r += c.r * c.a;
                    g += c.g * c.a;
                    b += c.b * c.a;
                    a += c.a;
                }
                int count = step * step;
                output[y * size + x] = a == 0 ? default : new Color32(
                    (byte)((r + a / 2) / a), (byte)((g + a / 2) / a), (byte)((b + a / 2) / a),
                    (byte)((a + count / 2) / count));
            }
            if (preview) result.Apply();
            return result;
        }

        public static void WriteIco(string path, Texture2D shortcut, byte[] png)
        {
            int[] sizes = { 256, 128, 64, 32, 16 };
            var frames = new byte[sizes.Length][];
            frames[0] = png;
            for (int i = 1; i < sizes.Length; i++)
            {
                var frame = Reduce(shortcut, sizes[i], false);
                try { frames[i] = frame.EncodeToPNG(); }
                finally { Object.DestroyImmediate(frame); }
            }

            using var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew));
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)frames.Length);
            int offset = 6 + 16 * frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                // ICO directory entries encode 256 as zero and point at embedded PNGs.
                byte side = sizes[i] == 256 ? (byte)0 : (byte)sizes[i];
                writer.Write(side);
                writer.Write(side);
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames) writer.Write(frame);
        }
    }
}
