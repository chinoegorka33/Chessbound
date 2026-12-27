namespace ClassicChess;

internal static class Program
{
    public static void Main()
    {
        Lang.Select(ViewOptions.Load(ViewOptions.PlayerPath).Language);
        Application.Initialize(true);
        try
        {
            GameAudio.Start();
            while (true)
            {
                using var window = new ChessWindow();
                Application.Run(window);
                if (window.NextLanguage == null) break;
                Lang.Select(window.NextLanguage);
            }
        }
        finally
        {
            GameAudio.Stop();
            Application.Shutdown();
        }
    }
}
