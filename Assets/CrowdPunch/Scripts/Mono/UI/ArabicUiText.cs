using System;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

namespace CrowdPunch.Mono.UI
{
    internal static class ArabicUiText
    {
        internal static string Shape(string text)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (string.IsNullOrEmpty(text) || !icuAvailable) return text;
            try
            {
                var lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    if (Array.Exists(lines[i].ToCharArray(), c => c is >= '\u0600' and <= '\u08FF'))
                        lines[i] = ShapeLine(lines[i]);
                return string.Join("\n", lines);
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
            {
                icuAvailable = false;
            }
#endif
            return text;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static bool icuAvailable = true;
        private const uint ShapeLetters = 8;
        private const uint MirrorCharacters = 2;
        private const uint RemoveBidiControls = 8;

        private static string ShapeLine(string line)
        {
            var shaped = new char[line.Length];
            int error = 0;
            // uGUI's legacy generator expects visual order and does not join Arabic letters.
            int length = u_shapeArabic(line, line.Length, shaped, shaped.Length, ShapeLetters, ref error);
            if (error > 0) return line;

            var pinnedText = GCHandle.Alloc(shaped, GCHandleType.Pinned);
            IntPtr paragraph = IntPtr.Zero;
            try
            {
                paragraph = ubidi_open();
                if (paragraph == IntPtr.Zero) return line;
                error = 0;
                ubidi_setPara(paragraph, pinnedText.AddrOfPinnedObject(), length, 1, IntPtr.Zero, ref error);
                if (error > 0) return line;

                var visual = new char[length];
                length = ubidi_writeReordered(paragraph, visual, visual.Length, MirrorCharacters | RemoveBidiControls, ref error);
                return error > 0 ? line : new string(visual, 0, length);
            }
            finally
            {
                if (paragraph != IntPtr.Zero) ubidi_close(paragraph);
                pinnedText.Free();
            }
        }

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int u_shapeArabic(string source, int sourceLength, [Out] char[] destination,
            int destinationCapacity, uint options, ref int error);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern IntPtr ubidi_open();

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern void ubidi_setPara(IntPtr paragraph, IntPtr text, int length, byte level,
            IntPtr embeddingLevels, ref int error);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int ubidi_writeReordered(IntPtr paragraph, [Out] char[] destination, int capacity,
            uint options, ref int error);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern void ubidi_close(IntPtr paragraph);
#endif
    }
}
