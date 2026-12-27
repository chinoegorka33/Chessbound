using System;
using System.IO;

namespace ClassicChess
{
    internal static class GameFiles
    {
        public static readonly string Saves = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves");

        public static Stream Open(string relativePath)
        {
#if STANDALONE
            return typeof(GameFiles).Assembly.GetManifestResourceStream(relativePath)
                ?? throw new FileNotFoundException("Missing game resource", relativePath);
#else
            return File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath));
#endif
        }
    }
}
