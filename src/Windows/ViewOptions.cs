using System;
using System.IO;
using System.Linq;
using System.Security;

namespace ClassicChess
{
    internal enum DisplayMode { Windowed, Borderless, Fullscreen }

    internal sealed class ViewOptions
    {
        public DisplayMode Display;

        public static DisplayMode NextDisplay(DisplayMode mode) => mode switch
        {
            DisplayMode.Windowed => DisplayMode.Borderless,
            DisplayMode.Borderless => DisplayMode.Fullscreen,
            _ => DisplayMode.Windowed
        };
        public GraphicEffects Graphics = GraphicEffects.All;
        public bool Falling
        {
            get { return (Graphics & GraphicEffects.Ambient) != 0; }
            set
            {
                const GraphicEffects legacy = GraphicEffects.Ambient | GraphicEffects.Battle | GraphicEffects.Transitions;
                Graphics = value ? Graphics | legacy : Graphics & ~legacy;
            }
        }
        public bool Coordinates = true;
        public bool MoveHints = true;
        public AudioLevels Audio = AudioLevels.Defaults;
        public MusicProfile Music = MusicProfile.Default;
        public string Language = Lang.Default;
        public bool DeveloperMode;

        public static string PlayerPath
        {
            get { return Path.Combine(GameFiles.Saves, "settings.txt"); }
        }

        public static ViewOptions Load(string path)
        {
            var defaults = new ViewOptions();
            if (path == null || !File.Exists(path)) return defaults;
            try
            {
                string[] lines = File.ReadAllLines(path);
                int flags;
                if (lines.Length == 0 || !int.TryParse(lines[0], out flags) || flags < 0 || flags > 31 || (flags & 17) == 17)
                    return defaults;
                var graphics = (flags & 2) != 0 ? GraphicEffects.All :
                    GraphicEffects.Background | GraphicEffects.PieceMotion | GraphicEffects.Icons;
                int savedGraphics;
                if (lines.Length > 4 && int.TryParse(lines[4], out savedGraphics) && savedGraphics >= 0 && savedGraphics <= (int)GraphicEffects.All)
                    graphics = (GraphicEffects)savedGraphics;
                return new ViewOptions
                {
                    Display = (flags & 1) != 0 ? DisplayMode.Fullscreen :
                        (flags & 16) != 0 ? DisplayMode.Borderless : DisplayMode.Windowed,
                    Graphics = graphics,
                    Coordinates = (flags & 4) != 0,
                    MoveHints = (flags & 8) != 0,
                    Audio = lines.Length > 1 ? ParseAudio(lines[1]) : AudioLevels.Defaults,
                    Music = lines.Length > 5 ? MusicProfile.Load(lines.Skip(5), MusicFolder(path)) : MusicProfile.Default,
                    Language = lines.Length > 2 && Lang.IsSupported(lines[2]) ? lines[2] : Lang.Default,
                    DeveloperMode = lines.Length > 3 && lines[3] == "1"
                };
            }
            catch (IOException) { return defaults; }
            catch (UnauthorizedAccessException) { return defaults; }
            catch (SecurityException) { return defaults; }
        }

        public static string MusicFolder(string settingsPath)
        {
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath ?? PlayerPath)), "Music");
        }

        private static AudioLevels ParseAudio(string line)
        {
            string[] parts = line.Split(' ');
            var values = new int[5];
            if (parts.Length != values.Length) return AudioLevels.Defaults;
            for (int i = 0; i < values.Length; i++)
                if (!int.TryParse(parts[i], out values[i]) || values[i] < 0 || values[i] > (i == 4 ? 1 : 100))
                    return AudioLevels.Defaults;
            return new AudioLevels(values[0], values[1], values[2], values[3], values[4] == 1);
        }

        public bool Save(string path)
        {
            if (path == null) return true;
            int mode = Display == DisplayMode.Fullscreen ? 1 : Display == DisplayMode.Borderless ? 16 : 0;
            int flags = mode | (Falling ? 2 : 0) | (Coordinates ? 4 : 0) | (MoveHints ? 8 : 0);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(temp, new[] { flags.ToString(),
                    string.Format("{0} {1} {2} {3} {4}", Audio.Master, Audio.Music, Audio.Effects, Audio.Buttons, Audio.Muted ? 1 : 0),
                    Language, DeveloperMode ? "1" : "0", ((int)Graphics).ToString() }.Concat(Music.Serialize()));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (SecurityException) { return false; }
            finally
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
            }
        }
    }
}
