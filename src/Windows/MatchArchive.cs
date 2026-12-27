using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ClassicChess
{
    internal sealed class ArchiveEntry
    {
        public readonly Guid Id;
        public readonly DateTime SavedAt;
        public readonly ClassicStats Stats;
        public readonly RogueStats? Run;
        public readonly int Mode;
        public readonly bool PartialHistory;
        public readonly bool DeveloperRun;

        public ArchiveEntry(Guid id, DateTime savedAt, ClassicStats stats, int mode, bool partialHistory = false)
        {
            Id = id; SavedAt = savedAt; Stats = stats; Mode = mode; PartialHistory = partialHistory;
        }

        public ArchiveEntry(Guid id, DateTime savedAt, RogueStats run, bool partialHistory = false, bool developerRun = false)
        {
            Id = id; SavedAt = savedAt; Run = run; PartialHistory = partialHistory; DeveloperRun = developerRun;
        }

        public string ModeName { get { return Run.HasValue ? Lang.Get("Рогалик") : Mode < 0 ? Lang.Get("Локальная сеть") : Mode == 0 ? Lang.Get("На одном компьютере") : Lang.Get("ИИ · ") + ChessAi.Name((AiLevel)Mode); } }
        public string First { get { return Mode < 0 ? Lang.Get("Хост") : Lang.Get("Белые"); } }
        public string Second { get { return Mode < 0 ? Lang.Get("Гость") : Mode == 0 ? Lang.Get("Чёрные") : Lang.Get("ИИ"); } }
        public override string ToString() { return SavedAt.ToLocalTime().ToString("g", Lang.Culture) + "   ·   " + ModeName; }
    }

    internal sealed class MatchArchive
    {
        private const string Version = "chess-archive:1";
        private const string RogueVersion = "chess-archive:rogue:1";
        private const string DeveloperRogueVersion = "chess-archive:rogue:dev:1";
        private readonly string folder;

        public MatchArchive(string folder) { this.folder = folder; }

        private string PathFor(Guid id) { return Path.Combine(folder, id.ToString("N") + ".txt"); }
        public bool Contains(Guid id) { return Read(PathFor(id)) != null; }

        public bool Store(ArchiveEntry entry)
        {
            string path = PathFor(entry.Id), temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            if (Contains(entry.Id)) return true;
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(temp, new[] { entry.DeveloperRun ? DeveloperRogueVersion : entry.Run.HasValue ? RogueVersion : Version,
                    string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", entry.SavedAt.Ticks, entry.Mode, entry.PartialHistory ? 1 : 0),
                    entry.Run.HasValue ? entry.Run.Value.Serialize() : entry.Stats.Serialize() });
                File.Move(temp, path);
                return true;
            }
            catch (Exception error)
            {
                if (!GameSave.IsFileError(error)) throw;
                return Contains(entry.Id);
            }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception error) { if (!GameSave.IsFileError(error)) throw; }
            }
        }

        public ArchiveEntry[] Load(out bool failed)
        {
            failed = false;
            try
            {
                if (!Directory.Exists(folder)) return new ArchiveEntry[0];
                var entries = new List<ArchiveEntry>();
                foreach (string path in Directory.EnumerateFiles(folder, "*.txt"))
                {
                    var entry = Read(path);
                    if (entry == null) failed = true;
                    else entries.Add(entry);
                }
                return entries.OrderByDescending(entry => entry.SavedAt).ToArray();
            }
            catch (Exception error)
            {
                if (!GameSave.IsFileError(error)) throw;
                failed = true;
                return new ArchiveEntry[0];
            }
        }

        private static ArchiveEntry Read(string path)
        {
            try
            {
                Guid id;
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out id) || !File.Exists(path)) return null;
                using (var reader = new StreamReader(path))
                {
                    string version = reader.ReadLine();
                    if (version != Version && version != RogueVersion && version != DeveloperRogueVersion) return null;
                    var fields = (reader.ReadLine() ?? "").Split(' ');
                    long ticks;
                    int mode;
                    if (fields.Length != 3 || !long.TryParse(fields[0], out ticks) || ticks <= 0 || ticks > DateTime.MaxValue.Ticks ||
                        !int.TryParse(fields[1], out mode) || mode < -1 || mode > (int)AiLevel.Cheater ||
                        (fields[2] != "0" && fields[2] != "1")) return null;
                    var date = new DateTime(ticks, DateTimeKind.Utc);
                    string payload = reader.ReadLine();
                    if (reader.ReadLine() != null) return null;
                    if (version != Version)
                    {
                        RogueStats run;
                        return RogueStats.Read(payload, out run) ? new ArchiveEntry(id, date, run, fields[2] == "1",
                            version == DeveloperRogueVersion) : null;
                    }
                    ClassicStats stats;
                    return ClassicStats.Read(payload, out stats) && stats.Rounds > 0
                        ? new ArchiveEntry(id, date, stats, mode, fields[2] == "1") : null;
                }
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; return null; }
        }
    }
}
