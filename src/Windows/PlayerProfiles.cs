using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ClassicChess
{
    internal sealed class PlayerProfile
    {
        public readonly Guid Id;
        public readonly string Name;
        internal readonly string Folder;
        private long pendingTime;
        public GameSave Storage { get { return new GameSave(Path.Combine(Folder, "game.txt")); } }

        public PlayerProfile(Guid id, string name, string folder) { Id = id; Name = name; Folder = folder; }

        private string TimeFile { get { return Path.Combine(Folder, "playtime.txt"); } }

        public long PlayTime
        {
            get
            {
                long saved;
                return TryReadTime(out saved) ? saved + pendingTime : pendingTime;
            }
        }

        private bool TryReadTime(out long time)
        {
            time = 0;
            try { return !File.Exists(TimeFile) || (long.TryParse(File.ReadAllText(TimeFile), out time) && time >= 0); }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; return false; }
        }

        public bool AddTime(long milliseconds)
        {
            pendingTime += milliseconds;
            if (pendingTime == 0) return true;
            long saved;
            if (!Directory.Exists(Folder) || !TryReadTime(out saved) ||
                !PlayerProfiles.WriteFile(TimeFile, new[] { (saved + pendingTime).ToString(CultureInfo.InvariantCulture) })) return false;
            pendingTime = 0;
            return true;
        }

        internal (int Classic,int Runs,string Duration,long Wins) Summary()
        {
            bool failed;
            var records = Storage.Archive().Load(out failed);
            int rogue = records.Count(entry => entry.Run.HasValue);
            long wins = records.Where(entry => entry.Run.HasValue).Sum(entry => (long)entry.Run.Value.Wins);
            return (records.Length-rogue,rogue,new ClassicStats { Milliseconds = PlayTime }.Duration,wins);
        }

        public string Statistics()
        {
            var summary=Summary();
            return Lang.Format("Завершено: Классика {0}  ·  Рогалик {1}\nВ игре {2}  ·  Побед в забегах {3}",
                summary.Classic,summary.Runs,summary.Duration,summary.Wins);
        }
    }

    internal sealed class PlayerProfiles
    {
        public const int Limit = 3;
        public const int SaveSlots = 5;
        private const string Version = "chess-profiles:1";
        private readonly string folder, index;
        private PlayerProfile[] profiles = new PlayerProfile[0];
        public IEnumerable<PlayerProfile> Entries { get { return profiles; } }
        public PlayerProfile Active { get; private set; }
        public bool Available { get; private set; }

        public PlayerProfiles(string folder, string legacyFolder = null)
        {
            this.folder = folder;
            index = Path.Combine(folder, "profiles.txt");
            try
            {
                if (File.Exists(index)) Available = Load();
                else Available = CreateInitial(legacyFolder);
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; }
        }

        public static PlayerProfiles ForPlayer()
        {
            string root = GameFiles.Saves;
            return new PlayerProfiles(Path.Combine(root, "profiles"), root);
        }

        private PlayerProfile Entry(Guid id, string name)
        { return new PlayerProfile(id, name, Path.Combine(folder, id.ToString("N"))); }

        private bool Load()
        {
            string[] lines = File.ReadAllLines(index);
            if (lines.Length < 2 || lines.Length > Limit + 2 || lines[0] != Version) return false;
            var list = new List<PlayerProfile>();
            foreach (string line in lines.Skip(2))
            {
                string[] fields = line.Split('\t');
                Guid id;
                if (fields.Length != 2 || !Guid.TryParseExact(fields[0], "N", out id) || id == Guid.Empty ||
                    !ValidName(fields[1]) || list.Any(item => item.Id == id)) return false;
                list.Add(Entry(id, fields[1]));
            }
            Guid selected;
            if (!Guid.TryParseExact(lines[1], "N", out selected)) return false;
            var active = list.FirstOrDefault(item => item.Id == selected);
            if ((list.Count == 0 && selected != Guid.Empty) || (list.Count != 0 && active == null)) return false;
            foreach (var player in list)
            {
                string discarded = DiscardedPath(player);
                if (!Directory.Exists(player.Folder) && Directory.Exists(discarded)) Directory.Move(discarded, player.Folder);
            }
            profiles = list.ToArray();
            Active = active;
            return true;
        }

        public static bool ValidName(string name)
        { return !string.IsNullOrWhiteSpace(name) && name.Length <= 22 && !name.Any(char.IsControl); }

        private bool CreateInitial(string legacyFolder)
        {
            var player = Entry(Guid.NewGuid(), Lang.Get("Профиль 1"));
            try
            {
                Directory.CreateDirectory(player.Folder);
                if (legacyFolder != null) CopyLegacy(legacyFolder, player);
                return SetProfiles(new[] { player }, player);
            }
            finally { if (Active == null) RemoveFolder(player.Folder); }
        }

        private static void CopyLegacy(string from, PlayerProfile player)
        {
            var names = new[] { "game.txt", "rogue-game.txt" }.Concat(Enumerable.Range(1, SaveSlots).Select(i => "game.txt.slot" + i));
            foreach (string name in names)
            {
                string source = Path.Combine(from, name);
                if (File.Exists(source)) File.Copy(source, Path.Combine(player.Folder, name));
            }
            string sourceArchive = Path.Combine(from, "game.txt.archive");
            if (Directory.Exists(sourceArchive))
            {
                string destination = Path.Combine(player.Folder, "game.txt.archive");
                Directory.CreateDirectory(destination);
                foreach (string file in Directory.EnumerateFiles(sourceArchive, "*.txt"))
                    File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            }
            var storage = player.Storage;
            bool ignored;
            var archive = storage.Archive();
            var records = archive.Load(out ignored);
            long previousTime = records.Where(entry => !entry.Run.HasValue).Sum(entry => entry.Stats.Milliseconds);
            for (int i = 1; i <= SaveSlots; i++)
            {
                var slot = storage.ForSlot(i);
                var open = slot.Exists ? slot.LoadClassic() : i == 1 ? storage.LoadClassic() : null;
                if (open != null && !archive.Contains(open.Id)) previousTime += open.Previous.Milliseconds + open.Elapsed;
            }
            if (!player.AddTime(previousTime)) throw new IOException("Could not migrate profile time.");
        }

        public bool Create(string name)
        {
            if (!Available || profiles.Length >= Limit || !ValidName(name) ||
                profiles.Any(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))) return false;
            var player = Entry(Guid.NewGuid(), name);
            try
            {
                Directory.CreateDirectory(player.Folder);
                return SetProfiles(profiles.Concat(new[] { player }).ToArray(), player);
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; return false; }
            finally { if (Active != player) RemoveFolder(player.Folder); }
        }

        public bool Select(PlayerProfile player)
        { return Available && profiles.Contains(player) && (Active == player || SetProfiles(profiles, player)); }

        public bool Delete(PlayerProfile player)
        {
            if (!Available || !profiles.Contains(player)) return false;
            var survivors = profiles.Where(entry => entry != player).ToArray();
            var selected = Active == player ? survivors.FirstOrDefault() : Active;
            string discarded = DiscardedPath(player);
            bool moved = false;
            try
            {
                if (Directory.Exists(player.Folder))
                {
                    Directory.Move(player.Folder, discarded);
                    moved = true;
                }
                if (!SetProfiles(survivors, selected))
                {
                    if (moved) Directory.Move(discarded, player.Folder);
                    return false;
                }
                if (moved) RemoveFolder(discarded);
                return true;
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; return false; }
        }

        private string DiscardedPath(PlayerProfile player)
        { return Path.Combine(folder, "removed-" + player.Id.ToString("N")); }

        private bool SetProfiles(PlayerProfile[] list, PlayerProfile selected)
        {
            Guid activeId = selected == null ? Guid.Empty : selected.Id;
            if (!WriteFile(index, new[] { Version, activeId.ToString("N") }.Concat(list.Select(p => p.Id.ToString("N") + "\t" + p.Name))))
                return false;
            profiles = list;
            Active = selected;
            return true;
        }

        internal static bool WriteFile(string path, IEnumerable<string> lines)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, lines, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; return false; }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception error) { if (!GameSave.IsFileError(error)) throw; }
            }
        }

        private static void RemoveFolder(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, true); }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; }
        }
    }
}
